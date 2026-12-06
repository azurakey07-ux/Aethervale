using System;
using System.Collections.Generic;
using Aethervale.Army;
using Aethervale.Civilization;
using Aethervale.Core;
using Aethervale.Grid;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using EnhancedTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using InputTouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Aethervale.Trading
{
    public enum CaravanRunState
    {
        InTransit = 0,
        ArrivedAwaitingClaim = 1
    }

    [Serializable]
    public class ActiveCaravanRun
    {
        public string caravanId;
        public string worldId;
        public List<ItemAmount> cargo = new List<ItemAmount>();
        public List<UnitAmount> escortSquad = new List<UnitAmount>();
        public int escortPower;
        public float ambushRisk;
        public int grossPayoutCoins;
        public int finalPayoutCoins;
        public int xpReward;
        public double remainingSeconds;
        public double totalDurationSeconds;
        public int state;
        public bool wasAmbushed;

        public CaravanRunState ParsedState => (CaravanRunState)Mathf.Clamp(state, 0, 1);

        public float Progress =>
            totalDurationSeconds <= 0.001
                ? 1f
                : Mathf.Clamp01((float)(1.0 - (remainingSeconds / totalDurationSeconds)));
    }

    [Serializable]
    public class TradingCaravanSaveBundle
    {
        public List<ActiveCaravanRun> activeCaravans = new List<ActiveCaravanRun>();
    }

    /// <summary>
    /// Bangunan Astral Portal / Airship Dock untuk Trading Antar Dunia:
    /// - Memilih 1 dari 3 Dunia NPC, memuat muatan dagangan dari Silo/Barn.
    /// - WAJIB menugaskan pasukan pengawal dari BarracksBuilding (Combat Power >= minEscortPower).
    /// - Menekan risiko penyergapan perompak portal (0% saat EscortPower >= RecommendedPower).
    /// - Berbasis timer real-time dengan dukungan offline progress melalui SaveSystem.
    /// </summary>
    [DefaultExecutionOrder(-4)]
    [RequireComponent(typeof(PlaceableObject))]
    public class TradingCaravan : MonoBehaviour, ISaveableModule
    {
        public static TradingCaravan Instance { get; private set; }
        public static event Action<TradingCaravan> OnPortalClicked;

        [Header("Caravan Fleet Limits")]
        [SerializeField] private int baseMaxCaravans = 1;
        [SerializeField] private int absoluteMaxCaravans = 3;

        [Header("Visual Feedback (Opsional)")]
        [SerializeField] private Renderer portalGlowRenderer;
        [SerializeField] private Color activeTransitColor = new Color(0.35f, 0.85f, 1f, 1f);
        [SerializeField] private Color readyClaimColor = new Color(0.98f, 0.82f, 0.22f, 1f);

        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorPropertyId = Shader.PropertyToID("_Color");

        private PlaceableObject _placeable;
        private MaterialPropertyBlock _propertyBlock;
        private Camera _cachedMainCamera;
        private GridManager _cachedGridManager;
        private IsometricCameraController _cachedCameraController;
        private bool _trackingClick;
        private Vector2 _pointerDownPos;

        private readonly List<ActiveCaravanRun> _activeCaravans = new List<ActiveCaravanRun>();

        public string SaveModuleKey => "TradingCaravans";

        public int MaxActiveCaravans
        {
            get
            {
                int portalLv = CivilizationManager.Instance != null
                    ? CivilizationManager.Instance.GetBuildingLevel(CivilizationManager.PortalBuildingKey)
                    : 1;
                return Mathf.Clamp(baseMaxCaravans + (portalLv - 1), 1, absoluteMaxCaravans);
            }
        }

        public IReadOnlyList<ActiveCaravanRun> ActiveCaravans => _activeCaravans;

        public event Action<ActiveCaravanRun> OnCaravanDispatched;
        public event Action<ActiveCaravanRun> OnCaravanArrived;
        public event Action<ActiveCaravanRun> OnCaravanClaimed;

        private void Awake()
        {
            _placeable = GetComponent<PlaceableObject>();
            _propertyBlock = new MaterialPropertyBlock();

            if (portalGlowRenderer == null)
            {
                portalGlowRenderer = GetComponentInChildren<Renderer>();
            }

            if ((_placeable == null || !_placeable.IsPreview) && Instance == null)
            {
                Instance = this;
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
            AdvanceCaravans(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// Menghitung risiko penyergapan aktual (0..baseAmbushRisk) sesuai rumus GDD:
        /// 0% bila EscortPower >= RecommendedPower.
        /// </summary>
        public float CalculateAmbushRisk(string worldId, int escortPower)
        {
            WorldMarketManager market = WorldMarketManager.Instance;
            TradingWorldDefinition world = market != null
                ? market.GetWorldDefinition(worldId)
                : EconomyDatabase.Instance.GetTradingWorld(worldId);

            if (world == null)
            {
                return 0f;
            }

            if (world.recommendedEscortPower <= 0 || escortPower >= world.recommendedEscortPower)
            {
                return 0f;
            }

            if (escortPower <= 0)
            {
                return world.baseAmbushRisk;
            }

            float ratio = Mathf.Clamp01((float)escortPower / world.recommendedEscortPower);
            return Mathf.Clamp(world.baseAmbushRisk * (1f - ratio), 0f, world.baseAmbushRisk);
        }

        public bool CanDispatchCaravan(
            string worldId,
            IReadOnlyList<ItemAmount> cargo,
            IReadOnlyList<UnitAmount> escortSquad,
            out int escortPower,
            out float ambushRisk,
            out int estimatedPayout,
            out string reason)
        {
            escortPower = 0;
            ambushRisk = 0f;
            estimatedPayout = 0;
            reason = string.Empty;

            if (_activeCaravans.Count >= MaxActiveCaravans)
            {
                reason = $"Slot karavan aktif penuh ({_activeCaravans.Count}/{MaxActiveCaravans}). Upgrade Astral Portal untuk menambah slot.";
                return false;
            }

            WorldMarketManager market = WorldMarketManager.Instance;
            if (market == null)
            {
                reason = "WorldMarketManager belum tersedia di Scene.";
                return false;
            }

            TradingWorldDefinition world = market.GetWorldDefinition(worldId);
            if (world == null)
            {
                reason = $"Dunia tujuan '{worldId}' tidak ditemukan.";
                return false;
            }

            if (!market.IsWorldUnlocked(worldId))
            {
                reason = $"{world.name} membutuhkan Citadel Lv {world.unlockCitadelLevel}.";
                return false;
            }

            // Validasi kargo dagangan dari Silo/Barn
            int totalCargoItems = 0;
            if (cargo != null)
            {
                for (int i = 0; i < cargo.Count; i++)
                {
                    if (!string.IsNullOrEmpty(cargo[i].itemId) && cargo[i].quantity > 0)
                    {
                        totalCargoItems += cargo[i].quantity;
                    }
                }
            }

            if (totalCargoItems <= 0)
            {
                reason = "Muat minimal 1 barang dagangan dari Silo/Barn.";
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null && !inv.HasItems(cargo))
            {
                reason = "Barang dagangan di Silo/Barn tidak mencukupi.";
                return false;
            }

            estimatedPayout = market.CalculateCargoTotalValue(worldId, cargo);

            // Wajib menugaskan pasukan pengawal dari Barracks
            BarracksBuilding barracks = BarracksBuilding.Instance;
            if (barracks == null)
            {
                reason = "Warriors' Barracks tidak ditemukan. Karavan wajib memiliki pengawal.";
                return false;
            }

            if (!barracks.CanDeploySquad(escortSquad, out escortPower, out string squadReason))
            {
                reason = $"Pengawal wajib: {squadReason}";
                return false;
            }

            if (escortPower < world.minEscortPower)
            {
                reason = $"Power pengawal kurang untuk {world.name} (minimal {world.minEscortPower}, saat ini {escortPower}).";
                return false;
            }

            ambushRisk = CalculateAmbushRisk(worldId, escortPower);
            return true;
        }

        /// <summary>
        /// Mengirim karavan trading ke dunia tujuan: memotong barang dari Silo/Barn,
        /// menugaskan pasukan pengawal dari Barracks, dan memulai timer perjalanan.
        /// </summary>
        public bool TryDispatchCaravan(string worldId, List<ItemAmount> cargo, List<UnitAmount> escortSquad)
        {
            if (!CanDispatchCaravan(worldId, cargo, escortSquad, out int escortPower, out float ambushRisk, out int grossPayout, out string reason))
            {
                Debug.LogWarning($"[TradingCaravan] Gagal mengirim karavan: {reason}");
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            BarracksBuilding barracks = BarracksBuilding.Instance;
            TradingWorldDefinition world = WorldMarketManager.Instance.GetWorldDefinition(worldId);

            if (inv != null && !inv.TryConsumeItems(cargo))
            {
                return false;
            }

            if (!barracks.TryDeploySquad(escortSquad, out escortPower))
            {
                // Rollback kargo jika deploy pasukan gagal
                if (inv != null)
                {
                    for (int i = 0; i < cargo.Count; i++)
                    {
                        inv.TryAddItem(cargo[i].itemId, cargo[i].quantity);
                    }
                }

                return false;
            }

            ActiveCaravanRun run = new ActiveCaravanRun
            {
                caravanId = Guid.NewGuid().ToString("N").Substring(0, 8),
                worldId = worldId,
                cargo = CloneItemList(cargo),
                escortSquad = CloneUnitList(escortSquad),
                escortPower = escortPower,
                ambushRisk = ambushRisk,
                grossPayoutCoins = grossPayout,
                finalPayoutCoins = grossPayout,
                xpReward = world.xpRewardPerTrade,
                remainingSeconds = Math.Max(1.0, world.travelTimeSeconds),
                totalDurationSeconds = Math.Max(1.0, world.travelTimeSeconds),
                state = (int)CaravanRunState.InTransit,
                wasAmbushed = false
            };

            _activeCaravans.Add(run);
            RefreshVisualState();
            OnCaravanDispatched?.Invoke(run);

            Debug.Log($"[TradingCaravan] Karavan berangkat ke {world.name} ({world.travelTimeSeconds}d) | Estimasi: {grossPayout} Koin | Pengawal Pwr {escortPower} | Risiko Ambush: {Mathf.RoundToInt(ambushRisk * 100f)}%.");
            return true;
        }

        public void AdvanceCaravans(double elapsedSeconds)
        {
            if (elapsedSeconds <= 0.0 || _activeCaravans.Count == 0)
            {
                return;
            }

            bool stateChanged = false;
            float cargoLossRatio = 0.35f;
            EconomyDatabase db = EconomyDatabase.Instance;
            if (db != null && db.IsLoaded && db.Root.starterConfig != null && db.Root.starterConfig.ambushCargoLossRatio > 0f)
            {
                cargoLossRatio = db.Root.starterConfig.ambushCargoLossRatio;
            }

            for (int i = 0; i < _activeCaravans.Count; i++)
            {
                ActiveCaravanRun run = _activeCaravans[i];
                if (run.ParsedState != CaravanRunState.InTransit)
                {
                    continue;
                }

                run.remainingSeconds = Math.Max(0.0, run.remainingSeconds - elapsedSeconds);
                if (run.remainingSeconds <= 0.0)
                {
                    run.state = (int)CaravanRunState.ArrivedAwaitingClaim;
                    run.wasAmbushed = run.ambushRisk > 0.0001f && UnityEngine.Random.value < run.ambushRisk;
                    run.finalPayoutCoins = run.wasAmbushed
                        ? Mathf.Max(1, Mathf.RoundToInt(run.grossPayoutCoins * (1f - cargoLossRatio)))
                        : run.grossPayoutCoins;

                    stateChanged = true;
                    string statusText = run.wasAmbushed
                        ? $"DISERGAP! Sisa hasil {run.finalPayoutCoins}/{run.grossPayoutCoins} Koin"
                        : $"AMAN! Hasil {run.finalPayoutCoins} Koin";
                    Debug.Log($"[TradingCaravan] Karavan dari {run.worldId} tiba: {statusText}. Siap diklaim.");
                    OnCaravanArrived?.Invoke(run);
                }
            }

            if (stateChanged)
            {
                RefreshVisualState();
            }
        }

        /// <summary>
        /// Mengklaim hasil penjualan karavan yang sudah tiba dan mengembalikan pasukan pengawal ke Barak.
        /// </summary>
        public bool TryClaimCaravan(string caravanId)
        {
            int index = -1;
            for (int i = 0; i < _activeCaravans.Count; i++)
            {
                if (_activeCaravans[i].caravanId == caravanId)
                {
                    index = i;
                    break;
                }
            }

            if (index < 0)
            {
                return false;
            }

            ActiveCaravanRun run = _activeCaravans[index];
            if (run.ParsedState != CaravanRunState.ArrivedAwaitingClaim)
            {
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                inv.AddCoins(run.finalPayoutCoins);
                inv.AddXp(run.xpReward);
            }

            double recoverySec = 180.0;
            EconomyDatabase db = EconomyDatabase.Instance;
            if (db != null && db.IsLoaded && db.Root.starterConfig != null && db.Root.starterConfig.woundedRecoverySeconds > 0)
            {
                recoverySec = db.Root.starterConfig.woundedRecoverySeconds;
            }

            if (BarracksBuilding.Instance != null)
            {
                BarracksBuilding.Instance.ReturnSquad(run.escortSquad, markWounded: run.wasAmbushed, recoverySeconds: recoverySec);
            }

            _activeCaravans.RemoveAt(index);
            RefreshVisualState();
            OnCaravanClaimed?.Invoke(run);

            Debug.Log($"[TradingCaravan] Karavan diklaim: +{run.finalPayoutCoins} Koin, +{run.xpReward} XP" +
                      (run.wasAmbushed ? " (pengawal masuk pemulihan akibat penyergapan)." : " (pengawal kembali aman)."));
            return true;
        }

        #region Selection & Visuals

        private void RefreshVisualState()
        {
            if (portalGlowRenderer == null || (_placeable != null && _placeable.IsPreview))
            {
                return;
            }

            bool hasReady = false;
            bool hasInTransit = false;
            for (int i = 0; i < _activeCaravans.Count; i++)
            {
                if (_activeCaravans[i].ParsedState == CaravanRunState.ArrivedAwaitingClaim)
                {
                    hasReady = true;
                }
                else
                {
                    hasInTransit = true;
                }
            }

            if (hasReady || hasInTransit)
            {
                Color tint = hasReady ? readyClaimColor : activeTransitColor;
                portalGlowRenderer.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorPropertyId, tint);
                _propertyBlock.SetColor(LegacyColorPropertyId, tint);
                portalGlowRenderer.SetPropertyBlock(_propertyBlock);
            }
            else
            {
                portalGlowRenderer.SetPropertyBlock(null);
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
                TradingCaravan hitPortal = hit.collider.GetComponentInParent<TradingCaravan>();
                if (hitPortal == this)
                {
                    OnPortalClicked?.Invoke(this);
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

        #region ISaveableModule

        public string ExportModuleJson()
        {
            TradingCaravanSaveBundle bundle = new TradingCaravanSaveBundle();
            bundle.activeCaravans.AddRange(_activeCaravans);
            return JsonUtility.ToJson(bundle);
        }

        public void ImportModuleJson(string json, double offlineElapsedSeconds)
        {
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            TradingCaravanSaveBundle bundle = JsonUtility.FromJson<TradingCaravanSaveBundle>(json);
            if (bundle == null || bundle.activeCaravans == null)
            {
                return;
            }

            _activeCaravans.Clear();
            _activeCaravans.AddRange(bundle.activeCaravans);

            if (offlineElapsedSeconds > 0.0)
            {
                AdvanceCaravans(offlineElapsedSeconds);
            }

            RefreshVisualState();
            Debug.Log($"[TradingCaravan] {_activeCaravans.Count} karavan aktif dipulihkan (offline: {offlineElapsedSeconds:F0}d).");
        }

        private static List<ItemAmount> CloneItemList(IReadOnlyList<ItemAmount> source)
        {
            List<ItemAmount> copy = new List<ItemAmount>(source.Count);
            for (int i = 0; i < source.Count; i++)
            {
                if (!string.IsNullOrEmpty(source[i].itemId) && source[i].quantity > 0)
                {
                    copy.Add(new ItemAmount(source[i].itemId, source[i].quantity));
                }
            }

            return copy;
        }

        private static List<UnitAmount> CloneUnitList(IReadOnlyList<UnitAmount> source)
        {
            List<UnitAmount> copy = new List<UnitAmount>(source.Count);
            for (int i = 0; i < source.Count; i++)
            {
                if (!string.IsNullOrEmpty(source[i].unitId) && source[i].quantity > 0)
                {
                    copy.Add(new UnitAmount { unitId = source[i].unitId, quantity = source[i].quantity });
                }
            }

            return copy;
        }

        #endregion
    }
}
