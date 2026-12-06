using System;
using System.Collections.Generic;
using Aethervale.Army;
using Aethervale.Civilization;
using Aethervale.Core;
using Aethervale.Farming;
using Aethervale.Grid;
using Aethervale.Production;
using Aethervale.Trading;
using Aethervale.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aethervale.UI
{
    [Serializable]
    public class QuestSaveData
    {
        public int activeQuestIndex;
        public int harvestCount;
        public int buildCount;
        public int craftedCollectedCount;
        public int tradeCount;
        public int bonusLoopsCompleted;
        public int oresMinedCount;
        public int weaponsForgedCount;
        public int armorsForgedCount;
        public int royalBreadCraftedCount;
        public int vitalityElixirCraftedCount;
        public int sanctuaryDropsCraftedCount;
        public int runicKeyForgedCount;
        public bool spicedBreadUnlocked;
        public bool furnaceUpgradeUnlocked;
        public bool workerSpeedBuffUnlocked;
        public bool beastFeedUnlocked;
        public bool sanctuaryPassiveDropsUnlocked;
        public bool wardenTitleUnlocked;
    }

    /// <summary>
    /// Widget HUD Strategi PC Interaktif:
    /// 1. Kontrol Kecepatan Simulasi Waktu (Pause, 1x, 2x, 4x) + Shortcut P / F1 / F2 / F3.
    /// 2. Kompas Landmark 528m (Lompat kamera mulus 1-klik ke Kota, Air Terjun, Pelabuhan, Beringin, Plateau).
    /// 3. Pelacak Misi Kerajaan (Quest Tracker) dengan progress bar real-time & tombol Klaim Hadiah!
    /// 4. Sabuk Bibit Cepat + Tombol Panen Semua Otomatis di kiri bawah layar.
    /// </summary>
    public class KingdomQuestAndHudWidget : MonoBehaviour, ISaveableModule
    {
        private class QuestStepDef
        {
            public string title;
            public string description;
            public int targetValue;
            public int rewardCoins;
            public int rewardXp;
            public int rewardGems;
            public Func<KingdomQuestAndHudWidget, int> progressGetter;
            public Action<KingdomQuestAndHudWidget> onClaimed;
        }

        public static KingdomQuestAndHudWidget Instance { get; private set; }

        public static bool SpicedBreadUnlocked => Instance != null && Instance._spicedBreadUnlocked;
        public static bool FurnaceUpgradeUnlocked => Instance != null && Instance._furnaceUpgradeUnlocked;
        public static bool WorkerSpeedBuffUnlocked => Instance != null && Instance._workerSpeedBuffUnlocked;
        public static bool BeastFeedUnlocked => Instance != null && Instance._beastFeedUnlocked;
        public static bool SanctuaryPassiveDropsUnlocked => Instance != null && Instance._sanctuaryPassiveDropsUnlocked;
        public static bool WardenTitleUnlocked => Instance != null && Instance._wardenTitleUnlocked;

        public string SaveModuleKey => "KingdomQuests";

        private Font _font;
        private GridManager _gridManager;
        private IsometricCameraController _camController;

        // Quest progression counters
        private int _activeQuestIndex;
        private int _harvestCount;
        private int _buildCount;
        private int _craftedCollectedCount;
        private int _tradeCount;
        private int _bonusLoopsCompleted;
        private int _oresMinedCount;
        private int _weaponsForgedCount;
        private int _armorsForgedCount;
        private int _royalBreadCraftedCount;
        private int _vitalityElixirCraftedCount;
        private int _sanctuaryDropsCraftedCount;
        private int _runicKeyForgedCount;
        private bool _spicedBreadUnlocked;
        private bool _furnaceUpgradeUnlocked;
        private bool _workerSpeedBuffUnlocked;
        private bool _beastFeedUnlocked;
        private bool _sanctuaryPassiveDropsUnlocked;
        private bool _wardenTitleUnlocked;
        private QuestStepDef[] _quests;

        // Time Speed UI
        private int _speedMode = 1; // 0=Pause, 1=1x, 2=2x, 3=4x
        private readonly Image[] _speedBtnImages = new Image[4];

        // Quest Card UI
        private GameObject _questRoot;
        private GameObject _questBody;
        private Text _questHeaderText;
        private Text _questCollapseBtnText;
        private Text _questTitleText;
        private Text _questDescText;
        private Text _questProgressText;
        private Image _questProgressFill;
        private Button _questClaimBtn;
        private Image _questClaimBtnImg;
        private Text _questClaimBtnText;
        private bool _questCollapsed;

        // Quick Seed & Harvest Bar UI
        private GameObject _seedBarRoot;
        private Transform _seedButtonsHolder;
        private Button _harvestAllBtn;
        private Image _harvestAllBtnImg;
        private Text _harvestAllBtnText;
        private int _lastBuiltSeedCitadelLv = -1;
        private string _lastHighlightedSeedId = string.Empty;

        // Top-right Container (Speed + Compass)
        private GameObject _topRightHudRoot;

        private float _refreshTimer;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            InitQuestDefinitions();
            BuildAllOverlayWidgets();
        }

        private void OnEnable()
        {
            CropPlot.OnAnyPlotHarvested += OnPlotHarvested;
            CropPlot.OnSelectedCropChanged += OnSeedSelectionChanged;
            MiningAndSmithingManager.OnOreMined += OnOreMined;
            MiningAndSmithingManager.OnGearForged += OnGearForged;
            if (InventoryManager.Instance != null)
            {
                InventoryManager.Instance.OnItemChanged += OnInventoryItemChanged;
            }
        }

        private void Start()
        {
            _gridManager = FindAnyObjectByType<GridManager>();
            _camController = FindAnyObjectByType<IsometricCameraController>();

            if (_gridManager != null)
            {
                _gridManager.OnObjectPlaced += OnGridObjectPlaced;
            }

            if (InventoryManager.Instance != null)
            {
                InventoryManager.Instance.OnItemChanged -= OnInventoryItemChanged;
                InventoryManager.Instance.OnItemChanged += OnInventoryItemChanged;
            }

            if (TradingCaravan.Instance != null)
            {
                TradingCaravan.Instance.OnCaravanArrived += OnCaravanCompleted;
            }

            ApplySpeedMode(1, silent: true);
            RebuildSeedStripIfNeeded(force: true);
            RefreshQuestCardUI();
            RefreshHarvestAllButton();
        }

        private void OnDisable()
        {
            CropPlot.OnAnyPlotHarvested -= OnPlotHarvested;
            CropPlot.OnSelectedCropChanged -= OnSeedSelectionChanged;
            MiningAndSmithingManager.OnOreMined -= OnOreMined;
            MiningAndSmithingManager.OnGearForged -= OnGearForged;

            if (_gridManager != null)
            {
                _gridManager.OnObjectPlaced -= OnGridObjectPlaced;
            }

            if (InventoryManager.Instance != null)
            {
                InventoryManager.Instance.OnItemChanged -= OnInventoryItemChanged;
            }

            if (TradingCaravan.Instance != null)
            {
                TradingCaravan.Instance.OnCaravanArrived -= OnCaravanCompleted;
            }
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            HandleSpeedShortcuts();

            bool modalOpen = UIManager.Instance != null && UIManager.Instance.ActivePopup != ActivePopupType.None;
            bool placing = _gridManager != null && _gridManager.IsPlacing;

            if (_questRoot != null && _questRoot.activeSelf == modalOpen)
            {
                _questRoot.SetActive(!modalOpen);
            }

            if (_topRightHudRoot != null && _topRightHudRoot.activeSelf == modalOpen)
            {
                _topRightHudRoot.SetActive(!modalOpen);
            }

            bool showSeedBar = !modalOpen && !placing;
            if (_seedBarRoot != null && _seedBarRoot.activeSelf != showSeedBar)
            {
                _seedBarRoot.SetActive(showSeedBar);
            }

            _refreshTimer += Time.unscaledDeltaTime;
            if (_refreshTimer >= 0.25f)
            {
                _refreshTimer = 0f;
                RebuildSeedStripIfNeeded(force: false);
                RefreshQuestCardUI();
                RefreshHarvestAllButton();
            }
        }

        #region Quest Definitions & Events

        private void InitQuestDefinitions()
        {
            _quests = new[]
            {
                new QuestStepDef
                {
                    title = "1. Panen Kanal Berteras (Farmer & Baker)",
                    description = "Bangun Canal Watermill & Bakery lalu olah panen menjadi 10 Roti Kerajaan.",
                    targetValue = 11,
                    rewardCoins = 220,
                    rewardXp = 100,
                    rewardGems = 3,
                    progressGetter = w => (HasPlacedBuilding("bld_canal_watermill_bakery") ? 1 : 0) + Mathf.Min(10, w._royalBreadCraftedCount),
                    onClaimed = w =>
                    {
                        w._spicedBreadUnlocked = true;
                        UIManager.Instance?.ShowToast("Resep Spiced Bread terbuka di Canal Watermill & Bakery!", 3.2f);
                    }
                },
                new QuestStepDef
                {
                    title = "2. Gema Gua Stalaktit (Blacksmith)",
                    description = "Tambang 3 material di gua stalaktit, lalu tempa 2 senjata & 1 armor di Forge.",
                    targetValue = 6,
                    rewardCoins = 280,
                    rewardXp = 140,
                    rewardGems = 4,
                    progressGetter = w => Mathf.Min(3, w._oresMinedCount) + Mathf.Min(2, w._weaponsForgedCount) + Mathf.Min(1, w._armorsForgedCount),
                    onClaimed = w =>
                    {
                        w._furnaceUpgradeUnlocked = true;
                        UIManager.Instance?.ShowToast("Upgrade Tungku (+20% Kecepatan Tempa) & Tambang Tier 4-5 terbuka!", 3.2f);
                    }
                },
                new QuestStepDef
                {
                    title = "3. Ramuan Embun Bulan (Apothecary)",
                    description = "Bangun Apothecary Conservatory, kumpulkan Embun Bulan (klik Mooncalf/Stag) & racik 5 Vitality Elixir.",
                    targetValue = 6,
                    rewardCoins = 340,
                    rewardXp = 180,
                    rewardGems = 5,
                    progressGetter = w => (HasPlacedBuilding("bld_apothecary_conservatory") ? 1 : 0) + Mathf.Min(5, w._vitalityElixirCraftedCount),
                    onClaimed = w =>
                    {
                        w._workerSpeedBuffUnlocked = true;
                        w._beastFeedUnlocked = true;
                        UIManager.Instance?.ShowToast("Buff Kerja Warga +15% & Resep Pakan Makhluk Fantasi terbuka!", 3.2f);
                    }
                },
                new QuestStepDef
                {
                    title = "4. Penjaga Langit & Lumut (Artisan)",
                    description = "Bangun Aether Beast Sanctuary lalu olah Pakan menjadi 2 bahan langka (Gryphon Feather / Runic Moss).",
                    targetValue = 3,
                    rewardCoins = 420,
                    rewardXp = 220,
                    rewardGems = 6,
                    progressGetter = w => (HasPlacedBuilding("bld_aether_beast_sanctuary") ? 1 : 0) + Mathf.Min(2, w._sanctuaryDropsCraftedCount),
                    onClaimed = w =>
                    {
                        w._sanctuaryPassiveDropsUnlocked = true;
                        UIManager.Instance?.ShowToast("Drop pasif Gryphon Feather & Runic Moss dari Sanctuary aktif!", 3.2f);
                    }
                },
                new QuestStepDef
                {
                    title = "5. Segel Gerbang Reruntuhan (Scholar)",
                    description = "Bangun Scholar's Relic Archive lalu tempa Runic Key di Panel Tempa [G] untuk mengaktifkan Reruntuhan.",
                    targetValue = 2,
                    rewardCoins = 650,
                    rewardXp = 350,
                    rewardGems = 12,
                    progressGetter = w =>
                    {
                        bool hasKey = w._runicKeyForgedCount > 0 || (InventoryManager.Instance != null && InventoryManager.Instance.GetItemCount("item_runic_key") > 0);
                        return (HasPlacedBuilding("bld_scholars_relic_archive") ? 1 : 0) + (hasKey ? 1 : 0);
                    },
                    onClaimed = w =>
                    {
                        w._wardenTitleUnlocked = true;
                        Vector3 gatePos = new Vector3(16f, WorldTerrainSampler.SampleHeight(16f, -20f), -20f);
                        WorldFeedbackManager.SpawnSparkles(gatePos + Vector3.up * 2f, new Color(0.45f, 0.92f, 1f), 28);
                        WorldFeedbackManager.SpawnPopup(gatePos + Vector3.up * 2.5f, "Segel Reruntuhan Aktif! ★ Warden of Aethervale", new Color(0.55f, 0.96f, 1f));
                        UIManager.Instance?.ShowToast("Gelar ★ Warden of Aethervale diraih! Fase ekspansi kerajaan terbuka!", 3.8f);
                    }
                },
                new QuestStepDef
                {
                    title = "6. Garda Pelindung Desa",
                    description = "Capai 45 Combat Power pasukan di Barak [M].",
                    targetValue = 45,
                    rewardCoins = 240,
                    rewardXp = 100,
                    rewardGems = 3,
                    progressGetter = _ => BarracksBuilding.Instance != null ? BarracksBuilding.Instance.GetAvailableCombatPower() : 0
                },
                new QuestStepDef
                {
                    title = "7. Saudagar Lintas Dunia",
                    description = "Berangkatkan 1 Airship Dagang di Astral Portal [T].",
                    targetValue = 1,
                    rewardCoins = 320,
                    rewardXp = 135,
                    rewardGems = 4,
                    progressGetter = w => w._tradeCount + (TradingCaravan.Instance != null ? TradingCaravan.Instance.ActiveCaravans.Count : 0)
                },
                new QuestStepDef
                {
                    title = "8. Kebangkitan Kerajaan",
                    description = "Upgrade Royal Citadel ke Level 2 di Panel Kerajaan [C].",
                    targetValue = 2,
                    rewardCoins = 550,
                    rewardXp = 220,
                    rewardGems = 8,
                    progressGetter = _ => CivilizationManager.Instance != null ? CivilizationManager.Instance.CitadelLevel : 1
                }
            };
        }

        private static bool HasPlacedBuilding(string objectId)
        {
            PlaceableObject[] placed = FindObjectsByType<PlaceableObject>();
            for (int i = 0; i < placed.Length; i++)
            {
                if (placed[i] != null && !placed[i].IsPreview && placed[i].ObjectId == objectId)
                {
                    return true;
                }
            }

            return false;
        }

        private void OnOreMined(string oreItemId, int amount)
        {
            _oresMinedCount += Mathf.Max(1, amount);
            RefreshQuestCardUI();
        }

        private void OnGearForged(SmithingBlueprint bp)
        {
            if (bp == null) return;
            if (bp.outputItemId == "item_runic_key")
            {
                _runicKeyForgedCount++;
            }
            else if (bp.isArmor)
            {
                _armorsForgedCount++;
            }
            else
            {
                _weaponsForgedCount++;
            }

            RefreshQuestCardUI();
        }

        private void OnPlotHarvested(CropPlot plot, CropDefinition crop)
        {
            _harvestCount++;
            if (InventoryManager.Instance != null && crop != null &&
                (crop.id == "crop_starleaf" || UnityEngine.Random.value < 0.35f) &&
                InventoryManager.Instance.HasSpaceFor("item_moon_essence", 1))
            {
                InventoryManager.Instance.TryAddItem("item_moon_essence", 1);
            }

            RefreshQuestCardUI();
            RefreshHarvestAllButton();
        }

        private void OnGridObjectPlaced(PlaceableObject obj, Vector2Int pos)
        {
            _buildCount++;
            RefreshQuestCardUI();
        }

        private void OnInventoryItemChanged(string itemId, int oldCount, int newCount)
        {
            if (newCount <= oldCount || string.IsNullOrEmpty(itemId))
            {
                return;
            }

            int delta = newCount - oldCount;
            if (itemId == "item_royal_bread")
            {
                _royalBreadCraftedCount += delta;
            }
            else if (itemId == "item_vitality_elixir")
            {
                _vitalityElixirCraftedCount += delta;
            }
            else if (itemId == "item_gryphon_feather" || itemId == "item_runic_moss")
            {
                _sanctuaryDropsCraftedCount += delta;
            }
            else if (itemId == "item_runic_key")
            {
                _runicKeyForgedCount += delta;
            }

            ItemDefinition def = EconomyDatabase.Instance.GetItem(itemId);
            if (def != null && (def.category == "ProcessedFood" || def.category == "MilitarySupply" || def.category == "Potion" || def.category == "Weapon"))
            {
                _craftedCollectedCount += delta;
            }

            RefreshQuestCardUI();
        }

        private void OnCaravanCompleted(ActiveCaravanRun run)
        {
            _tradeCount++;
            RefreshQuestCardUI();
        }

        private void OnSeedSelectionChanged(string newCropId)
        {
            RebuildSeedStripIfNeeded(force: true);
        }

        private void ClaimCurrentQuest()
        {
            InventoryManager inv = InventoryManager.Instance;
            if (inv == null)
            {
                return;
            }

            if (_activeQuestIndex < _quests.Length)
            {
                QuestStepDef q = _quests[_activeQuestIndex];
                if (q.progressGetter(this) < q.targetValue)
                {
                    return;
                }

                inv.AddCoins(q.rewardCoins);
                inv.AddXp(q.rewardXp);
                if (q.rewardGems > 0)
                {
                    inv.AddGems(q.rewardGems);
                }

                _activeQuestIndex++;
                ProceduralSfxManager.Play(SfxType.UpgradeFanfare);
                UIManager.Instance?.ShowToast($"Misi Selesai! +{q.rewardCoins} Koin, +{q.rewardXp} XP{(q.rewardGems > 0 ? $", +{q.rewardGems} Gems" : "")}!");
                q.onClaimed?.Invoke(this);
                UIManager.Instance?.RefreshTopHud();
                RefreshQuestCardUI();
                return;
            }

            // Kontrak Panen Berulang setelah semua 6 misi utama tamat
            int targetHarvest = 6 + _bonusLoopsCompleted * 4;
            if (_harvestCount >= targetHarvest)
            {
                _harvestCount = 0;
                _bonusLoopsCompleted++;
                inv.AddCoins(200);
                inv.AddXp(90);
                inv.AddGems(2);
                ProceduralSfxManager.Play(SfxType.UpgradeFanfare);
                UIManager.Instance?.ShowToast("Kontrak Kerajaan Tuntas! +200 Koin, +90 XP, +2 Gems!");
                UIManager.Instance?.RefreshTopHud();
                RefreshQuestCardUI();
            }
        }

        #endregion

        #region Game Speed Controls

        private void HandleSpeedShortcuts()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.pKey.wasPressedThisFrame)
            {
                ApplySpeedMode(_speedMode == 0 ? 1 : 0, silent: false);
            }
            else if (kb.f1Key.wasPressedThisFrame)
            {
                ApplySpeedMode(1, silent: false);
            }
            else if (kb.f2Key.wasPressedThisFrame)
            {
                ApplySpeedMode(2, silent: false);
            }
            else if (kb.f3Key.wasPressedThisFrame)
            {
                ApplySpeedMode(3, silent: false);
            }
        }

        private void ApplySpeedMode(int mode, bool silent)
        {
            _speedMode = Mathf.Clamp(mode, 0, 3);
            float[] scales = { 0f, 1f, 2f, 4f };
            string[] labels = { "Jeda (Pause & Bangun Aktif)", "Kecepatan Normal (1x)", "Kecepatan Cepat (2x)", "Kecepatan Turbo (4x)" };
            Time.timeScale = scales[_speedMode];

            for (int i = 0; i < _speedBtnImages.Length; i++)
            {
                if (_speedBtnImages[i] == null) continue;
                bool active = i == _speedMode;
                _speedBtnImages[i].color = active
                    ? (i == 0 ? new Color(0.88f, 0.36f, 0.20f, 1f) : new Color(0.24f, 0.72f, 0.28f, 1f))
                    : new Color(0.26f, 0.20f, 0.14f, 0.94f);
            }

            if (!silent)
            {
                UIManager.Instance?.ShowToast($"Waktu Simulasi: {labels[_speedMode]}", 1.8f);
            }
        }

        #endregion

        #region UI Construction & Live Refresh

        private void BuildAllOverlayWidgets()
        {
            // Bersihkan duplikat bila ada
            Transform oldTr = transform.Find("TopRightSpeedAndCompass");
            if (oldTr != null) DestroyImmediate(oldTr.gameObject);
            Transform oldQ = transform.Find("KingdomQuestTracker");
            if (oldQ != null) DestroyImmediate(oldQ.gameObject);
            Transform oldS = transform.Find("QuickSeedAndHarvestStrip");
            if (oldS != null) DestroyImmediate(oldS.gameObject);

            BuildTopRightSpeedAndCompassBar();
            BuildLeftQuestTrackerCard();
            BuildBottomLeftQuickSeedStrip();
        }

        private void BuildTopRightSpeedAndCompassBar()
        {
            _topRightHudRoot = new GameObject("TopRightSpeedAndCompass", typeof(RectTransform), typeof(VerticalLayoutGroup));
            _topRightHudRoot.transform.SetParent(transform, false);
            RectTransform rt = _topRightHudRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-16f, -68f);
            rt.sizeDelta = new Vector2(560f, 86f);

            VerticalLayoutGroup vlg = _topRightHudRoot.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperRight;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Row 1: Game Speed Control Pill (Crisp Pixel-Perfect 1080p)
            GameObject speedRow = CreateGlassPanel(_topRightHudRoot.transform, "SpeedBar");
            speedRow.AddComponent<LayoutElement>().minHeight = 38f;
            HorizontalLayoutGroup sHlg = speedRow.AddComponent<HorizontalLayoutGroup>();
            sHlg.padding = new RectOffset(12, 8, 5, 5);
            sHlg.spacing = 6f;
            sHlg.childAlignment = TextAnchor.MiddleRight;
            sHlg.childControlWidth = true;
            sHlg.childControlHeight = true;
            sHlg.childForceExpandWidth = false;

            GameObject lblGo = new GameObject("SpeedLabel", typeof(RectTransform), typeof(LayoutElement));
            lblGo.transform.SetParent(speedRow.transform, false);
            lblGo.GetComponent<LayoutElement>().flexibleWidth = 1f;
            Text sLbl = lblGo.AddComponent<Text>();
            sLbl.font = _font;
            sLbl.fontSize = 14;
            sLbl.fontStyle = FontStyle.Bold;
            sLbl.color = new Color(0.99f, 0.93f, 0.76f, 1f);
            sLbl.alignment = TextAnchor.MiddleLeft;
            sLbl.text = "Simulasi [P / F1-F3]:";

            string[] speedLabels = { "II Jeda", "1x", "2x", "4x" };
            float[] widths = { 72f, 48f, 48f, 48f };
            for (int i = 0; i < 4; i++)
            {
                int captured = i;
                Button btn = CreateMiniPillButton(speedRow.transform, $"SpeedBtn_{i}", speedLabels[i], new Color(0.26f, 0.20f, 0.14f, 0.95f), widths[i], out Image bgImg, out _);
                _speedBtnImages[i] = bgImg;
                btn.onClick.AddListener(() => ApplySpeedMode(captured, silent: false));
            }

            // Row 2: Quick Landmark Camera Jump Compass (Termasuk Gua Kristal Tambang!)
            GameObject compassRow = CreateGlassPanel(_topRightHudRoot.transform, "LandmarkCompassBar");
            compassRow.AddComponent<LayoutElement>().minHeight = 38f;
            HorizontalLayoutGroup cHlg = compassRow.AddComponent<HorizontalLayoutGroup>();
            cHlg.padding = new RectOffset(8, 8, 5, 5);
            cHlg.spacing = 5f;
            cHlg.childAlignment = TextAnchor.MiddleCenter;
            cHlg.childControlWidth = true;
            cHlg.childControlHeight = true;
            cHlg.childForceExpandWidth = true;

            AddLandmarkJumpButton(compassRow.transform, "Kota", new Vector3(24f, 0f, 24f));
            AddLandmarkJumpButton(compassRow.transform, "Reruntuhan", new Vector3(16f, 0f, -20f));
            AddLandmarkJumpButton(compassRow.transform, "Gua", new Vector3(-36f, 0f, 72f));
            AddLandmarkJumpButton(compassRow.transform, "Air Terjun", new Vector3(-78f, 0f, 150f));
            AddLandmarkJumpButton(compassRow.transform, "Teluk Zamrud", new Vector3(114f, 0f, -34f));
            AddLandmarkJumpButton(compassRow.transform, "Pilar Laut", new Vector3(198f, 0f, -118f));
            AddLandmarkJumpButton(compassRow.transform, "Danau Utara", new Vector3(148f, 0f, 236f));
            AddLandmarkJumpButton(compassRow.transform, "Mesa Emas", new Vector3(236f, 0f, 136f));
        }

        private void AddLandmarkJumpButton(Transform parent, string title, Vector3 worldPos)
        {
            Button btn = CreateMiniPillButton(parent, $"Jump_{title}", title, new Color(0.22f, 0.46f, 0.72f, 0.96f), 0f, out _, out _);
            btn.onClick.AddListener(() =>
            {
                if (_camController == null) _camController = FindAnyObjectByType<IsometricCameraController>();
                _camController?.FocusOnWorldPoint(worldPos, instant: false);
                UIManager.Instance?.ShowToast($"Kamera menuju {title}...", 1.4f);
            });
        }

        private void BuildLeftQuestTrackerCard()
        {
            _questRoot = CreateGlassPanel(transform, "KingdomQuestTracker");
            RectTransform rt = _questRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(16f, -68f);
            rt.sizeDelta = new Vector2(348f, 0f);

            VerticalLayoutGroup vlg = _questRoot.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 10, 12);
            vlg.spacing = 7f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = _questRoot.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Header bar + Collapse button
            GameObject header = CreatePanel(_questRoot.transform, "Header", new Color(0.80f, 0.42f, 0.16f, 0.98f));
            header.AddComponent<LayoutElement>().minHeight = 34f;
            HorizontalLayoutGroup hHlg = header.AddComponent<HorizontalLayoutGroup>();
            hHlg.padding = new RectOffset(10, 6, 4, 4);
            hHlg.spacing = 6f;
            hHlg.childControlWidth = true;
            hHlg.childControlHeight = true;
            hHlg.childForceExpandWidth = false;

            GameObject hTxtGo = new GameObject("HeaderText", typeof(RectTransform), typeof(LayoutElement));
            hTxtGo.transform.SetParent(header.transform, false);
            hTxtGo.GetComponent<LayoutElement>().flexibleWidth = 1f;
            _questHeaderText = hTxtGo.AddComponent<Text>();
            _questHeaderText.font = _font;
            _questHeaderText.fontSize = 15;
            _questHeaderText.fontStyle = FontStyle.Bold;
            _questHeaderText.color = new Color(1f, 0.98f, 0.90f, 1f);
            _questHeaderText.alignment = TextAnchor.MiddleLeft;
            _questHeaderText.text = "★ Misi Kerajaan (1/6)";

            Button collapseBtn = CreateMiniPillButton(header.transform, "CollapseBtn", "–", new Color(0.32f, 0.18f, 0.08f, 0.95f), 30f, out _, out _questCollapseBtnText);
            collapseBtn.onClick.AddListener(() =>
            {
                _questCollapsed = !_questCollapsed;
                if (_questBody != null) _questBody.SetActive(!_questCollapsed);
                if (_questCollapseBtnText != null) _questCollapseBtnText.text = _questCollapsed ? "+" : "–";
            });

            // Quest Body
            _questBody = new GameObject("QuestBody", typeof(RectTransform), typeof(VerticalLayoutGroup));
            _questBody.transform.SetParent(_questRoot.transform, false);
            VerticalLayoutGroup bVlg = _questBody.GetComponent<VerticalLayoutGroup>();
            bVlg.spacing = 6f;
            bVlg.childControlWidth = true;
            bVlg.childControlHeight = true;
            bVlg.childForceExpandWidth = true;
            bVlg.childForceExpandHeight = false;

            _questTitleText = CreateBodyText(_questBody.transform, "Title", 16, FontStyle.Bold, new Color(1f, 0.93f, 0.58f, 1f), 22f);
            _questDescText = CreateBodyText(_questBody.transform, "Desc", 14, FontStyle.Normal, new Color(0.98f, 0.96f, 0.90f, 1f), 34f);

            // Progress Bar
            GameObject barBg = CreatePanel(_questBody.transform, "ProgressTrack", new Color(0.08f, 0.05f, 0.03f, 0.94f));
            barBg.AddComponent<LayoutElement>().minHeight = 22f;
            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(barBg.transform, false);
            RectTransform fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = new Vector2(2f, 2f);
            fRt.offsetMax = new Vector2(-2f, -2f);
            _questProgressFill = fillGo.GetComponent<Image>();
            _questProgressFill.sprite = ProceduralUISpriteFactory.GetWhiteSprite();
            _questProgressFill.type = Image.Type.Filled;
            _questProgressFill.fillMethod = Image.FillMethod.Horizontal;
            _questProgressFill.color = new Color(0.32f, 0.84f, 0.34f, 1f);

            GameObject pTxtGo = new GameObject("ProgressLabel", typeof(RectTransform));
            pTxtGo.transform.SetParent(barBg.transform, false);
            RectTransform pTxtRt = pTxtGo.GetComponent<RectTransform>();
            pTxtRt.anchorMin = Vector2.zero;
            pTxtRt.anchorMax = Vector2.one;
            pTxtRt.offsetMin = Vector2.zero;
            pTxtRt.offsetMax = Vector2.zero;
            _questProgressText = pTxtGo.AddComponent<Text>();
            _questProgressText.font = _font;
            _questProgressText.fontSize = 13;
            _questProgressText.fontStyle = FontStyle.Bold;
            _questProgressText.alignment = TextAnchor.MiddleCenter;
            _questProgressText.color = Color.white;

            // Claim / Reward Button
            _questClaimBtn = CreateMiniPillButton(_questBody.transform, "ClaimRewardBtn", "Hadiah: +90 Koin", new Color(0.28f, 0.72f, 0.24f, 1f), 0f, out _questClaimBtnImg, out _questClaimBtnText);
            _questClaimBtn.gameObject.GetComponent<LayoutElement>().minHeight = 36f;
            _questClaimBtn.onClick.AddListener(ClaimCurrentQuest);
        }

        private void RefreshQuestCardUI()
        {
            if (_questTitleText == null)
            {
                return;
            }

            if (_activeQuestIndex < _quests.Length)
            {
                QuestStepDef q = _quests[_activeQuestIndex];
                int curr = Mathf.Clamp(q.progressGetter(this), 0, q.targetValue);
                bool done = curr >= q.targetValue;

                _questHeaderText.text = $"★ Misi Kerajaan ({_activeQuestIndex + 1}/{_quests.Length})";
                _questTitleText.text = q.title;
                _questDescText.text = q.description;
                _questProgressFill.fillAmount = q.targetValue > 0 ? curr / (float)q.targetValue : 1f;
                _questProgressText.text = $"{curr} / {q.targetValue}";

                string gemPart = q.rewardGems > 0 ? $" +{q.rewardGems} Gems" : string.Empty;
                _questClaimBtn.interactable = done;
                _questClaimBtnImg.color = done ? new Color(0.24f, 0.76f, 0.24f, 1f) : new Color(0.36f, 0.32f, 0.28f, 0.92f);
                _questClaimBtnText.text = done
                    ? $"★ KLAIM HADIAH (+{q.rewardCoins} Koin, +{q.rewardXp} XP{gemPart})"
                    : $"Hadiah: +{q.rewardCoins} Koin, +{q.rewardXp} XP{gemPart}";
            }
            else
            {
                int target = 6 + _bonusLoopsCompleted * 4;
                int curr = Mathf.Clamp(_harvestCount, 0, target);
                bool done = curr >= target;

                _questHeaderText.text = _wardenTitleUnlocked
                    ? "★ Warden of Aethervale | Kontrak Aktif"
                    : "★ Kontrak Kerajaan Aktif";
                _questTitleText.text = $"Panen Raya #{_bonusLoopsCompleted + 1}";
                _questDescText.text = $"Panen {target} petak tanaman untuk bonus kas kerajaan.";
                _questProgressFill.fillAmount = curr / (float)target;
                _questProgressText.text = $"{curr} / {target}";

                _questClaimBtn.interactable = done;
                _questClaimBtnImg.color = done ? new Color(0.24f, 0.76f, 0.24f, 1f) : new Color(0.36f, 0.32f, 0.28f, 0.92f);
                _questClaimBtnText.text = done
                    ? "★ KLAIM BONUS (+200 Koin, +90 XP, +2 Gems)"
                    : "Hadiah: +200 Koin, +90 XP, +2 Gems";
            }
        }

        private void BuildBottomLeftQuickSeedStrip()
        {
            _seedBarRoot = CreateGlassPanel(transform, "QuickSeedAndHarvestStrip");
            RectTransform rt = _seedBarRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(16f, 84f);
            rt.sizeDelta = new Vector2(960f, 48f);

            HorizontalLayoutGroup hlg = _seedBarRoot.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(10, 10, 6, 6);
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            GameObject seedsGo = new GameObject("SeedPills", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            seedsGo.transform.SetParent(_seedBarRoot.transform, false);
            seedsGo.GetComponent<LayoutElement>().flexibleWidth = 1f;
            HorizontalLayoutGroup sHlg = seedsGo.GetComponent<HorizontalLayoutGroup>();
            sHlg.spacing = 5f;
            sHlg.childControlWidth = true;
            sHlg.childControlHeight = true;
            sHlg.childForceExpandWidth = true;
            _seedButtonsHolder = seedsGo.transform;

            // Tombol Tanam Otomatis Semua Petak Kosong (1-Klik!)
            Button plantAllBtn = CreateMiniPillButton(
                _seedBarRoot.transform,
                "PlantAllBtn",
                "Tanam Semua",
                new Color(0.20f, 0.58f, 0.88f, 0.96f),
                118f,
                out _,
                out _);
            plantAllBtn.onClick.AddListener(PlantAllEmptyPlots);

            // Tombol Panen Semua Otomatis (1-Klik!)
            _harvestAllBtn = CreateMiniPillButton(
                _seedBarRoot.transform,
                "HarvestAllBtn",
                "★ Panen Semua (0)",
                new Color(0.34f, 0.32f, 0.28f, 0.92f),
                148f,
                out _harvestAllBtnImg,
                out _harvestAllBtnText);
            _harvestAllBtn.onClick.AddListener(HarvestAllReadyCrops);

            // Tombol + Petak Sawah Cepat
            Button addPlotBtn = CreateMiniPillButton(
                _seedBarRoot.transform,
                "QuickAddPlotBtn",
                "+ Petak Sawah",
                new Color(0.24f, 0.68f, 0.24f, 0.96f),
                118f,
                out _,
                out _);
            addPlotBtn.onClick.AddListener(() =>
            {
                if (_gridManager == null) _gridManager = FindAnyObjectByType<GridManager>();
                if (_gridManager != null)
                {
                    PlaceableObject prefab = _gridManager.FindPrefabByObjectId("crop_plot");
                    if (prefab != null)
                    {
                        _gridManager.StartPlacement(prefab);
                    }
                }
            });
        }

        public void PlantAllEmptyPlots()
        {
            string seedId = CropPlot.SelectedCropId;
            IReadOnlyList<CropPlot> plots = CropPlot.AllPlots;
            int planted = 0;
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i] != null && plots[i].State == CropPlotState.Empty)
                {
                    if (plots[i].TryPlant(seedId))
                    {
                        planted++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            if (planted > 0)
            {
                CropDefinition def = EconomyDatabase.Instance.GetCrop(seedId);
                UIManager.Instance?.ShowToast($"Menanam {planted} petak kosong dengan {def?.name ?? seedId}!");
                UIManager.Instance?.RefreshTopHud();
            }
            else
            {
                UIManager.Instance?.ShowToast("Tidak ada petak kosong atau koin bibit tidak cukup.", 2.0f);
            }
        }

        private void RebuildSeedStripIfNeeded(bool force)
        {
            if (_seedButtonsHolder == null || !EconomyDatabase.Instance.IsLoaded || EconomyDatabase.Instance.Root.crops == null)
            {
                return;
            }

            int civLv = CivilizationManager.Instance != null ? CivilizationManager.Instance.CitadelLevel : 1;
            string activeSeed = CropPlot.SelectedCropId;
            if (!force && civLv == _lastBuiltSeedCitadelLv && activeSeed == _lastHighlightedSeedId)
            {
                return;
            }

            _lastBuiltSeedCitadelLv = civLv;
            _lastHighlightedSeedId = activeSeed;

            for (int i = _seedButtonsHolder.childCount - 1; i >= 0; i--)
            {
                Destroy(_seedButtonsHolder.GetChild(i).gameObject);
            }

            CropDefinition[] crops = EconomyDatabase.Instance.Root.crops;
            for (int i = 0; i < crops.Length; i++)
            {
                CropDefinition c = crops[i];
                bool unlocked = civLv >= c.unlockCitadelLevel;
                bool selected = c.id == activeSeed;

                Color bg = !unlocked
                    ? new Color(0.28f, 0.25f, 0.22f, 0.78f)
                    : (selected ? new Color(0.22f, 0.72f, 0.26f, 1f) : new Color(0.32f, 0.23f, 0.14f, 0.94f));

                string label = unlocked ? $"{c.name} {c.seedCostCoins}G" : $"Lv.{c.unlockCitadelLevel}";
                string capturedId = c.id;
                string capturedName = c.name;

                Button btn = CreateMiniPillButton(_seedButtonsHolder, $"Seed_{c.id}", label, bg, 0f, out _, out _);
                btn.interactable = unlocked;
                btn.onClick.AddListener(() =>
                {
                    CropPlot.SelectCrop(capturedId);
                    UIManager.Instance?.ShowToast($"Bibit aktif: {capturedName} — Klik/Geser petak tanah kosong untuk menanam!", 2.2f);
                });
            }
        }

        private void RefreshHarvestAllButton()
        {
            if (_harvestAllBtn == null)
            {
                return;
            }

            int readyCount = 0;
            IReadOnlyList<CropPlot> plots = CropPlot.AllPlots;
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i] != null && plots[i].State == CropPlotState.ReadyToHarvest)
                {
                    readyCount++;
                }
            }

            bool hasReady = readyCount > 0;
            _harvestAllBtn.interactable = hasReady;
            _harvestAllBtnImg.color = hasReady
                ? new Color(0.92f, 0.58f, 0.10f, 1f)
                : new Color(0.34f, 0.30f, 0.26f, 0.85f);
            _harvestAllBtnText.text = hasReady ? $"★ Panen Semua ({readyCount})" : "Panen Semua (0)";
        }

        public void HarvestAllReadyCrops()
        {
            IReadOnlyList<CropPlot> plots = CropPlot.AllPlots;
            int harvested = 0;
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i] != null && plots[i].State == CropPlotState.ReadyToHarvest)
                {
                    if (plots[i].TryHarvest())
                    {
                        harvested++;
                    }
                    else
                    {
                        break; // Silo penuh
                    }
                }
            }

            if (harvested > 0)
            {
                UIManager.Instance?.ShowToast($"Berhasil memanen {harvested} petak ladang sekaligus ke Silo!");
                UIManager.Instance?.RefreshTopHud();
            }

            RefreshHarvestAllButton();
        }

        #endregion

        #region UI Element Helpers & Save Integration

        private static GameObject CreateGlassPanel(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = ProceduralUISpriteFactory.GetDarkGlassHudSprite();
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            return go;
        }

        private static GameObject CreatePanel(Transform parent, string name, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = ProceduralUISpriteFactory.GetRoundedRectSprite();
            img.type = Image.Type.Sliced;
            img.color = color;
            return go;
        }

        private Text CreateBodyText(Transform parent, string name, int size, FontStyle style, Color color, float minH)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().minHeight = minH;
            Text t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.lineSpacing = 1.12f;
            t.alignment = TextAnchor.MiddleLeft;
            return t;
        }

        private Button CreateMiniPillButton(Transform parent, string name, string text, Color bgColor, float fixedWidth, out Image bgOut, out Text txtOut)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(UIButtonJuice));
            go.transform.SetParent(parent, false);

            bgOut = go.GetComponent<Image>();
            bgOut.sprite = ProceduralUISpriteFactory.GetPlayStoreButtonSprite();
            bgOut.type = Image.Type.Sliced;
            bgOut.color = bgColor;

            LayoutElement le = go.GetComponent<LayoutElement>();
            if (fixedWidth > 0f)
            {
                le.minWidth = fixedWidth;
                le.preferredWidth = fixedWidth;
                le.flexibleWidth = 0f;
            }
            else
            {
                le.flexibleWidth = 1f;
            }

            GameObject tGo = new GameObject("Text", typeof(RectTransform));
            tGo.transform.SetParent(go.transform, false);
            RectTransform tRt = tGo.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(6f, 3f);
            tRt.offsetMax = new Vector2(-6f, -2f);

            txtOut = tGo.AddComponent<Text>();
            txtOut.font = _font;
            txtOut.fontSize = 13;
            txtOut.fontStyle = FontStyle.Bold;
            txtOut.color = Color.white;
            txtOut.alignment = TextAnchor.MiddleCenter;
            txtOut.horizontalOverflow = HorizontalWrapMode.Overflow;
            txtOut.verticalOverflow = VerticalWrapMode.Overflow;
            txtOut.text = text;
            txtOut.raycastTarget = false;

            Shadow sh = tGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0.08f, 0.04f, 0.01f, 0.85f);
            sh.effectDistance = new Vector2(1f, -1f);

            return go.GetComponent<Button>();
        }

        public string ExportModuleJson()
        {
            QuestSaveData data = new QuestSaveData
            {
                activeQuestIndex = _activeQuestIndex,
                harvestCount = _harvestCount,
                buildCount = _buildCount,
                craftedCollectedCount = _craftedCollectedCount,
                tradeCount = _tradeCount,
                bonusLoopsCompleted = _bonusLoopsCompleted,
                oresMinedCount = _oresMinedCount,
                weaponsForgedCount = _weaponsForgedCount,
                armorsForgedCount = _armorsForgedCount,
                royalBreadCraftedCount = _royalBreadCraftedCount,
                vitalityElixirCraftedCount = _vitalityElixirCraftedCount,
                sanctuaryDropsCraftedCount = _sanctuaryDropsCraftedCount,
                runicKeyForgedCount = _runicKeyForgedCount,
                spicedBreadUnlocked = _spicedBreadUnlocked,
                furnaceUpgradeUnlocked = _furnaceUpgradeUnlocked,
                workerSpeedBuffUnlocked = _workerSpeedBuffUnlocked,
                beastFeedUnlocked = _beastFeedUnlocked,
                sanctuaryPassiveDropsUnlocked = _sanctuaryPassiveDropsUnlocked,
                wardenTitleUnlocked = _wardenTitleUnlocked
            };
            return JsonUtility.ToJson(data);
        }

        public void ImportModuleJson(string json, double offlineElapsedSeconds)
        {
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            QuestSaveData data = JsonUtility.FromJson<QuestSaveData>(json);
            if (data == null)
            {
                return;
            }

            _activeQuestIndex = Mathf.Max(0, data.activeQuestIndex);
            _harvestCount = Mathf.Max(0, data.harvestCount);
            _buildCount = Mathf.Max(0, data.buildCount);
            _craftedCollectedCount = Mathf.Max(0, data.craftedCollectedCount);
            _tradeCount = Mathf.Max(0, data.tradeCount);
            _bonusLoopsCompleted = Mathf.Max(0, data.bonusLoopsCompleted);
            _oresMinedCount = Mathf.Max(0, data.oresMinedCount);
            _weaponsForgedCount = Mathf.Max(0, data.weaponsForgedCount);
            _armorsForgedCount = Mathf.Max(0, data.armorsForgedCount);
            _royalBreadCraftedCount = Mathf.Max(0, data.royalBreadCraftedCount);
            _vitalityElixirCraftedCount = Mathf.Max(0, data.vitalityElixirCraftedCount);
            _sanctuaryDropsCraftedCount = Mathf.Max(0, data.sanctuaryDropsCraftedCount);
            _runicKeyForgedCount = Mathf.Max(0, data.runicKeyForgedCount);
            _spicedBreadUnlocked = data.spicedBreadUnlocked;
            _furnaceUpgradeUnlocked = data.furnaceUpgradeUnlocked;
            _workerSpeedBuffUnlocked = data.workerSpeedBuffUnlocked;
            _beastFeedUnlocked = data.beastFeedUnlocked;
            _sanctuaryPassiveDropsUnlocked = data.sanctuaryPassiveDropsUnlocked;
            _wardenTitleUnlocked = data.wardenTitleUnlocked;
            RefreshQuestCardUI();
        }

        #endregion
    }
}
