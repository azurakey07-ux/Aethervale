using System;
using System.Collections.Generic;
using Aethervale.Civilization;
using Aethervale.Core;
using UnityEngine;

namespace Aethervale.Army
{
    public enum ExpeditionRunState
    {
        InProgress = 0,
        CompletedAwaitingClaim = 1
    }

    [Serializable]
    public class ActiveExpeditionRun
    {
        public string runId;
        public string expeditionId;
        public List<UnitAmount> assignedSquad = new List<UnitAmount>();
        public int squadPower;
        public float successChance;
        public double remainingSeconds;
        public double totalDurationSeconds;
        public int state;
        public bool rolledSuccess;

        public ExpeditionRunState ParsedState => (ExpeditionRunState)Mathf.Clamp(state, 0, 1);

        public float Progress =>
            totalDurationSeconds <= 0.001
                ? 1f
                : Mathf.Clamp01((float)(1.0 - (remainingSeconds / totalDurationSeconds)));
    }

    [Serializable]
    public class ExpeditionSaveBundle
    {
        public List<ActiveExpeditionRun> activeRuns = new List<ActiveExpeditionRun>();
    }

    /// <summary>
    /// Mengelola misi ekspedisi PvE berbasis timer:
    /// - Mengirim pasukan dari BarracksBuilding ke ekspedisi yang terbuka sesuai level Citadel.
    /// - Menghitung peluang sukses dari perbandingan Combat Power skuad vs Recommended Power.
    /// - Memberikan hadiah material langka ke Barn + Koin + XP saat menang, atau pemulihan cedera saat gagal.
    /// - Mendukung penuh offline progress melalui SaveSystem.
    /// </summary>
    [DefaultExecutionOrder(-5)]
    public class ExpeditionManager : MonoBehaviour, ISaveableModule
    {
        public static ExpeditionManager Instance { get; private set; }

        [Header("Expedition Rules")]
        [SerializeField] private int maxConcurrentExpeditions = 2;
        [SerializeField] private float defeatConsolationRatio = 0.25f;

        private readonly List<ExpeditionDefinition> _availableExpeditions = new List<ExpeditionDefinition>();
        private readonly List<ActiveExpeditionRun> _activeRuns = new List<ActiveExpeditionRun>();

        public string SaveModuleKey => "Expeditions";
        public int MaxConcurrentExpeditions => maxConcurrentExpeditions;
        public IReadOnlyList<ExpeditionDefinition> AvailableExpeditions => _availableExpeditions;
        public IReadOnlyList<ActiveExpeditionRun> ActiveRuns => _activeRuns;

        public event Action<ActiveExpeditionRun> OnExpeditionStarted;
        public event Action<ActiveExpeditionRun> OnExpeditionFinished;
        public event Action<ActiveExpeditionRun, bool> OnExpeditionClaimed;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            LoadExpeditionDefinitions();
        }

        private void Start()
        {
            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.RegisterModule(this);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            AdvanceExpeditions(Time.unscaledDeltaTime);
        }

        private void LoadExpeditionDefinitions()
        {
            _availableExpeditions.Clear();
            EconomyDatabase db = EconomyDatabase.Instance;
            if (db != null && db.IsLoaded && db.Root.expeditions != null)
            {
                _availableExpeditions.AddRange(db.Root.expeditions);
            }
        }

