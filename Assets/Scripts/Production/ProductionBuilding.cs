using System;
using System.Collections.Generic;
using Aethervale.Core;
using Aethervale.Grid;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using EnhancedTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using InputTouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Aethervale.Production
{
    public enum ProductionVisualState
    {
        Idle = 0,
        Working = 1,
        HasCompletedOutput = 2
    }

    [Serializable]
    public class ProductionQueueJob
    {
        public string recipeId;
        public double remainingSeconds;
        public double totalDurationSeconds;

        public float Progress =>
            totalDurationSeconds <= 0.001
                ? 1f
                : Mathf.Clamp01((float)(1.0 - (remainingSeconds / totalDurationSeconds)));
    }

    [Serializable]
    public class CompletedProductEntry
    {
        public string recipeId;
        public string outputItemId;
        public int quantity;
        public int xpReward;
    }

    [Serializable]
    public class ProductionBuildingSaveData
    {
        public string instanceId;
        public string buildingId;
        public int gridX;
        public int gridY;
        public int unlockedQueueSlots;
        public bool wasDynamicallyPlaced;
        public List<ProductionQueueJob> queue = new List<ProductionQueueJob>();
        public List<CompletedProductEntry> completedOutputs = new List<CompletedProductEntry>();
    }

    [Serializable]
    public class ProductionModuleSaveBundle
    {
        public List<ProductionBuildingSaveData> buildings = new List<ProductionBuildingSaveData>();
    }

    /// <summary>
    /// Bangunan mesin produksi (mis. Mana Bakery, Arcane Apothecary, Runic Forge):
    /// - Antrean produksi berurutan (default 2 slot, bisa di-upgrade hingga 5 slot dengan Gems).
    /// - Validasi & pemotongan bahan Silo/Barn atomik saat masuk antrean.
    /// - Timer berurutan dengan carry-over penuh untuk offline progress lewat SaveSystem.
    /// - Pengambilan produk jadi ke Barn hanya jika kapasitas Barn mencukupi.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(PlaceableObject))]
    public class ProductionBuilding : MonoBehaviour
    {
        [Header("Building Configuration")]
        [Tooltip("ID bangunan sesuai economy_data.json (bld_mana_bakery, bld_arcane_apothecary, bld_runic_forge).")]
        [SerializeField] private string buildingId = "bld_mana_bakery";
        [Tooltip("Biarkan kosong untuk otomatis menggunakan ID deterministik berbasis koordinat grid.")]
        [SerializeField] private string customInstanceId = "";
        [SerializeField] private bool wasDynamicallyPlaced = false;

        [Header("Queue Fallback Settings (di-override oleh economy_data.json bila cocok)")]
        [SerializeField] private int fallbackDefaultQueueSlots = 2;
        [SerializeField] private int fallbackMaxQueueSlots = 5;
        [SerializeField] private int[] fallbackSlotUpgradeGemCosts = new int[] { 10, 25, 50 };

        [Header("Optional ScriptableObject Recipe Overrides")]
        [SerializeField] private RecipeAsset[] customRecipeAssets;

        [Header("Visual Feedback (Opsional)")]
        [SerializeField] private GameObject idleVisual;
        [SerializeField] private GameObject workingVisual;
        [SerializeField] private GameObject readyToCollectVisual;
        [SerializeField] private Renderer statusTintRenderer;
        [SerializeField] private Color workingTintColor = new Color(1f, 0.72f, 0.35f, 1f);
        [SerializeField] private Color readyTintColor = new Color(1f, 0.92f, 0.25f, 1f);

        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorPropertyId = Shader.PropertyToID("_Color");

        // Registry & koordinator seleksi / save lintas semua mesin produksi aktif.
        private static readonly List<ProductionBuilding> ActiveBuildings = new List<ProductionBuilding>();
        private static ProductionSaveBridge _saveBridge;
        private static int _lastInputFrame = -1;
        private static bool _trackingClick;
        private static Vector2 _pointerDownPos;
        private static Camera _cachedMainCamera;
        private static GridManager _cachedGridManager;
        private static IsometricCameraController _cachedCameraController;

        public static IReadOnlyList<ProductionBuilding> AllBuildings => ActiveBuildings;
        public static ProductionBuilding SelectedBuilding { get; private set; }
        public static event Action<ProductionBuilding> OnSelectedBuildingChanged;
        public static Func<int> CurrentCitadelLevelProvider { get; set; }

        private PlaceableObject _placeable;
        private MaterialPropertyBlock _propertyBlock;
        private bool _wasPreview;
        private bool _configLoaded;

        private string _displayName;
        private int _defaultQueueSlots = 2;
        private int _maxQueueSlots = 5;
        private int _populationRequired = 2;
        private int[] _slotUpgradeGemCosts;
        private int _unlockedQueueSlots = 2;

        private readonly List<ProductionQueueJob> _queue = new List<ProductionQueueJob>();
        private readonly List<CompletedProductEntry> _completedOutputs = new List<CompletedProductEntry>();
        private readonly List<RecipeData> _availableRecipes = new List<RecipeData>();

        public string BuildingId => buildingId;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? buildingId : _displayName;
        public int PopulationRequired => _populationRequired;
        public int UnlockedQueueSlots => _unlockedQueueSlots;
        public int MaxQueueSlots => _maxQueueSlots;
        public int ActiveQueueCount => _queue.Count;
        public int FreeQueueSlots => Mathf.Max(0, _unlockedQueueSlots - _queue.Count);
        public int CompletedCount => _completedOutputs.Count;
        public bool IsWorking => _queue.Count > 0;
        public bool CanUpgradeQueueSlot => _unlockedQueueSlots < _maxQueueSlots;
        public PlaceableObject Placeable => _placeable;
        public bool WasDynamicallyPlaced
        {
            get => wasDynamicallyPlaced;
            set => wasDynamicallyPlaced = value;
        }

        public IReadOnlyList<ProductionQueueJob> Queue => _queue;
        public IReadOnlyList<CompletedProductEntry> CompletedOutputs => _completedOutputs;
        public IReadOnlyList<RecipeData> AvailableRecipes => _availableRecipes;
        public ProductionQueueJob CurrentJob => _queue.Count > 0 ? _queue[0] : null;

        public ProductionVisualState CurrentVisualState
        {
            get
            {
                if (_completedOutputs.Count > 0)
                {
                    return ProductionVisualState.HasCompletedOutput;
                }

                return _queue.Count > 0 ? ProductionVisualState.Working : ProductionVisualState.Idle;
            }
        }

        public string InstanceId
        {
            get
            {
                if (!string.IsNullOrEmpty(customInstanceId))
                {
                    return customInstanceId;
                }

                if (_placeable != null && _placeable.IsPlaced)
                {
                    Vector2Int origin = _placeable.OriginGridPosition;
                    return $"{buildingId}_{origin.x}_{origin.y}";
                }

                Vector3 p = transform.position;
                return $"{buildingId}_{Mathf.RoundToInt(p.x)}_{Mathf.RoundToInt(p.z)}";
            }
        }

        public event Action<ProductionBuilding> OnQueueChanged;
        public event Action<ProductionBuilding, CompletedProductEntry> OnItemCrafted;
        public event Action<ProductionBuilding, CompletedProductEntry> OnProductCollected;
        public event Action<ProductionBuilding> OnCollectBlockedBarnFull;
        public event Action<ProductionBuilding, int> OnQueueSlotsUpgraded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ActiveBuildings.Clear();
            SelectedBuilding = null;
            _saveBridge = null;
            _lastInputFrame = -1;
            _trackingClick = false;
            _cachedMainCamera = null;
            _cachedGridManager = null;
            _cachedCameraController = null;
        }

        public static float GlobalWorkerSpeedMultiplier =>
            Aethervale.UI.KingdomQuestAndHudWidget.WorkerSpeedBuffUnlocked ? 1.15f : 1.0f;

        private void Awake()
        {
            _placeable = GetComponent<PlaceableObject>();
            _propertyBlock = new MaterialPropertyBlock();

            if (statusTintRenderer == null)
            {
                statusTintRenderer = GetComponentInChildren<Renderer>();
            }

            LoadConfigAndRecipes();
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            if (!ActiveBuildings.Contains(this))
            {
                ActiveBuildings.Add(this);
            }

            RefreshVisualState();
        }

        private void Start()
        {
            EnsureSaveBridgeRegistered();
            RefreshVisualState();
        }

        private void OnDisable()
        {
            ActiveBuildings.Remove(this);
            if (SelectedBuilding == this)
            {
                SelectBuilding(null);
            }
        }

        private void Update()
        {
            if (_placeable != null && _placeable.IsPreview)
            {
                _wasPreview = true;
                return;
            }

            if (_wasPreview)
            {
                _wasPreview = false;
                wasDynamicallyPlaced = true;
                EnsureSaveBridgeRegistered();
                RefreshVisualState();
            }

            ProcessSelectionInputOncePerFrame();
            AdvanceProductionTime(Time.unscaledDeltaTime * GlobalWorkerSpeedMultiplier);
        }

        private void LoadConfigAndRecipes()
        {
            if (_configLoaded)
            {
                return;
            }

            _configLoaded = true;
            _defaultQueueSlots = Mathf.Max(1, fallbackDefaultQueueSlots);
            _maxQueueSlots = Mathf.Max(_defaultQueueSlots, fallbackMaxQueueSlots);
            _slotUpgradeGemCosts = fallbackSlotUpgradeGemCosts;
            _displayName = _placeable != null && !string.IsNullOrEmpty(_placeable.DisplayName)
                ? _placeable.DisplayName
                : buildingId;

            EconomyDatabase db = EconomyDatabase.Instance;
            if (db != null && db.IsLoaded)
            {
                ProductionBuildingDefinition def = db.GetProductionBuilding(buildingId);
                if (def != null)
                {
                    _displayName = def.name;
                    _defaultQueueSlots = Mathf.Max(1, def.defaultQueueSlots);
                    _maxQueueSlots = Mathf.Max(_defaultQueueSlots, def.maxQueueSlots);
                    _populationRequired = Mathf.Max(0, def.populationRequired);
                    if (def.slotUpgradeCostsGems != null && def.slotUpgradeCostsGems.Length > 0)
                    {
                        _slotUpgradeGemCosts = def.slotUpgradeCostsGems;
                    }
                }
            }

            _unlockedQueueSlots = _defaultQueueSlots;
            RefreshAvailableRecipes();
        }

        public void RefreshAvailableRecipes()
        {
            _availableRecipes.Clear();

            if (customRecipeAssets != null && customRecipeAssets.Length > 0)
            {
                for (int i = 0; i < customRecipeAssets.Length; i++)
                {
                    if (customRecipeAssets[i] != null && customRecipeAssets[i].recipe != null)
                    {
                        RecipeCatalog.RegisterCustomRecipe(customRecipeAssets[i].recipe);
                        _availableRecipes.Add(customRecipeAssets[i].recipe);
                    }
                }
            }

            IReadOnlyList<RecipeData> dbRecipes = RecipeCatalog.GetRecipesForBuilding(buildingId);
            for (int i = 0; i < dbRecipes.Count; i++)
            {
                bool alreadyAdded = false;
                for (int j = 0; j < _availableRecipes.Count; j++)
                {
                    if (_availableRecipes[j].recipeId == dbRecipes[i].recipeId)
                    {
                        alreadyAdded = true;
                        break;
                    }
                }

                if (!alreadyAdded)
                {
                    _availableRecipes.Add(dbRecipes[i]);
                }
            }
        }

        #region Queue & Crafting Operations

        /// <summary>
        /// Biaya Astral Gems untuk membuka slot antrean berikutnya (mengembalikan -1 jika sudah maksimal).
        /// </summary>
        public int GetNextSlotUpgradeGemCost()
        {
            if (!CanUpgradeQueueSlot)
            {
                return -1;
            }

            int upgradeStepIndex = _unlockedQueueSlots - _defaultQueueSlots;
            if (_slotUpgradeGemCosts != null && _slotUpgradeGemCosts.Length > 0)
            {
                int clampedIndex = Mathf.Clamp(upgradeStepIndex, 0, _slotUpgradeGemCosts.Length - 1);
                return _slotUpgradeGemCosts[clampedIndex];
            }

            return 10 * (upgradeStepIndex + 1);
        }

        /// <summary>
        /// Memperluas kapasitas slot antrean dengan Astral Gems.
        /// </summary>
        public bool TryUpgradeQueueSlot()
        {
            if (!CanUpgradeQueueSlot)
            {
                Debug.Log($"[Production] {DisplayName} sudah mencapai slot antrean maksimal ({_maxQueueSlots}).");
                return false;
            }

            int gemCost = GetNextSlotUpgradeGemCost();
            InventoryManager inv = InventoryManager.Instance;
            if (inv != null && !inv.TrySpendGems(gemCost))
            {
                Debug.LogWarning($"[Production] Gems tidak cukup untuk upgrade slot {DisplayName} (butuh {gemCost}, punya {inv.Gems}).");
                return false;
            }

            _unlockedQueueSlots++;
            OnQueueSlotsUpgraded?.Invoke(this, _unlockedQueueSlots);
            OnQueueChanged?.Invoke(this);
            Debug.Log($"[Production] Slot antrean {DisplayName} ditingkatkan -> {_unlockedQueueSlots}/{_maxQueueSlots} (-{gemCost} Gems).");
            return true;
        }

        public bool CanEnqueueRecipe(string recipeId, out string reason)
        {
            reason = string.Empty;

            if (_placeable != null && _placeable.IsPreview)
            {
                reason = "Bangunan masih dalam mode preview.";
                return false;
            }

            if (FreeQueueSlots <= 0)
            {
                reason = $"Antrean penuh ({_queue.Count}/{_unlockedQueueSlots}).";
                return false;
            }

            RecipeData recipe = FindRecipeOnBuilding(recipeId);
            if (recipe == null)
            {
                reason = $"Resep '{recipeId}' tidak tersedia di {DisplayName}.";
                return false;
            }

            int currentCitadelLv = CurrentCitadelLevelProvider != null ? CurrentCitadelLevelProvider() : 1;
            if (currentCitadelLv < recipe.unlockCitadelLevel)
            {
                reason = $"Membutuhkan Citadel Lv {recipe.unlockCitadelLevel} (saat ini Lv {currentCitadelLv}).";
                return false;
            }

            if (recipeId == "recipe_spiced_bread" && !Aethervale.UI.KingdomQuestAndHudWidget.SpicedBreadUnlocked)
            {
                reason = "Selesaikan Misi 1 (Panen Kanal Berteras) terlebih dahulu.";
                return false;
            }

            if (recipeId == "recipe_beast_feed" && !Aethervale.UI.KingdomQuestAndHudWidget.BeastFeedUnlocked)
            {
                reason = "Selesaikan Misi 3 (Ramuan Embun Bulan) terlebih dahulu.";
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null && !inv.HasItems(recipe.ingredients))
            {
                reason = "Bahan di Silo/Barn tidak mencukupi.";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Memvalidasi bahan di Silo/Barn, memotong bahan secara atomik, lalu memasukkan resep ke antrean produksi.
        /// </summary>
        public bool TryEnqueueRecipe(string recipeId)
        {
            if (!CanEnqueueRecipe(recipeId, out string reason))
            {
                Debug.LogWarning($"[Production] Gagal antre '{recipeId}' di {DisplayName}: {reason}");
                return false;
            }

            RecipeData recipe = FindRecipeOnBuilding(recipeId);
            InventoryManager inv = InventoryManager.Instance;
            if (inv != null && !inv.TryConsumeItems(recipe.ingredients))
            {
                return false;
            }

            ProductionQueueJob job = new ProductionQueueJob
            {
                recipeId = recipe.recipeId,
                remainingSeconds = recipe.craftTimeSeconds,
                totalDurationSeconds = recipe.craftTimeSeconds
            };

            _queue.Add(job);
            RefreshVisualState();
            OnQueueChanged?.Invoke(this);

            Debug.Log($"[Production] {DisplayName} mulai/mengantre {recipe.displayName} ({recipe.craftTimeSeconds}d). Antrean: {_queue.Count}/{_unlockedQueueSlots}.");
            return true;
        }

        /// <summary>
        /// Memajukan timer antrean secara berurutan (sisa waktu diteruskan ke item berikutnya).
        /// Dipakai di Update() maupun saat memuat offline progress dari SaveSystem.
        /// </summary>
        public void AdvanceProductionTime(double elapsedSeconds)
        {
            if (elapsedSeconds <= 0.0 || _queue.Count == 0)
            {
                return;
            }

            bool completedAny = false;
            double remainingDelta = elapsedSeconds;

            while (remainingDelta > 0.0 && _queue.Count > 0)
            {
                ProductionQueueJob head = _queue[0];
                if (remainingDelta >= head.remainingSeconds)
                {
                    remainingDelta -= head.remainingSeconds;
                    _queue.RemoveAt(0);
                    CompleteJob(head);
                    completedAny = true;
                }
                else
                {
                    head.remainingSeconds -= remainingDelta;
                    remainingDelta = 0.0;
                }
            }

            if (completedAny)
            {
                RefreshVisualState();
                OnQueueChanged?.Invoke(this);
            }
        }

        private void CompleteJob(ProductionQueueJob job)
        {
            RecipeData recipe = FindRecipeOnBuilding(job.recipeId) ?? RecipeCatalog.GetRecipe(job.recipeId);
            if (recipe == null)
            {
                return;
            }

            CompletedProductEntry entry = new CompletedProductEntry
            {
                recipeId = recipe.recipeId,
                outputItemId = recipe.outputItemId,
                quantity = recipe.outputQuantity,
                xpReward = recipe.xpReward
            };

            _completedOutputs.Add(entry);
            OnItemCrafted?.Invoke(this, entry);
            Debug.Log($"[Production] {DisplayName} selesai membuat {entry.quantity}x {recipe.displayName}! Siap diambil ({_completedOutputs.Count} di baki).");
        }

        /// <summary>
        /// Mengambil 1 produk jadi tertua ke Barn (hanya berhasil jika Barn masih memiliki ruang kosong).
        /// </summary>
        public bool TryCollectNextCompleted()
        {
            if (_completedOutputs.Count == 0)
            {
                return false;
            }

            CompletedProductEntry next = _completedOutputs[0];
            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                if (!inv.HasSpaceFor(next.outputItemId, next.quantity))
                {
                    OnCollectBlockedBarnFull?.Invoke(this);
                    Debug.LogWarning($"[Production] Barn penuh ({inv.BarnUsed}/{inv.BarnCapacity})! Tidak dapat mengambil {next.quantity}x {next.outputItemId}.");
                    return false;
                }

                if (!inv.TryAddItem(next.outputItemId, next.quantity))
                {
                    return false;
                }

                inv.AddXp(next.xpReward);
            }

            _completedOutputs.RemoveAt(0);
            RefreshVisualState();
            OnProductCollected?.Invoke(this, next);
            OnQueueChanged?.Invoke(this);

            Debug.Log($"[Production] Mengambil {next.quantity}x {next.outputItemId} (+{next.xpReward} XP) ke Barn dari {DisplayName}.");
            return true;
        }

        /// <summary>
        /// Mengambil sebanyak mungkin produk jadi yang masih muat di Barn.
        /// </summary>
        public int TryCollectAllCompleted()
        {
            int collectedCount = 0;
            while (_completedOutputs.Count > 0)
            {
                if (!TryCollectNextCompleted())
                {
                    break;
                }

                collectedCount++;
            }

            return collectedCount;
        }

        private RecipeData FindRecipeOnBuilding(string recipeId)
        {
            for (int i = 0; i < _availableRecipes.Count; i++)
            {
                if (_availableRecipes[i].recipeId == recipeId)
                {
                    return _availableRecipes[i];
                }
            }

            return null;
        }

        #endregion

        #region Visuals & Selection

        public static void SelectBuilding(ProductionBuilding building)
        {
            if (SelectedBuilding == building)
            {
                return;
            }

            SelectedBuilding = building;
            OnSelectedBuildingChanged?.Invoke(building);
        }

        public void RefreshVisualState()
        {
            if (_placeable != null && _placeable.IsPreview)
            {
                return;
            }

            ProductionVisualState state = CurrentVisualState;

            if (idleVisual != null)
            {
                idleVisual.SetActive(state == ProductionVisualState.Idle);
            }

            if (workingVisual != null)
            {
                workingVisual.SetActive(state == ProductionVisualState.Working);
            }

            if (readyToCollectVisual != null)
            {
                readyToCollectVisual.SetActive(state == ProductionVisualState.HasCompletedOutput);
            }

            if (statusTintRenderer != null && idleVisual == null && workingVisual == null && readyToCollectVisual == null)
            {
                if (state == ProductionVisualState.Idle)
                {
                    statusTintRenderer.SetPropertyBlock(null);
                }
                else
                {
                    Color tint = state == ProductionVisualState.HasCompletedOutput ? readyTintColor : workingTintColor;
                    statusTintRenderer.GetPropertyBlock(_propertyBlock);
                    _propertyBlock.SetColor(BaseColorPropertyId, tint);
                    _propertyBlock.SetColor(LegacyColorPropertyId, tint);
                    statusTintRenderer.SetPropertyBlock(_propertyBlock);
                }
            }
        }

        private static void ProcessSelectionInputOncePerFrame()
        {
            if (_lastInputFrame == Time.frameCount)
            {
                return;
            }

            _lastInputFrame = Time.frameCount;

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
                        HandleBuildingTapAt(touch.screenPosition);
                    }

                    _trackingClick = false;
                }
                else if (touch.phase == InputTouchPhase.Canceled)
                {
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
                    HandleBuildingTapAt(mousePos);
                }

                _trackingClick = false;
            }
        }

        private static void HandleBuildingTapAt(Vector2 screenPos)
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
            ProductionBuilding hitBuilding = null;

            if (Physics.Raycast(ray, out RaycastHit hit, 500f))
            {
                ProductionBuilding candidate = hit.collider.GetComponentInParent<ProductionBuilding>();
                if (candidate != null && (candidate._placeable == null || !candidate._placeable.IsPreview))
                {
                    hitBuilding = candidate;
                }
            }

            if (hitBuilding != null)
            {
                // Tap cepat saat ada produk jadi akan langsung memanen ke Barn, lalu membuka panel bangunan.
                if (hitBuilding.CompletedCount > 0)
                {
                    hitBuilding.TryCollectAllCompleted();
                }

                SelectBuilding(hitBuilding);
                Debug.Log($"[Production] Memilih {hitBuilding.DisplayName} (Antrean: {hitBuilding.ActiveQueueCount}/{hitBuilding.UnlockedQueueSlots}, Siap Ambil: {hitBuilding.CompletedCount}).");
            }
            else if (SelectedBuilding != null)
            {
                // Klik pada rumput kosong menutup pilihan bangunan.
                SelectBuilding(null);
            }
        }

        private static bool IsCameraDragging()
        {
            if (_cachedCameraController == null)
            {
                _cachedCameraController = FindAnyObjectByType<IsometricCameraController>();
            }

            return _cachedCameraController != null && _cachedCameraController.IsDragging;
        }

        #endregion

        #region Save / Load Serialization & Offline Progress Bridge

        public ProductionBuildingSaveData ExportSaveData()
        {
            Vector2Int gridPos = _placeable != null && _placeable.IsPlaced
                ? _placeable.OriginGridPosition
                : new Vector2Int(Mathf.RoundToInt(transform.position.x), Mathf.RoundToInt(transform.position.z));

            ProductionBuildingSaveData saveData = new ProductionBuildingSaveData
            {
                instanceId = InstanceId,
                buildingId = buildingId,
                gridX = gridPos.x,
                gridY = gridPos.y,
                unlockedQueueSlots = _unlockedQueueSlots,
                wasDynamicallyPlaced = wasDynamicallyPlaced,
                queue = new List<ProductionQueueJob>(_queue.Count),
                completedOutputs = new List<CompletedProductEntry>(_completedOutputs.Count)
            };

            for (int i = 0; i < _queue.Count; i++)
            {
                saveData.queue.Add(new ProductionQueueJob
                {
                    recipeId = _queue[i].recipeId,
                    remainingSeconds = _queue[i].remainingSeconds,
                    totalDurationSeconds = _queue[i].totalDurationSeconds
                });
            }

            for (int i = 0; i < _completedOutputs.Count; i++)
            {
                saveData.completedOutputs.Add(new CompletedProductEntry
                {
                    recipeId = _completedOutputs[i].recipeId,
                    outputItemId = _completedOutputs[i].outputItemId,
                    quantity = _completedOutputs[i].quantity,
                    xpReward = _completedOutputs[i].xpReward
                });
            }

            return saveData;
        }

        public void ImportSaveData(ProductionBuildingSaveData saveData, double offlineElapsedSeconds)
        {
            if (saveData == null)
            {
                return;
            }

            LoadConfigAndRecipes();

            if (!string.IsNullOrEmpty(saveData.instanceId))
            {
                customInstanceId = saveData.instanceId;
            }

            wasDynamicallyPlaced = saveData.wasDynamicallyPlaced;
            _unlockedQueueSlots = Mathf.Clamp(saveData.unlockedQueueSlots, _defaultQueueSlots, _maxQueueSlots);

            _queue.Clear();
            if (saveData.queue != null)
            {
                for (int i = 0; i < saveData.queue.Count; i++)
                {
                    _queue.Add(saveData.queue[i]);
                }
            }

            _completedOutputs.Clear();
            if (saveData.completedOutputs != null)
            {
                for (int i = 0; i < saveData.completedOutputs.Count; i++)
                {
                    _completedOutputs.Add(saveData.completedOutputs[i]);
                }
            }

            if (offlineElapsedSeconds > 0.0 && _queue.Count > 0)
            {
                AdvanceProductionTime(offlineElapsedSeconds);
            }

            RefreshVisualState();
            OnQueueChanged?.Invoke(this);
        }

        private static void EnsureSaveBridgeRegistered()
        {
            if (SaveSystem.Instance == null)
            {
                return;
            }

            if (_saveBridge == null)
            {
                _saveBridge = new ProductionSaveBridge();
            }

            SaveSystem.Instance.RegisterModule(_saveBridge);
        }

        private sealed class ProductionSaveBridge : ISaveableModule
        {
            public string SaveModuleKey => "ProductionBuildings";

            public string ExportModuleJson()
            {
                ProductionModuleSaveBundle bundle = new ProductionModuleSaveBundle();
                for (int i = 0; i < ActiveBuildings.Count; i++)
                {
                    ProductionBuilding b = ActiveBuildings[i];
                    if (b == null || (b.Placeable != null && b.Placeable.IsPreview))
                    {
                        continue;
                    }

                    bundle.buildings.Add(b.ExportSaveData());
                }

                return JsonUtility.ToJson(bundle);
            }

            public void ImportModuleJson(string json, double offlineElapsedSeconds)
            {
                if (string.IsNullOrEmpty(json))
                {
                    return;
                }

                ProductionModuleSaveBundle bundle = JsonUtility.FromJson<ProductionModuleSaveBundle>(json);
                if (bundle == null || bundle.buildings == null)
                {
                    return;
                }

                Dictionary<string, ProductionBuilding> byId = new Dictionary<string, ProductionBuilding>();
                Dictionary<Vector2Int, ProductionBuilding> byGrid = new Dictionary<Vector2Int, ProductionBuilding>();

                for (int i = 0; i < ActiveBuildings.Count; i++)
                {
                    ProductionBuilding b = ActiveBuildings[i];
                    if (b == null || (b.Placeable != null && b.Placeable.IsPreview))
                    {
                        continue;
                    }

                    byId[b.InstanceId] = b;
                    if (b.Placeable != null && b.Placeable.IsPlaced)
                    {
                        byGrid[b.Placeable.OriginGridPosition] = b;
                    }
                }

                for (int i = 0; i < bundle.buildings.Count; i++)
                {
                    ProductionBuildingSaveData entry = bundle.buildings[i];
                    Vector2Int pos = new Vector2Int(entry.gridX, entry.gridY);
                    ProductionBuilding target = null;

                    if (!string.IsNullOrEmpty(entry.instanceId) && byId.TryGetValue(entry.instanceId, out ProductionBuilding foundById))
                    {
                        target = foundById;
                    }
                    else if (byGrid.TryGetValue(pos, out ProductionBuilding foundByGrid))
                    {
                        target = foundByGrid;
                    }
                    else if (entry.wasDynamicallyPlaced)
                    {
                        GridManager gm = FindAnyObjectByType<GridManager>();
                        PlaceableObject prefab = gm != null ? gm.FindPrefabByObjectId(entry.buildingId) : null;
                        if (prefab != null)
                        {
                            PlaceableObject spawned = Instantiate(prefab);
                            if (gm.TryPlaceObject(spawned, pos))
                            {
                                target = spawned.GetComponent<ProductionBuilding>();
                                if (target != null)
                                {
                                    target.WasDynamicallyPlaced = true;
                                }
                            }
                            else
                            {
                                Destroy(spawned.gameObject);
                            }
                        }
                    }

                    if (target != null)
                    {
                        target.ImportSaveData(entry, offlineElapsedSeconds);
                    }
                }
            }
        }

        #endregion
    }
}
