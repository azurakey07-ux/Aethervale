using System;
using System.Collections.Generic;
using Aethervale.Civilization;
using Aethervale.Core;
using Aethervale.Grid;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using EnhancedTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using InputTouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Aethervale.Army
{
    [Serializable]
    public class UnitTrainingJob
    {
        public string unitId;
        public double remainingSeconds;
        public double totalDurationSeconds;

        public float Progress =>
            totalDurationSeconds <= 0.001
                ? 1f
                : Mathf.Clamp01((float)(1.0 - (remainingSeconds / totalDurationSeconds)));
    }

    [Serializable]
    public class WoundedUnitJob
    {
        public string unitId;
        public double remainingSeconds;
        public double totalDurationSeconds;
    }

    [Serializable]
    public class BarracksSaveData
    {
        public List<UnitAmount> availableUnits = new List<UnitAmount>();
        public List<UnitAmount> deployedUnits = new List<UnitAmount>();
        public List<UnitTrainingJob> trainingQueue = new List<UnitTrainingJob>();
        public List<WoundedUnitJob> woundedUnits = new List<WoundedUnitJob>();
    }

    /// <summary>
    /// Bangunan Barak (Warriors' Barracks):
    /// - Melatih 3 tipe pasukan fantasi dengan antrean timer berurutan + offline progress.
    /// - Memvalidasi level Citadel, kapasitas Populasi dari CivilizationManager, Koin, dan logistik Barn.
    /// - Menyediakan roster pasukan terpadu (Available / Deployed / Wounded) untuk Ekspedisi PvE (Modul 6)
    ///   dan Pengawalan Trading Antar Dunia (Modul 7).
    /// </summary>
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(PlaceableObject))]
    public class BarracksBuilding : MonoBehaviour, ISaveableModule
    {
        public static BarracksBuilding Instance { get; private set; }
        public static event Action<BarracksBuilding> OnBarracksClicked;

        [Header("Queue Settings")]
        [SerializeField] private int baseQueueSlots = 2;
        [SerializeField] private int maxQueueSlots = 5;

        [Header("Optional ScriptableObject Unit Overrides")]
        [SerializeField] private UnitAsset[] customUnitAssets;

        [Header("Visual Feedback (Opsional)")]
        [SerializeField] private Renderer statusTintRenderer;
        [SerializeField] private Color trainingTintColor = new Color(0.95f, 0.42f, 0.32f, 1f);

        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorPropertyId = Shader.PropertyToID("_Color");

        private PlaceableObject _placeable;
        private MaterialPropertyBlock _propertyBlock;
        private Camera _cachedMainCamera;
        private GridManager _cachedGridManager;
        private IsometricCameraController _cachedCameraController;
        private bool _trackingClick;
        private Vector2 _pointerDownPos;
        private bool _initializedRoster;

        private readonly Dictionary<string, int> _availableUnits = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _deployedUnits = new Dictionary<string, int>();
        private readonly List<UnitTrainingJob> _trainingQueue = new List<UnitTrainingJob>();
        private readonly List<WoundedUnitJob> _woundedUnits = new List<WoundedUnitJob>();

        public string SaveModuleKey => "Barracks";

        public int UnlockedQueueSlots
        {
            get
            {
                int barracksLv = CivilizationManager.Instance != null
                    ? CivilizationManager.Instance.GetBuildingLevel(CivilizationManager.BarracksBuildingKey)
                    : 1;
                return Mathf.Clamp(baseQueueSlots + (barracksLv - 1), 1, maxQueueSlots);
            }
        }

        public int MaxQueueSlots => maxQueueSlots;
        public int ActiveQueueCount => _trainingQueue.Count;
        public int FreeQueueSlots => Mathf.Max(0, UnlockedQueueSlots - _trainingQueue.Count);
        public IReadOnlyList<UnitTrainingJob> TrainingQueue => _trainingQueue;
        public IReadOnlyList<WoundedUnitJob> WoundedUnits => _woundedUnits;

        public event Action OnRosterChanged;
        public event Action OnTrainingQueueChanged;
        public event Action<UnitData> OnUnitTrained;

        private void Awake()
        {
            _placeable = GetComponent<PlaceableObject>();
            _propertyBlock = new MaterialPropertyBlock();

            if (statusTintRenderer == null)
            {
                statusTintRenderer = GetComponentInChildren<Renderer>();
            }

            RegisterCustomUnits();

            if (_placeable == null || !_placeable.IsPreview)
            {
                if (Instance == null)
                {
                    Instance = this;
                }

                InitializeStarterGarrison();
            }
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
        }

        private void Start()
        {
            if (_placeable != null && _placeable.IsPreview)
            {
                return;
            }

            if (Instance == null)
            {
                Instance = this;
            }

            InitializeStarterGarrison();
            SyncArmyPopulationWithCivilization();

            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.RegisterModule(this);
            }

            RefreshVisualState();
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
            if (_placeable != null && _placeable.IsPreview)
            {
                return;
            }

            HandleSelectionTap();
            AdvanceTimers(Time.unscaledDeltaTime);
        }

        private void RegisterCustomUnits()
        {
            UnitCatalog.EnsureLoaded();
            if (customUnitAssets == null)
            {
                return;
            }

            for (int i = 0; i < customUnitAssets.Length; i++)
            {
                if (customUnitAssets[i] != null && customUnitAssets[i].unit != null)
                {
                    UnitCatalog.RegisterCustomUnit(customUnitAssets[i].unit);
                }
            }
        }

        private void InitializeStarterGarrison()
        {
            if (_initializedRoster)
            {
                return;
            }

            _initializedRoster = true;
            _availableUnits.Clear();
            _deployedUnits.Clear();
            _trainingQueue.Clear();
            _woundedUnits.Clear();

            EconomyDatabase db = EconomyDatabase.Instance;
            if (db != null && db.IsLoaded && db.Root.starterConfig != null && db.Root.starterConfig.starterUnits != null)
            {
                for (int i = 0; i < db.Root.starterConfig.starterUnits.Length; i++)
                {
                    UnitAmount ua = db.Root.starterConfig.starterUnits[i];
                    if (!string.IsNullOrEmpty(ua.unitId) && ua.quantity > 0)
                    {
                        AddDictCount(_availableUnits, ua.unitId, ua.quantity);
                    }
                }
            }
        }

        #region Roster Queries

        public int GetAvailableCount(string unitId) => GetDictCount(_availableUnits, unitId);
        public int GetDeployedCount(string unitId) => GetDictCount(_deployedUnits, unitId);

        public int GetWoundedCount(string unitId)
        {
            int count = 0;
            for (int i = 0; i < _woundedUnits.Count; i++)
            {
                if (_woundedUnits[i].unitId == unitId)
                {
                    count++;
                }
            }

            return count;
        }

        public int GetTotalOwnedCount(string unitId)
        {
            return GetAvailableCount(unitId) + GetDeployedCount(unitId) + GetWoundedCount(unitId);
        }

        public int GetTotalAvailableUnitCount()
        {
            int total = 0;
            foreach (KeyValuePair<string, int> pair in _availableUnits)
            {
                total += pair.Value;
            }

            return total;
        }

        /// <summary>
        /// Bonus Combat Power permanen dari Senjata & Armor hasil tempaan yang dipasang di Gudang Senjata Kerajaan.
        /// </summary>
        public static int ArmoryBonusCombatPower { get; set; }

        public int GetAvailableCombatPower()
        {
            int power = 0;
            foreach (KeyValuePair<string, int> pair in _availableUnits)
            {
                UnitData def = UnitCatalog.GetUnit(pair.Key);
                if (def != null && pair.Value > 0)
                {
                    power += def.combatPower * pair.Value;
                }
            }

            return power > 0 ? power + ArmoryBonusCombatPower : ArmoryBonusCombatPower;
        }

        public int GetTotalCombatPower()
        {
            int power = 0;
            IReadOnlyList<UnitData> allUnits = UnitCatalog.GetAllUnits();
            for (int i = 0; i < allUnits.Count; i++)
            {
                UnitData u = allUnits[i];
                power += u.combatPower * GetTotalOwnedCount(u.unitId);
            }

            return power;
        }

        public int CalculateSquadPower(IReadOnlyList<UnitAmount> squad)
        {
            if (squad == null)
            {
                return 0;
            }

            int power = 0;
            for (int i = 0; i < squad.Count; i++)
            {
                UnitData u = UnitCatalog.GetUnit(squad[i].unitId);
                if (u != null && squad[i].quantity > 0)
                {
                    power += u.combatPower * squad[i].quantity;
                }
            }

            return power;
        }

        public int CalculateTotalReservedArmyPopulation()
        {
            int totalPop = 0;
            IReadOnlyList<UnitData> allUnits = UnitCatalog.GetAllUnits();
            for (int i = 0; i < allUnits.Count; i++)
            {
                UnitData u = allUnits[i];
                totalPop += u.populationCost * GetTotalOwnedCount(u.unitId);
            }

            for (int i = 0; i < _trainingQueue.Count; i++)
            {
                UnitData u = UnitCatalog.GetUnit(_trainingQueue[i].unitId);
                if (u != null)
                {
                    totalPop += u.populationCost;
                }
            }

            return totalPop;
        }

        public void SyncArmyPopulationWithCivilization()
        {
            if (CivilizationManager.Instance != null)
            {
                CivilizationManager.Instance.SetArmyPopulationUsed(CalculateTotalReservedArmyPopulation());
            }
        }

        #endregion

        #region Training Queue

        public bool CanTrainUnit(string unitId, out string reason)
        {
            reason = string.Empty;
            if (_placeable != null && _placeable.IsPreview)
            {
                reason = "Barak masih dalam mode preview.";
                return false;
            }

            if (FreeQueueSlots <= 0)
            {
                reason = $"Antrean barak penuh ({ActiveQueueCount}/{UnlockedQueueSlots}).";
                return false;
            }

            UnitData unit = UnitCatalog.GetUnit(unitId);
            if (unit == null)
            {
                reason = $"Unit '{unitId}' tidak ditemukan.";
                return false;
            }

            CivilizationManager civ = CivilizationManager.Instance;
            if (civ != null && !civ.CanRecruitUnit(unit.populationCost, unit.unlockCitadelLevel, out reason))
            {
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                if (!inv.CanAffordCoins(unit.trainCostCoins))
                {
                    reason = $"Koin tidak cukup (butuh {unit.trainCostCoins}, punya {inv.Coins}).";
                    return false;
                }

                if (unit.logisticsCost != null && unit.logisticsCost.Count > 0 && !inv.HasItems(unit.logisticsCost))
                {
                    reason = "Logistik pasukan di Barn tidak mencukupi.";
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Memvalidasi populasi, Citadel, Koin, dan logistik Barn lalu memasukkan pasukan ke antrean latih.
        /// </summary>
        public bool TryEnqueueTraining(string unitId)
        {
            if (!CanTrainUnit(unitId, out string reason))
            {
                Debug.LogWarning($"[Barracks] Gagal melatih '{unitId}': {reason}");
                return false;
            }

            UnitData unit = UnitCatalog.GetUnit(unitId);
            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                if (!inv.TrySpendCoins(unit.trainCostCoins))
                {
                    return false;
                }

                if (unit.logisticsCost != null && unit.logisticsCost.Count > 0 && !inv.TryConsumeItems(unit.logisticsCost))
                {
                    inv.AddCoins(unit.trainCostCoins);
                    return false;
                }
            }

            _trainingQueue.Add(new UnitTrainingJob
            {
                unitId = unit.unitId,
                remainingSeconds = unit.trainTimeSeconds,
                totalDurationSeconds = unit.trainTimeSeconds
            });

            SyncArmyPopulationWithCivilization();
            RefreshVisualState();
            OnTrainingQueueChanged?.Invoke();

            Debug.Log($"[Barracks] Melatih {unit.displayName} ({unit.trainTimeSeconds}d, Power {unit.combatPower}, Pop {unit.populationCost}). Antrean: {ActiveQueueCount}/{UnlockedQueueSlots}.");
            return true;
        }

        /// <summary>
        /// Memajukan timer antrean latih berurutan dan timer pemulihan pasukan cedera secara paralel.
        /// Mendukung offline progress dari SaveSystem.
        /// </summary>
        public void AdvanceTimers(double elapsedSeconds)
        {
            if (elapsedSeconds <= 0.0)
            {
                return;
            }

            bool rosterChanged = false;
            bool queueChanged = false;

            // 1. Antrean latih berurutan (sisa waktu diteruskan ke unit berikutnya)
            double remainingTrainDelta = elapsedSeconds;
            while (remainingTrainDelta > 0.0 && _trainingQueue.Count > 0)
            {
                UnitTrainingJob head = _trainingQueue[0];
                if (remainingTrainDelta >= head.remainingSeconds)
                {
                    remainingTrainDelta -= head.remainingSeconds;
                    _trainingQueue.RemoveAt(0);
                    CompleteTrainingJob(head);
                    rosterChanged = true;
                    queueChanged = true;
                }
                else
                {
                    head.remainingSeconds -= remainingTrainDelta;
                    remainingTrainDelta = 0.0;
                }
            }

            // 2. Pemulihan pasukan cedera berjalan paralel
            for (int i = _woundedUnits.Count - 1; i >= 0; i--)
            {
                _woundedUnits[i].remainingSeconds -= elapsedSeconds;
                if (_woundedUnits[i].remainingSeconds <= 0.0)
                {
                    string healedId = _woundedUnits[i].unitId;
                    _woundedUnits.RemoveAt(i);
                    AddDictCount(_availableUnits, healedId, 1);
                    rosterChanged = true;
                    Debug.Log($"[Barracks] 1x {healedId} selesai pulih dan siap bertugas kembali.");
                }
            }

            if (queueChanged || rosterChanged)
            {
                SyncArmyPopulationWithCivilization();
                RefreshVisualState();
            }

            if (queueChanged)
            {
                OnTrainingQueueChanged?.Invoke();
            }

            if (rosterChanged)
            {
                OnRosterChanged?.Invoke();
            }
        }

        private void CompleteTrainingJob(UnitTrainingJob job)
        {
            UnitData unit = UnitCatalog.GetUnit(job.unitId);
            if (unit == null)
            {
                return;
            }

            AddDictCount(_availableUnits, unit.unitId, 1);
            if (InventoryManager.Instance != null)
            {
                InventoryManager.Instance.AddXp(unit.xpReward);
            }

            OnUnitTrained?.Invoke(unit);
            Debug.Log($"[Barracks] {unit.displayName} selesai dilatih (+{unit.xpReward} XP)! Total siap: {GetAvailableCount(unit.unitId)} (Power total siap: {GetAvailableCombatPower()}).");
        }

        #endregion

        #region Squad Deployment & Recovery (Dipakai ExpeditionManager & TradingCaravan)

        public bool CanDeploySquad(IReadOnlyList<UnitAmount> squad, out int totalPower, out string reason)
        {
            totalPower = 0;
            reason = string.Empty;

            if (squad == null || squad.Count == 0)
            {
                reason = "Pilih minimal 1 pasukan untuk dikirim.";
                return false;
            }

            Dictionary<string, int> needed = new Dictionary<string, int>();
            for (int i = 0; i < squad.Count; i++)
            {
                if (string.IsNullOrEmpty(squad[i].unitId) || squad[i].quantity <= 0)
                {
                    continue;
                }

                AddDictCount(needed, squad[i].unitId, squad[i].quantity);
            }

            if (needed.Count == 0)
            {
                reason = "Jumlah pasukan tidak valid.";
                return false;
            }

            foreach (KeyValuePair<string, int> pair in needed)
            {
                UnitData unit = UnitCatalog.GetUnit(pair.Key);
                if (unit == null)
                {
                    reason = $"Unit '{pair.Key}' tidak dikenal.";
                    return false;
                }

                int available = GetAvailableCount(pair.Key);
                if (available < pair.Value)
                {
                    reason = $"{unit.displayName} siap tidak cukup (butuh {pair.Value}, tersedia {available}).";
                    return false;
                }

                totalPower += unit.combatPower * pair.Value;
            }

            return true;
        }

        public bool TryDeploySquad(IReadOnlyList<UnitAmount> squad, out int totalPower)
        {
            if (!CanDeploySquad(squad, out totalPower, out string reason))
            {
                Debug.LogWarning($"[Barracks] Gagal mengirim pasukan: {reason}");
                return false;
            }

            for (int i = 0; i < squad.Count; i++)
            {
                if (!string.IsNullOrEmpty(squad[i].unitId) && squad[i].quantity > 0)
                {
                    AddDictCount(_availableUnits, squad[i].unitId, -squad[i].quantity);
                    AddDictCount(_deployedUnits, squad[i].unitId, squad[i].quantity);
                }
            }

            OnRosterChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Mengembalikan pasukan dari Ekspedisi atau Pengawalan Trading ke Barak.
        /// Jika markWounded = true, pasukan masuk masa pemulihan sementara (tidak mati permanen).
        /// </summary>
        public void ReturnSquad(IReadOnlyList<UnitAmount> squad, bool markWounded = false, double recoverySeconds = 180.0)
        {
            if (squad == null || squad.Count == 0)
            {
                return;
            }

            double clampedRecovery = Math.Max(10.0, recoverySeconds);

            for (int i = 0; i < squad.Count; i++)
            {
                string unitId = squad[i].unitId;
                int qty = squad[i].quantity;
                if (string.IsNullOrEmpty(unitId) || qty <= 0)
                {
                    continue;
                }

                int currentDeployed = GetDeployedCount(unitId);
                int returning = Mathf.Min(currentDeployed, qty);
                if (returning <= 0)
                {
                    continue;
                }

                AddDictCount(_deployedUnits, unitId, -returning);

                if (markWounded)
                {
                    for (int n = 0; n < returning; n++)
                    {
                        _woundedUnits.Add(new WoundedUnitJob
                        {
                            unitId = unitId,
                            remainingSeconds = clampedRecovery,
                            totalDurationSeconds = clampedRecovery
                        });
                    }
                }
                else
                {
                    AddDictCount(_availableUnits, unitId, returning);
                }
            }

            SyncArmyPopulationWithCivilization();
            OnRosterChanged?.Invoke();
        }

        /// <summary>
        /// Memulihkan semua pasukan cedera secara instan memakai 1x Starlight Salve atau 1x Mana Potion.
        /// </summary>
        public bool TryHealAllWoundedWithPotion()
        {
            if (_woundedUnits.Count == 0)
            {
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                bool consumed = inv.TryConsumeItem("item_starlight_salve", 1) ||
                                inv.TryConsumeItem("item_mana_potion", 1);
                if (!consumed)
                {
                    Debug.LogWarning("[Barracks] Butuh 1x Starlight Salve atau 1x Mana Potion di Barn untuk memulihkan pasukan.");
                    return false;
                }
            }

            for (int i = 0; i < _woundedUnits.Count; i++)
            {
                AddDictCount(_availableUnits, _woundedUnits[i].unitId, 1);
            }

            int healedCount = _woundedUnits.Count;
            _woundedUnits.Clear();
            OnRosterChanged?.Invoke();
            Debug.Log($"[Barracks] {healedCount} pasukan dipulihkan instan!");
            return true;
        }

        /// <summary>
        /// Menyusun skuad otomatis dari pasukan siap yang memadai untuk target Combat Power.
        /// </summary>
        public List<UnitAmount> BuildAutoSquad(int targetPower)
        {
            List<UnitAmount> squad = new List<UnitAmount>();
            IReadOnlyList<UnitData> allUnits = UnitCatalog.GetAllUnits();
            int accumulatedPower = 0;

            // Mulai dari unit paling kuat dulu agar efisien
            for (int i = allUnits.Count - 1; i >= 0; i--)
            {
                UnitData u = allUnits[i];
                int available = GetAvailableCount(u.unitId);
                if (available <= 0)
                {
                    continue;
                }

                int neededToReach = targetPower > accumulatedPower
                    ? Mathf.CeilToInt((targetPower - accumulatedPower) / (float)u.combatPower)
                    : 0;
                int take = targetPower <= 0 ? available : Mathf.Clamp(neededToReach, 0, available);

                if (take > 0)
                {
                    squad.Add(new UnitAmount { unitId = u.unitId, quantity = take });
                    accumulatedPower += take * u.combatPower;
                }
            }

            // Jika belum mencapai targetPower, tambahkan seluruh sisa pasukan siap
            if (accumulatedPower < targetPower)
            {
                squad.Clear();
                for (int i = 0; i < allUnits.Count; i++)
                {
                    int available = GetAvailableCount(allUnits[i].unitId);
                    if (available > 0)
                    {
                        squad.Add(new UnitAmount { unitId = allUnits[i].unitId, quantity = available });
                    }
                }
            }

            return squad;
        }

        #endregion

        #region Selection & Visuals

        private void RefreshVisualState()
        {
            if (statusTintRenderer == null || (_placeable != null && _placeable.IsPreview))
            {
                return;
            }

            if (_trainingQueue.Count > 0)
            {
                statusTintRenderer.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorPropertyId, trainingTintColor);
                _propertyBlock.SetColor(LegacyColorPropertyId, trainingTintColor);
                statusTintRenderer.SetPropertyBlock(_propertyBlock);
            }
            else
            {
                statusTintRenderer.SetPropertyBlock(null);
            }
        }

        private void HandleSelectionTap()
        {
            if (_cachedGridManager == null)
            {
                _cachedGridManager = FindAnyObjectByType<GridManager>();
            }

            if (_cachedGridManager != null && _cachedGridManager.IsPlacing)
            {
                _trackingClick = false;
                return;
            }

            var touches = EnhancedTouch.activeTouches;
            if (touches.Count > 0)
            {
                if (touches.Count > 1)
                {
                    _trackingClick = false;
                    return;
                }

                EnhancedTouch touch = touches[0];
                if (touch.phase == InputTouchPhase.Began)
                {
                    _trackingClick = !UIInputGuard.IsPointerOverUI(touch.screenPosition);
                    _pointerDownPos = touch.screenPosition;
                }
                else if (touch.phase == InputTouchPhase.Ended)
                {
                    if (_trackingClick &&
                        Vector2.Distance(_pointerDownPos, touch.screenPosition) <= 14f &&
                        !IsCameraDragging())
                    {
                        CheckTapHitSelf(touch.screenPosition);
                    }

                    _trackingClick = false;
                }

                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            Vector2 mousePos = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame)
            {
                _trackingClick = !UIInputGuard.IsPointerOverUI(mousePos);
                _pointerDownPos = mousePos;
            }
            else if (mouse.leftButton.wasReleasedThisFrame)
            {
                if (_trackingClick &&
                    !UIInputGuard.IsPointerOverUI(mousePos) &&
                    Vector2.Distance(_pointerDownPos, mousePos) <= 14f &&
                    !IsCameraDragging())
                {
                    CheckTapHitSelf(mousePos);
                }

                _trackingClick = false;
            }
        }

        private void CheckTapHitSelf(Vector2 screenPos)
        {
            if (_cachedMainCamera == null)
            {
                _cachedMainCamera = Camera.main;
            }

            if (_cachedMainCamera == null)
            {
                return;
            }

            Ray ray = _cachedMainCamera.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 500f))
            {
                BarracksBuilding hitBarracks = hit.collider.GetComponentInParent<BarracksBuilding>();
                if (hitBarracks == this)
                {
                    OnBarracksClicked?.Invoke(this);
                }
            }
        }

        private bool IsCameraDragging()
        {
            if (_cachedCameraController == null)
            {
                _cachedCameraController = FindAnyObjectByType<IsometricCameraController>();
            }

            return _cachedCameraController != null && _cachedCameraController.IsDragging;
        }

        #endregion

        #region ISaveableModule (SaveSystem Integration)

        public string ExportModuleJson()
        {
            BarracksSaveData data = new BarracksSaveData();

            foreach (KeyValuePair<string, int> pair in _availableUnits)
            {
                if (pair.Value > 0)
                {
                    data.availableUnits.Add(new UnitAmount { unitId = pair.Key, quantity = pair.Value });
                }
            }

            foreach (KeyValuePair<string, int> pair in _deployedUnits)
            {
                if (pair.Value > 0)
                {
                    data.deployedUnits.Add(new UnitAmount { unitId = pair.Key, quantity = pair.Value });
                }
            }

            for (int i = 0; i < _trainingQueue.Count; i++)
            {
                data.trainingQueue.Add(new UnitTrainingJob
                {
                    unitId = _trainingQueue[i].unitId,
                    remainingSeconds = _trainingQueue[i].remainingSeconds,
                    totalDurationSeconds = _trainingQueue[i].totalDurationSeconds
                });
            }

            for (int i = 0; i < _woundedUnits.Count; i++)
            {
                data.woundedUnits.Add(new WoundedUnitJob
                {
                    unitId = _woundedUnits[i].unitId,
                    remainingSeconds = _woundedUnits[i].remainingSeconds,
                    totalDurationSeconds = _woundedUnits[i].totalDurationSeconds
                });
            }

            return JsonUtility.ToJson(data);
        }

        public void ImportModuleJson(string json, double offlineElapsedSeconds)
        {
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            BarracksSaveData data = JsonUtility.FromJson<BarracksSaveData>(json);
            if (data == null)
            {
                return;
            }

            _initializedRoster = true;
            _availableUnits.Clear();
            _deployedUnits.Clear();
            _trainingQueue.Clear();
            _woundedUnits.Clear();

            if (data.availableUnits != null)
            {
                for (int i = 0; i < data.availableUnits.Count; i++)
                {
                    AddDictCount(_availableUnits, data.availableUnits[i].unitId, data.availableUnits[i].quantity);
                }
            }

            if (data.deployedUnits != null)
            {
                for (int i = 0; i < data.deployedUnits.Count; i++)
                {
                    AddDictCount(_deployedUnits, data.deployedUnits[i].unitId, data.deployedUnits[i].quantity);
                }
            }

            if (data.trainingQueue != null)
            {
                _trainingQueue.AddRange(data.trainingQueue);
            }

            if (data.woundedUnits != null)
            {
                _woundedUnits.AddRange(data.woundedUnits);
            }

            if (offlineElapsedSeconds > 0.0)
            {
                AdvanceTimers(offlineElapsedSeconds);
            }

            SyncArmyPopulationWithCivilization();
            RefreshVisualState();
            OnRosterChanged?.Invoke();
            OnTrainingQueueChanged?.Invoke();
            Debug.Log($"[Barracks] Roster pasukan dimuat (Power siap: {GetAvailableCombatPower()}, Antrean: {ActiveQueueCount}).");
        }

        private static int GetDictCount(Dictionary<string, int> dict, string key)
        {
            return !string.IsNullOrEmpty(key) && dict.TryGetValue(key, out int count) ? count : 0;
        }

        private static void AddDictCount(Dictionary<string, int> dict, string key, int delta)
        {
            if (string.IsNullOrEmpty(key) || delta == 0)
            {
                return;
            }

            int next = GetDictCount(dict, key) + delta;
            if (next <= 0)
            {
                dict.Remove(key);
            }
            else
            {
                dict[key] = next;
            }
        }

        #endregion
    }
}
