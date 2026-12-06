using System;
using System.Collections.Generic;
using Aethervale.Core;
using Aethervale.Grid;
using Aethervale.UI;
using Aethervale.Visuals;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using EnhancedTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using InputTouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Aethervale.Farming
{
    public enum CropPlotState
    {
        Empty = 0,
        Growing = 1,
        ReadyToHarvest = 2
    }

    [Serializable]
    public class CropPlotSaveData
    {
        public string plotId;
        public int gridX;
        public int gridY;
        public string cropId;
        public int state;
        public double remainingSeconds;
        public double totalDurationSeconds;
        public bool wasDynamicallyPlaced;
    }

    /// <summary>
    /// Lahan tanam magis: mendukung tanam bibit, timer tumbuh real-time (plus offline progress),
    /// state visual (Empty, Growing, ReadyToHarvest), dan input swipe/drag untuk menanam atau memanen
    /// banyak petak sekaligus tanpa bentrok dengan pan kamera isometrik.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(PlaceableObject))]
    public class CropPlot : MonoBehaviour
    {
        private enum ActiveSwipeAction
        {
            None = 0,
            Plant = 1,
            Harvest = 2
        }

        [Header("Plot Identity")]
        [Tooltip("Biarkan kosong untuk otomatis menggunakan koordinat grid PlaceableObject (plot_x_y).")]
        [SerializeField] private string customPlotId = "";
        [SerializeField] private bool wasDynamicallyPlaced = false;

        [Header("Visual Objects (Opsional - aktif otomatis per state)")]
        [SerializeField] private GameObject emptyVisual;
        [SerializeField] private GameObject growingVisual;
        [SerializeField] private GameObject readyVisual;
        [SerializeField] private Vector3 growingMinScale = new Vector3(0.45f, 0.25f, 0.45f);
        [SerializeField] private Vector3 growingMaxScale = Vector3.one;

        [Header("Fallback Color Tint (URP _BaseColor, langsung bekerja di Cube polos)")]
        [SerializeField] private Renderer fallbackRenderer;
        [SerializeField] private Color emptyColor = new Color(0.42f, 0.28f, 0.16f, 1f);
        [SerializeField] private Color growingColor = new Color(0.24f, 0.68f, 0.28f, 1f);
        [SerializeField] private Color readyColor = new Color(0.96f, 0.78f, 0.18f, 1f);

        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorPropertyId = Shader.PropertyToID("_Color");

        // Registry & koordinator input swipe bersama agar hanya 1 raycast dijalankan per frame.
        private static readonly List<CropPlot> ActivePlots = new List<CropPlot>();
        private static readonly List<RaycastResult> UiRaycastResults = new List<RaycastResult>(8);
        private static int _lastSwipeFrame = -1;
        private static ActiveSwipeAction _currentSwipeAction = ActiveSwipeAction.None;
        private static IsometricCameraController _cachedCameraController;
        private static GridManager _cachedGridManager;
        private static Camera _cachedMainCamera;

        /// <summary>
        /// Crop ID yang sedang aktif dipakai saat swipe/tap lahan kosong (default: crop_sunwheat).
        /// </summary>
        public static string SelectedCropId { get; private set; } = "crop_sunwheat";

        public static IReadOnlyList<CropPlot> AllPlots => ActivePlots;
        public static event Action<string> OnSelectedCropChanged;
        public static event Action<CropPlot, CropDefinition> OnAnyPlotPlanted;
        public static event Action<CropPlot, CropDefinition> OnAnyPlotHarvested;
        public static event Action<CropPlot> OnAnyGrowingPlotTapped;

        private PlaceableObject _placeable;
        private MaterialPropertyBlock _propertyBlock;
        private bool _wasPreview;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ActivePlots.Clear();
            UiRaycastResults.Clear();
            _lastSwipeFrame = -1;
            _currentSwipeAction = ActiveSwipeAction.None;
            _cachedCameraController = null;
            _cachedGridManager = null;
            _cachedMainCamera = null;
            SelectedCropId = "crop_sunwheat";
        }

        public CropPlotState State { get; private set; } = CropPlotState.Empty;
        public string CurrentCropId { get; private set; } = string.Empty;
        public double RemainingSeconds { get; private set; }
        public double TotalDurationSeconds { get; private set; }
        public PlaceableObject Placeable => _placeable;
        public bool WasDynamicallyPlaced
        {
            get => wasDynamicallyPlaced;
            set => wasDynamicallyPlaced = value;
        }

        public float GrowthProgress
        {
            get
            {
                if (State == CropPlotState.Empty)
                {
                    return 0f;
                }

                if (State == CropPlotState.ReadyToHarvest || TotalDurationSeconds <= 0.001)
                {
                    return 1f;
                }

                return Mathf.Clamp01((float)(1.0 - (RemainingSeconds / TotalDurationSeconds)));
            }
        }

        public string PlotId
        {
            get
            {
                if (!string.IsNullOrEmpty(customPlotId))
                {
                    return customPlotId;
                }

                if (_placeable != null && _placeable.IsPlaced)
                {
                    Vector2Int origin = _placeable.OriginGridPosition;
                    return $"plot_{origin.x}_{origin.y}";
                }

                Vector3 p = transform.position;
                return $"plot_{Mathf.RoundToInt(p.x)}_{Mathf.RoundToInt(p.z)}";
            }
        }

        private void Awake()
        {
            _placeable = GetComponent<PlaceableObject>();
            _propertyBlock = new MaterialPropertyBlock();

            if (fallbackRenderer == null)
            {
                fallbackRenderer = GetComponentInChildren<Renderer>();
            }
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            if (!ActivePlots.Contains(this))
            {
                ActivePlots.Add(this);
            }

            RefreshVisualState();
        }

        private void OnDisable()
        {
            ActivePlots.Remove(this);
            if (ActivePlots.Count == 0 && _currentSwipeAction != ActiveSwipeAction.None)
            {
                EndSwipeSession();
            }
        }

        private void Update()
        {
            // Jangan proses interaksi atau timer selama objek masih berupa ghost preview penempatan.
            if (_placeable != null && _placeable.IsPreview)
            {
                _wasPreview = true;
                return;
            }

            if (_wasPreview)
            {
                _wasPreview = false;
                RefreshVisualState();
            }

            ProcessSharedSwipeInputOncePerFrame();
            // Gunakan Time.deltaTime agar kecepatan simulasi (Pause / 1x / 2x / 4x) bekerja penuh pada pertanian!
            TickGrowthTimer(Time.deltaTime);
        }

        /// <summary>
        /// Mengganti bibit aktif yang akan ditanam saat tap/swipe lahan kosong.
        /// </summary>
        public static void SelectCrop(string cropId)
        {
            if (string.IsNullOrEmpty(cropId))
            {
                return;
            }

            CropDefinition def = EconomyDatabase.Instance.GetCrop(cropId);
            if (def == null)
            {
                Debug.LogWarning($"[CropPlot] CropId '{cropId}' tidak ditemukan di economy_data.json.");
                return;
            }

            SelectedCropId = cropId;
            OnSelectedCropChanged?.Invoke(cropId);
            Debug.Log($"[CropPlot] Bibit aktif diganti ke: {def.name} ({def.growTimeSeconds}s, biaya {def.seedCostCoins} koin)");
        }

        /// <summary>
        /// Menanam bibit berdasarkan cropId dari economy_data.json.
        /// </summary>
        public bool TryPlant(string cropId)
        {
            if (State != CropPlotState.Empty)
            {
                return false;
            }

            if (_placeable != null && _placeable.IsPreview)
            {
                return false;
            }

            CropDefinition crop = EconomyDatabase.Instance.GetCrop(cropId);
            if (crop == null)
            {
                Debug.LogWarning($"[CropPlot] Gagal tanam: '{cropId}' tidak ada di EconomyDatabase.");
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                bool emergencyFreeSeed =
                    crop.id == "crop_sunwheat" &&
                    inv.Coins < crop.seedCostCoins &&
                    inv.GetItemCount(crop.harvestItemId) == 0;

                if (!emergencyFreeSeed && !inv.TrySpendCoins(crop.seedCostCoins))
                {
                    UIManager.Instance?.ShowToast($"Koin tidak cukup untuk bibit {crop.name} (butuh {crop.seedCostCoins} Koin).", 2.2f);
                    return false;
                }

                if (emergencyFreeSeed)
                {
                    Debug.Log("[CropPlot] Bibit Sunwheat darurat (gratis) dipakai untuk mencegah softlock.");
                }
            }

            CurrentCropId = crop.id;
            TotalDurationSeconds = Math.Max(1.0, crop.growTimeSeconds);
            RemainingSeconds = TotalDurationSeconds;
            State = CropPlotState.Growing;

            RefreshVisualState();
            OnAnyPlotPlanted?.Invoke(this, crop);
            Debug.Log($"[CropPlot] Menanam {crop.name} di {PlotId} (tumbuh {crop.growTimeSeconds} detik).");
            return true;
        }

        /// <summary>
        /// Memanen tanaman jika sudah siap dan Silo memiliki ruang kosong.
        /// </summary>
        public bool TryHarvest()
        {
            if (State != CropPlotState.ReadyToHarvest)
            {
                return false;
            }

            CropDefinition crop = EconomyDatabase.Instance.GetCrop(CurrentCropId);
            if (crop == null)
            {
                ResetToEmpty();
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                if (!inv.HasSpaceFor(crop.harvestItemId, crop.harvestYield))
                {
                    ProceduralSfxManager.Play(SfxType.Error, 0.7f);
                    WorldFeedbackManager.SpawnPopup(transform.position + Vector3.up * 0.9f, "Silo Penuh! Jual di Gudang [I]", new Color(1f, 0.45f, 0.40f));
                    UIManager.Instance?.ShowToast($"Silo Penuh ({inv.SiloUsed}/{inv.SiloCapacity})! Tekan [I] untuk jual sebagian hasil panen atau upgrade Silo di [C].", 3.0f);
                    return false;
                }

                if (!inv.TryAddItem(crop.harvestItemId, crop.harvestYield))
                {
                    return false;
                }

                inv.AddXp(crop.xpReward);
            }

            ResetToEmpty();
            OnAnyPlotHarvested?.Invoke(this, crop);
            Debug.Log($"[CropPlot] Panen {crop.harvestYield}x {crop.name} (+{crop.xpReward} XP) dari {PlotId}.");
            return true;
        }

        /// <summary>
        /// Memajukan timer tumbuh secara instan (dipakai oleh SaveSystem untuk offline progress).
        /// </summary>
        public void ApplyOfflineProgress(double elapsedSeconds)
        {
            if (elapsedSeconds <= 0.0 || State != CropPlotState.Growing)
            {
                return;
            }

            TickGrowthTimer(elapsedSeconds);
        }

        private void TickGrowthTimer(double deltaSeconds)
        {
            if (State != CropPlotState.Growing || deltaSeconds <= 0.0)
            {
                return;
            }

            RemainingSeconds = Math.Max(0.0, RemainingSeconds - deltaSeconds);
            if (RemainingSeconds <= 0.0)
            {
                State = CropPlotState.ReadyToHarvest;
                RefreshVisualState();
            }
            else
            {
                UpdateGrowingScaleOnly();
            }
        }

        private void ResetToEmpty()
        {
            CurrentCropId = string.Empty;
            TotalDurationSeconds = 0.0;
            RemainingSeconds = 0.0;
            State = CropPlotState.Empty;
            RefreshVisualState();
        }

        public void RefreshVisualState()
        {
            if (_placeable != null && _placeable.IsPreview)
            {
                return;
            }

            if (emptyVisual != null)
            {
                emptyVisual.SetActive(State == CropPlotState.Empty);
            }

            if (growingVisual != null)
            {
                growingVisual.SetActive(State == CropPlotState.Growing);
                UpdateGrowingScaleOnly();
            }

            if (readyVisual != null)
            {
                readyVisual.SetActive(State == CropPlotState.ReadyToHarvest);
                if (State == CropPlotState.ReadyToHarvest)
                {
                    TintReadyCropVisualBySpecies();
                }
            }

            // Jika tidak memakai 3 child model terpisah, ubah warna renderer dasar via MaterialPropertyBlock (URP).
            if (fallbackRenderer != null && emptyVisual == null && growingVisual == null && readyVisual == null)
            {
                Color stateColor = emptyColor;
                if (State == CropPlotState.Growing)
                {
                    stateColor = Color.Lerp(emptyColor, growingColor, 0.35f + GrowthProgress * 0.65f);
                }
                else if (State == CropPlotState.ReadyToHarvest)
                {
                    stateColor = readyColor;
                }

                fallbackRenderer.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorPropertyId, stateColor);
                _propertyBlock.SetColor(LegacyColorPropertyId, stateColor);
                fallbackRenderer.SetPropertyBlock(_propertyBlock);
            }
        }

        private void UpdateGrowingScaleOnly()
        {
            if (growingVisual != null && State == CropPlotState.Growing)
            {
                growingVisual.transform.localScale = Vector3.Lerp(growingMinScale, growingMaxScale, GrowthProgress);
            }
            else if (fallbackRenderer != null && emptyVisual == null && growingVisual == null && readyVisual == null && State == CropPlotState.Growing)
            {
                Color stateColor = Color.Lerp(emptyColor, growingColor, 0.35f + GrowthProgress * 0.65f);
                fallbackRenderer.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorPropertyId, stateColor);
                _propertyBlock.SetColor(LegacyColorPropertyId, stateColor);
                fallbackRenderer.SetPropertyBlock(_propertyBlock);
            }
        }

        #region Save / Load Data

        private void TintReadyCropVisualBySpecies()
        {
            if (readyVisual == null)
            {
                return;
            }

            Color earTint = new Color(0.98f, 0.80f, 0.22f, 1f); // Sunwheat Gold
            if (CurrentCropId == "crop_glowberry") earTint = new Color(0.98f, 0.36f, 0.56f, 1f);
            else if (CurrentCropId == "crop_starleaf") earTint = new Color(0.56f, 0.96f, 0.98f, 1f);
            else if (CurrentCropId == "crop_emberroot") earTint = new Color(1.00f, 0.46f, 0.14f, 1f);
            else if (CurrentCropId == "crop_aetherbloom") earTint = new Color(0.76f, 0.44f, 1.00f, 1f);

            Renderer[] childRends = readyVisual.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < childRends.Length; i++)
            {
                if (childRends[i] != null && childRends[i].gameObject.name.StartsWith("WheatEar"))
                {
                    childRends[i].GetPropertyBlock(_propertyBlock);
                    _propertyBlock.SetColor(BaseColorPropertyId, earTint);
                    _propertyBlock.SetColor(LegacyColorPropertyId, earTint);
                    childRends[i].SetPropertyBlock(_propertyBlock);
                }
            }
        }

        public CropPlotSaveData ExportSaveData()
        {
            Vector2Int gridPos = _placeable != null && _placeable.IsPlaced
                ? _placeable.OriginGridPosition
                : new Vector2Int(Mathf.FloorToInt(transform.position.x), Mathf.FloorToInt(transform.position.z));

            return new CropPlotSaveData
            {
                plotId = PlotId,
                gridX = gridPos.x,
                gridY = gridPos.y,
                cropId = CurrentCropId,
                state = (int)State,
                remainingSeconds = RemainingSeconds,
                totalDurationSeconds = TotalDurationSeconds,
                wasDynamicallyPlaced = wasDynamicallyPlaced
            };
        }

        public void ImportSaveData(CropPlotSaveData data, double offlineElapsedSeconds)
        {
            if (data == null)
            {
                return;
            }

            customPlotId = string.IsNullOrEmpty(data.plotId) ? customPlotId : data.plotId;
            wasDynamicallyPlaced = data.wasDynamicallyPlaced;
            CurrentCropId = data.cropId ?? string.Empty;
            TotalDurationSeconds = Math.Max(0.0, data.totalDurationSeconds);
            RemainingSeconds = Math.Max(0.0, data.remainingSeconds);
            State = (CropPlotState)Mathf.Clamp(data.state, 0, 2);

            if (State == CropPlotState.Growing)
            {
                ApplyOfflineProgress(offlineElapsedSeconds);
            }

            RefreshVisualState();
        }

        #endregion

        #region Shared Swipe-to-Plant / Swipe-to-Harvest Input Coordinator

        private static void ProcessSharedSwipeInputOncePerFrame()
        {
            if (_lastSwipeFrame == Time.frameCount)
            {
                return;
            }

            _lastSwipeFrame = Time.frameCount;

            // Hotkey uji cepat pemilihan bibit di Editor (Q/E atau F1/F2).
            HandleSeedSwitchHotkeys();

            if (_cachedGridManager == null)
            {
                _cachedGridManager = FindAnyObjectByType<GridManager>();
            }

            // Jangan ganggu mode penempatan bangunan di GridManager.
            if (_cachedGridManager != null && _cachedGridManager.IsPlacing)
            {
                if (_currentSwipeAction != ActiveSwipeAction.None)
                {
                    EndSwipeSession();
                }

                return;
            }

            var touches = EnhancedTouch.activeTouches;
            if (touches.Count > 0)
            {
                if (touches.Count > 1)
                {
                    EndSwipeSession();
                    return;
                }

                EnhancedTouch touch = touches[0];
                switch (touch.phase)
                {
                    case InputTouchPhase.Began:
                        TryBeginSwipeAtScreenPosition(touch.screenPosition);
                        break;

                    case InputTouchPhase.Moved:
                    case InputTouchPhase.Stationary:
                        if (_currentSwipeAction != ActiveSwipeAction.None)
                        {
                            ContinueSwipeAtScreenPosition(touch.screenPosition);
                        }
                        break;

                    case InputTouchPhase.Ended:
                    case InputTouchPhase.Canceled:
                        EndSwipeSession();
                        break;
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
                TryBeginSwipeAtScreenPosition(mousePos);
            }
            else if (mouse.leftButton.isPressed && _currentSwipeAction != ActiveSwipeAction.None)
            {
                ContinueSwipeAtScreenPosition(mousePos);
            }
            else if (mouse.leftButton.wasReleasedThisFrame || !mouse.leftButton.isPressed)
            {
                if (_currentSwipeAction != ActiveSwipeAction.None)
                {
                    EndSwipeSession();
                }
            }
        }

        private static void TryBeginSwipeAtScreenPosition(Vector2 screenPos)
        {
            if (IsScreenPointOverUI(screenPos))
            {
                return;
            }

            CropPlot hitPlot = RaycastPlotAtScreenPosition(screenPos);
            if (hitPlot == null)
            {
                return;
            }

            if (hitPlot.State == CropPlotState.ReadyToHarvest)
            {
                BeginSwipeSession(ActiveSwipeAction.Harvest);
                hitPlot.TryHarvest();
            }
            else if (hitPlot.State == CropPlotState.Empty)
            {
                if (hitPlot.TryPlant(SelectedCropId))
                {
                    BeginSwipeSession(ActiveSwipeAction.Plant);
                }
            }
            else if (hitPlot.State == CropPlotState.Growing)
            {
                OnAnyGrowingPlotTapped?.Invoke(hitPlot);
                CropDefinition def = EconomyDatabase.Instance.GetCrop(hitPlot.CurrentCropId);
                string cropName = def != null ? def.name : hitPlot.CurrentCropId;
                Debug.Log($"[CropPlot] {cropName} di {hitPlot.PlotId}: sisa {Mathf.CeilToInt((float)hitPlot.RemainingSeconds)} detik ({Mathf.RoundToInt(hitPlot.GrowthProgress * 100f)}%).");
            }
        }

        private static void ContinueSwipeAtScreenPosition(Vector2 screenPos)
        {
            CropPlot hitPlot = RaycastPlotAtScreenPosition(screenPos);
            if (hitPlot == null)
            {
                return;
            }

            if (_currentSwipeAction == ActiveSwipeAction.Harvest && hitPlot.State == CropPlotState.ReadyToHarvest)
            {
                hitPlot.TryHarvest();
            }
            else if (_currentSwipeAction == ActiveSwipeAction.Plant && hitPlot.State == CropPlotState.Empty)
            {
                hitPlot.TryPlant(SelectedCropId);
            }
        }

        private static void BeginSwipeSession(ActiveSwipeAction action)
        {
            _currentSwipeAction = action;
            if (_cachedCameraController == null)
            {
                _cachedCameraController = FindAnyObjectByType<IsometricCameraController>();
            }

            if (_cachedCameraController != null)
            {
                _cachedCameraController.CancelCurrentDrag();
                _cachedCameraController.IsPanLocked = true;
            }
        }

        private static void EndSwipeSession()
        {
            _currentSwipeAction = ActiveSwipeAction.None;
            if (_cachedCameraController != null)
            {
                _cachedCameraController.IsPanLocked = false;
            }
        }

        private static CropPlot RaycastPlotAtScreenPosition(Vector2 screenPos)
        {
            if (_cachedMainCamera == null)
            {
                _cachedMainCamera = Camera.main;
            }

            if (_cachedMainCamera == null)
            {
                return null;
            }

            Ray ray = _cachedMainCamera.ScreenPointToRay(screenPos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 500f);
            RaycastHit closestTerrainHit = default;
            bool hasTerrainHit = false;
            float minTerrainDist = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;

                CropPlot directPlot = col.GetComponentInParent<CropPlot>();
                if (directPlot != null && (directPlot._placeable == null || !directPlot._placeable.IsPreview))
                {
                    return directPlot;
                }

                if (hits[i].distance < minTerrainDist)
                {
                    minTerrainDist = hits[i].distance;
                    closestTerrainHit = hits[i];
                    hasTerrainHit = true;
                }
            }

            // Akurat 100% di lereng bukit, terasering, maupun atas plateau memakai titik tabrak MeshCollider terrain!
            if (hasTerrainHit && _cachedGridManager != null)
            {
                Vector2Int gridPos = _cachedGridManager.WorldToGrid(closestTerrainHit.point);
                PlaceableObject occupant = _cachedGridManager.GetOccupant(gridPos);
                if (occupant != null && !occupant.IsPreview)
                {
                    CropPlot plot = occupant.GetComponent<CropPlot>();
                    if (plot != null)
                    {
                        return plot;
                    }
                }
            }

            return null;
        }

        private static void HandleSeedSwitchHotkeys()
        {
            // F1-F3 kini dipakai untuk kecepatan waktu simulasi PC; pemilihan bibit ada di Sabuk Bibit Cepat bawah layar.
        }

        private static bool IsScreenPointOverUI(Vector2 screenPosition)
        {
            return UIInputGuard.IsPointerOverUI(screenPosition);
        }

        #endregion
    }
}