        public ExpeditionDefinition GetExpeditionDefinition(string expeditionId)
        {
            for (int i = 0; i < _availableExpeditions.Count; i++)
            {
                if (_availableExpeditions[i].id == expeditionId)
                {
                    return _availableExpeditions[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Menghitung peluang sukses (0..1) berdasarkan Combat Power skuad terhadap Recommended Power misi.
        /// </summary>
        public float CalculateSuccessChance(int squadPower, int recommendedPower)
        {
            if (squadPower <= 0)
            {
                return 0f;
            }

            if (recommendedPower <= 0 || squadPower >= recommendedPower)
            {
                return 1f;
            }

            float ratio = (float)squadPower / recommendedPower;
            return Mathf.Clamp(0.15f + 0.80f * ratio, 0.15f, 0.95f);
        }

        public bool CanStartExpedition(string expeditionId, IReadOnlyList<UnitAmount> squad, out string reason)
        {
            reason = string.Empty;

            if (_activeRuns.Count >= maxConcurrentExpeditions)
            {
                reason = $"Batas ekspedisi aktif penuh ({_activeRuns.Count}/{maxConcurrentExpeditions}).";
                return false;
            }

            ExpeditionDefinition def = GetExpeditionDefinition(expeditionId);
            if (def == null)
            {
                reason = $"Misi ekspedisi '{expeditionId}' tidak ditemukan.";
                return false;
            }

            int citadelLv = CivilizationManager.Instance != null ? CivilizationManager.Instance.CitadelLevel : 1;
            if (citadelLv < def.unlockCitadelLevel)
            {
                reason = $"{def.name} membutuhkan Citadel Lv {def.unlockCitadelLevel}.";
                return false;
            }

            BarracksBuilding barracks = BarracksBuilding.Instance;
            if (barracks == null)
            {
                reason = "Warriors' Barracks tidak ditemukan di Scene.";
                return false;
            }

            if (!barracks.CanDeploySquad(squad, out int _, out reason))
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// Memulai misi ekspedisi PvE dengan skuad yang dipilih pemain.
        /// </summary>
        public bool TryStartExpedition(string expeditionId, List<UnitAmount> squad)
        {
            if (!CanStartExpedition(expeditionId, squad, out string reason))
            {
                Debug.LogWarning($"[Expedition] Gagal memulai '{expeditionId}': {reason}");
                return false;
            }

            ExpeditionDefinition def = GetExpeditionDefinition(expeditionId);
            BarracksBuilding barracks = BarracksBuilding.Instance;

            if (!barracks.TryDeploySquad(squad, out int totalPower))
            {
                return false;
            }

            float chance = CalculateSuccessChance(totalPower, def.recommendedPower);
            ActiveExpeditionRun run = new ActiveExpeditionRun
            {
                runId = Guid.NewGuid().ToString("N").Substring(0, 8),
                expeditionId = def.id,
                assignedSquad = new List<UnitAmount>(squad),
                squadPower = totalPower,
                successChance = chance,
                remainingSeconds = Math.Max(1.0, def.durationSeconds),
                totalDurationSeconds = Math.Max(1.0, def.durationSeconds),
                state = (int)ExpeditionRunState.InProgress,
                rolledSuccess = false
            };

            _activeRuns.Add(run);
            OnExpeditionStarted?.Invoke(run);

            Debug.Log($"[Expedition] Skuad (Power {totalPower}, Peluang Sukses {Mathf.RoundToInt(chance * 100f)}%) berangkat ke {def.name} ({def.durationSeconds}d).");
            return true;
        }

        /// <summary>
        /// Shortcut untuk langsung mengirim skuad otomatis terbaik dari Barak ke misi tertentu.
        /// </summary>
        public bool TryStartAutoSquadExpedition(string expeditionId)
        {
            ExpeditionDefinition def = GetExpeditionDefinition(expeditionId);
            BarracksBuilding barracks = BarracksBuilding.Instance;
            if (def == null || barracks == null)
            {
                return false;
            }

            List<UnitAmount> autoSquad = barracks.BuildAutoSquad(def.recommendedPower);
            return TryStartExpedition(expeditionId, autoSquad);
        }

        public void AdvanceExpeditions(double elapsedSeconds)
        {
            if (elapsedSeconds <= 0.0 || _activeRuns.Count == 0)
            {
                return;
            }

            for (int i = 0; i < _activeRuns.Count; i++)
            {
                ActiveExpeditionRun run = _activeRuns[i];
                if (run.ParsedState != ExpeditionRunState.InProgress)
                {
                    continue;
                }

                run.remainingSeconds = Math.Max(0.0, run.remainingSeconds - elapsedSeconds);
                if (run.remainingSeconds <= 0.0)
                {
                    run.state = (int)ExpeditionRunState.CompletedAwaitingClaim;
                    run.rolledSuccess = UnityEngine.Random.value <= run.successChance;
                    ExpeditionDefinition def = GetExpeditionDefinition(run.expeditionId);
                    string expName = def != null ? def.name : run.expeditionId;
                    string statusText = run.rolledSuccess ? "BERHASIL" : "GAGAL (Pasukan Cedera)";
                    Debug.Log($"[Expedition] Ekspedisi '{expName}' selesai: {statusText}! Siap diklaim.");
                    OnExpeditionFinished?.Invoke(run);
                }
            }
        }

        /// <summary>
        /// Mengklaim hasil ekspedisi yang sudah selesai: hadiah material langka masuk ke Barn (cek ruang kosong),
        /// Koin + XP ditambahkan, dan pasukan dikembalikan ke Barak.
        /// </summary>
        public bool TryClaimExpedition(string runId)
        {
            int index = -1;
            for (int i = 0; i < _activeRuns.Count; i++)
            {
                if (_activeRuns[i].runId == runId)
                {
                    index = i;
                    break;
                }
            }

            if (index < 0)
            {
                return false;
            }

            ActiveExpeditionRun run = _activeRuns[index];
            if (run.ParsedState != ExpeditionRunState.CompletedAwaitingClaim)
            {
                Debug.LogWarning("[Expedition] Ekspedisi masih berlangsung dan belum bisa diklaim.");
                return false;
            }

            ExpeditionDefinition def = GetExpeditionDefinition(run.expeditionId);
            InventoryManager inv = InventoryManager.Instance;
            BarracksBuilding barracks = BarracksBuilding.Instance;

            if (run.rolledSuccess && def != null)
            {
                if (inv != null && def.rewardItems != null && def.rewardItems.Length > 0)
                {
                    if (!inv.HasSpaceForBatch(def.rewardItems))
                    {
                        Debug.LogWarning($"[Expedition] Barn tidak cukup ruang ({inv.BarnUsed}/{inv.BarnCapacity}) untuk menerima hadiah {def.name}!");
                        return false;
                    }

                    for (int i = 0; i < def.rewardItems.Length; i++)
                    {
                        inv.TryAddItem(def.rewardItems[i].itemId, def.rewardItems[i].quantity);
                    }
                }

                if (inv != null)
                {
                    inv.AddCoins(def.rewardCoins);
                    inv.AddXp(def.rewardXp);
                }

                if (barracks != null)
                {
                    barracks.ReturnSquad(run.assignedSquad, markWounded: false);
                }

                Debug.Log($"[Expedition] Hadiah {def.name} diklaim: +{def.rewardCoins} Koin, +{def.rewardXp} XP, dan material langka masuk Barn!");
            }
            else
            {
                int salvageCoins = def != null ? Mathf.RoundToInt(def.rewardCoins * defeatConsolationRatio) : 0;
                int salvageXp = def != null ? Mathf.RoundToInt(def.rewardXp * defeatConsolationRatio) : 0;
                if (inv != null)
                {
                    inv.AddCoins(salvageCoins);
                    inv.AddXp(salvageXp);
                }

                double recoverySec = 180.0;
                EconomyDatabase db = EconomyDatabase.Instance;
                if (db != null && db.IsLoaded && db.Root.starterConfig != null && db.Root.starterConfig.woundedRecoverySeconds > 0)
                {
                    recoverySec = db.Root.starterConfig.woundedRecoverySeconds;
                }

                if (barracks != null)
                {
                    barracks.ReturnSquad(run.assignedSquad, markWounded: true, recoverySeconds: recoverySec);
                }

                Debug.Log($"[Expedition] Ekspedisi gagal. Mendapat sisa rampasan +{salvageCoins} Koin, +{salvageXp} XP; pasukan masuk pemulihan ({recoverySec:F0}d).");
            }

            _activeRuns.RemoveAt(index);
            OnExpeditionClaimed?.Invoke(run, run.rolledSuccess);
            return true;
        }

        #region ISaveableModule (SaveSystem Integration)

        public string ExportModuleJson()
        {
            ExpeditionSaveBundle bundle = new ExpeditionSaveBundle();
            for (int i = 0; i < _activeRuns.Count; i++)
            {
                bundle.activeRuns.Add(_activeRuns[i]);
            }

            return JsonUtility.ToJson(bundle);
        }

        public void ImportModuleJson(string json, double offlineElapsedSeconds)
        {
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            ExpeditionSaveBundle bundle = JsonUtility.FromJson<ExpeditionSaveBundle>(json);
            if (bundle == null || bundle.activeRuns == null)
            {
                return;
            }

            _activeRuns.Clear();
            _activeRuns.AddRange(bundle.activeRuns);

            if (offlineElapsedSeconds > 0.0)
            {
                AdvanceExpeditions(offlineElapsedSeconds);
            }

            Debug.Log($"[Expedition] {_activeRuns.Count} misi ekspedisi aktif dipulihkan (offline: {offlineElapsedSeconds:F0}d).");
        }

        #endregion
    }
}
