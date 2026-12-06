using System;
using System.Collections.Generic;
using System.Text;
using Aethervale.Army;
using Aethervale.Civilization;
using Aethervale.Core;
using Aethervale.Farming;
using Aethervale.Grid;
using Aethervale.Politics;
using Aethervale.Production;
using Aethervale.Trading;
using Aethervale.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aethervale.UI
{
    public enum ActivePopupType
    {
        None = 0,
        CropPlot = 1,
        Production = 2,
        Barracks = 3,
        TradingPortal = 4,
        Civilization = 5,
        BuildMenu = 6,
        StorageWarehouse = 7,
        MiningSmithing = 8
    }

    /// <summary>
    /// Controller utama Canvas UI Mobile bergaya Play Store (Supercell / Hay Day / Township):
    /// - HUD Atas: Crest Level Citadel + XP Bar, Populasi, Koin, Gems, Silo & Barn Fill Bars, Army Power, & Tombol Audio.
    /// - Dock Bawah: Tombol 3D berikon lengkap dengan Red/Gold Notification Dots otomatis (!).
    /// - Modal Jendela Kayu & Perkamen: Backdrop dimmer, animasi pop-in pegas, kartu resep/unit krem, dan tombol 3D responsif.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("Top HUD Text References")]
        [SerializeField] private Text coinsText;
        [SerializeField] private Text gemsText;
        [SerializeField] private Text citadelText;
        [SerializeField] private Text populationText;
        [SerializeField] private Text siloText;
        [SerializeField] private Text barnText;
        [SerializeField] private Text armyPowerText;

        [Header("Top HUD Fill Bars & Controls (Play Store Style)")]
        [SerializeField] private Image xpFillImage;
        [SerializeField] private Image siloFillImage;
        [SerializeField] private Image barnFillImage;
        [SerializeField] private Button citadelCrestButton;
        [SerializeField] private Button soundToggleButton;
        [SerializeField] private Text soundToggleText;

        [Header("Toast & Placement Bar")]
        [SerializeField] private GameObject toastBanner;
        [SerializeField] private Text toastText;
        [SerializeField] private GameObject placementControlBar;
        [SerializeField] private Text placementHintText;

        [Header("Shared Popup Container")]
        [SerializeField] private GameObject popupBackdrop;
        [SerializeField] private Button popupBackdropButton;
        [SerializeField] private GameObject popupRootPanel;
        [SerializeField] private Text popupTitleText;
        [SerializeField] private Text popupLiveStatusText;
        [SerializeField] private Transform popupContentContainer;
        [SerializeField] private Button popupCloseButton;

        [Header("Bottom Navigation Buttons & Notification Badges")]
        [SerializeField] private Button farmNavButton;
        [SerializeField] private Button buildNavButton;
        [SerializeField] private Button forgeNavButton;
        [SerializeField] private Button civNavButton;
        [SerializeField] private Button armyNavButton;
        [SerializeField] private Button tradingNavButton;
        [SerializeField] private Button saveNavButton;

        [SerializeField] private GameObject farmAlertBadge;
        [SerializeField] private GameObject civAlertBadge;
        [SerializeField] private GameObject armyAlertBadge;
        [SerializeField] private GameObject tradingAlertBadge;

        [Header("Placement Action Buttons")]
        [SerializeField] private Button rotatePlacementButton;
        [SerializeField] private Button confirmPlacementButton;
        [SerializeField] private Button cancelPlacementButton;

        [Header("Styling")]
        [SerializeField] private Font uiFont;

        // Play Store Cozy Palette
        private static readonly Color BtnGreen = new Color(0.28f, 0.74f, 0.24f, 1f);
        private static readonly Color BtnAmber = new Color(0.95f, 0.60f, 0.14f, 1f);
        private static readonly Color BtnBlue = new Color(0.20f, 0.58f, 0.90f, 1f);
        private static readonly Color BtnCrimson = new Color(0.86f, 0.28f, 0.25f, 1f);
        private static readonly Color BtnSlate = new Color(0.46f, 0.50f, 0.56f, 1f);
        private static readonly Color InkDark = new Color(0.23f, 0.15f, 0.09f, 1f);
        private static readonly Color HeaderInk = new Color(0.46f, 0.24f, 0.08f, 1f);

        private ActivePopupType _activePopup = ActivePopupType.None;
        private CropPlot _inspectedPlot;
        private ProductionBuilding _inspectedProduction;
        private string _selectedTradeWorldId = "world_pyrelia";
        private int _buildCategoryFilter; // 0=Semua, 1=Pertanian & Kincir, 2=Tambang & Tempa, 3=Pengolahan, 4=Kota & Kastil, 5=Benteng & Era 0
        private int _storageTabFilter;    // 0=Semua, 1=Silo, 2=Barn
        private int _smithingTabFilter;   // 0=Senjata (5), 1=Armor (5), 2=Bangunan Tambang & Tempa (4)
        private int _tradingSubTab;       // 0=Bursa Bebas (Supply-Demand), 1=Kas & Pajak, 2=Portal & Airship
        private int _civSubTab;           // 0=Citadel & Lahan, 1=Diplomasi Dunia [K], 2=Dewan, Edict & Event

        private readonly Dictionary<string, int> _stagedCargo = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _stagedEscort = new Dictionary<string, int>();

        private class LiveProgressTracker
        {
            public Image fillImage;
            public Text rightStatusText;
            public Func<float> progressGetter;
            public Func<string> statusGetter;
        }

        private readonly List<LiveProgressTracker> _liveProgressTrackers = new List<LiveProgressTracker>();

        private GridManager _gridManager;
        private RectTransform _popupWindowRect;
        private float _popupOpenAnimTimer;
        private float _toastTimer;
        private float _liveRefreshTimer;
        private bool _needsPopupRebuild;
        private bool _eventsSubscribed;

        public ActivePopupType ActivePopup => _activePopup;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (uiFont == null)
            {
                uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            // Pastikan Canvas memakai resolusi Pixel-Perfect 1920x1080 agar teks LegacyRuntime.ttf tajam 1:1 tanpa blur!
            EnsureCrisp1080pCanvas();

            if (MiningAndSmithingManager.Instance == null && FindAnyObjectByType<MiningAndSmithingManager>() == null)
            {
                GameObject sysGo = GameObject.Find("GameSystems") ?? gameObject;
                sysGo.AddComponent<MiningAndSmithingManager>();
            }

            if (popupRootPanel != null)
            {
                _popupWindowRect = popupRootPanel.GetComponent<RectTransform>();
            }

            if (GetComponent<KingdomQuestAndHudWidget>() == null)
            {
                gameObject.AddComponent<KingdomQuestAndHudWidget>();
            }
        }

        private void EnsureCrisp1080pCanvas()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas != null)
            {
                canvas.pixelPerfect = true;
            }

            CanvasScaler scaler = GetComponent<CanvasScaler>();
            if (scaler != null && scaler.referenceResolution.x > 2500f)
            {
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;

                RectTransform[] rects = GetComponentsInChildren<RectTransform>(true);
                for (int i = 0; i < rects.Length; i++)
                {
                    if (rects[i] == transform) continue;
                    rects[i].anchoredPosition *= 0.5f;
                    rects[i].sizeDelta *= 0.5f;
                }

                Text[] texts = GetComponentsInChildren<Text>(true);
                for (int i = 0; i < texts.Length; i++)
                {
                    texts[i].fontSize = Mathf.Max(13, Mathf.RoundToInt(texts[i].fontSize * 0.52f));
                    Shadow sh = texts[i].GetComponent<Shadow>();
                    if (sh != null)
                    {
                        sh.effectDistance = new Vector2(1f, -1f);
                    }
                }

                LayoutGroup[] groups = GetComponentsInChildren<LayoutGroup>(true);
                for (int i = 0; i < groups.Length; i++)
                {
                    groups[i].padding = new RectOffset(
                        Mathf.Max(2, groups[i].padding.left / 2),
                        Mathf.Max(2, groups[i].padding.right / 2),
                        Mathf.Max(2, groups[i].padding.top / 2),
                        Mathf.Max(2, groups[i].padding.bottom / 2));
                    if (groups[i] is HorizontalOrVerticalLayoutGroup hv)
                    {
                        hv.spacing *= 0.5f;
                    }
                }

                LayoutElement[] elems = GetComponentsInChildren<LayoutElement>(true);
                for (int i = 0; i < elems.Length; i++)
                {
                    if (elems[i].minWidth > 0f) elems[i].minWidth *= 0.5f;
                    if (elems[i].preferredWidth > 0f) elems[i].preferredWidth *= 0.5f;
                    if (elems[i].minHeight > 0f) elems[i].minHeight *= 0.5f;
                    if (elems[i].preferredHeight > 0f) elems[i].preferredHeight *= 0.5f;
                }
            }

            if (_popupWindowRect == null && popupRootPanel != null)
            {
                _popupWindowRect = popupRootPanel.GetComponent<RectTransform>();
            }
            if (_popupWindowRect != null && _popupWindowRect.sizeDelta.x > 1800f)
            {
                _popupWindowRect.sizeDelta = new Vector2(1380f, 860f);
            }

            // Pastikan tombol Dock "Tempa [G]" tersedia di BottomNavBar bila scene lama belum di-rebuild
            if (forgeNavButton == null && buildNavButton != null && buildNavButton.transform.parent != null)
            {
                Transform dock = buildNavButton.transform.parent;
                Transform existingForge = dock.Find("ForgeNavBtn");
                if (existingForge != null)
                {
                    forgeNavButton = existingForge.GetComponent<Button>();
                }
                else
                {
                    GameObject clone = Instantiate(buildNavButton.gameObject, dock);
                    clone.name = "ForgeNavBtn";
                    clone.transform.SetSiblingIndex(buildNavButton.transform.GetSiblingIndex() + 1);
                    Image bg = clone.GetComponent<Image>();
                    if (bg != null) bg.color = new Color(0.84f, 0.40f, 0.14f, 1f);
                    Transform ic = clone.transform.Find("Icon");
                    if (ic != null && ic.GetComponent<Image>() != null)
                    {
                        ic.GetComponent<Image>().sprite = ProceduralUISpriteFactory.GetIconSprite(UiIconType.Anvil);
                    }
                    Transform lbl = clone.transform.Find("Label");
                    if (lbl != null && lbl.GetComponent<Text>() != null)
                    {
                        lbl.GetComponent<Text>().text = "Tempa [G]";
                    }
                    forgeNavButton = clone.GetComponent<Button>();
                }
            }
        }

        private void OnEnable()
        {
            BindButtons();
        }

        private void Start()
        {
            SubscribeGameplayEvents();
            _gridManager = FindAnyObjectByType<GridManager>();
            if (_gridManager != null)
            {
                _gridManager.OnPlacementModeChanged += HandlePlacementModeChanged;
            }

            ClosePopup();
            if (placementControlBar != null)
            {
                placementControlBar.SetActive(false);
            }

            if (toastBanner != null)
            {
                toastBanner.SetActive(false);
            }

            RefreshSoundButtonVisual();
            RefreshTopHud();
            RefreshNotificationBadges();
        }

        private void OnDisable()
        {
            UnsubscribeGameplayEvents();
            if (_gridManager != null)
            {
                _gridManager.OnPlacementModeChanged -= HandlePlacementModeChanged;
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
            float dt = Time.unscaledDeltaTime;

            HandlePcKeyboardShortcuts();

            if (_toastTimer > 0f)
            {
                _toastTimer -= dt;
                if (_toastTimer <= 0f && toastBanner != null)
                {
                    toastBanner.SetActive(false);
                }
            }

            // Snappy Play Store modal pop-in spring animation
            if (_popupOpenAnimTimer > 0f && _popupWindowRect != null)
            {
                _popupOpenAnimTimer = Mathf.Max(0f, _popupOpenAnimTimer - dt);
                float t = 1f - (_popupOpenAnimTimer / 0.20f);
                float scale = t < 0.7f
                    ? Mathf.Lerp(0.84f, 1.035f, t / 0.7f)
                    : Mathf.Lerp(1.035f, 1.0f, (t - 0.7f) / 0.3f);
                _popupWindowRect.localScale = Vector3.one * scale;
            }

            if (_needsPopupRebuild)
            {
                _needsPopupRebuild = false;
                RebuildActivePopupContent();
            }

            // Update animasi halus seluruh progress bar visual di dalam jendela 2K Dashboard setiap frame!
            if (_activePopup != ActivePopupType.None && _liveProgressTrackers.Count > 0)
            {
                for (int i = 0; i < _liveProgressTrackers.Count; i++)
                {
                    LiveProgressTracker tr = _liveProgressTrackers[i];
                    if (tr.fillImage != null && tr.progressGetter != null)
                    {
                        tr.fillImage.fillAmount = Mathf.Clamp01(tr.progressGetter());
                    }
                    if (tr.rightStatusText != null && tr.statusGetter != null)
                    {
                        tr.rightStatusText.text = tr.statusGetter();
                    }
                }
            }

            _liveRefreshTimer += dt;
            if (_liveRefreshTimer >= 0.25f)
            {
                _liveRefreshTimer = 0f;
                RefreshTopHud();
                RefreshNotificationBadges();
                if (_activePopup != ActivePopupType.None)
                {
                    RefreshPopupLiveStatusText();
                }
            }
        }

        private void HandlePcKeyboardShortcuts()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            // Esc menutup jendela popup bila ada yang sedang terbuka
            if (kb.escapeKey.wasPressedThisFrame && _activePopup != ActivePopupType.None)
            {
                ClosePopup();
                return;
            }

            // F5 Quick Save kapan saja di PC/Laptop
            if (kb.f5Key.wasPressedThisFrame)
            {
                if (SaveSystem.Instance != null)
                {
                    SaveSystem.Instance.SaveGame();
                    ProceduralSfxManager.Play(SfxType.Collect);
                    ShowToast("Quick Save berhasil disimpan! (F5)");
                }

                return;
            }

            // Pintasan panel strategi PC
            if (kb.bKey.wasPressedThisFrame)
            {
                if (_activePopup == ActivePopupType.BuildMenu) ClosePopup();
                else OpenBuildMenuPopup();
            }
            else if (kb.fKey.wasPressedThisFrame)
            {
                if (_activePopup == ActivePopupType.CropPlot) ClosePopup();
                else OpenCropPlotPopup(null);
            }
            else if (kb.cKey.wasPressedThisFrame)
            {
                if (_activePopup == ActivePopupType.Civilization) ClosePopup();
                else OpenCivilizationPopup();
            }
            else if (kb.mKey.wasPressedThisFrame)
            {
                if (_activePopup == ActivePopupType.Barracks) ClosePopup();
                else OpenBarracksPopup();
            }
            else if (kb.tKey.wasPressedThisFrame)
            {
                if (_activePopup == ActivePopupType.TradingPortal) ClosePopup();
                else OpenTradingPortalPopup();
            }
            else if (kb.gKey.wasPressedThisFrame)
            {
                if (_activePopup == ActivePopupType.MiningSmithing) ClosePopup();
                else OpenMiningSmithingPopup();
            }
            else if (kb.iKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)
            {
                if (_activePopup == ActivePopupType.StorageWarehouse) ClosePopup();
                else OpenStorageWarehousePopup();
            }
            else if (kb.kKey.wasPressedThisFrame)
            {
                if (_activePopup == ActivePopupType.Civilization && _civSubTab == 1) ClosePopup();
                else
                {
                    _civSubTab = 1;
                    OpenCivilizationPopup();
                }
            }
        }

        #region Setup & Events

        private void BindButtons()
        {
            BindNavButton(popupCloseButton, ClosePopup);
            BindNavButton(popupBackdropButton, ClosePopup);
            BindNavButton(citadelCrestButton, OpenCivilizationPopup);

            BindNavButton(soundToggleButton, () =>
            {
                if (ProceduralSfxManager.Instance != null)
                {
                    ProceduralSfxManager.Instance.IsMuted = !ProceduralSfxManager.Instance.IsMuted;
                    RefreshSoundButtonVisual();
                    ShowToast(ProceduralSfxManager.Instance.IsMuted ? "Suara dimatikan (Mute)" : "Suara diaktifkan");
                }
            });

            BindNavButton(farmNavButton, () => OpenCropPlotPopup(null));
            BindNavButton(buildNavButton, OpenBuildMenuPopup);
            BindNavButton(forgeNavButton, OpenMiningSmithingPopup);
            BindNavButton(civNavButton, OpenCivilizationPopup);
            BindNavButton(armyNavButton, OpenBarracksPopup);
            BindNavButton(tradingNavButton, OpenTradingPortalPopup);
            BindNavButton(saveNavButton, () =>
            {
                if (SaveSystem.Instance != null)
                {
                    SaveSystem.Instance.SaveGame();
                    ProceduralSfxManager.Play(SfxType.Collect);
                    ShowToast("Progres kerajaan berhasil disimpan!");
                }
            });

            BindNavButton(rotatePlacementButton, () => _gridManager?.RotatePreview());
            BindNavButton(confirmPlacementButton, () => _gridManager?.ConfirmPlacement());
            BindNavButton(cancelPlacementButton, () => _gridManager?.CancelPlacement());

            // Buat seluruh kapsul resource di HUD Atas menjadi interaktif (klik -> buka panel terkait!)
            MakeHudPillClickable(siloText, OpenStorageWarehousePopup);
            MakeHudPillClickable(barnText, OpenStorageWarehousePopup);
            MakeHudPillClickable(populationText, OpenCivilizationPopup);
            MakeHudPillClickable(armyPowerText, OpenBarracksPopup);
            MakeHudPillClickable(coinsText, OpenTradingPortalPopup);
        }

        private static void MakeHudPillClickable(Text pillLabel, Action onClick)
        {
            if (pillLabel == null || pillLabel.transform.parent == null || onClick == null)
            {
                return;
            }

            GameObject pillGo = pillLabel.transform.parent.gameObject;
            Button btn = pillGo.GetComponent<Button>();
            if (btn == null)
            {
                btn = pillGo.AddComponent<Button>();
            }

            if (pillGo.GetComponent<UIButtonJuice>() == null)
            {
                pillGo.AddComponent<UIButtonJuice>();
            }

            BindNavButton(btn, onClick);
        }

        private static void BindNavButton(Button btn, Action onClick)
        {
            if (btn == null)
            {
                return;
            }

            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => onClick?.Invoke());
            if (btn.GetComponent<UIButtonJuice>() == null)
            {
                btn.gameObject.AddComponent<UIButtonJuice>();
            }
        }

        private void RefreshSoundButtonVisual()
        {
            if (soundToggleText == null)
            {
                return;
            }

            bool muted = ProceduralSfxManager.Instance != null && ProceduralSfxManager.Instance.IsMuted;
            soundToggleText.text = muted ? "SFX: OFF" : "SFX: ON";
        }

        private void SubscribeGameplayEvents()
        {
            if (_eventsSubscribed)
            {
                return;
            }

            _eventsSubscribed = true;
            CropPlot.OnAnyGrowingPlotTapped += HandleGrowingPlotTapped;
            CropPlot.OnAnyPlotHarvested += HandlePlotHarvested;
            ProductionBuilding.OnSelectedBuildingChanged += HandleProductionSelected;
            BarracksBuilding.OnBarracksClicked += HandleBarracksClicked;
            TradingCaravan.OnPortalClicked += HandlePortalClicked;

            if (InventoryManager.Instance != null)
            {
                InventoryManager.Instance.OnStorageFull += HandleStorageFull;
            }

            if (ExpeditionManager.Instance != null)
            {
                ExpeditionManager.Instance.OnExpeditionFinished += HandleExpeditionFinished;
            }

            if (TradingCaravan.Instance != null)
            {
                TradingCaravan.Instance.OnCaravanArrived += HandleCaravanArrived;
            }

            if (WorldMarketManager.Instance != null)
            {
                WorldMarketManager.Instance.OnMarketRotated += HandleMarketRotated;
            }
        }

        private void UnsubscribeGameplayEvents()
        {
            if (!_eventsSubscribed)
            {
                return;
            }

            _eventsSubscribed = false;
            CropPlot.OnAnyGrowingPlotTapped -= HandleGrowingPlotTapped;
            CropPlot.OnAnyPlotHarvested -= HandlePlotHarvested;
            ProductionBuilding.OnSelectedBuildingChanged -= HandleProductionSelected;
            BarracksBuilding.OnBarracksClicked -= HandleBarracksClicked;
            TradingCaravan.OnPortalClicked -= HandlePortalClicked;

            if (InventoryManager.Instance != null)
            {
                InventoryManager.Instance.OnStorageFull -= HandleStorageFull;
            }

            if (ExpeditionManager.Instance != null)
            {
                ExpeditionManager.Instance.OnExpeditionFinished -= HandleExpeditionFinished;
            }

            if (TradingCaravan.Instance != null)
            {
                TradingCaravan.Instance.OnCaravanArrived -= HandleCaravanArrived;
            }

            if (WorldMarketManager.Instance != null)
            {
                WorldMarketManager.Instance.OnMarketRotated -= HandleMarketRotated;
            }
        }

        private void HandleGrowingPlotTapped(CropPlot plot)
        {
            OpenCropPlotPopup(plot);
        }

        private void HandlePlotHarvested(CropPlot _, CropDefinition crop)
        {
            if (crop != null)
            {
                ShowToast($"Panen +{crop.harvestYield} {crop.name} (+{crop.xpReward} XP)");
            }

            if (_activePopup == ActivePopupType.CropPlot || _activePopup == ActivePopupType.Production)
            {
                _needsPopupRebuild = true;
            }
        }

        private void HandleProductionSelected(ProductionBuilding building)
        {
            if (building != null)
            {
                OpenProductionPopup(building);
            }
            else if (_activePopup == ActivePopupType.Production)
            {
                ClosePopup();
            }
        }

        private void HandleBarracksClicked(BarracksBuilding _)
        {
            OpenBarracksPopup();
        }

        private void HandlePortalClicked(TradingCaravan _)
        {
            OpenTradingPortalPopup();
        }

        private void HandleStorageFull(StorageType storage)
        {
            ShowToast($"{storage} penuh! Olah/ekspor barang atau upgrade kapasitas gudang.");
        }

        private void HandleExpeditionFinished(ActiveExpeditionRun run)
        {
            ProceduralSfxManager.Play(SfxType.Collect);
            ShowToast("Pasukan Ekspedisi telah kembali! Klaim hadiahnya di Barak.");
            if (_activePopup == ActivePopupType.Barracks)
            {
                _needsPopupRebuild = true;
            }
        }

        private void HandleCaravanArrived(ActiveCaravanRun run)
        {
            ProceduralSfxManager.Play(SfxType.Collect);
            string status = run.wasAmbushed ? "Airship tiba (sempat disergap!)" : "Airship dagang tiba dengan selamat!";
            ShowToast($"{status} Klaim hasil koin di Portal.");
            if (_activePopup == ActivePopupType.TradingPortal)
            {
                _needsPopupRebuild = true;
            }
        }

        private void HandleMarketRotated()
        {
            ShowToast("Tren harga pasar antar dunia telah diperbarui!");
            if (_activePopup == ActivePopupType.TradingPortal)
            {
                _needsPopupRebuild = true;
            }
        }

        private void HandlePlacementModeChanged(bool isPlacing)
        {
            if (placementControlBar != null)
            {
                placementControlBar.SetActive(isPlacing);
            }

            if (isPlacing && placementHintText != null && _gridManager != null && _gridManager.CurrentPreview != null)
            {
                placementHintText.text = $"Pasang: {_gridManager.CurrentPreview.DisplayName}  •  Klik Kiri: Taruh  •  Shift+Klik: Beruntun  •  R: Putar  •  Klik Kanan/Esc: Batal";
            }
        }

        #endregion

        #region Public Popup Controls, Top HUD & Notification Badges

        public void ShowToast(string message, float duration = 3.0f)
        {
            if (toastBanner == null || toastText == null)
            {
                return;
            }

            toastText.text = message;
            toastBanner.SetActive(true);
            _toastTimer = duration;
        }

        public void RefreshTopHud()
        {
            InventoryManager inv = InventoryManager.Instance;
            CivilizationManager civ = CivilizationManager.Instance;
            BarracksBuilding barracks = BarracksBuilding.Instance;

            if (coinsText != null)
            {
                coinsText.text = inv != null ? FormatCompactNumber(inv.Coins) : "0";
            }

            if (gemsText != null)
            {
                gemsText.text = inv != null ? FormatCompactNumber(inv.Gems) : "0";
            }

            if (citadelText != null)
            {
                if (civ != null)
                {
                    int reqXp = civ.NextLevelDef != null ? civ.NextLevelDef.requiredXp : civ.CurrentXp;
                    citadelText.text = civ.NextLevelDef != null
                        ? $"Lv.{civ.CitadelLevel}  •  {civ.CurrentXp}/{reqXp} XP"
                        : $"Lv.{civ.CitadelLevel} (MAX)";
                }
                else
                {
                    citadelText.text = "Lv.1";
                }
            }

            if (xpFillImage != null && civ != null)
            {
                if (civ.NextLevelDef != null && civ.NextLevelDef.requiredXp > 0)
                {
                    xpFillImage.fillAmount = Mathf.Clamp01(civ.CurrentXp / (float)civ.NextLevelDef.requiredXp);
                }
                else
                {
                    xpFillImage.fillAmount = 1f;
                }
            }

            if (populationText != null)
            {
                populationText.text = civ != null
                    ? $"{civ.UsedPopulation}/{civ.MaxPopulation}"
                    : "0/0";
            }

            if (siloText != null)
            {
                siloText.text = inv != null ? $"Silo {inv.SiloUsed}/{inv.SiloCapacity}" : "Silo -";
            }

            if (siloFillImage != null && inv != null && inv.SiloCapacity > 0)
            {
                float ratio = Mathf.Clamp01(inv.SiloUsed / (float)inv.SiloCapacity);
                siloFillImage.fillAmount = ratio;
                siloFillImage.color = ratio >= 0.9f ? BtnCrimson : (ratio >= 0.72f ? BtnAmber : BtnGreen);
            }

            if (barnText != null)
            {
                barnText.text = inv != null ? $"Barn {inv.BarnUsed}/{inv.BarnCapacity}" : "Barn -";
            }

            if (barnFillImage != null && inv != null && inv.BarnCapacity > 0)
            {
                float ratio = Mathf.Clamp01(inv.BarnUsed / (float)inv.BarnCapacity);
                barnFillImage.fillAmount = ratio;
                barnFillImage.color = ratio >= 0.9f ? BtnCrimson : (ratio >= 0.72f ? BtnAmber : BtnGreen);
            }

            if (armyPowerText != null)
            {
                armyPowerText.text = barracks != null
                    ? $"Pwr {barracks.GetAvailableCombatPower()}"
                    : "Pwr 0";
            }
        }

        private void RefreshNotificationBadges()
        {
            if (farmAlertBadge != null)
            {
                bool anyCropReady = false;
                IReadOnlyList<CropPlot> plots = CropPlot.AllPlots;
                for (int i = 0; i < plots.Count; i++)
                {
                    if (plots[i] != null && plots[i].State == CropPlotState.ReadyToHarvest)
                    {
                        anyCropReady = true;
                        break;
                    }
                }
                farmAlertBadge.SetActive(anyCropReady);
            }

            if (civAlertBadge != null && CivilizationManager.Instance != null)
            {
                bool canUpCitadel = CivilizationManager.Instance.CanUpgradeCitadel(out _);
                civAlertBadge.SetActive(canUpCitadel);
            }

            if (armyAlertBadge != null)
            {
                bool alert = false;
                if (ExpeditionManager.Instance != null)
                {
                    var runs = ExpeditionManager.Instance.ActiveRuns;
                    for (int i = 0; i < runs.Count; i++)
                    {
                        if (runs[i].ParsedState == ExpeditionRunState.CompletedAwaitingClaim)
                        {
                            alert = true;
                            break;
                        }
                    }
                }

                if (!alert && BarracksBuilding.Instance != null && BarracksBuilding.Instance.WoundedUnits.Count > 0)
                {
                    alert = true;
                }

                armyAlertBadge.SetActive(alert);
            }

            if (tradingAlertBadge != null && TradingCaravan.Instance != null)
            {
                bool claimReady = false;
                var caravans = TradingCaravan.Instance.ActiveCaravans;
                for (int i = 0; i < caravans.Count; i++)
                {
                    if (caravans[i].ParsedState == CaravanRunState.ArrivedAwaitingClaim)
                    {
                        claimReady = true;
                        break;
                    }
                }
                tradingAlertBadge.SetActive(claimReady);
            }
        }

        public void OpenCropPlotPopup(CropPlot plot)
        {
            _inspectedPlot = plot;
            _activePopup = ActivePopupType.CropPlot;
            ShowPopupRoot("Ladang & Bibit Tanaman Magis");
        }

        public void OpenProductionPopup(ProductionBuilding building)
        {
            if (building == null)
            {
                return;
            }

            _inspectedProduction = building;
            _activePopup = ActivePopupType.Production;
            ShowPopupRoot(building.DisplayName);
        }

        public void OpenBarracksPopup()
        {
            _activePopup = ActivePopupType.Barracks;
            ShowPopupRoot("Warriors' Barracks & Ekspedisi");
        }

        public void OpenTradingPortalPopup()
        {
            _activePopup = ActivePopupType.TradingPortal;
            AutoFillDefaultEscortIfEmpty();
            ShowPopupRoot("Astral Portal & Airship Dagang");
        }

        public void OpenCivilizationPopup()
        {
            _activePopup = ActivePopupType.Civilization;
            ShowPopupRoot("Kerajaan, Upgrade & Ekspansi Lahan");
        }

        public void OpenBuildMenuPopup()
        {
            _activePopup = ActivePopupType.BuildMenu;
            ShowPopupRoot("Katalog Pembangunan Kerajaan [B]");
        }

        public void OpenStorageWarehousePopup()
        {
            _activePopup = ActivePopupType.StorageWarehouse;
            ShowPopupRoot("Inventaris Gudang Silo & Barn [I / Tab]");
        }

        public void OpenMiningSmithingPopup()
        {
            _activePopup = ActivePopupType.MiningSmithing;
            ShowPopupRoot("Pertambangan Gua & Penempaan Senjata/Armor [G]");
        }

        public void ClosePopup()
        {
            _activePopup = ActivePopupType.None;
            _inspectedPlot = null;
            if (_inspectedProduction != null)
            {
                ProductionBuilding prev = _inspectedProduction;
                _inspectedProduction = null;
                if (ProductionBuilding.SelectedBuilding == prev)
                {
                    ProductionBuilding.SelectBuilding(null);
                }
            }

            if (popupBackdrop != null)
            {
                popupBackdrop.SetActive(false);
            }

            if (popupRootPanel != null)
            {
                popupRootPanel.SetActive(false);
            }
        }

        private void ShowPopupRoot(string title)
        {
            if (popupBackdrop != null)
            {
                popupBackdrop.SetActive(true);
            }

            if (popupRootPanel != null)
            {
                popupRootPanel.SetActive(true);
                if (_popupWindowRect == null)
                {
                    _popupWindowRect = popupRootPanel.GetComponent<RectTransform>();
                }

                if (_popupWindowRect != null)
                {
                    _popupWindowRect.localScale = Vector3.one * 0.86f;
                    _popupOpenAnimTimer = 0.20f;
                }
            }

            if (popupTitleText != null)
            {
                popupTitleText.text = title;
            }

            RebuildActivePopupContent();
            RefreshPopupLiveStatusText();
        }

        #endregion

        #region Live Status Line

        private void RefreshPopupLiveStatusText()
        {
            if (popupLiveStatusText == null)
            {
                return;
            }

            switch (_activePopup)
            {
                case ActivePopupType.CropPlot:
                {
                    CropDefinition selected = EconomyDatabase.Instance.GetCrop(CropPlot.SelectedCropId);
                    string selText = selected != null
                        ? $"Bibit Aktif: {selected.name} ({selected.seedCostCoins} Koin • {selected.growTimeSeconds}d)"
                        : CropPlot.SelectedCropId;

                    if (_inspectedPlot != null && _inspectedPlot.State == CropPlotState.Growing)
                    {
                        CropDefinition c = EconomyDatabase.Instance.GetCrop(_inspectedPlot.CurrentCropId);
                        string cName = c != null ? c.name : _inspectedPlot.CurrentCropId;
                        popupLiveStatusText.text = $"{selText}\nSedang tumbuh: {cName} — Sisa {Mathf.CeilToInt((float)_inspectedPlot.RemainingSeconds)}d ({Mathf.RoundToInt(_inspectedPlot.GrowthProgress * 100f)}%)";
                    }
                    else
                    {
                        popupLiveStatusText.text = $"{selText}\nTips: Geser jari (swipe) melintasi petak tanah untuk menanam atau memanen sekaligus!";
                    }
                    break;
                }

                case ActivePopupType.Production:
                {
                    if (_inspectedProduction == null)
                    {
                        popupLiveStatusText.text = string.Empty;
                        return;
                    }

                    StringBuilder sb = new StringBuilder();
                    sb.Append($"Antrean Mesin: {_inspectedProduction.ActiveQueueCount}/{_inspectedProduction.UnlockedQueueSlots} Slot   •   Produk Matang: {_inspectedProduction.CompletedCount}");
                    if (_inspectedProduction.CurrentJob != null)
                    {
                        RecipeData r = RecipeCatalog.GetRecipe(_inspectedProduction.CurrentJob.recipeId);
                        string rName = r != null ? r.displayName : _inspectedProduction.CurrentJob.recipeId;
                        sb.Append($"\nSedang mengolah {rName} — Sisa {Mathf.CeilToInt((float)_inspectedProduction.CurrentJob.remainingSeconds)} detik");
                    }
                    else
                    {
                        sb.Append("\nMesin siap digunakan — ketuk tombol 'Olah' pada kartu resep di bawah.");
                    }

                    popupLiveStatusText.text = sb.ToString();
                    break;
                }

                case ActivePopupType.Barracks:
                {
                    BarracksBuilding b = BarracksBuilding.Instance;
                    ExpeditionManager exp = ExpeditionManager.Instance;
                    StringBuilder sb = new StringBuilder();
                    if (b != null)
                    {
                        sb.Append($"Combat Power Siap: {b.GetAvailableCombatPower()}   •   Slot Latih: {b.ActiveQueueCount}/{b.UnlockedQueueSlots}");
                        if (b.TrainingQueue.Count > 0)
                        {
                            UnitData u = UnitCatalog.GetUnit(b.TrainingQueue[0].unitId);
                            sb.Append($" ({(u != null ? u.displayName : b.TrainingQueue[0].unitId)}: {Mathf.CeilToInt((float)b.TrainingQueue[0].remainingSeconds)}d)");
                        }
                    }

                    if (exp != null && exp.ActiveRuns.Count > 0)
                    {
                        sb.Append("\nStatus Ekspedisi: ");
                        for (int i = 0; i < exp.ActiveRuns.Count; i++)
                        {
                            ActiveExpeditionRun r = exp.ActiveRuns[i];
                            ExpeditionDefinition d = exp.GetExpeditionDefinition(r.expeditionId);
                            string label = d != null ? d.name : r.expeditionId;
                            if (i > 0)
                            {
                                sb.Append(" | ");
                            }

                            sb.Append(r.ParsedState == ExpeditionRunState.InProgress
                                ? $"{label} ({Mathf.CeilToInt((float)r.remainingSeconds)}d)"
                                : $"{label} [SIAP KLAIM!]");
                        }
                    }

                    popupLiveStatusText.text = sb.ToString();
                    break;
                }

                case ActivePopupType.TradingPortal:
                {
                    WorldMarketManager market = WorldMarketManager.Instance;
                    TradingCaravan portal = TradingCaravan.Instance;
                    StringBuilder sb = new StringBuilder();
                    if (market != null)
                    {
                        TimeSpan ts = TimeSpan.FromSeconds(Math.Max(0, market.TimeUntilNextRotationSeconds));
                        sb.Append($"Siklus Pasar #{market.CycleIndex} (Update {ts.Hours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2})");
                    }

                    if (portal != null)
                    {
                        sb.Append($"   •   Armada Airship: {portal.ActiveCaravans.Count}/{portal.MaxActiveCaravans}");
                        for (int i = 0; i < portal.ActiveCaravans.Count; i++)
                        {
                            ActiveCaravanRun c = portal.ActiveCaravans[i];
                            sb.Append(c.ParsedState == CaravanRunState.InTransit
                                ? $"\nAirship menuju {c.worldId}: sisa {Mathf.CeilToInt((float)c.remainingSeconds)}d (Est. {c.grossPayoutCoins} Koin)"
                                : $"\nAirship kembali: {(c.wasAmbushed ? "Disergap Perompak" : "Tiba Selamat")} — Klaim {c.finalPayoutCoins} Koin!");
                        }
                    }

                    popupLiveStatusText.text = sb.ToString();
                    break;
                }

                case ActivePopupType.Civilization:
                {
                    CivilizationManager civ = CivilizationManager.Instance;
                    popupLiveStatusText.text = civ != null
                        ? $"Citadel Lv.{civ.CitadelLevel}/{civ.MaxCitadelLevel}   •   Populasi Desa: {civ.UsedPopulation}/{civ.MaxPopulation} (Pekerja {civ.WorkerPopulationUsed}, Militer {civ.ArmyPopulationUsed})   •   Cottage: {civ.CottageCount}/{civ.MaxCottages}"
                        : "CivilizationManager belum aktif.";
                    break;
                }

                case ActivePopupType.BuildMenu:
                {
                    CivilizationManager civ = CivilizationManager.Instance;
                    popupLiveStatusText.text = civ != null
                        ? $"Populasi Tersedia: {civ.FreePopulation} Warga   •   Petak Ladang: {CropPlot.AllPlots.Count}/{civ.MaxCropPlots}   •   Bebas dibangun di lembah, lereng & bukit plateau"
                        : "Bebas dibangun di lembah, lereng bukit, maupun atas plateau (otomatis berundak).";
                    break;
                }

                case ActivePopupType.StorageWarehouse:
                {
                    InventoryManager inv = InventoryManager.Instance;
                    popupLiveStatusText.text = inv != null
                        ? $"Silo Hasil Panen: {inv.SiloUsed}/{inv.SiloCapacity} (Sisa {inv.SiloFreeSpace})   •   Barn Material & Produk: {inv.BarnUsed}/{inv.BarnCapacity} (Sisa {inv.BarnFreeSpace})"
                        : "Gudang belum terhubung.";
                    break;
                }

                case ActivePopupType.MiningSmithing:
                {
                    MiningAndSmithingManager ms = MiningAndSmithingManager.Instance;
                    if (ms == null)
                    {
                        popupLiveStatusText.text = "Sistem Tambang & Penempaan sedang dimuat...";
                        break;
                    }

                    int shafts = ms.CountPlacedMiningBuildings(MiningAndSmithingManager.MineShaftBuildingId);
                    int quarries = ms.CountPlacedMiningBuildings(MiningAndSmithingManager.DeepQuarryBuildingId);
                    string forgeState = ms.IsForging
                        ? $"Menempa {ms.GetBlueprint(ms.ActiveBlueprintId)?.displayName} ({Mathf.CeilToInt(ms.ForgeRemainingSeconds)}d)"
                        : "Paron Tempa Siap Digunakan";
                    popupLiveStatusText.text = $"Bonus Garnisun Senjata & Armor: +{ms.GetTotalEquippedPower()} Power   •   Pos Tambang: {shafts}  |  Tambang Dalam: {quarries}   •   {forgeState}";
                    break;
                }
            }
        }

        #endregion

        #region Dynamic Popup Content Builders

        private void RebuildActivePopupContent()
        {
            if (popupContentContainer == null)
            {
                return;
            }

            _liveProgressTrackers.Clear();
            ClearContainer(popupContentContainer);

            // Bar Navigasi Departemen di bagian atas dalam jendela (pindah tab instan tanpa tutup modal!)
            BuildInnerDepartmentNavigationRibbon();

            switch (_activePopup)
            {
                case ActivePopupType.CropPlot:
                    BuildCropPlotContent();
                    break;
                case ActivePopupType.Production:
                    BuildProductionContent();
                    break;
                case ActivePopupType.Barracks:
                    BuildBarracksContent();
                    break;
                case ActivePopupType.TradingPortal:
                    BuildTradingPortalContent();
                    break;
                case ActivePopupType.Civilization:
                    BuildCivilizationContent();
                    break;
                case ActivePopupType.BuildMenu:
                    BuildBuildMenuContent();
                    break;
                case ActivePopupType.StorageWarehouse:
                    BuildStorageWarehouseContent();
                    break;
                case ActivePopupType.MiningSmithing:
                    BuildMiningSmithingContent();
                    break;
            }
        }

        private void BuildInnerDepartmentNavigationRibbon()
        {
            GameObject navStrip = CreateHorizontalRow(44f);
            AddDeptSwitchTab(navStrip.transform, "Ladang [F]", UiIconType.Wheat, _activePopup == ActivePopupType.CropPlot, () => OpenCropPlotPopup(null));
            AddDeptSwitchTab(navStrip.transform, "Bangun [B]", UiIconType.Hammer, _activePopup == ActivePopupType.BuildMenu, OpenBuildMenuPopup);
            AddDeptSwitchTab(navStrip.transform, "Tempa [G]", UiIconType.Anvil, _activePopup == ActivePopupType.MiningSmithing, OpenMiningSmithingPopup);
            AddDeptSwitchTab(navStrip.transform, "Kerajaan [C]", UiIconType.Shield, _activePopup == ActivePopupType.Civilization, OpenCivilizationPopup);
            AddDeptSwitchTab(navStrip.transform, "Pasukan [M]", UiIconType.Sword, _activePopup == ActivePopupType.Barracks, OpenBarracksPopup);
            AddDeptSwitchTab(navStrip.transform, "Portal [T]", UiIconType.Portal, _activePopup == ActivePopupType.TradingPortal, OpenTradingPortalPopup);
            AddDeptSwitchTab(navStrip.transform, "Gudang [I]", UiIconType.Barn, _activePopup == ActivePopupType.StorageWarehouse, OpenStorageWarehousePopup);
        }

        private void AddDeptSwitchTab(Transform parent, string label, UiIconType icon, bool isActive, Action onSelect)
        {
            // Tetap interactable=true pada tab aktif dengan warna hijau zamrud cerah agar tidak pernah pudar menjadi abu-abu!
            Color bg = isActive ? new Color(0.20f, 0.68f, 0.28f, 1f) : new Color(0.32f, 0.23f, 0.16f, 0.96f);
            GameObject btnGo = CreateChildButton(parent, label, bg, true, () =>
            {
                if (!isActive) onSelect?.Invoke();
            });
            btnGo.GetComponent<LayoutElement>().flexibleWidth = 1f;

            // Tambahkan ikon HD di sisi kiri tab departemen
            GameObject icGo = new GameObject("TabIcon", typeof(RectTransform), typeof(Image));
            icGo.transform.SetParent(btnGo.transform, false);
            RectTransform icRt = icGo.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0f, 0.5f);
            icRt.anchorMax = new Vector2(0f, 0.5f);
            icRt.pivot = new Vector2(0f, 0.5f);
            icRt.anchoredPosition = new Vector2(8f, 1f);
            icRt.sizeDelta = new Vector2(26f, 26f);
            Image icImg = icGo.GetComponent<Image>();
            icImg.sprite = ProceduralUISpriteFactory.GetIconSprite(icon);
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            Transform txtTr = btnGo.transform.Find("Text");
            if (txtTr != null)
            {
                txtTr.GetComponent<RectTransform>().offsetMin = new Vector2(36f, 4f);
                Text t = txtTr.GetComponent<Text>();
                if (t != null) t.fontSize = 14;
            }
        }

        private void BuildCropPlotContent()
        {
            EconomyDatabase db = EconomyDatabase.Instance;
            InventoryManager inv = InventoryManager.Instance;
            CivilizationManager civ = CivilizationManager.Instance;
            int citadelLv = civ != null ? civ.CitadelLevel : 1;

            RealLifeFarmingSystem realFarm = RealLifeFarmingSystem.Instance;
            if (realFarm == null)
            {
                GameObject gs = GameObject.Find("GameSystems");
                realFarm = (gs != null ? gs : gameObject).AddComponent<RealLifeFarmingSystem>();
            }
            AddSectionHeader($"Pertanian Real-Life (Bajak Bebas & Irigasi Air) — {realFarm.PlowedFields.Count} Lahan Bajakan  •  {realFarm.Canals.Count} Kanal Irigasi");
            GameObject realFarmRow = CreateHorizontalRow(42f);
            CreateChildButton(realFarmRow.transform, "Bajak Lahan [L]", BtnAmber, true, () =>
            {
                ClosePopup();
                realFarm.StartPlowMode();
            }).GetComponent<LayoutElement>().flexibleWidth = 1f;
            CreateChildButton(realFarmRow.transform, "Gali Kanal Air [U]", BtnBlue, true, () =>
            {
                ClosePopup();
                realFarm.StartCanalDigMode();
            }).GetComponent<LayoutElement>().flexibleWidth = 1f;
            CreateChildButton(realFarmRow.transform, "Tanam Bajakan", BtnGreen, realFarm.PlowedFields.Count > 0, () =>
            {
                realFarm.PlantAllEmptyPlowedFields(CropPlot.SelectedCropId);
                RebuildActivePopupContent();
            }).GetComponent<LayoutElement>().flexibleWidth = 1f;
            CreateChildButton(realFarmRow.transform, "Panen Bajakan", BtnGreen, realFarm.PlowedFields.Count > 0, () =>
            {
                realFarm.HarvestAllReadyPlowedFields();
                RebuildActivePopupContent();
            }).GetComponent<LayoutElement>().flexibleWidth = 1f;

            int readyCount = 0;
            int growingCount = 0;
            int emptyCount = 0;
            IReadOnlyList<CropPlot> allPlots = CropPlot.AllPlots;
            for (int i = 0; i < allPlots.Count; i++)
            {
                if (allPlots[i] == null) continue;
                if (allPlots[i].State == CropPlotState.ReadyToHarvest) readyCount++;
                else if (allPlots[i].State == CropPlotState.Growing) growingCount++;
                else emptyCount++;
            }

            int maxPlots = civ != null ? civ.MaxCropPlots : 28;
            AddLiveProgressCard(
                "Status Lahan Pertanian Kerajaan",
                $"Total Petak Terpasang: {allPlots.Count}/{maxPlots}   •   Siap Panen: {readyCount}   •   Tumbuh: {growingCount}   •   Kosong: {emptyCount}",
                new Color(0.28f, 0.76f, 0.28f, 1f),
                UiIconType.Wheat,
                () => maxPlots > 0 ? allPlots.Count / (float)maxPlots : 0f,
                () => $"{allPlots.Count}/{maxPlots} Petak");

            if (_inspectedPlot != null && _inspectedPlot.State == CropPlotState.Growing)
            {
                CropPlot targetPlot = _inspectedPlot;
                CropDefinition gDef = db.GetCrop(targetPlot.CurrentCropId);
                string gName = gDef != null ? gDef.name : targetPlot.CurrentCropId;
                AddLiveProgressCard(
                    $"Pertumbuhan Petak Dipilih: {gName}",
                    "Tanaman sedang menyerap energi matahari & air pegunungan...",
                    BtnBlue,
                    UiIconType.Wheat,
                    () => targetPlot != null ? targetPlot.GrowthProgress : 1f,
                    () => targetPlot != null ? $"{Mathf.RoundToInt(targetPlot.GrowthProgress * 100f)}% ({Mathf.CeilToInt((float)targetPlot.RemainingSeconds)}d)" : "Selesai");
            }

            // Baris Aksi Interaktif 3-Tombol (Tanam Otomatis, Panen Semua, + Petak Baru)
            GameObject quickRow = CreateHorizontalRow(48f);
            GameObject plantAllBtn = CreateChildButton(
                quickRow.transform,
                emptyCount > 0 ? $"Tanam Semua Kosong ({emptyCount})" : "Semua Petak Terisi",
                BtnBlue,
                emptyCount > 0,
                () =>
                {
                    KingdomQuestAndHudWidget.Instance?.PlantAllEmptyPlots();
                    RebuildActivePopupContent();
                    RefreshPopupLiveStatusText();
                });
            plantAllBtn.GetComponent<LayoutElement>().flexibleWidth = 1f;

            GameObject harvestBtn = CreateChildButton(
                quickRow.transform,
                readyCount > 0 ? $"★ Panen Semua Matang ({readyCount})" : "Belum Ada Matang",
                BtnAmber,
                readyCount > 0,
                () =>
                {
                    KingdomQuestAndHudWidget.Instance?.HarvestAllReadyCrops();
                    RebuildActivePopupContent();
                    RefreshPopupLiveStatusText();
                });
            harvestBtn.GetComponent<LayoutElement>().flexibleWidth = 1f;

            if (_gridManager != null)
            {
                PlaceableObject plotPrefab = _gridManager.FindPrefabByObjectId("crop_plot");
                if (plotPrefab != null)
                {
                    GameObject buildPlotBtn = CreateChildButton(
                        quickRow.transform,
                        "+ Pasang Petak Sawah Baru",
                        BtnGreen,
                        true,
                        () =>
                        {
                            ClosePopup();
                            _gridManager.StartPlacement(plotPrefab);
                        });
                    buildPlotBtn.GetComponent<LayoutElement>().flexibleWidth = 1f;
                }
            }

            AddSectionHeader("Katalog Bibit Tanaman Magis 2K (Grid 2 Kolom — Pilih Bibit Aktif)");
            if (db.IsLoaded && db.Root.crops != null)
            {
                Transform currentGridRow = null;
                for (int i = 0; i < db.Root.crops.Length; i++)
                {
                    if (i % 2 == 0) currentGridRow = CreateTwoColumnRow();

                    CropDefinition crop = db.Root.crops[i];
                    bool unlocked = citadelLv >= crop.unlockCitadelLevel;
                    bool isSelected = CropPlot.SelectedCropId == crop.id;
                    int stock = inv != null ? inv.GetItemCount(crop.harvestItemId) : 0;

                    string activeTag = isSelected ? " <color=#1F7A28><b>[AKTIF]</b></color>" : string.Empty;
                    string info = $"<b>{crop.name}</b>{activeTag}  •  Stok Silo: <b>{stock}</b>\nBibit: {crop.seedCostCoins} Koin  |  Tumbuh: {crop.growTimeSeconds}d ({crop.harvestYield}x)  |  +{crop.xpReward} XP";
                    string btnLabel = !unlocked ? $"Lv.{crop.unlockCitadelLevel}" : (isSelected ? "Dipilih" : "Pilih");
                    Color btnColor = isSelected ? BtnGreen : BtnBlue;

                    string capturedId = crop.id;
                    AddActionRowToParent(currentGridRow, info, btnLabel, unlocked && !isSelected, btnColor, () =>
                    {
                        CropPlot.SelectCrop(capturedId);
                        ShowToast($"Bibit aktif diganti ke {crop.name}");
                        RebuildActivePopupContent();
                        RefreshPopupLiveStatusText();
                    }, UiIconType.Wheat);
                }
            }
        }

        private void BuildProductionContent()
        {
            if (_inspectedProduction == null)
            {
                return;
            }

            InventoryManager inv = InventoryManager.Instance;
            ProductionBuilding activeProd = _inspectedProduction;

            if (activeProd.IsWorking && activeProd.CurrentJob != null)
            {
                RecipeData curRec = RecipeCatalog.GetRecipe(activeProd.CurrentJob.recipeId);
                string curName = curRec != null ? curRec.displayName : activeProd.CurrentJob.recipeId;
                AddLiveProgressCard(
                    $"Sedang Mengolah: {curName}",
                    $"Slot Antrean Aktif: {activeProd.ActiveQueueCount}/{activeProd.UnlockedQueueSlots}   •   Produk Siap Ambil: {activeProd.CompletedCount}",
                    BtnAmber,
                    UiIconType.Barn,
                    () => activeProd != null && activeProd.CurrentJob != null ? activeProd.CurrentJob.Progress : 1f,
                    () => activeProd != null && activeProd.CurrentJob != null
                        ? $"{Mathf.RoundToInt(activeProd.CurrentJob.Progress * 100f)}% ({Mathf.CeilToInt((float)activeProd.CurrentJob.remainingSeconds)}d)"
                        : "Selesai!");
            }

            if (_inspectedProduction.CompletedCount > 0)
            {
                AddFullWidthButton(
                    $"Ambil Semua Produk Matang ({_inspectedProduction.CompletedCount}) ke Barn",
                    BtnGreen,
                    true,
                    () =>
                    {
                        int taken = _inspectedProduction.TryCollectAllCompleted();
                        if (taken > 0)
                        {
                            ProceduralSfxManager.Play(SfxType.Collect);
                            WorldFeedbackManager.Punch(_inspectedProduction.transform, 0.18f, 0.28f);
                            ShowToast($"Mengambil {taken} produk olahan ke Barn!");
                        }

                        RebuildActivePopupContent();
                        RefreshPopupLiveStatusText();
                    });
            }

            AddSectionHeader("Resep Pengolahan Tersedia");
            var recipes = _inspectedProduction.AvailableRecipes;
            for (int i = 0; i < recipes.Count; i++)
            {
                RecipeData recipe = recipes[i];
                bool canCraft = _inspectedProduction.CanEnqueueRecipe(recipe.recipeId, out string failReason);
                string info = $"<b>{recipe.displayName}</b>   •   Durasi {recipe.craftTimeSeconds}d  |  +{recipe.xpReward} XP  |  Min Lv.{recipe.unlockCitadelLevel}\nBahan: {FormatItemCostsRich(recipe.ingredients, inv)}";
                if (!canCraft && !string.IsNullOrEmpty(failReason))
                {
                    info += $"\n<color=#B83228>• {failReason}</color>";
                }

                string capturedRecipeId = recipe.recipeId;
                AddActionRow(info, "Olah", canCraft, BtnAmber, () =>
                {
                    if (_inspectedProduction.TryEnqueueRecipe(capturedRecipeId))
                    {
                        ProceduralSfxManager.Play(SfxType.CraftStart);
                        WorldFeedbackManager.Punch(_inspectedProduction.transform, 0.15f, 0.25f);
                        ShowToast($"{_inspectedProduction.DisplayName}: mengolah {recipe.displayName}!");
                        RebuildActivePopupContent();
                        RefreshPopupLiveStatusText();
                    }
                }, UiIconType.Barn);
            }

            if (_inspectedProduction.CanUpgradeQueueSlot)
            {
                int gemCost = _inspectedProduction.GetNextSlotUpgradeGemCost();
                bool canAfford = inv == null || inv.CanAffordGems(gemCost);
                AddFullWidthButton(
                    $"Buka +1 Slot Antrean ({gemCost} Gems)  •  Saat ini {_inspectedProduction.UnlockedQueueSlots}/{_inspectedProduction.MaxQueueSlots}",
                    BtnBlue,
                    canAfford,
                    () =>
                    {
                        if (_inspectedProduction.TryUpgradeQueueSlot())
                        {
                            ProceduralSfxManager.Play(SfxType.UpgradeFanfare);
                            ShowToast($"Slot antrean {_inspectedProduction.DisplayName} bertambah jadi {_inspectedProduction.UnlockedQueueSlots}!");
                            RebuildActivePopupContent();
                            RefreshPopupLiveStatusText();
                        }
                    });
            }
        }

        private void BuildBarracksContent()
        {
            BarracksBuilding barracks = BarracksBuilding.Instance;
            ExpeditionManager expMgr = ExpeditionManager.Instance;
            InventoryManager inv = InventoryManager.Instance;

            if (barracks == null)
            {
                AddSectionHeader("Warriors' Barracks belum dibangun di desa.");
                return;
            }

            AddSectionHeader("Rekrutmen Pasukan Kerajaan (Butuh Logistik Barn)");
            IReadOnlyList<UnitData> units = UnitCatalog.GetAllUnits();
            for (int i = 0; i < units.Count; i++)
            {
                UnitData u = units[i];
                bool canTrain = barracks.CanTrainUnit(u.unitId, out string failReason);
                string info = $"<b>{u.displayName}</b>   •   Power {u.combatPower}  |  Pop {u.populationCost}  |  {u.trainTimeSeconds}d (Lv.{u.unlockCitadelLevel}+)\n" +
                              $"Siaga: <b>{barracks.GetAvailableCount(u.unitId)}</b>  |  Tugas: {barracks.GetDeployedCount(u.unitId)}  |  Cedera: {barracks.GetWoundedCount(u.unitId)}\n" +
                              $"Logistik: {u.trainCostCoins} Koin + {FormatItemCostsRich(u.logisticsCost, inv)}";
                if (!canTrain && !string.IsNullOrEmpty(failReason))
                {
                    info += $"\n<color=#B83228>• {failReason}</color>";
                }

                string capturedUnitId = u.unitId;
                AddActionRow(info, "Latih", canTrain, BtnCrimson, () =>
                {
                    if (barracks.TryEnqueueTraining(capturedUnitId))
                    {
                        ProceduralSfxManager.Play(SfxType.CraftStart);
                        WorldFeedbackManager.Punch(barracks.transform, 0.16f, 0.25f);
                        ShowToast($"Melatih {u.displayName} di Barak!");
                        RebuildActivePopupContent();
                        RefreshPopupLiveStatusText();
                    }
                }, UiIconType.Sword);
            }

            if (barracks.WoundedUnits.Count > 0)
            {
                AddFullWidthButton(
                    $"Pulihkan Instan {barracks.WoundedUnits.Count} Pasukan Cedera (1x Salve / Mana Potion)",
                    BtnGreen,
                    true,
                    () =>
                    {
                        if (barracks.TryHealAllWoundedWithPotion())
                        {
                            ProceduralSfxManager.Play(SfxType.Collect);
                            ShowToast("Seluruh pasukan pulih dan siap tempur!");
                            RebuildActivePopupContent();
                        }
                        else
                        {
                            ShowToast(" Memerlukan 1x Starlight Salve atau Mana Potion di Barn.");
                        }
                    });
            }

            if (expMgr != null)
            {
                AddSectionHeader($"Peta Misi Ekspedisi PvE ({expMgr.ActiveRuns.Count}/{expMgr.MaxConcurrentExpeditions} Berjalan)");

                for (int i = 0; i < expMgr.ActiveRuns.Count; i++)
                {
                    ActiveExpeditionRun run = expMgr.ActiveRuns[i];
                    ExpeditionDefinition def = expMgr.GetExpeditionDefinition(run.expeditionId);
                    string eName = def != null ? def.name : run.expeditionId;

                    if (run.ParsedState == ExpeditionRunState.CompletedAwaitingClaim)
                    {
                        string capturedRunId = run.runId;
                        string resultLabel = run.rolledSuccess ? "<color=#247A28>MENANG!</color>" : "<color=#B83228>MUNDUR</color>";
                        AddActionRow(
                            $"<b>{eName}</b> — {resultLabel} (Skuad Power {run.squadPower})",
                            "Klaim",
                            true,
                            BtnGreen,
                            () =>
                            {
                                if (expMgr.TryClaimExpedition(capturedRunId))
                                {
                                    ProceduralSfxManager.Play(SfxType.Collect);
                                    ShowToast($"Hadiah ekspedisi {eName} masuk ke gudang!");
                                    RebuildActivePopupContent();
                                    RefreshPopupLiveStatusText();
                                }
                            }, UiIconType.Shield);
                    }
                    else
                    {
                        AddActionRow(
                            $"<b>{eName}</b> — Pasukan Dalam Misi (Power {run.squadPower} • Peluang {Mathf.RoundToInt(run.successChance * 100f)}%)",
                            "Aktif",
                            false,
                            BtnSlate,
                            null, UiIconType.Sword);
                    }
                }

                var missions = expMgr.AvailableExpeditions;
                for (int i = 0; i < missions.Count; i++)
                {
                    ExpeditionDefinition m = missions[i];
                    List<UnitAmount> autoSquad = barracks.BuildAutoSquad(m.recommendedPower);
                    int squadPower = barracks.CalculateSquadPower(autoSquad);
                    float chance = expMgr.CalculateSuccessChance(squadPower, m.recommendedPower);
                    bool canStart = expMgr.CanStartExpedition(m.id, autoSquad, out string failReason);

                    string info = $"<b>{m.name}</b>   •   Durasi {m.durationSeconds}d  |  Rek. Power {m.recommendedPower} (Lv.{m.unlockCitadelLevel}+)\n" +
                                  $"Skuad Siap: Power {squadPower} ({Mathf.RoundToInt(chance * 100f)}% Menang)  |  Hadiah: {m.rewardCoins} Koin, +{m.rewardXp} XP";
                    if (!canStart && !string.IsNullOrEmpty(failReason))
                    {
                        info += $"\n<color=#B83228>• {failReason}</color>";
                    }

                    string capturedExpId = m.id;
                    AddActionRow(info, "Kirim", canStart, BtnBlue, () =>
                    {
                        if (expMgr.TryStartAutoSquadExpedition(capturedExpId))
                        {
                            ProceduralSfxManager.Play(SfxType.CraftStart);
                            ShowToast($"Skuad berangkat menuju {m.name}!");
                            RebuildActivePopupContent();
                            RefreshPopupLiveStatusText();
                        }
                    }, UiIconType.Sword);
                }
            }
        }

        private void BuildFreeMarketExchangeTab(RealWorldEconomyEngine econ)
        {
            econ.EnsureInitializedFromDatabase();
            EconomyDatabase db = EconomyDatabase.Instance;
            InventoryManager inv = InventoryManager.Instance;

            EconomicShockEvent ev = econ.ActiveShock;
            WorldSeason season = AethervaleWorldState.Instance != null ? AethervaleWorldState.Instance.CurrentSeason : WorldSeason.Spring;
            AddSectionHeader($"Berita Ekonomi ({season}): {ev.title} — {ev.description}");

            // Pilih 3 Kanal Logistik (Kafilah Darat, Kapal Niaga, Astral Portal)
            GameObject chRow = CreateHorizontalRow(42f);
            TradeChannelType[] channels = { TradeChannelType.LandCaravan, TradeChannelType.MaritimeCog, TradeChannelType.AstralPortal };
            string[] chLabels = { "Kafilah Darat (Biaya 5%)", "Kapal Niaga (Bonus Dermaga)", "Astral Portal (Premium)" };
            for (int c = 0; c < channels.Length; c++)
            {
                TradeChannelType capturedCh = channels[c];
                GameObject btn = CreateChildButton(
                    chRow.transform,
                    chLabels[c],
                    econ.ActiveChannel == capturedCh ? BtnGreen : BtnSlate,
                    true,
                    () =>
                    {
                        econ.SetTradeChannel(capturedCh);
                        RebuildActivePopupContent();
                    });
                btn.GetComponent<LayoutElement>().flexibleWidth = 1f;
            }

            if (db == null || !db.IsLoaded || db.Root == null || db.Root.items == null)
            {
                AddSectionHeader("Database komoditas belum dimuat.");
                return;
            }

            AddSectionHeader("Bursa Komoditas Hidup (Jual/Beli Barang Apa Saja — Harga Mengikuti Stok & Musim)");
            ItemDefinition[] items = db.Root.items;
            for (int i = 0; i < items.Length; i++)
            {
                ItemDefinition item = items[i];
                if (item == null || string.IsNullOrEmpty(item.id)) continue;

                CommodityMarketState st = econ.GetCommodityState(item.id);
                int owned = inv != null ? inv.GetItemCount(item.id) : 0;
                int sellPrice = econ.GetSellUnitPrice(item.id);
                int buyPrice = econ.GetBuyUnitPrice(item.id);
                string supplyTag = st != null ? RealWorldEconomyEngine.GetSupplyStatusLabel(st.supplyIndex) : "Seimbang";
                string trend = st != null && Mathf.Abs(st.trendDeltaPct) >= 0.5f
                    ? (st.trendDeltaPct > 0f
                        ? $" <color=#1F7A28>▲+{st.trendDeltaPct:F0}%</color>"
                        : $" <color=#B83228>▼{st.trendDeltaPct:F0}%</color>")
                    : string.Empty;

                string capturedId = item.id;
                string label = $"<b>{item.name}</b> (Stokmu: <b>{owned}</b>)  •  Pasar: {supplyTag}{trend}\n" +
                               $"Jual: <b>{sellPrice} Koin</b>  |  Beli: <b>{buyPrice} Koin</b>";

                if (owned > 0)
                {
                    int batch = Mathf.Min(5, owned);
                    AddActionRow(label, $"Jual {batch} (+{sellPrice * batch})", true, BtnGreen, () =>
                    {
                        if (econ.TrySellCommodity(capturedId, batch, out _, out string msg))
                        {
                            ProceduralSfxManager.Play(SfxType.Collect);
                            ShowToast(msg, 2.5f);
                            RebuildActivePopupContent();
                        }
                        else ShowToast(msg, 2.4f);
                    }, UiIconType.Coin);
                }
                else
                {
                    bool canBuy = inv != null && inv.CanAffordCoins(buyPrice);
                    AddActionRow(label, $"Beli 1 (-{buyPrice})", canBuy, BtnAmber, () =>
                    {
                        if (econ.TryBuyCommodity(capturedId, 1, out _, out string msg))
                        {
                            ProceduralSfxManager.Play(SfxType.Collect);
                            ShowToast(msg, 2.5f);
                            RebuildActivePopupContent();
                        }
                        else ShowToast(msg, 2.4f);
                    }, UiIconType.Coin);
                }
            }
        }

        private void BuildFiscalAndTaxTab(RealWorldEconomyEngine econ)
        {
            FiscalLedgerSnapshot ledger = econ.EstimateCurrentFiscalLedger();
            string netColor = ledger.netCashflow >= 0 ? "#1F7A28" : "#B83228";
            string netSign = ledger.netCashflow >= 0 ? "+" : "";

            AddSectionHeader($"Laporan Keuangan Kerajaan (Siklus berikutnya: {Mathf.CeilToInt(econ.SecondsUntilNextFiscalTick)} detik)");
            AddActionRow(
                $"<b>Pemasukan:</b> Pajak Warga +{ledger.citizenTaxIncome}  •  Bea Impor +{ledger.tradeTariffIncome}  •  Bonus Bank Guild +{ledger.guildBankBonusIncome}\n" +
                $"<b>Pengeluaran:</b> Gaji Pasukan -{ledger.armyWagesExpense}  •  Perawatan Tembok -{ledger.wallMaintenanceExpense}\n" +
                $"<b>Arus Kas Bersih:</b> <color={netColor}><b>{netSign}{ledger.netCashflow} Koin/siklus</b></color>  |  Total Omzet Dagang: <b>{econ.LifetimeTradeRevenue} Koin</b>",
                "Tarik Siklus",
                true,
                BtnGreen,
                () =>
                {
                    econ.RunFiscalAndMarketCycle();
                    ProceduralSfxManager.Play(SfxType.Collect);
                    ShowToast($"Siklus kas kerajaan diselesaikan ({netSign}{ledger.netCashflow} Koin).", 2.6f);
                    RebuildActivePopupContent();
                },
                UiIconType.Coin);

            AddSectionHeader("Kebijakan Pajak Warga (Siap Terhubung ke Dewan Politik Fase 4)");
            GameObject taxRow = CreateHorizontalRow(44f);
            TaxPolicyTier[] tiers = { TaxPolicyTier.Low, TaxPolicyTier.Normal, TaxPolicyTier.High };
            string[] tierNames = { "Pajak Rendah 5% (+Moral)", "Pajak Normal 12% (Seimbang)", "Pajak Tinggi 22% (Kas Cepat)" };
            for (int i = 0; i < tiers.Length; i++)
            {
                TaxPolicyTier capturedTier = tiers[i];
                string capturedTierName = tierNames[i];
                GameObject btn = CreateChildButton(
                    taxRow.transform,
                    capturedTierName,
                    econ.CurrentTaxPolicy == capturedTier ? BtnBlue : BtnSlate,
                    true,
                    () =>
                    {
                        econ.SetTaxPolicy(capturedTier);
                        ShowToast($"Kebijakan pajak diubah: {capturedTierName}", 2.2f);
                        RebuildActivePopupContent();
                    });
                btn.GetComponent<LayoutElement>().flexibleWidth = 1f;
            }

            AddSectionHeader("Kebijakan Bea Masuk Impor (Melindungi Produksi Lokal vs Harga Impor Murah)");
            GameObject tariffRow = CreateHorizontalRow(44f);
            float[] rates = { 0f, 0.10f, 0.25f };
            string[] rateNames = { "Perdagangan Bebas (0%)", "Bea Moderat (10%)", "Proteksi Tinggi (25%)" };
            for (int i = 0; i < rates.Length; i++)
            {
                float capturedRate = rates[i];
                bool active = Mathf.Abs(econ.ImportTariffRate - capturedRate) < 0.02f;
                GameObject btn = CreateChildButton(
                    tariffRow.transform,
                    rateNames[i],
                    active ? BtnAmber : BtnSlate,
                    true,
                    () =>
                    {
                        econ.SetImportTariff(capturedRate);
                        ShowToast($"Bea masuk impor diatur ke {Mathf.RoundToInt(capturedRate * 100f)}%.", 2.2f);
                        RebuildActivePopupContent();
                    });
                btn.GetComponent<LayoutElement>().flexibleWidth = 1f;
            }
        }

        private void BuildTradingPortalContent()
        {
            RealWorldEconomyEngine econ = RealWorldEconomyEngine.Instance;

            // 3-Tab Fase 3: Bursa Bebas (Supply-Demand) | Kas, Pajak & Tarif | Portal & Airship
            GameObject tradeTabs = CreateHorizontalRow(44f);
            string[] tabNames = { "Bursa Bebas (Supply-Demand)", "Kas, Pajak & Tarif", "Portal & Airship" };
            for (int t = 0; t < tabNames.Length; t++)
            {
                int captured = t;
                GameObject btn = CreateChildButton(
                    tradeTabs.transform,
                    tabNames[t],
                    _tradingSubTab == t ? BtnBlue : BtnSlate,
                    true,
                    () =>
                    {
                        _tradingSubTab = captured;
                        RebuildActivePopupContent();
                    });
                btn.GetComponent<LayoutElement>().flexibleWidth = 1f;
            }

            if (_tradingSubTab == 0 && econ != null)
            {
                BuildFreeMarketExchangeTab(econ);
                return;
            }
            if (_tradingSubTab == 1 && econ != null)
            {
                BuildFiscalAndTaxTab(econ);
                return;
            }

            WorldMarketManager market = WorldMarketManager.Instance;
            TradingCaravan portal = TradingCaravan.Instance;
            BarracksBuilding barracks = BarracksBuilding.Instance;
            InventoryManager inv = InventoryManager.Instance;

            if (market == null || portal == null)
            {
                AddSectionHeader("Portal Trading belum siap.");
                return;
            }

            if (portal.ActiveCaravans.Count > 0)
            {
                AddSectionHeader("Armada Airship & Kafilah Portal");
                for (int i = 0; i < portal.ActiveCaravans.Count; i++)
                {
                    ActiveCaravanRun run = portal.ActiveCaravans[i];
                    TradingWorldDefinition wDef = market.GetWorldDefinition(run.worldId);
                    string wName = wDef != null ? wDef.name : run.worldId;

                    if (run.ParsedState == CaravanRunState.ArrivedAwaitingClaim)
                    {
                        string capturedCaravanId = run.caravanId;
                        string outcome = run.wasAmbushed
                            ? $"<color=#B83228>Disergap Void Raider!</color> Sisa Hasil: <b>{run.finalPayoutCoins} Koin</b>"
                            : $"<color=#247A28>Pelayaran Aman!</color> Hasil: <b>{run.finalPayoutCoins} Koin</b> (+{run.xpReward} XP)";
                        AddActionRow($"<b>{wName}</b>\n{outcome}", "Klaim", true, BtnGreen, () =>
                        {
                            if (portal.TryClaimCaravan(capturedCaravanId))
                            {
                                ProceduralSfxManager.Play(SfxType.Collect);
                                ShowToast($"Berhasil klaim +{run.finalPayoutCoins} Koin dari Airship!");
                                RebuildActivePopupContent();
                                RefreshPopupLiveStatusText();
                            }
                        }, UiIconType.Coin);
                    }
                    else
                    {
                        AddActionRow(
                            $"<b>{wName}</b> — Airship Berlayar (Pengawal Pwr {run.escortPower}, Risiko {Mathf.RoundToInt(run.ambushRisk * 100f)}%)\nEstimasi Bayaran: {run.grossPayoutCoins} Koin",
                            "Berlayar",
                            false,
                            BtnSlate,
                            null, UiIconType.Portal);
                    }
                }
            }

            AddSectionHeader("Pilih Dunia Tujuan Ekspor-Impor");
            GameObject tabRow = CreateHorizontalRow(50f);
            for (int i = 0; i < market.WorldDefinitions.Count; i++)
            {
                TradingWorldDefinition w = market.WorldDefinitions[i];
                bool unlocked = market.IsWorldUnlocked(w.id);
                bool selected = _selectedTradeWorldId == w.id;
                string capturedWorldId = w.id;
                string shortName = w.name.Split(',')[0] + (unlocked ? "" : $" (Lv.{w.unlockCitadelLevel})");
                Color bg = selected ? BtnBlue : new Color(0.54f, 0.44f, 0.34f, 1f);
                CreateChildButton(tabRow.transform, shortName, bg, true, () =>
                {
                    _selectedTradeWorldId = capturedWorldId;
                    _stagedCargo.Clear();
                    AutoFillDefaultEscortIfEmpty();
                    RebuildActivePopupContent();
                    RefreshPopupLiveStatusText();
                });
            }

            TradingWorldDefinition activeWorld = market.GetWorldDefinition(_selectedTradeWorldId);
            WorldMarketRuntimeState worldState = market.GetWorldState(_selectedTradeWorldId);
            if (activeWorld == null || worldState == null)
            {
                return;
            }

            AddSectionHeader($"{activeWorld.name}  •  PP {activeWorld.travelTimeSeconds}d  |  Min/Aman Power: {activeWorld.minEscortPower}/{activeWorld.recommendedEscortPower}");

            AddSectionHeader("1. Muat Komoditas Ekspor ke Airship");
            for (int i = 0; i < worldState.exportQuotes.Count; i++)
            {
                WorldExportQuote q = worldState.exportQuotes[i];
                ItemDefinition itemDef = EconomyDatabase.Instance.GetItem(q.itemId);
                string itemName = itemDef != null ? itemDef.name : q.itemId;
                int owned = inv != null ? inv.GetItemCount(q.itemId) : 0;
                int staged = GetDictValue(_stagedCargo, q.itemId);
                string hotTag = q.isHotDemand ? " <color=#C94A18>[PERMINTAAN TINGGI!]</color>" : "";
                string info = $"<b>{itemName}</b>{hotTag} — <b>{q.unitPriceCoins} Koin</b>/unit ({q.currentMultiplier:F2}x)\nStok Gudang: {owned}   •   Dimuat ke Kargo: <b>{staged}</b>";

                string capturedItemId = q.itemId;
                AddCounterRow(
                    info,
                    staged > 0,
                    staged < owned,
                    () =>
                    {
                        SetDictValue(_stagedCargo, capturedItemId, staged - 1);
                        RebuildActivePopupContent();
                    },
                    () =>
                    {
                        SetDictValue(_stagedCargo, capturedItemId, staged + 1);
                        RebuildActivePopupContent();
                    });
            }

            AddSectionHeader("2. Tugaskan Pasukan Pengawal Airship (Wajib)");
            IReadOnlyList<UnitData> units = UnitCatalog.GetAllUnits();
            for (int i = 0; i < units.Count; i++)
            {
                UnitData u = units[i];
                int available = barracks != null ? barracks.GetAvailableCount(u.unitId) : 0;
                int staged = Mathf.Min(available, GetDictValue(_stagedEscort, u.unitId));
                SetDictValue(_stagedEscort, u.unitId, staged);

                string info = $"<b>{u.displayName}</b> (Power {u.combatPower})   •   Siaga: {available}  |  Mengawal: <b>{staged}</b>";
                string capturedUnitId = u.unitId;
                AddCounterRow(
                    info,
                    staged > 0,
                    staged < available,
                    () =>
                    {
                        SetDictValue(_stagedEscort, capturedUnitId, staged - 1);
                        RebuildActivePopupContent();
                    },
                    () =>
                    {
                        SetDictValue(_stagedEscort, capturedUnitId, staged + 1);
                        RebuildActivePopupContent();
                    });
            }

            List<ItemAmount> cargoList = BuildItemList(_stagedCargo);
            List<UnitAmount> escortList = BuildUnitList(_stagedEscort);
            bool canDispatch = portal.CanDispatchCaravan(
                _selectedTradeWorldId,
                cargoList,
                escortList,
                out int escortPower,
                out float ambushRisk,
                out int estPayout,
                out string dispatchReason);

            string summary = canDispatch
                ? $"Estimasi Hasil: {estPayout} Koin (+{activeWorld.xpRewardPerTrade} XP)  •  Pengawal Pwr {escortPower}  •  Risiko Sergap {Mathf.RoundToInt(ambushRisk * 100f)}%"
                : $"Syarat keberangkatan: {dispatchReason}";
            AddSectionHeader(summary);

            AddFullWidthButton(
                $"Berangkatkan Airship ke {activeWorld.name.Split(',')[0]} (+{estPayout} Koin)",
                BtnGreen,
                canDispatch,
                () =>
                {
                    if (portal.TryDispatchCaravan(_selectedTradeWorldId, cargoList, escortList))
                    {
                        ProceduralSfxManager.Play(SfxType.UpgradeFanfare);
                        _stagedCargo.Clear();
                        _stagedEscort.Clear();
                        ShowToast($"Airship dagang lepas landas menuju {activeWorld.name.Split(',')[0]}!");
                        RebuildActivePopupContent();
                        RefreshPopupLiveStatusText();
                    }
                });

            AddSectionHeader("3. Impor Material Langka Dunia Ini (Masuk Barn)");
            for (int i = 0; i < worldState.importStocks.Count; i++)
            {
                WorldImportStock imp = worldState.importStocks[i];
                ItemDefinition itemDef = EconomyDatabase.Instance.GetItem(imp.itemId);
                string itemName = itemDef != null ? itemDef.name : imp.itemId;
                bool canBuy = market.CanBuyImport(_selectedTradeWorldId, imp.itemId, 1, out string buyReason);
                string info = $"<b>{itemName}</b> — Harga {imp.importPriceCoins} Koin\nStok Pedagang: {imp.remainingStock}/{imp.maxStock}  |  Min Citadel Lv.{imp.unlockCitadelLevel}";
                if (!canBuy && !string.IsNullOrEmpty(buyReason))
                {
                    info += $"\n<color=#B83228>• {buyReason}</color>";
                }

                string capturedImpId = imp.itemId;
                AddActionRow(info, "Beli", canBuy, BtnAmber, () =>
                {
                    if (market.TryBuyImport(_selectedTradeWorldId, capturedImpId, 1))
                    {
                        ProceduralSfxManager.Play(SfxType.Coin);
                        ShowToast($"Impor +1 {itemName} disimpan ke Barn!");
                        RebuildActivePopupContent();
                    }
                }, UiIconType.Gem);
            }

            AddFullWidthButton("Perbarui Siklus Harga Pasar (Simulasi Rotasi)", BtnBlue, true, () =>
            {
                market.ForceRotateMarket();
                RebuildActivePopupContent();
                RefreshPopupLiveStatusText();
            });
        }

        private void BuildDiplomacyWorldTab(DiplomacyAndPoliticsEngine pol)
        {
            int myPower = pol.GetPlayerDiplomaticPower();
            AddSectionHeader($"Peta Diplomasi Kerajaan — Daya Tangkal Militer & Bentengmu: {myPower}  •  Stabilitas: {pol.KingdomStability}%");

            IReadOnlyList<AiFactionState> factions = pol.AiFactions;
            for (int i = 0; i < factions.Count; i++)
            {
                AiFactionState f = factions[i];
                string capturedId = f.id;
                bool contacted = pol.IsFactionContacted(f);
                string stanceTag = DiplomacyAndPoliticsEngine.GetStanceLabel(f.stance);
                string relColor = f.relationScore >= 15 ? "#1F7A28" : (f.relationScore <= -15 ? "#B83228" : "#444444");
                string relSign = f.relationScore >= 0 ? "+" : "";

                if (!contacted)
                {
                    AddActionRow(
                        $"<b>{f.displayName}</b> ({f.realmOrigin})\n{f.archetype}\n<color=#7A541C>Belum Terjangkau — Bangun <b>Gerbang Lift Bawah Tanah</b> di tab Benteng & Era 0 untuk membuka kontak!</color>",
                        "Terkunci",
                        false,
                        BtnSlate,
                        null,
                        UiIconType.Portal);
                    continue;
                }

                string breakdown = pol.GetRelationBreakdown(f);
                string headerInfo =
                    $"<b>{f.displayName}</b> ({f.realmOrigin})  •  {stanceTag}  •  Relasi: <color={relColor}><b>{relSign}{f.relationScore}</b></color>\n" +
                    $"{f.archetype}  |  Militer: <b>{f.militaryStrength}</b>  |  Wilayah: <b>{f.territoryCount}</b>\n" +
                    $"<color=#4A4035>{breakdown}</color>";

                AddActionRow(headerInfo, "Hadiah (-120)", true, BtnBlue, () =>
                {
                    pol.SendDiplomaticGift(capturedId, out string msg);
                    ShowToast(msg, 2.6f);
                    RebuildActivePopupContent();
                }, UiIconType.Coin);

                GameObject actRow = CreateHorizontalRow(38f);
                if (f.stance == DiplomaticStance.AtWar)
                {
                    CreateChildButton(actRow.transform, "Negosiasi Perjanjian Damai", BtnGreen, true, () =>
                    {
                        pol.NegotiatePeaceTreaty(capturedId, out string msg);
                        ShowToast(msg, 2.8f);
                        RebuildActivePopupContent();
                    }).GetComponent<LayoutElement>().flexibleWidth = 1f;
                }
                else
                {
                    CreateChildButton(actRow.transform, f.hasTradePact ? "Putus Dagang" : "Perjanjian Dagang", f.hasTradePact ? BtnSlate : BtnGreen, true, () =>
                    {
                        pol.ToggleTradeAgreement(capturedId, out string msg);
                        ShowToast(msg, 2.6f);
                        RebuildActivePopupContent();
                    }).GetComponent<LayoutElement>().flexibleWidth = 1f;

                    CreateChildButton(actRow.transform, f.hasNonAggressionPact ? "Batal Non-Agresi" : "Non-Agresi", f.hasNonAggressionPact ? BtnSlate : BtnBlue, true, () =>
                    {
                        pol.ToggleNonAggressionPact(capturedId, out string msg);
                        ShowToast(msg, 2.6f);
                        RebuildActivePopupContent();
                    }).GetComponent<LayoutElement>().flexibleWidth = 1f;

                    CreateChildButton(actRow.transform, f.hasDefensiveAlliance ? "Sekutu Aktif" : "Aliansi (+50)", f.hasDefensiveAlliance ? BtnGreen : BtnAmber, !f.hasDefensiveAlliance, () =>
                    {
                        pol.ProposeDefensiveAlliance(capturedId, out string msg);
                        ShowToast(msg, 2.8f);
                        RebuildActivePopupContent();
                    }).GetComponent<LayoutElement>().flexibleWidth = 1f;

                    CreateChildButton(actRow.transform, f.stance == DiplomaticStance.Vassal ? "Vassal" : "Tuntut Vassal", BtnAmber, f.stance != DiplomaticStance.Vassal, () =>
                    {
                        pol.DemandVassalization(capturedId, out string msg);
                        ShowToast(msg, 2.8f);
                        RebuildActivePopupContent();
                    }).GetComponent<LayoutElement>().flexibleWidth = 1f;

                    CreateChildButton(actRow.transform, f.isEmbargoed ? "Cabut Embargo" : "Embargo", BtnSlate, true, () =>
                    {
                        pol.ToggleTradeEmbargo(capturedId, out string msg);
                        ShowToast(msg, 2.6f);
                        RebuildActivePopupContent();
                    }).GetComponent<LayoutElement>().flexibleWidth = 1f;

                    CreateChildButton(actRow.transform, "Deklarasi Perang!", BtnCrimson, true, () =>
                    {
                        pol.DeclareWar(capturedId, "Klaim Hegemoni Lembah", out string msg);
                        ShowToast(msg, 3.0f);
                        RebuildActivePopupContent();
                    }).GetComponent<LayoutElement>().flexibleWidth = 1f;
                }
            }
        }

        private void BuildInternalCouncilAndEdictsTab(DiplomacyAndPoliticsEngine pol)
        {
            string stabStatus = pol.KingdomStability >= 70 ? "<color=#1F7A28><b>Stabil</b></color>" : (pol.KingdomStability >= 45 ? "<color=#C77812><b>Gelisah</b></color>" : "<color=#B83228><b>Risiko Pemberontakan!</b></color>");
            AddSectionHeader($"Dewan Politik Dalam Negeri — Stabilitas Kerajaan: {pol.KingdomStability}% ({stabStatus})");

            IReadOnlyList<InternalCouncilFaction> council = pol.Council;
            for (int i = 0; i < council.Count; i++)
            {
                InternalCouncilFaction c = council[i];
                string col = c.approval >= 65 ? "#1F7A28" : (c.approval >= 45 ? "#C77812" : "#B83228");
                AddActionRow(
                    $"<b>{c.displayName}</b>  •  Kepuasan: <color={col}><b>{c.approval}%</b></color>\nAspirasi: {c.mainDesire}",
                    c.approval >= 65 ? "Loyal" : "Waspada",
                    false,
                    c.approval >= 65 ? BtnGreen : BtnAmber,
                    null,
                    UiIconType.Shield);
            }

            AddSectionHeader("Hukum Kerajaan (Kingdom Edicts ala Stellaris — Klik untuk Sahkan / Cabut)");
            KingdomEdictType[] allEdicts =
            {
                KingdomEdictType.FreeTradeCharter,
                KingdomEdictType.MartialConscription,
                KingdomEdictType.GranarySubsidy,
                KingdomEdictType.ArcaneResearchGrant
            };
            for (int i = 0; i < allEdicts.Length; i++)
            {
                KingdomEdictType capturedEdict = allEdicts[i];
                bool active = pol.IsEdictActive(capturedEdict);
                AddActionRow(
                    $"<b>{DiplomacyAndPoliticsEngine.GetEdictLabel(capturedEdict)}</b>\nStatus: {(active ? "<color=#1F7A28><b>AKTIF BERLAKU</b></color>" : "Belum disahkan")}",
                    active ? "Cabut" : "Sahkan",
                    true,
                    active ? BtnSlate : BtnBlue,
                    () =>
                    {
                        pol.ToggleEdict(capturedEdict, out string msg);
                        ProceduralSfxManager.Play(SfxType.Collect);
                        ShowToast(msg, 2.4f);
                        RebuildActivePopupContent();
                    },
                    UiIconType.Shield);
            }

            AddSectionHeader("Event Narasi & Sidang Dewan (Keputusan Bercabang)");
            if (pol.HasActiveEvent && pol.ActiveEvent != null)
            {
                PoliticalNarrativeEvent ev = pol.ActiveEvent;
                AddActionRow($"<b>[EVENT AKTIF] {ev.title}</b>\n{ev.description}", "Putuskan", false, BtnAmber, null, UiIconType.Portal);
                AddFullWidthButton($"Opsi A: {ev.optionALabel}", BtnBlue, true, () =>
                {
                    pol.ResolveActiveEvent(0, out string res);
                    ProceduralSfxManager.Play(SfxType.Collect);
                    ShowToast(res, 3.0f);
                    RebuildActivePopupContent();
                });
                AddFullWidthButton($"Opsi B: {ev.optionBLabel}", BtnAmber, true, () =>
                {
                    pol.ResolveActiveEvent(1, out string res);
                    ProceduralSfxManager.Play(SfxType.Collect);
                    ShowToast(res, 3.0f);
                    RebuildActivePopupContent();
                });
                AddFullWidthButton($"Opsi C: {ev.optionCLabel}", BtnGreen, true, () =>
                {
                    pol.ResolveActiveEvent(2, out string res);
                    ProceduralSfxManager.Play(SfxType.Collect);
                    ShowToast(res, 3.0f);
                    RebuildActivePopupContent();
                });
            }
            else
            {
                AddActionRow(
                    $"Belum ada krisis mendesak di meja Dewan (siklus politik berikutnya: {Mathf.CeilToInt(pol.SecondsUntilNextCycle)} detik).",
                    "Panggil Sidang",
                    true,
                    BtnBlue,
                    () =>
                    {
                        pol.TriggerNextNarrativeEvent();
                        ShowToast("Utusan baru tiba di aula Dewan Kerajaan!", 2.4f);
                        RebuildActivePopupContent();
                    },
                    UiIconType.Portal);
            }
        }

        private void BuildCivilizationContent()
        {
            DiplomacyAndPoliticsEngine pol = DiplomacyAndPoliticsEngine.Instance;
            if (pol == null)
            {
                GameObject gs = GameObject.Find("GameSystems");
                pol = (gs != null ? gs : gameObject).AddComponent<DiplomacyAndPoliticsEngine>();
            }

            // 3-Tab Fase 4 di Panel Kerajaan [C] / [K]
            GameObject civTabs = CreateHorizontalRow(44f);
            string[] civTabNames = { "Citadel & Lahan", "Diplomasi Dunia [K]", "Dewan, Edict & Event" };
            for (int t = 0; t < civTabNames.Length; t++)
            {
                int captured = t;
                GameObject btn = CreateChildButton(
                    civTabs.transform,
                    civTabNames[t],
                    _civSubTab == t ? BtnBlue : BtnSlate,
                    true,
                    () =>
                    {
                        _civSubTab = captured;
                        RebuildActivePopupContent();
                    });
                btn.GetComponent<LayoutElement>().flexibleWidth = 1f;
            }

            if (_civSubTab == 1 && pol != null)
            {
                BuildDiplomacyWorldTab(pol);
                return;
            }
            if (_civSubTab == 2 && pol != null)
            {
                BuildInternalCouncilAndEdictsTab(pol);
                return;
            }

            CivilizationManager civ = CivilizationManager.Instance;
            LandExpansion expansion = LandExpansion.Instance;
            InventoryManager inv = InventoryManager.Instance;

            if (civ != null)
            {
                AddSectionHeader("Pusat Kerajaan — Citadel (Town Hall)");
                if (civ.NextLevelDef != null)
                {
                    CivilizationLevelDefinition next = civ.NextLevelDef;
                    bool canUp = civ.CanUpgradeCitadel(out string failReason);
                    string info = $"<b>Citadel Lv.{civ.CitadelLevel} -> Lv.{next.level}</b>\nBatas Ladang: {next.maxCropPlots}  |  Max Cottage: {next.maxCottages}  |  Populasi Dasar: {next.basePopulation}\n" +
                                  $"Syarat: XP {civ.CurrentXp}/{next.requiredXp}  •  {next.upgradeCostCoins} Koin  •  {FormatItemCostsRich(next.upgradeMaterials, inv)}";
                    if (!canUp && !string.IsNullOrEmpty(failReason))
                    {
                        info += $"\n<color=#B83228>• {failReason}</color>";
                    }

                    AddActionRow(info, "Upgrade", canUp, BtnGreen, () =>
                    {
                        if (civ.TryUpgradeCitadel())
                        {
                            ShowToast($"Selamat! Citadel meningkat ke Level {civ.CitadelLevel}!");
                            RebuildActivePopupContent();
                            RefreshPopupLiveStatusText();
                        }
                    }, UiIconType.Shield);
                }
                else
                {
                    AddSectionHeader("Citadel telah mencapai kemegahan tertinggi (Level Maksimal)!");
                }

                AddSectionHeader("Peningkatan Kapasitas Gudang & Fasilitas");
                AddBuildingUpgradeButton(civ, inv, CivilizationManager.SiloBuildingKey, "+25 Kapasitas Silo", UiIconType.Wheat);
                AddBuildingUpgradeButton(civ, inv, CivilizationManager.BarnBuildingKey, "+30 Kapasitas Barn", UiIconType.Barn);
                AddBuildingUpgradeButton(civ, inv, CivilizationManager.BarracksBuildingKey, "+1 Slot Latih Barak", UiIconType.Sword);
                AddBuildingUpgradeButton(civ, inv, CivilizationManager.PortalBuildingKey, "+1 Armada Airship", UiIconType.Portal);
            }

            if (expansion != null)
            {
                AddSectionHeader("Pembukaan Wilayah Lembah Baru");
                var zones = expansion.Zones;
                for (int i = 0; i < zones.Count; i++)
                {
                    ExpansionZoneConfig z = zones[i];
                    if (z.isUnlocked)
                    {
                        AddActionRow($"<b>{z.displayName}</b> ({z.gridSize.x}x{z.gridSize.y} petak) — Wilayah sudah terbuka", "Terbuka", false, BtnSlate, null, UiIconType.Shield);
                    }
                    else
                    {
                        bool canUnlock = expansion.CanUnlockZone(z.zoneId, out string failReason);
                        string info = $"<b>{z.displayName}</b> ({z.gridSize.x}x{z.gridSize.y} petak, Min Lv.{z.unlockCitadelLevel})\nBiaya Buka: {z.unlockCostCoins} Koin  •  {FormatItemCostsRich(z.requiredMaterials, inv)}";
                        if (!canUnlock && !string.IsNullOrEmpty(failReason))
                        {
                            info += $"\n<color=#B83228>• {failReason}</color>";
                        }

                        string capturedZoneId = z.zoneId;
                        AddActionRow(info, "Buka", canUnlock, BtnAmber, () =>
                        {
                            if (expansion.TryUnlockZone(capturedZoneId))
                            {
                                ShowToast($"Wilayah {z.displayName} terbuka untuk pembangunan!");
                                RebuildActivePopupContent();
                            }
                        }, UiIconType.Hammer);
                    }
                }
            }
        }

        private void BuildBuildMenuContent()
        {
            if (_gridManager == null)
            {
                AddSectionHeader("GridManager belum terhubung.");
                return;
            }

            // Tab Kategori Interaktif (25 Bangunan + Sistem Tembok Bebas & Era 0!)
            GameObject tabRow = CreateHorizontalRow(46f);
            string[] tabTitles = { "Semua (25)", "Pertanian & Kincir", "Tambang & Tempa", "Mesin Olahan", "Kota & Kastil", "Benteng & Era 0" };
            for (int t = 0; t < tabTitles.Length; t++)
            {
                int capturedTab = t;
                bool active = _buildCategoryFilter == t;
                GameObject tabBtn = CreateChildButton(
                    tabRow.transform,
                    tabTitles[t],
                    active ? BtnBlue : BtnSlate,
                    true,
                    () =>
                    {
                        _buildCategoryFilter = capturedTab;
                        RebuildActivePopupContent();
                    });
                tabBtn.GetComponent<LayoutElement>().flexibleWidth = 1f;
            }

            if (_buildCategoryFilter == 0 || _buildCategoryFilter == 1)
            {
                AddSectionHeader("Pertanian Terasering, Peternakan & Kincir Raya (Ukuran 1x1 – 3x3)");
                Transform row = CreateTwoColumnRow();
                AddPlaceableMenuOption("crop_plot", "Petak Ladang & Sawah Terasering (1x1)", "Gratis  •  <color=#1F7A28><b>[Terasering Otomatis]</b></color> Miring mengikuti bukit & sengkedan batu", UiIconType.Wheat, row);
                AddPlaceableMenuOption("bld_gryphon_coop", "Feather-Gryphon Coop (2x2)", "110 Koin  •  <color=#1D5B8C><b>[Adaptif Lereng]</b></color> Kandang peternakan Gryphon beratap sirap", UiIconType.Barn, row);

                Transform rowW = CreateTwoColumnRow();
                AddPlaceableMenuOption("bld_grand_windmill", "Kincir Angin Raya (3x3)", "260 Koin  •  Menara kincir gandum 3 tingkat dengan baling-baling raksasa berputar", UiIconType.Wheat, rowW);
                AddPlaceableMenuOption("bld_stone_well", "Sumur Batu Desa (1x1)", "45 Koin  •  Sumur mata air pegunungan mungil untuk sudut ladang & taman", UiIconType.Gem, rowW);
            }

            if (_buildCategoryFilter == 0 || _buildCategoryFilter == 2)
            {
                AddSectionHeader("Pertambangan 5 Bijih & Penempaan Senjata/Armor (Ukuran 2x2 – 4x3)");
                Transform rowM1 = CreateTwoColumnRow();
                AddPlaceableMenuOption(MiningAndSmithingManager.MineShaftBuildingId, "Pos Terowongan Tambang (2x2)", "150 Koin  •  <b>[Tambang Pasif]</b> Menggali Copper, Iron & Silver Ore otomatis", UiIconType.Pickaxe, rowM1);
                AddPlaceableMenuOption(MiningAndSmithingManager.DeepQuarryBuildingId, "Penggali Tambang Dalam (4x3)", "380 Koin  •  <b>[Tambang Raksasa]</b> Menara derek penggali Silver, Gold & Mythril Crystal!", UiIconType.Pickaxe, rowM1);

                Transform rowM2 = CreateTwoColumnRow();
                AddPlaceableMenuOption(MiningAndSmithingManager.OreSmelterBuildingId, "Tungku Peleburan Bijih (3x2)", "240 Koin  •  <b>[+25% Kecepatan Tempa]</b> Tungku ganda pelebur logam mulia", UiIconType.Anvil, rowM2);
                AddPlaceableMenuOption(MiningAndSmithingManager.ArmorSmithyBuildingId, "Bengkel Senjata & Armor (3x3)", "320 Koin  •  <b>[+35% Kecepatan Tempa]</b> Aula pandai besi senjata & zirah kerajaan", UiIconType.Anvil, rowM2);
            }

            if (_buildCategoryFilter == 0 || _buildCategoryFilter == 3)
            {
                AddSectionHeader("Mesin Pengolahan Hasil Panen & Alkimia (Ukuran 2x2 – 3x2)");
                Transform rowA = CreateTwoColumnRow();
                AddPlaceableMenuOption("bld_mana_bakery", "Mana Bakery & Kincir (2x2)", "120 Koin  •  Butuh 2 Pekerja  •  Membuat Roti Mana & Ransum Tempur", UiIconType.Barn, rowA);
                AddPlaceableMenuOption("bld_arcane_apothecary", "Arcane Apothecary (2x2)", "220 Koin + 2 Skywood Timber  •  Butuh 2 Pekerja  •  Meracik Potion & Salve", UiIconType.Gem, rowA);
                Transform rowB = CreateTwoColumnRow();
                AddPlaceableMenuOption("bld_runic_forge", "Runic Forge Smithy (3x2)", "280 Koin + 2 Iron Ore  •  Butuh 3 Pekerja  •  Menempa Runic Blade & Perbekalan", UiIconType.Hammer, rowB);
                AddPlaceableMenuOption("bld_canal_watermill_bakery", "Canal Watermill & Bakery (3x2)", "160 Koin  •  Kincir Air & Tungku Bata  •  Mengolah Roti Kerajaan & Spiced Bread", UiIconType.Barn, rowB);

                Transform rowC = CreateTwoColumnRow();
                AddPlaceableMenuOption("bld_apothecary_conservatory", "Apothecary Conservatory (2x2)", "240 Koin + 2 Timber  •  Kubah Kaca Patri  •  Meracik Vitality Elixir & Pakan", UiIconType.Gem, rowC);
                AddPlaceableMenuOption("bld_aether_beast_sanctuary", "Aether Beast Sanctuary (3x3)", "300 Koin + 2 Timber  •  Pelihara Makhluk Fantasi untuk Bulu Gryphon & Lumut Rune", UiIconType.Shield, rowC);

                Transform rowD = CreateTwoColumnRow();
                AddPlaceableMenuOption("bld_scholars_relic_archive", "Scholar's Relic Archive (2x2)", "360 Koin + 2 Iron Ore  •  Menara Riset Relik  •  +15% Kecepatan Tempa & Ekstrak Embun", UiIconType.Sword, rowD);
            }

            if (_buildCategoryFilter == 0 || _buildCategoryFilter == 4)
            {
                AddSectionHeader("Pemukiman, Benteng & Kastil Bangsawan (Ukuran 1x1 – 4x4)");
                Transform row1 = CreateTwoColumnRow();
                AddPlaceableMenuOption(CivilizationManager.CottageObjectId, "Peasant Cottage (2x2)", "100 Koin + 2 Skywood Timber  •  <b>+6 Populasi</b>  •  <color=#1D5B8C><b>[Fondasi Tebing]</b></color>", UiIconType.Population, row1);
                AddPlaceableMenuOption("bld_townhouse", "Merchant Townhouse (2x2)", "140 Koin  •  <b>+4 Populasi</b>  •  Rumah bertingkat batu slate-biru & kayu medieval", UiIconType.Population, row1);

                Transform row2 = CreateTwoColumnRow();
                AddPlaceableMenuOption("bld_grand_manor", "Kastil Bangsawan Raya (4x4)", "480 Koin  •  <color=#1F7A28><b>+14 Populasi Kerajaan!</b></color>  •  Istana bermenara kembar megah", UiIconType.Shield, row2);
                AddPlaceableMenuOption("bld_tavern", "Guildhall & Tavern Inn (3x2)", "200 Koin  •  Penginapan besar beratap ganda untuk pelancong & ksatria", UiIconType.Shield, row2);

                Transform row3 = CreateTwoColumnRow();
                AddPlaceableMenuOption("bld_watchtower", "Menara Penjaga Tebing (2x2)", "160 Koin  •  Menara batu tinggi cocok di bibir tebing plateau", UiIconType.Sword, row3);
                AddPlaceableMenuOption("bld_market_stall", "Kios Pasar Alun-Alun (2x1)", "60 Koin  •  Lapak tenda kain pedagang desa", UiIconType.Coin, row3);

                Transform row4 = CreateTwoColumnRow();
                AddPlaceableMenuOption("bld_fountain", "Air Mancur Alun-Alun (2x2)", "80 Koin  •  Kolam batu bundar penghias taman & persimpangan", UiIconType.Gem, row4);
            }

            if (_buildCategoryFilter == 0 || _buildCategoryFilter == 5)
            {
                AddSectionHeader("Tembok Bebas [V], Gerbang [H], Jembatan Manual [J], Bajak & Irigasi [L/U] & Era 0–3");
                GameObject fortCtrlRow = CreateHorizontalRow(44f);
                CreateChildButton(fortCtrlRow.transform, "Tarik Palisade Kayu [V]", BtnAmber, true, () =>
                {
                    ClosePopup();
                    ModularWallBuilder.Instance?.StartWallDrawing(WallStylePreset.WoodPalisade);
                }).GetComponent<LayoutElement>().flexibleWidth = 1f;
                CreateChildButton(fortCtrlRow.transform, "Tarik Tembok Batu [V]", BtnBlue, true, () =>
                {
                    ClosePopup();
                    ModularWallBuilder.Instance?.StartWallDrawing(WallStylePreset.StoneCurtain);
                }).GetComponent<LayoutElement>().flexibleWidth = 1f;
                CreateChildButton(fortCtrlRow.transform, "Pasang Gerbang [H]", BtnGreen, true, () =>
                {
                    ClosePopup();
                    ModularWallBuilder.Instance?.StartGateUpgradeMode();
                }).GetComponent<LayoutElement>().flexibleWidth = 1f;

                GameObject bridgeCtrlRow = CreateHorizontalRow(42f);
                CreateChildButton(bridgeCtrlRow.transform, "Jembatan Kayu [J]", BtnAmber, true, () =>
                {
                    ClosePopup();
                    ModularBridgeBuilder b = ModularBridgeBuilder.Instance;
                    if (b == null) { GameObject gs = GameObject.Find("GameSystems"); b = (gs != null ? gs : gameObject).AddComponent<ModularBridgeBuilder>(); }
                    b.StartBridgeDrawing(BridgeStylePreset.WoodFrontier, BridgeWidthPreset.Medium);
                }).GetComponent<LayoutElement>().flexibleWidth = 1f;
                CreateChildButton(bridgeCtrlRow.transform, "Jembatan Batu [J]", BtnBlue, true, () =>
                {
                    ClosePopup();
                    ModularBridgeBuilder b = ModularBridgeBuilder.Instance;
                    if (b == null) { GameObject gs = GameObject.Find("GameSystems"); b = (gs != null ? gs : gameObject).AddComponent<ModularBridgeBuilder>(); }
                    b.StartBridgeDrawing(BridgeStylePreset.StoneArch, BridgeWidthPreset.Medium);
                }).GetComponent<LayoutElement>().flexibleWidth = 1f;
                CreateChildButton(bridgeCtrlRow.transform, "Grand Viaduct Lebar [J]", BtnGreen, true, () =>
                {
                    ClosePopup();
                    ModularBridgeBuilder b = ModularBridgeBuilder.Instance;
                    if (b == null) { GameObject gs = GameObject.Find("GameSystems"); b = (gs != null ? gs : gameObject).AddComponent<ModularBridgeBuilder>(); }
                    b.StartBridgeDrawing(BridgeStylePreset.GrandViaduct, BridgeWidthPreset.Wide);
                }).GetComponent<LayoutElement>().flexibleWidth = 1f;

                GameObject farmCtrlRow = CreateHorizontalRow(42f);
                CreateChildButton(farmCtrlRow.transform, "Bajak Lahan Bebas [L]", BtnGreen, true, () =>
                {
                    ClosePopup();
                    RealLifeFarmingSystem f = RealLifeFarmingSystem.Instance;
                    if (f == null) { GameObject gs = GameObject.Find("GameSystems"); f = (gs != null ? gs : gameObject).AddComponent<RealLifeFarmingSystem>(); }
                    f.StartPlowMode();
                }).GetComponent<LayoutElement>().flexibleWidth = 1f;
                CreateChildButton(farmCtrlRow.transform, "Gali Kanal Irigasi [U]", BtnBlue, true, () =>
                {
                    ClosePopup();
                    RealLifeFarmingSystem f = RealLifeFarmingSystem.Instance;
                    if (f == null) { GameObject gs = GameObject.Find("GameSystems"); f = (gs != null ? gs : gameObject).AddComponent<RealLifeFarmingSystem>(); }
                    f.StartCanalDigMode();
                }).GetComponent<LayoutElement>().flexibleWidth = 1f;

                GameObject envCtrlRow = CreateHorizontalRow(42f);
                CreateChildButton(envCtrlRow.transform, "Ganti Siang / Malam [F6]", BtnSlate, true, () =>
                {
                    Bg3AtmosphereAndSeasonController.Instance?.CycleTimeOfDay();
                }).GetComponent<LayoutElement>().flexibleWidth = 1f;
                CreateChildButton(envCtrlRow.transform, "Ganti 4 Musim [F7]", BtnSlate, true, () =>
                {
                    Bg3AtmosphereAndSeasonController.Instance?.CycleSeason();
                }).GetComponent<LayoutElement>().flexibleWidth = 1f;

                Transform rowE1 = CreateTwoColumnRow();
                AddPlaceableMenuOption("bld_campfire_hub", "Api Unggun Perintis (1x1)", "15 Koin  •  Titik kumpul Era 0 Nomad & penerangan malam hangat", UiIconType.Gem, rowE1);
                AddPlaceableMenuOption("bld_nomad_tent", "Tenda Perintis Nomad (2x2)", "25 Koin  •  <b>+3 Populasi</b>  •  Hunian awal membangun peradaban dari 0", UiIconType.Population, rowE1);

                Transform rowE2 = CreateTwoColumnRow();
                AddPlaceableMenuOption("bld_woodcutter_camp", "Kemah Penebang Kayu (2x2)", "40 Koin  •  Pos pemotongan kayu hutan Era 0–1 untuk palisade & rumah", UiIconType.Hammer, rowE2);
                AddPlaceableMenuOption("bld_hunter_lodge", "Pondok Pemburu Rimba (2x2)", "55 Koin  •  Pasokan daging & kulit hutan untuk penduduk awal", UiIconType.Sword, rowE2);

                Transform rowE3 = CreateTwoColumnRow();
                AddPlaceableMenuOption("bld_stone_dock", "Dermaga Pelabuhan Batu (3x2)", "180 Koin  •  Pelabuhan kapal niaga sungai & ekspor maritim", UiIconType.Coin, rowE3);
                AddPlaceableMenuOption("bld_guild_bank", "Balai Bank & Serikat Dagang (3x3)", "340 Koin  •  Pusat kas kerajaan, pinjaman & bursa dagang Era 2–3", UiIconType.Coin, rowE3);

                Transform rowE4 = CreateTwoColumnRow();
                AddPlaceableMenuOption("bld_dwarven_gate", "Gerbang Lift Bawah Tanah (3x3)", "520 Koin  •  Akses menuju Dunia Gua Lapisan 2 (Underdark Caverns)", UiIconType.Portal, rowE4);
            }

            AddSectionHeader("Mode Uji Cepat (Developer Sandbox)");
            AddFullWidthButton("+ Tambah Paket Modal Uji Coba (+800 Koin, +300 XP, 5 Bijih Tambang & Kayu)", BtnAmber, true, () =>
            {
                InventoryManager inv = InventoryManager.Instance;
                if (inv != null)
                {
                    inv.AddCoins(800);
                    inv.AddXp(300);
                    inv.TryAddItem("item_sunwheat", 6);
                    inv.TryAddItem("item_copper_ore", 6);
                    inv.TryAddItem("item_iron_ore", 6);
                    inv.TryAddItem("item_silver_ore", 5);
                    inv.TryAddItem("item_gold_ore", 4);
                    inv.TryAddItem("item_mythril_ore", 4);
                    inv.TryAddItem("item_skywood_timber", 6);
                    inv.TryAddItem("item_frost_crystal", 4);
                    inv.TryAddItem("item_astral_deed", 2);
                    ProceduralSfxManager.Play(SfxType.Collect);
                    ShowToast("Paket koin & 5 material tambang ditambahkan ke Silo & Barn!");
                    RefreshTopHud();
                    RebuildActivePopupContent();
                }
            });
        }

        private void BuildMiningSmithingContent()
        {
            MiningAndSmithingManager ms = MiningAndSmithingManager.Instance;
            InventoryManager inv = InventoryManager.Instance;
            if (ms == null || inv == null)
            {
                AddSectionHeader("Sistem Pertambangan & Penempaan belum siap.");
                return;
            }

            // 1. Ringkasan Stok 5 Material Pertambangan + Aksi Cepat ke Gua Kristal
            int copper = inv.GetItemCount("item_copper_ore");
            int iron = inv.GetItemCount("item_iron_ore");
            int silver = inv.GetItemCount("item_silver_ore");
            int gold = inv.GetItemCount("item_gold_ore");
            int mythril = inv.GetItemCount("item_mythril_ore");

            AddSectionHeader($"Stok 5 Material Tambang di Barn  •  Copper: {copper}  |  Iron: {iron}  |  Silver: {silver}  |  Gold: {gold}  |  Mythril: {mythril}");

            GameObject topActions = CreateHorizontalRow(46f);
            GameObject jumpCaveBtn = CreateChildButton(
                topActions.transform,
                "Kamera ke Gua Kristal Tambang (-36, 72)",
                BtnBlue,
                true,
                () =>
                {
                    ClosePopup();
                    IsometricCameraController cam = FindAnyObjectByType<IsometricCameraController>();
                    cam?.FocusOnWorldPoint(new Vector3(-36f, 0f, 72f), instant: false);
                    ShowToast("Klik urat kristal berwarna di dalam & depan Gua untuk menambang langsung!", 3.0f);
                });
            jumpCaveBtn.GetComponent<LayoutElement>().flexibleWidth = 1f;

            bool canProspect = inv.CanAffordCoins(25) && inv.BarnFreeSpace >= 2;
            GameObject prospectBtn = CreateChildButton(
                topActions.transform,
                "Ekspedisi Gali Cepat (25 Koin -> +2..3 Bijih Acak)",
                BtnAmber,
                canProspect,
                () =>
                {
                    if (!inv.TrySpendCoins(25)) return;
                    string[] pool = { "item_copper_ore", "item_iron_ore", "item_silver_ore", "item_gold_ore", "item_mythril_ore" };
                    int roll = UnityEngine.Random.Range(0, 100);
                    string picked = roll < 30 ? pool[0] : (roll < 56 ? pool[1] : (roll < 76 ? pool[2] : (roll < 91 ? pool[3] : pool[4])));
                    int qty = picked == "item_mythril_ore" || picked == "item_gold_ore" ? 2 : 3;
                    if (inv.TryAddItem(picked, qty))
                    {
                        inv.AddXp(8);
                        ItemDefinition d = EconomyDatabase.Instance.GetItem(picked);
                        ProceduralSfxManager.Play(SfxType.Collect);
                        ShowToast($"Penambang menemukan +{qty} {d?.name ?? picked} (+8 XP)!", 2.2f);
                        RefreshTopHud();
                        RebuildActivePopupContent();
                        RefreshPopupLiveStatusText();
                    }
                    else
                    {
                        inv.AddCoins(25);
                        ShowToast("Barn penuh! Kosongkan ruang terlebih dahulu.");
                    }
                });
            prospectBtn.GetComponent<LayoutElement>().flexibleWidth = 1f;

            // 2. Progress Bar Live Penempaan Aktif & Kecepatan Tungku
            int smelters = ms.CountPlacedMiningBuildings(MiningAndSmithingManager.OreSmelterBuildingId);
            int smithies = ms.CountPlacedMiningBuildings(MiningAndSmithingManager.ArmorSmithyBuildingId);
            float speedMul = 1f + smelters * 0.25f + smithies * 0.35f;

            AddLiveProgressCard(
                ms.IsForging
                    ? $"Sedang Menempa: {ms.GetBlueprint(ms.ActiveBlueprintId)?.displayName}"
                    : "Tungku & Paron Kerajaan Siap Menempa",
                $"Kecepatan Tempa: {speedMul:0.00}x (Smelter: {smelters}, Armor Smithy: {smithies})   •   Total Power Garnisun Terpasang: +{ms.GetTotalEquippedPower()} Power",
                new Color(0.90f, 0.46f, 0.14f, 1f),
                UiIconType.Anvil,
                () => ms.IsForging ? ms.ForgeProgress : 1f,
                () => ms.IsForging ? $"{Mathf.RoundToInt(ms.ForgeProgress * 100f)}% ({Mathf.CeilToInt(ms.ForgeRemainingSeconds)}d)" : "Siap Tempa");

            // 3. Sub-Tab Penempaan Senjata (5), Armor (5), & Bangunan Tambang/Tempa (4)
            GameObject subTabs = CreateHorizontalRow(46f);
            string[] sTitles = { "Tempa Senjata (5)", "Tempa Armor (5)", "Bangunan Tambang & Tempa (4)" };
            for (int t = 0; t < sTitles.Length; t++)
            {
                int captured = t;
                bool active = _smithingTabFilter == t;
                GameObject tb = CreateChildButton(subTabs.transform, sTitles[t], active ? BtnBlue : BtnSlate, true, () =>
                {
                    _smithingTabFilter = captured;
                    RebuildActivePopupContent();
                });
                tb.GetComponent<LayoutElement>().flexibleWidth = 1f;
            }

            if (_smithingTabFilter == 2)
            {
                AddSectionHeader("Bangun Fasilitas Pertambangan & Bengkel Tempa di Dunia 3D");
                Transform r1 = CreateTwoColumnRow();
                AddPlaceableMenuOption(MiningAndSmithingManager.MineShaftBuildingId, "Pos Terowongan Tambang (2x2)", "150 Koin  •  Menambang Copper, Iron & Silver Ore secara berkala otomatis", UiIconType.Pickaxe, r1);
                AddPlaceableMenuOption(MiningAndSmithingManager.DeepQuarryBuildingId, "Penggali Tambang Dalam (4x3)", "380 Koin  •  Menambang Silver, Gold & Mythril Crystal berharga tinggi", UiIconType.Pickaxe, r1);

                Transform r2 = CreateTwoColumnRow();
                AddPlaceableMenuOption(MiningAndSmithingManager.OreSmelterBuildingId, "Tungku Peleburan Bijih (3x2)", "240 Koin  •  Mempercepat waktu penempaan senjata & armor sebesar +25%", UiIconType.Anvil, r2);
                AddPlaceableMenuOption(MiningAndSmithingManager.ArmorSmithyBuildingId, "Bengkel Senjata & Armor (3x3)", "320 Koin  •  Mempercepat waktu penempaan sebesar +35%", UiIconType.Anvil, r2);
                return;
            }

            bool wantArmor = _smithingTabFilter == 1;
            AddSectionHeader(wantArmor
                ? "Daftar Cetakan Zirah & Pelindung Ksatria (Tempa lalu Pasang ke Garnisun untuk +Combat Power!)"
                : "Daftar Cetakan Pedang, Tombak & Senjata Kerajaan (Tempa lalu Pasang ke Garnisun atau Ekspor!)");

            Transform cardRow = null;
            int shownCount = 0;
            IReadOnlyList<SmithingBlueprint> bps = ms.Blueprints;
            for (int i = 0; i < bps.Count; i++)
            {
                SmithingBlueprint bp = bps[i];
                if (bp.isArmor != wantArmor) continue;

                if (shownCount % 2 == 0) cardRow = CreateTwoColumnRow();
                shownCount++;
                AddSmithingBlueprintCard(cardRow, ms, inv, bp, speedMul);
            }
        }

        private void AddSmithingBlueprintCard(Transform targetParent, MiningAndSmithingManager ms, InventoryManager inv, SmithingBlueprint bp, float speedMul)
        {
            GameObject card = new GameObject("SmithingCard", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            card.transform.SetParent(targetParent, false);

            Image bg = card.GetComponent<Image>();
            bg.sprite = ProceduralUISpriteFactory.GetParchmentCardSprite();
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;

            HorizontalLayoutGroup hlg = card.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(12, 12, 10, 10);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            LayoutElement cLe = card.GetComponent<LayoutElement>();
            cLe.minHeight = 96f;
            cLe.flexibleWidth = 1f;

            CreateHdMedallion(card.transform, bp.isArmor ? UiIconType.Shield : UiIconType.Sword, bp.isArmor ? new Color(0.22f, 0.44f, 0.72f, 1f) : new Color(0.72f, 0.26f, 0.20f, 1f));

            int owned = inv.GetItemCount(bp.outputItemId);
            int equipped = ms.GetEquippedCount(bp.outputItemId);
            bool canForge = ms.CanForge(bp, out string failReason);
            int estSec = Mathf.Max(3, Mathf.RoundToInt(bp.craftSeconds / Mathf.Max(1f, speedMul)));

            string desc = $"<b>{bp.displayName}</b>  <color=#1F7A28><b>(+{bp.bonusCombatPower} Power)</b></color>\n" +
                          $"Biaya: <b>{bp.coinCost} Koin</b> • {estSec}d • {FormatItemCostsRich(bp.requiredOres, inv)}\n" +
                          $"Stok Barn: <b>{owned}</b>  •  Terpasang di Garnisun: <b>{equipped}x</b>";
            if (!canForge && !ms.IsForging && !string.IsNullOrEmpty(failReason))
            {
                desc += $"\n<color=#B83228>• {failReason}</color>";
            }

            GameObject lblGo = new GameObject("Label", typeof(RectTransform), typeof(LayoutElement));
            lblGo.transform.SetParent(card.transform, false);
            LayoutElement lblLe = lblGo.GetComponent<LayoutElement>();
            lblLe.flexibleWidth = 1f;
            lblLe.minHeight = 76f;
            Text lbl = lblGo.AddComponent<Text>();
            lbl.font = uiFont;
            lbl.fontSize = 14;
            lbl.supportRichText = true;
            lbl.lineSpacing = 1.12f;
            lbl.color = InkDark;
            lbl.alignment = TextAnchor.MiddleLeft;
            lbl.text = desc;

            // Kolom tombol kanan: Tempa + Pasang Garnisun
            GameObject btnCol = new GameObject("BtnCol", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            btnCol.transform.SetParent(card.transform, false);
            LayoutElement colLe = btnCol.GetComponent<LayoutElement>();
            colLe.minWidth = 132f;
            colLe.preferredWidth = 132f;
            colLe.flexibleWidth = 0f;
            VerticalLayoutGroup bVlg = btnCol.GetComponent<VerticalLayoutGroup>();
            bVlg.spacing = 5f;
            bVlg.childControlWidth = true;
            bVlg.childControlHeight = true;
            bVlg.childForceExpandWidth = true;

            string capturedBpId = bp.id;
            string capturedOutId = bp.outputItemId;
            GameObject forgeBtn = CreateChildButton(btnCol.transform, ms.IsForging ? "Sibuk" : "Tempa", BtnGreen, canForge, () =>
            {
                if (ms.TryStartForging(capturedBpId, out string err))
                {
                    RebuildActivePopupContent();
                    RefreshPopupLiveStatusText();
                    RefreshTopHud();
                }
                else if (!string.IsNullOrEmpty(err))
                {
                    ShowToast(err, 2.2f);
                }
            });
            forgeBtn.GetComponent<LayoutElement>().minHeight = 36f;

            GameObject equipBtn = CreateChildButton(btnCol.transform, $"Pasang (+{bp.bonusCombatPower})", BtnBlue, owned > 0, () =>
            {
                if (ms.TryEquipToGarrison(capturedOutId))
                {
                    RebuildActivePopupContent();
                    RefreshPopupLiveStatusText();
                    RefreshTopHud();
                }
            });
            equipBtn.GetComponent<LayoutElement>().minHeight = 34f;
        }

        private void BuildStorageWarehouseContent()
        {
            InventoryManager inv = InventoryManager.Instance;
            EconomyDatabase db = EconomyDatabase.Instance;
            if (inv == null || !db.IsLoaded)
            {
                AddSectionHeader("Gudang belum siap.");
                return;
            }

            // Gauge Visual Kapasitas Silo & Barn secara Real-Time!
            AddLiveProgressCard(
                "Kapasitas Royal Silo (Hasil Panen Pertanian)",
                $"Terpakai {inv.SiloUsed} dari {inv.SiloCapacity} slot   •   Ruang Kosong: {inv.SiloFreeSpace} slot",
                new Color(0.28f, 0.74f, 0.24f, 1f),
                UiIconType.Wheat,
                () => inv.SiloCapacity > 0 ? inv.SiloUsed / (float)inv.SiloCapacity : 0f,
                () => $"{inv.SiloUsed}/{inv.SiloCapacity}");

            AddLiveProgressCard(
                "Kapasitas Grand Barn (Produk Olahan, Logistik & Material)",
                $"Terpakai {inv.BarnUsed} dari {inv.BarnCapacity} slot   •   Ruang Kosong: {inv.BarnFreeSpace} slot",
                new Color(0.84f, 0.36f, 0.22f, 1f),
                UiIconType.Barn,
                () => inv.BarnCapacity > 0 ? inv.BarnUsed / (float)inv.BarnCapacity : 0f,
                () => $"{inv.BarnUsed}/{inv.BarnCapacity}");

            // Tab Filter Gudang
            GameObject tabRow = CreateHorizontalRow(46f);
            string[] tabs =
            {
                "Semua Barang",
                $"Silo Panen ({inv.SiloUsed}/{inv.SiloCapacity})",
                $"Barn Produk & Material ({inv.BarnUsed}/{inv.BarnCapacity})"
            };

            for (int t = 0; t < tabs.Length; t++)
            {
                int captured = t;
                bool active = _storageTabFilter == t;
                GameObject btn = CreateChildButton(tabRow.transform, tabs[t], active ? BtnBlue : BtnSlate, true, () =>
                {
                    _storageTabFilter = captured;
                    RebuildActivePopupContent();
                });
                btn.GetComponent<LayoutElement>().flexibleWidth = 1f;
            }

            AddSectionHeader("Daftar Komoditas 2K (Klik 'Jual Cepat' untuk Koin Instan atau Buka Portal [T] untuk Profit Tinggi)");
            ItemDefinition[] allItems = db.Root.items;
            int shown = 0;
            Transform gridRow = null;
            if (allItems != null)
            {
                for (int i = 0; i < allItems.Length; i++)
                {
                    ItemDefinition item = allItems[i];
                    StorageType st = inv.GetStorageType(item.id);
                    if (_storageTabFilter == 1 && st != StorageType.Silo) continue;
                    if (_storageTabFilter == 2 && st != StorageType.Barn) continue;

                    int qty = inv.GetItemCount(item.id);
                    if (qty <= 0 && _storageTabFilter == 0 && i >= 6)
                    {
                        continue;
                    }

                    if (shown % 2 == 0) gridRow = CreateTwoColumnRow();
                    shown++;

                    string storageBadge = st == StorageType.Silo ? "<color=#267326>[Silo]</color>" : "<color=#8C3B1D>[Barn]</color>";
                    string qtyColor = qty > 0 ? "#1F7A28" : "#7A7066";
                    string desc = $"<b>{item.name}</b> {storageBadge}  •  Stok: <color={qtyColor}><b>{qty}</b></color>\nHarga Jual Cepat: <b>{item.basePrice} Koin/unit</b>  •  {item.description}";
                    UiIconType icon = st == StorageType.Silo ? UiIconType.Wheat : UiIconType.Barn;

                    string capturedItemId = item.id;
                    string capturedItemName = item.name;
                    int capturedPrice = item.basePrice;
                    AddActionRowToParent(gridRow, desc, qty > 0 ? $"Jual (+{capturedPrice}G)" : "Kosong", qty > 0, BtnAmber, () =>
                    {
                        if (inv.TryConsumeItem(capturedItemId, 1))
                        {
                            inv.AddCoins(capturedPrice);
                            ProceduralSfxManager.Play(SfxType.Coin);
                            ShowToast($"Terjual 1x {capturedItemName} (+{capturedPrice} Koin)!", 1.8f);
                            RefreshTopHud();
                            RebuildActivePopupContent();
                            RefreshPopupLiveStatusText();
                        }
                    }, icon);
                }
            }

            if (shown == 0)
            {
                AddSectionHeader("Belum ada barang tersimpan di kategori ini.");
            }

            AddFullWidthButton("Tingkatkan Kapasitas Silo & Barn di Panel Kerajaan [C]", BtnBlue, true, OpenCivilizationPopup);
        }

        private void AddPlaceableMenuOption(string objectId, string title, string desc, UiIconType icon, Transform rowParent = null)
        {
            PlaceableObject prefab = _gridManager.FindPrefabByObjectId(objectId);
            if (prefab == null)
            {
                return;
            }

            bool canBuild = true;
            string rejectReason = string.Empty;
            if (CivilizationManager.Instance != null)
            {
                rejectReason = CivilizationManager.Instance.ValidateGridPlacement(prefab);
                canBuild = string.IsNullOrEmpty(rejectReason);
            }

            string fullDesc = $"<b>{title}</b>\n{desc}";
            if (!canBuild)
            {
                fullDesc += $"\n<color=#B83228>• {rejectReason}</color>";
            }

            AddActionRowToParent(rowParent, fullDesc, canBuild ? "Bangun" : "Terkunci", canBuild, BtnGreen, () =>
            {
                ClosePopup();
                _gridManager.StartPlacement(prefab);
            }, icon);
        }

        private void AddBuildingUpgradeButton(CivilizationManager civ, InventoryManager inv, string buildingKey, string bonusLabel, UiIconType icon)
        {
            bool canUp = civ.CanUpgradeBuilding(buildingKey, out BuildingUpgradeRequirement req, out string failReason);
            if (req == null)
            {
                AddActionRow($"<b>{buildingKey}</b> — Level Maksimal", "MAX", false, BtnSlate, null, icon);
                return;
            }

            string info = $"<b>{req.displayName} Lv.{req.currentLevel} -> Lv.{req.nextLevel}</b> ({bonusLabel}, Min Citadel Lv.{req.minCitadelLevel})\n" +
                          $"Biaya: {req.coinCost} Koin  •  {FormatItemCostsRich(req.materialCosts, inv)}";
            if (!canUp && !string.IsNullOrEmpty(failReason))
            {
                info += $"\n<color=#B83228>• {failReason}</color>";
            }

            AddActionRow(info, "Upgrade", canUp, BtnBlue, () =>
            {
                if (civ.TryUpgradeBuilding(buildingKey))
                {
                    ShowToast($"{req.displayName} meningkat ke Level {req.nextLevel}!");
                    RebuildActivePopupContent();
                    RefreshPopupLiveStatusText();
                }
            }, icon);
        }

        #endregion

        #region Play Store UGUI Card & Button Builders

        private void AddSectionHeader(string text)
        {
            GameObject go = new GameObject("SectionBanner", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(popupContentContainer, false);

            Image bannerImg = go.GetComponent<Image>();
            bannerImg.sprite = ProceduralUISpriteFactory.GetRoundedRectSprite();
            bannerImg.type = Image.Type.Sliced;
            bannerImg.color = new Color(0.88f, 0.78f, 0.60f, 0.96f);

            LayoutElement le = go.GetComponent<LayoutElement>();
            le.minHeight = 36f;
            le.flexibleWidth = 1f;

            GameObject txtGo = new GameObject("Text", typeof(RectTransform));
            txtGo.transform.SetParent(go.transform, false);
            RectTransform rt = txtGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(14f, 2f);
            rt.offsetMax = new Vector2(-14f, -2f);

            Text t = txtGo.AddComponent<Text>();
            t.font = uiFont;
            t.fontSize = 16;
            t.fontStyle = FontStyle.Bold;
            t.color = HeaderInk;
            t.alignment = TextAnchor.MiddleLeft;
            t.text = text;
        }

        private Transform CreateTwoColumnRow()
        {
            GameObject row = new GameObject("TwoColumnCardRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(popupContentContainer, false);

            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            LayoutElement le = row.GetComponent<LayoutElement>();
            le.minHeight = 88f;
            le.flexibleWidth = 1f;
            return row.transform;
        }

        private void AddLiveProgressCard(
            string title,
            string subtitle,
            Color barColor,
            UiIconType icon,
            Func<float> progressGetter,
            Func<string> statusGetter)
        {
            GameObject card = new GameObject("LiveProgressCard", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            card.transform.SetParent(popupContentContainer, false);

            Image bg = card.GetComponent<Image>();
            bg.sprite = ProceduralUISpriteFactory.GetParchmentCardSprite();
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.99f, 0.97f, 0.91f, 1f);

            HorizontalLayoutGroup hlg = card.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 10, 10);
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            LayoutElement cLe = card.GetComponent<LayoutElement>();
            cLe.minHeight = 78f;
            cLe.flexibleWidth = 1f;

            // Medallion Icon
            CreateHdMedallion(card.transform, icon, barColor);

            // Right Vertical Column (Title + Subtitle + Animated Bar)
            GameObject col = new GameObject("ProgressCol", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            col.transform.SetParent(card.transform, false);
            col.GetComponent<LayoutElement>().flexibleWidth = 1f;
            VerticalLayoutGroup vlg = col.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Top line: Title + Right live status
            GameObject topLine = new GameObject("TopLine", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            topLine.transform.SetParent(col.transform, false);
            topLine.GetComponent<LayoutElement>().minHeight = 20f;
            HorizontalLayoutGroup tHlg = topLine.GetComponent<HorizontalLayoutGroup>();
            tHlg.childControlWidth = true;
            tHlg.childControlHeight = true;
            tHlg.childForceExpandWidth = false;

            GameObject titleGo = new GameObject("Title", typeof(RectTransform), typeof(LayoutElement));
            titleGo.transform.SetParent(topLine.transform, false);
            titleGo.GetComponent<LayoutElement>().flexibleWidth = 1f;
            Text titleTxt = titleGo.AddComponent<Text>();
            titleTxt.font = uiFont;
            titleTxt.fontSize = 16;
            titleTxt.fontStyle = FontStyle.Bold;
            titleTxt.color = InkDark;
            titleTxt.alignment = TextAnchor.MiddleLeft;
            titleTxt.text = title;

            GameObject statGo = new GameObject("RightStat", typeof(RectTransform), typeof(LayoutElement));
            statGo.transform.SetParent(topLine.transform, false);
            statGo.GetComponent<LayoutElement>().minWidth = 148f;
            Text statTxt = statGo.AddComponent<Text>();
            statTxt.font = uiFont;
            statTxt.fontSize = 15;
            statTxt.fontStyle = FontStyle.Bold;
            statTxt.color = new Color(0.16f, 0.48f, 0.20f, 1f);
            statTxt.alignment = TextAnchor.MiddleRight;
            statTxt.text = statusGetter != null ? statusGetter() : string.Empty;

            // Subtitle
            GameObject subGo = new GameObject("Subtitle", typeof(RectTransform), typeof(LayoutElement));
            subGo.transform.SetParent(col.transform, false);
            subGo.GetComponent<LayoutElement>().minHeight = 18f;
            Text subTxt = subGo.AddComponent<Text>();
            subTxt.font = uiFont;
            subTxt.fontSize = 14;
            subTxt.color = new Color(0.36f, 0.26f, 0.16f, 1f);
            subTxt.alignment = TextAnchor.MiddleLeft;
            subTxt.text = subtitle;

            // Track + Fill
            GameObject track = new GameObject("BarTrack", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            track.transform.SetParent(col.transform, false);
            track.GetComponent<LayoutElement>().minHeight = 14f;
            Image trImg = track.GetComponent<Image>();
            trImg.sprite = ProceduralUISpriteFactory.GetRoundedRectSprite();
            trImg.type = Image.Type.Sliced;
            trImg.color = new Color(0.18f, 0.13f, 0.09f, 0.90f);

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(track.transform, false);
            RectTransform fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = new Vector2(2f, 2f);
            fRt.offsetMax = new Vector2(-2f, -2f);
            Image fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = ProceduralUISpriteFactory.GetWhiteSprite();
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.color = barColor;
            fillImg.fillAmount = progressGetter != null ? Mathf.Clamp01(progressGetter()) : 0f;

            _liveProgressTrackers.Add(new LiveProgressTracker
            {
                fillImage = fillImg,
                rightStatusText = statTxt,
                progressGetter = progressGetter,
                statusGetter = statusGetter
            });
        }

        private static void CreateHdMedallion(Transform parent, UiIconType icon, Color badgeTint)
        {
            GameObject badgeGo = new GameObject("IconMedallion", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            badgeGo.transform.SetParent(parent, false);
            Image badgeBg = badgeGo.GetComponent<Image>();
            badgeBg.sprite = ProceduralUISpriteFactory.GetCircleBadgeSprite();
            badgeBg.preserveAspect = true;
            badgeBg.color = badgeTint;
            LayoutElement badgeLe = badgeGo.GetComponent<LayoutElement>();
            badgeLe.minWidth = 54f;
            badgeLe.preferredWidth = 54f;
            badgeLe.minHeight = 54f;
            badgeLe.preferredHeight = 54f;
            badgeLe.flexibleWidth = 0f;
            badgeLe.flexibleHeight = 0f;

            GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(badgeGo.transform, false);
            RectTransform iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.14f, 0.14f);
            iconRt.anchorMax = new Vector2(0.86f, 0.86f);
            iconRt.offsetMin = Vector2.zero;
            iconRt.offsetMax = Vector2.zero;
            Image iconImg = iconGo.GetComponent<Image>();
            iconImg.sprite = ProceduralUISpriteFactory.GetIconSprite(icon);
            iconImg.preserveAspect = true;
        }

        private void AddActionRow(string description, string buttonLabel, bool interactable, Color buttonColor, Action onClick, UiIconType icon = UiIconType.Coin)
        {
            AddActionRowToParent(popupContentContainer, description, buttonLabel, interactable, buttonColor, onClick, icon);
        }

        private void AddActionRowToParent(Transform targetParent, string description, string buttonLabel, bool interactable, Color buttonColor, Action onClick, UiIconType icon = UiIconType.Coin)
        {
            GameObject row = new GameObject("ParchmentCardRow", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(targetParent != null ? targetParent : popupContentContainer, false);

            Image bg = row.GetComponent<Image>();
            bg.sprite = ProceduralUISpriteFactory.GetParchmentCardSprite();
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;

            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 10, 10);
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            LayoutElement rowLe = row.GetComponent<LayoutElement>();
            rowLe.minHeight = 84f;
            rowLe.flexibleWidth = 1f;

            // High-Def 256x256 Medallion Icon Badge (Square Aspect!)
            CreateHdMedallion(row.transform, icon, new Color(0.32f, 0.21f, 0.13f, 0.96f));

            // Description Text (Crisp Pixel-Perfect 1080p Typography)
            GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(LayoutElement));
            labelGo.transform.SetParent(row.transform, false);
            LayoutElement labelLe = labelGo.GetComponent<LayoutElement>();
            labelLe.flexibleWidth = 1f;
            labelLe.minHeight = 60f;

            Text labelText = labelGo.AddComponent<Text>();
            labelText.font = uiFont;
            labelText.fontSize = 15;
            labelText.supportRichText = true;
            labelText.lineSpacing = 1.14f;
            labelText.color = InkDark;
            labelText.alignment = TextAnchor.MiddleLeft;
            labelText.text = description;

            GameObject btnGo = CreateChildButton(row.transform, buttonLabel, buttonColor, interactable, onClick);
            LayoutElement btnLe = btnGo.GetComponent<LayoutElement>();
            btnLe.minWidth = 128f;
            btnLe.preferredWidth = 128f;
            btnLe.minHeight = 48f;
            btnLe.flexibleWidth = 0f;
        }

        private void AddCounterRow(string description, bool canMinus, bool canPlus, Action onMinus, Action onPlus)
        {
            GameObject row = new GameObject("CounterCardRow", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(popupContentContainer, false);

            Image bg = row.GetComponent<Image>();
            bg.sprite = ProceduralUISpriteFactory.GetParchmentCardSprite();
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;

            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 10, 10);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            LayoutElement rowLe = row.GetComponent<LayoutElement>();
            rowLe.minHeight = 72f;
            rowLe.flexibleWidth = 1f;

            GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(LayoutElement));
            labelGo.transform.SetParent(row.transform, false);
            labelGo.GetComponent<LayoutElement>().flexibleWidth = 1f;

            Text labelText = labelGo.AddComponent<Text>();
            labelText.font = uiFont;
            labelText.fontSize = 15;
            labelText.supportRichText = true;
            labelText.color = InkDark;
            labelText.alignment = TextAnchor.MiddleLeft;
            labelText.text = description;

            GameObject minusBtn = CreateChildButton(row.transform, "–", BtnCrimson, canMinus, onMinus);
            LayoutElement mLe = minusBtn.GetComponent<LayoutElement>();
            mLe.minWidth = 54f;
            mLe.preferredWidth = 54f;
            mLe.minHeight = 44f;
            mLe.flexibleWidth = 0f;

            GameObject plusBtn = CreateChildButton(row.transform, "+", BtnGreen, canPlus, onPlus);
            LayoutElement pLe = plusBtn.GetComponent<LayoutElement>();
            pLe.minWidth = 54f;
            pLe.preferredWidth = 54f;
            pLe.minHeight = 44f;
            pLe.flexibleWidth = 0f;
        }

        private void AddFullWidthButton(string label, Color color, bool interactable, Action onClick)
        {
            GameObject btnGo = CreateChildButton(popupContentContainer, label, color, interactable, onClick);
            LayoutElement le = btnGo.GetComponent<LayoutElement>();
            le.minHeight = 52f;
            le.flexibleWidth = 1f;
        }

        private GameObject CreateHorizontalRow(float minHeight)
        {
            GameObject row = new GameObject("HorizontalRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(popupContentContainer, false);

            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            LayoutElement le = row.GetComponent<LayoutElement>();
            le.minHeight = minHeight;
            le.flexibleWidth = 1f;
            return row;
        }

        private GameObject CreateChildButton(Transform parent, string label, Color color, bool interactable, Action onClick)
        {
            GameObject btnGo = new GameObject("PlayStoreBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(UIButtonJuice));
            btnGo.transform.SetParent(parent, false);

            Image img = btnGo.GetComponent<Image>();
            img.sprite = ProceduralUISpriteFactory.GetPlayStoreButtonSprite();
            img.type = Image.Type.Sliced;
            img.color = interactable ? color : new Color(0.56f, 0.53f, 0.49f, 0.92f);

            Button btn = btnGo.GetComponent<Button>();
            btn.interactable = interactable;
            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            GameObject txtGo = new GameObject("Text", typeof(RectTransform));
            txtGo.transform.SetParent(btnGo.transform, false);
            RectTransform txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(8f, 4f);
            txtRt.offsetMax = new Vector2(-8f, -3f);

            Text txt = txtGo.AddComponent<Text>();
            txt.font = uiFont;
            txt.fontSize = 15;
            txt.fontStyle = FontStyle.Bold;
            txt.color = interactable ? Color.white : new Color(0.90f, 0.88f, 0.84f, 1f);
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = label;
            txt.raycastTarget = false;

            Shadow shadow = txtGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.10f, 0.05f, 0.02f, 0.84f);
            shadow.effectDistance = new Vector2(1f, -1f);

            return btnGo;
        }

        private static void ClearContainer(Transform container)
        {
            for (int i = container.childCount - 1; i >= 0; i--)
            {
                Destroy(container.GetChild(i).gameObject);
            }
        }

        #endregion

        #region Helpers

        private static string FormatCompactNumber(int num)
        {
            if (num >= 1000000)
            {
                return $"{num / 1000000f:0.#}M";
            }

            if (num >= 10000)
            {
                return $"{num / 1000f:0.#}K";
            }

            return num.ToString("N0");
        }

        private void AutoFillDefaultEscortIfEmpty()
        {
            BarracksBuilding barracks = BarracksBuilding.Instance;
            WorldMarketManager market = WorldMarketManager.Instance;
            if (barracks == null || market == null)
            {
                return;
            }

            int totalStaged = 0;
            foreach (KeyValuePair<string, int> pair in _stagedEscort)
            {
                totalStaged += pair.Value;
            }

            if (totalStaged > 0)
            {
                return;
            }

            TradingWorldDefinition w = market.GetWorldDefinition(_selectedTradeWorldId);
            int targetPower = w != null ? w.recommendedEscortPower : 30;
            List<UnitAmount> autoSquad = barracks.BuildAutoSquad(targetPower);
            _stagedEscort.Clear();
            for (int i = 0; i < autoSquad.Count; i++)
            {
                _stagedEscort[autoSquad[i].unitId] = autoSquad[i].quantity;
            }
        }

        private static int GetDictValue(Dictionary<string, int> dict, string key)
        {
            return !string.IsNullOrEmpty(key) && dict.TryGetValue(key, out int val) ? val : 0;
        }

        private static void SetDictValue(Dictionary<string, int> dict, string key, int val)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            if (val <= 0)
            {
                dict.Remove(key);
            }
            else
            {
                dict[key] = val;
            }
        }

        private static List<ItemAmount> BuildItemList(Dictionary<string, int> dict)
        {
            List<ItemAmount> list = new List<ItemAmount>();
            foreach (KeyValuePair<string, int> pair in dict)
            {
                if (pair.Value > 0)
                {
                    list.Add(new ItemAmount(pair.Key, pair.Value));
                }
            }

            return list;
        }

        private static List<UnitAmount> BuildUnitList(Dictionary<string, int> dict)
        {
            List<UnitAmount> list = new List<UnitAmount>();
            foreach (KeyValuePair<string, int> pair in dict)
            {
                if (pair.Value > 0)
                {
                    list.Add(new UnitAmount { unitId = pair.Key, quantity = pair.Value });
                }
            }

            return list;
        }

        private static string FormatItemCostsRich(IReadOnlyList<ItemAmount> costs, InventoryManager inv)
        {
            if (costs == null || costs.Count == 0)
            {
                return "Tanpa material";
            }

            StringBuilder sb = new StringBuilder();
            EconomyDatabase db = EconomyDatabase.Instance;
            for (int i = 0; i < costs.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                ItemDefinition def = db.GetItem(costs[i].itemId);
                string name = def != null ? def.name : costs[i].itemId;
                int owned = inv != null ? inv.GetItemCount(costs[i].itemId) : 0;
                int needed = costs[i].quantity;
                string col = owned >= needed ? "#1F7A28" : "#B83228";
                sb.Append($"{name} <color={col}><b>({owned}/{needed})</b></color>");
            }

            return sb.ToString();
        }

        #endregion
    }
}
