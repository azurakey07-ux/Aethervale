using System.Collections.Generic;
using Aethervale.Army;
using Aethervale.Civilization;
using Aethervale.Core;
using Aethervale.Farming;
using Aethervale.Grid;
using Aethervale.Production;
using Aethervale.Trading;
using Aethervale.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using EnhancedTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using InputTouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Aethervale.Visuals
{
    /// <summary>
    /// Sistem interaktivitas dunia & UI World-Space (Game Feel / PC UX):
    /// - Gelembung Status 3D Interaktif di atas atap bangunan & ladang (Klik 1x untuk Panen / Ambil Produk Matang / Klaim!).
    /// - Cincin Hover Kursor Mouse + Kartu Inspektor & Diagnostik Lereng Real-Time mengikuti kursor di PC.
    /// - Squash & Stretch elastis, Floating Text (+Item/+Koin/+XP), dan Efek Partikel Berkilau.
    /// </summary>
    public class WorldFeedbackManager : MonoBehaviour
    {
        private class ScalePunchState
        {
            public Transform target;
            public Vector3 baseScale;
            public float elapsed;
            public float duration;
            public float intensity;
        }

        private class FloatingPopupItem
        {
            public RectTransform rect;
            public CanvasGroup group;
            public Vector3 worldStart;
            public float elapsed;
            public float duration;
        }

        private class SparkleParticle
        {
            public Transform transform;
            public Vector3 velocity;
            public float elapsed;
            public float lifetime;
            public Vector3 startScale;
        }

        private class WorldOverheadBubble
        {
            public Transform target;
            public float heightOffset;
            public GameObject rootGo;
            public RectTransform rect;
            public Image bgImage;
            public Text label;
            public Image progressBarFill;
            public GameObject progressTrack;
            public System.Action onClickAction;
        }

        public static WorldFeedbackManager Instance { get; private set; }

        private readonly List<ScalePunchState> _activePunches = new List<ScalePunchState>();
        private readonly List<FloatingPopupItem> _activePopups = new List<FloatingPopupItem>();
        private readonly List<SparkleParticle> _activeSparkles = new List<SparkleParticle>();
        private readonly List<RaycastResult> _uiHits = new List<RaycastResult>(8);
        private readonly Dictionary<Transform, WorldOverheadBubble> _overheadBubbles = new Dictionary<Transform, WorldOverheadBubble>();
        private readonly List<Transform> _staleBubbleKeys = new List<Transform>();

        private Canvas _worldPopupCanvas;
        private RectTransform _worldCanvasRect;
        private Transform _bubblesContainer;
        private Font _popupFont;

        private Transform _selectionRing;
        private Transform _hoverRing;
        private Transform _selectedTarget;
        private Vector2 _selectedFootprint = Vector2.one;

        // PC Live Cursor Tooltip & Placement Diagnostic Card
        private GameObject _cursorTooltipGo;
        private RectTransform _cursorTooltipRect;
        private Image _cursorTooltipBg;
        private Text _cursorTooltipText;

        private Camera _mainCam;
        private GridManager _gridManager;
        private IsometricCameraController _camController;
        private Material _sparkleMat;

        private bool _pointerTracking;
        private Vector2 _pointerDownPos;
        private int _lastKnownCoins = -1;
        private float _bubbleScanTimer;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            RenderSettings.fog = false;
            _popupFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            SetupWorldPopupCanvas();
            SetupSelectionAndHoverRings();
            SetupSparkleMaterial();
            SetupCursorInspectorTooltip();
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            CropPlot.OnAnyPlotPlanted += HandlePlotPlanted;
            CropPlot.OnAnyPlotHarvested += HandlePlotHarvested;
            CropPlot.OnAnyGrowingPlotTapped += HandlePlotTapped;
            ProductionBuilding.OnSelectedBuildingChanged += HandleProductionSelected;
            BarracksBuilding.OnBarracksClicked += HandleBarracksClicked;
            TradingCaravan.OnPortalClicked += HandlePortalClicked;
        }

        private void Start()
        {
            _mainCam = Camera.main;
            _gridManager = FindAnyObjectByType<GridManager>();
            _camController = FindAnyObjectByType<IsometricCameraController>();

            if (_gridManager != null)
            {
                _gridManager.OnObjectPlaced += HandleObjectPlaced;
                _gridManager.OnPlacementModeChanged += HandlePlacementModeChanged;
            }

            if (InventoryManager.Instance != null)
            {
                _lastKnownCoins = InventoryManager.Instance.Coins;
                InventoryManager.Instance.OnCoinsChanged += HandleCoinsChanged;
                InventoryManager.Instance.OnStorageFull += HandleStorageFull;
            }

            if (CivilizationManager.Instance != null)
            {
                CivilizationManager.Instance.OnCitadelLevelChanged += HandleCitadelLevelUp;
                CivilizationManager.Instance.OnBuildingUpgraded += HandleBuildingUpgraded;
            }

            if (LandExpansion.Instance != null)
            {
                LandExpansion.Instance.OnZoneUnlocked += HandleZoneUnlocked;
            }
        }

        private void OnDisable()
        {
            CropPlot.OnAnyPlotPlanted -= HandlePlotPlanted;
            CropPlot.OnAnyPlotHarvested -= HandlePlotHarvested;
            CropPlot.OnAnyGrowingPlotTapped -= HandlePlotTapped;
            ProductionBuilding.OnSelectedBuildingChanged -= HandleProductionSelected;
            BarracksBuilding.OnBarracksClicked -= HandleBarracksClicked;
            TradingCaravan.OnPortalClicked -= HandlePortalClicked;

            if (_gridManager != null)
            {
                _gridManager.OnObjectPlaced -= HandleObjectPlaced;
                _gridManager.OnPlacementModeChanged -= HandlePlacementModeChanged;
            }

            if (InventoryManager.Instance != null)
            {
                InventoryManager.Instance.OnCoinsChanged -= HandleCoinsChanged;
                InventoryManager.Instance.OnStorageFull -= HandleStorageFull;
            }

            if (CivilizationManager.Instance != null)
            {
                CivilizationManager.Instance.OnCitadelLevelChanged -= HandleCitadelLevelUp;
                CivilizationManager.Instance.OnBuildingUpgraded -= HandleBuildingUpgraded;
            }

            if (LandExpansion.Instance != null)
            {
                LandExpansion.Instance.OnZoneUnlocked -= HandleZoneUnlocked;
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
            UpdateScalePunches(dt);
            UpdateFloatingPopups(dt);
            UpdateSparkles(Time.deltaTime > 0f ? Time.deltaTime : dt * 0.5f);
            UpdateSelectionRing(dt);
            UpdateWorldOverheadBubbles(dt);
            UpdatePcMouseHoverAndPlacementTooltip(dt);
            HandleDirectWorldBuildingTap();
        }

        #region Public Static API

        public static void Punch(Transform target, float intensity = 0.16f, float duration = 0.28f)
        {
            if (Instance == null || target == null)
            {
                return;
            }

            Instance.StartPunchInternal(target, intensity, duration);
        }

        public static void SpawnPopup(Vector3 worldPos, string message, Color textColor)
        {
            if (Instance == null || string.IsNullOrEmpty(message))
            {
                return;
            }

            Instance.SpawnPopupInternal(worldPos, message, textColor);
        }

        public static void SpawnSparkles(Vector3 worldPos, Color color, int count = 10)
        {
            if (Instance == null)
            {
                return;
            }

            Instance.SpawnSparklesInternal(worldPos, color, count);
        }

        public static void HighlightObject(PlaceableObject placeable, bool focusCamera = false)
        {
            if (Instance == null)
            {
                return;
            }

            Instance.SetHighlightInternal(placeable, focusCamera);
        }

        #endregion

        #region Interactive 3D World Overhead Status Bubbles

        private void UpdateWorldOverheadBubbles(float dt)
        {
            if (_bubblesContainer == null)
            {
                return;
            }

            if (_mainCam == null)
            {
                _mainCam = Camera.main;
                if (_mainCam == null)
                {
                    return;
                }
            }

            // Sembunyikan gelembung saat modal popup penuh sedang dibuka agar layar bersih
            bool hideAll = UIManager.Instance != null && UIManager.Instance.ActivePopup != ActivePopupType.None;
            if (_bubblesContainer.gameObject.activeSelf == hideAll)
            {
                _bubblesContainer.gameObject.SetActive(!hideAll);
            }

            if (hideAll)
            {
                return;
            }

            _bubbleScanTimer -= dt;
            if (_bubbleScanTimer <= 0f)
            {
                _bubbleScanTimer = 0.20f;
                SyncActiveOverheadBubbles();
            }

            float bob = Mathf.Sin(Time.unscaledTime * 3.8f) * 5.5f;
            foreach (KeyValuePair<Transform, WorldOverheadBubble> pair in _overheadBubbles)
            {
                WorldOverheadBubble b = pair.Value;
                if (b.target == null || b.rect == null)
                {
                    continue;
                }

                Vector3 worldPos = b.target.position + Vector3.up * b.heightOffset;
                Vector3 screenPos = _mainCam.WorldToScreenPoint(worldPos);
                if (screenPos.z < 0f)
                {
                    b.rootGo.SetActive(false);
                    continue;
                }

                if (!b.rootGo.activeSelf)
                {
                    b.rootGo.SetActive(true);
                }

                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_worldCanvasRect, screenPos, null, out Vector2 localPt))
                {
                    b.rect.anchoredPosition = localPt + new Vector2(0f, bob);
                }
            }
        }

        private void SyncActiveOverheadBubbles()
        {
            HashSet<Transform> activeTargets = new HashSet<Transform>();

            // 1. Petak Ladang Siap Panen (Klik gelembung -> langsung panen!)
            IReadOnlyList<CropPlot> plots = CropPlot.AllPlots;
            int readyShown = 0;
            for (int i = 0; i < plots.Count; i++)
            {
                CropPlot plot = plots[i];
                if (plot == null || plot.State != CropPlotState.ReadyToHarvest || readyShown >= 18)
                {
                    continue;
                }

                readyShown++;
                Transform t = plot.transform;
                activeTargets.Add(t);
                CropDefinition def = EconomyDatabase.Instance.GetCrop(plot.CurrentCropId);
                string cropName = def != null ? def.name : "Panen";
                CropPlot captured = plot;

                UpsertBubble(
                    t,
                    1.05f,
                    $"★ {cropName}",
                    new Color(0.24f, 0.68f, 0.20f, 0.96f),
                    -1f,
                    () =>
                    {
                        if (captured != null && captured.TryHarvest() && UIManager.Instance != null)
                        {
                            UIManager.Instance.RefreshTopHud();
                        }
                    });
            }

            // 2. Bangunan Produksi (Sedang Mengolah -> Progress Bar | Produk Selesai -> Klik Ambil Instan!)
            IReadOnlyList<ProductionBuilding> prods = ProductionBuilding.AllBuildings;
            for (int i = 0; i < prods.Count; i++)
            {
                ProductionBuilding pb = prods[i];
                if (pb == null || (pb.Placeable != null && pb.Placeable.IsPreview))
                {
                    continue;
                }

                ProductionBuilding captured = pb;
                if (pb.CompletedCount > 0)
                {
                    activeTargets.Add(pb.transform);
                    UpsertBubble(
                        pb.transform,
                        2.65f,
                        $"★ Ambil ({pb.CompletedCount})!",
                        new Color(0.92f, 0.58f, 0.10f, 0.98f),
                        1f,
                        () =>
                        {
                            if (captured != null)
                            {
                                int count = captured.TryCollectAllCompleted();
                                if (count > 0)
                                {
                                    ProceduralSfxManager.Play(SfxType.Collect);
                                    StartPunchInternal(captured.transform, 0.20f, 0.28f);
                                    SpawnSparklesInternal(captured.transform.position + Vector3.up * 1.4f, new Color(1f, 0.88f, 0.28f), 12);
                                    SpawnPopupInternal(captured.transform.position + Vector3.up * 2.1f, $"+{count} Produk Masuk Barn!", new Color(0.65f, 1f, 0.62f));
                                    UIManager.Instance?.RefreshTopHud();
                                }
                            }
                        });
                }
                else if (pb.IsWorking && pb.Queue.Count > 0)
                {
                    activeTargets.Add(pb.transform);
                    ProductionQueueJob job = pb.Queue[0];
                    RecipeData rec = RecipeCatalog.GetRecipe(job.recipeId);
                    string rName = rec != null ? rec.displayName : "Mengolah";
                    int secs = Mathf.CeilToInt((float)job.remainingSeconds);
                    UpsertBubble(
                        pb.transform,
                        2.55f,
                        $"{rName} • {secs}d",
                        new Color(0.18f, 0.34f, 0.56f, 0.92f),
                        job.Progress,
                        () => UIManager.Instance?.OpenProductionPopup(captured));
                }
            }

            // 3. Barak & Ekspedisi Siap Klaim
            BarracksBuilding barracks = BarracksBuilding.Instance;
            ExpeditionManager expMgr = ExpeditionManager.Instance;
            if (barracks != null && expMgr != null)
            {
                bool readyClaim = false;
                for (int i = 0; i < expMgr.ActiveRuns.Count; i++)
                {
                    if (expMgr.ActiveRuns[i].ParsedState == ExpeditionRunState.CompletedAwaitingClaim)
                    {
                        readyClaim = true;
                        break;
                    }
                }

                if (readyClaim)
                {
                    activeTargets.Add(barracks.transform);
                    UpsertBubble(
                        barracks.transform,
                        2.9f,
                        "★ Klaim Ekspedisi!",
                        new Color(0.84f, 0.26f, 0.22f, 0.96f),
                        1f,
                        () => UIManager.Instance?.OpenBarracksPopup());
                }
            }

            // 4. Astral Portal Airship Tiba
            TradingCaravan portal = TradingCaravan.Instance;
            if (portal != null)
            {
                bool caravanReady = false;
                for (int i = 0; i < portal.ActiveCaravans.Count; i++)
                {
                    if (portal.ActiveCaravans[i].ParsedState == CaravanRunState.ArrivedAwaitingClaim)
                    {
                        caravanReady = true;
                        break;
                    }
                }

                if (caravanReady)
                {
                    activeTargets.Add(portal.transform);
                    UpsertBubble(
                        portal.transform,
                        3.2f,
                        "★ Airship Tiba!",
                        new Color(0.54f, 0.32f, 0.84f, 0.96f),
                        1f,
                        () => UIManager.Instance?.OpenTradingPortalPopup());
                }
            }

            // Bersihkan gelembung yang sudah tidak aktif
            _staleBubbleKeys.Clear();
            foreach (KeyValuePair<Transform, WorldOverheadBubble> pair in _overheadBubbles)
            {
                if (pair.Key == null || !activeTargets.Contains(pair.Key))
                {
                    if (pair.Value.rootGo != null)
                    {
                        Destroy(pair.Value.rootGo);
                    }

                    _staleBubbleKeys.Add(pair.Key);
                }
            }

            for (int i = 0; i < _staleBubbleKeys.Count; i++)
            {
                _overheadBubbles.Remove(_staleBubbleKeys[i]);
            }
        }

        private void UpsertBubble(Transform target, float heightOffset, string text, Color bgColor, float progress01, System.Action onClick)
        {
            if (!_overheadBubbles.TryGetValue(target, out WorldOverheadBubble bubble) || bubble.rootGo == null)
            {
                GameObject go = new GameObject("WorldOverheadBubble", typeof(RectTransform), typeof(Image), typeof(Button), typeof(UIButtonJuice));
                go.transform.SetParent(_bubblesContainer, false);
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(168f, 36f);

                Image img = go.GetComponent<Image>();
                img.sprite = ProceduralUISpriteFactory.GetPlayStoreButtonSprite();
                img.type = Image.Type.Sliced;

                GameObject txtGo = new GameObject("Text", typeof(RectTransform));
                txtGo.transform.SetParent(go.transform, false);
                RectTransform txtRt = txtGo.GetComponent<RectTransform>();
                txtRt.anchorMin = Vector2.zero;
                txtRt.anchorMax = Vector2.one;
                txtRt.offsetMin = new Vector2(8f, 7f);
                txtRt.offsetMax = new Vector2(-8f, -3f);

                Text lbl = txtGo.AddComponent<Text>();
                lbl.font = _popupFont;
                lbl.fontSize = 14;
                lbl.fontStyle = FontStyle.Bold;
                lbl.alignment = TextAnchor.MiddleCenter;
                lbl.color = Color.white;
                lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
                lbl.raycastTarget = false;

                Shadow sh = txtGo.AddComponent<Shadow>();
                sh.effectColor = new Color(0.08f, 0.04f, 0.02f, 0.88f);
                sh.effectDistance = new Vector2(1f, -1f);

                GameObject track = new GameObject("ProgressTrack", typeof(RectTransform), typeof(Image));
                track.transform.SetParent(go.transform, false);
                RectTransform trRt = track.GetComponent<RectTransform>();
                trRt.anchorMin = new Vector2(0f, 0f);
                trRt.anchorMax = new Vector2(1f, 0f);
                trRt.pivot = new Vector2(0.5f, 0f);
                trRt.anchoredPosition = new Vector2(0f, 4f);
                trRt.sizeDelta = new Vector2(-18f, 5f);
                track.GetComponent<Image>().color = new Color(0.06f, 0.04f, 0.02f, 0.82f);

                GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                fillGo.transform.SetParent(track.transform, false);
                RectTransform fRt = fillGo.GetComponent<RectTransform>();
                fRt.anchorMin = Vector2.zero;
                fRt.anchorMax = Vector2.one;
                fRt.offsetMin = Vector2.zero;
                fRt.offsetMax = Vector2.zero;
                Image fillImg = fillGo.GetComponent<Image>();
                fillImg.sprite = ProceduralUISpriteFactory.GetWhiteSprite();
                fillImg.type = Image.Type.Filled;
                fillImg.fillMethod = Image.FillMethod.Horizontal;
                fillImg.color = new Color(0.45f, 0.96f, 0.42f, 1f);

                bubble = new WorldOverheadBubble
                {
                    target = target,
                    rootGo = go,
                    rect = rt,
                    bgImage = img,
                    label = lbl,
                    progressTrack = track,
                    progressBarFill = fillImg
                };

                Button btn = go.GetComponent<Button>();
                WorldOverheadBubble capturedBubble = bubble;
                btn.onClick.AddListener(() => capturedBubble.onClickAction?.Invoke());

                _overheadBubbles[target] = bubble;
            }

            bubble.heightOffset = heightOffset;
            bubble.bgImage.color = bgColor;
            bubble.label.text = text;
            bubble.onClickAction = onClick;
            bubble.rect.sizeDelta = new Vector2(Mathf.Clamp(text.Length * 8.6f + 34f, 124f, 236f), progress01 >= 0f ? 40f : 34f);

            bool showBar = progress01 >= 0f && progress01 < 0.999f;
            if (bubble.progressTrack.activeSelf != showBar)
            {
                bubble.progressTrack.SetActive(showBar);
            }

            if (showBar)
            {
                bubble.progressBarFill.fillAmount = Mathf.Clamp01(progress01);
            }
        }

        #endregion

        #region PC Mouse Hover Ring & Live Cursor Diagnostic / Inspector Tooltip

        private void SetupCursorInspectorTooltip()
        {
            _cursorTooltipGo = new GameObject("PcCursorInspectorTooltip", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            _cursorTooltipGo.transform.SetParent(_worldPopupCanvas.transform, false);

            CanvasGroup cg = _cursorTooltipGo.GetComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            _cursorTooltipRect = _cursorTooltipGo.GetComponent<RectTransform>();
            _cursorTooltipRect.pivot = new Vector2(0f, 1f);
            _cursorTooltipRect.sizeDelta = new Vector2(360f, 74f);

            _cursorTooltipBg = _cursorTooltipGo.GetComponent<Image>();
            _cursorTooltipBg.sprite = ProceduralUISpriteFactory.GetDarkGlassHudSprite();
            _cursorTooltipBg.type = Image.Type.Sliced;
            _cursorTooltipBg.color = Color.white;

            GameObject txtGo = new GameObject("TooltipText", typeof(RectTransform));
            txtGo.transform.SetParent(_cursorTooltipGo.transform, false);
            RectTransform txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(12f, 7f);
            txtRt.offsetMax = new Vector2(-12f, -7f);

            _cursorTooltipText = txtGo.AddComponent<Text>();
            _cursorTooltipText.font = _popupFont;
            _cursorTooltipText.fontSize = 14;
            _cursorTooltipText.supportRichText = true;
            _cursorTooltipText.lineSpacing = 1.15f;
            _cursorTooltipText.alignment = TextAnchor.MiddleLeft;
            _cursorTooltipText.color = new Color(0.98f, 0.95f, 0.86f, 1f);
            _cursorTooltipText.raycastTarget = false;

            _cursorTooltipGo.SetActive(false);
        }

        private void UpdatePcMouseHoverAndPlacementTooltip(float dt)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || _cursorTooltipGo == null)
            {
                return;
            }

            if (_mainCam == null)
            {
                _mainCam = Camera.main;
                if (_mainCam == null)
                {
                    return;
                }
            }

            if (UIManager.Instance != null && UIManager.Instance.ActivePopup != ActivePopupType.None)
            {
                HideHoverAndTooltip();
                return;
            }

            Vector2 mousePos = mouse.position.ReadValue();
            if (IsPointerOverUi(mousePos))
            {
                HideHoverAndTooltip();
                return;
            }

            // Mode 1: Sedang memasang bangunan/ladang -> Tampilkan Diagnostik Lereng & Validitas Real-Time!
            if (_gridManager != null && _gridManager.IsPlacing && _gridManager.CurrentPreview != null && _gridManager.HasValidPreviewPosition)
            {
                if (_hoverRing != null && _hoverRing.gameObject.activeSelf)
                {
                    _hoverRing.gameObject.SetActive(false);
                }

                PlaceableObject prev = _gridManager.CurrentPreview;
                _gridManager.InspectPlacementAt(_gridManager.CurrentPreviewGridPos, prev, out bool isValid, out _, out string diag);

                string header = $"<b>{prev.DisplayName} ({prev.EffectiveSize.x}x{prev.EffectiveSize.y})</b>";
                string statusCol = isValid ? "#7CFF78" : "#FF7A70";
                string sub = $"<color={statusCol}>{diag}</color>\n<color=#D8CCA8>Shift+Klik: Beruntun  •  [R] Putar  •  Klik-Kanan: Batal</color>";

                ShowCursorTooltipAt(
                    mousePos,
                    $"{header}\n{sub}",
                    isValid ? new Color(0.82f, 1.00f, 0.85f, 1f) : new Color(1.00f, 0.78f, 0.76f, 1f),
                    790f,
                    156f);
                return;
            }

            // Mode 2: Eksplorasi Normal -> Raycast ke bangunan/ladang di bawah kursor mouse!
            Ray ray = _mainCam.ScreenPointToRay(mousePos);
            if (!Physics.Raycast(ray, out RaycastHit hit, 260f))
            {
                HideHoverAndTooltip();
                return;
            }

            PlaceableObject hovered = hit.collider.GetComponentInParent<PlaceableObject>();
            if (hovered == null || hovered.IsPreview)
            {
                HideHoverAndTooltip();
                return;
            }

            // Tampilkan cincin hover halus di bawah bangunan yang disorot mouse
            if (_hoverRing != null)
            {
                if (!_hoverRing.gameObject.activeSelf)
                {
                    _hoverRing.gameObject.SetActive(true);
                }

                Vector2Int sz = hovered.EffectiveSize;
                _hoverRing.position = Vector3.Lerp(_hoverRing.position, hovered.transform.position + Vector3.up * 0.035f, dt * 22f);
                _hoverRing.localScale = new Vector3(Mathf.Max(0.72f, sz.x * 0.64f), 1f, Mathf.Max(0.72f, sz.y * 0.64f));
            }

            string tooltipBody = BuildHoveredObjectSummary(hovered);
            ShowCursorTooltipAt(mousePos, tooltipBody, Color.white, 720f, 142f);
        }

        private string BuildHoveredObjectSummary(PlaceableObject obj)
        {
            CropPlot plot = obj.GetComponent<CropPlot>();
            if (plot != null)
            {
                if (plot.State == CropPlotState.Empty)
                {
                    CropDefinition sel = EconomyDatabase.Instance.GetCrop(CropPlot.SelectedCropId);
                    string sName = sel != null ? $"{sel.name} ({sel.seedCostCoins} Koin)" : CropPlot.SelectedCropId;
                    return $"<b>Petak Ladang Kosong</b>\n<color=#8FF089>Klik / Tahan Geser untuk Tanam {sName}</color>";
                }

                CropDefinition c = EconomyDatabase.Instance.GetCrop(plot.CurrentCropId);
                string cName = c != null ? c.name : plot.CurrentCropId;
                if (plot.State == CropPlotState.ReadyToHarvest)
                {
                    return $"<b>{cName} — SIAP PANEN!</b>\n<color=#FFE45E>Klik / Geser Kursor untuk Panen (+{c?.harvestYield ?? 1} Hasil)</color>";
                }

                int pct = Mathf.RoundToInt(plot.GrowthProgress * 100f);
                int rem = Mathf.CeilToInt((float)plot.RemainingSeconds);
                return $"<b>Ladang: {cName}</b> ({pct}%)\n<color=#A6DCFF>Sisa waktu panen: {rem} detik  •  Klik: Ganti Bibit</color>";
            }

            ProductionBuilding prod = obj.GetComponent<ProductionBuilding>();
            if (prod != null)
            {
                if (prod.CompletedCount > 0)
                {
                    return $"<b>{prod.DisplayName}</b>\n<color=#FFE45E>★ {prod.CompletedCount} Produk Matang Siap Diambil! (Klik Bangunan)</color>";
                }

                if (prod.IsWorking && prod.Queue.Count > 0)
                {
                    RecipeData r = RecipeCatalog.GetRecipe(prod.Queue[0].recipeId);
                    string rName = r != null ? r.displayName : prod.Queue[0].recipeId;
                    return $"<b>{prod.DisplayName}</b> (Antrean {prod.ActiveQueueCount}/{prod.UnlockedQueueSlots})\n<color=#A6DCFF>Mengolah {rName} — {Mathf.CeilToInt((float)prod.Queue[0].remainingSeconds)}d</color>";
                }

                return $"<b>{prod.DisplayName}</b>\n<color=#8FF089>Mesin Siaga ({prod.UnlockedQueueSlots} Slot)  •  Klik untuk Mengolah Resep</color>";
            }

            string id = obj.ObjectId;
            if (id == "bld_citadel")
            {
                int lv = CivilizationManager.Instance != null ? CivilizationManager.Instance.CitadelLevel : 1;
                return $"<b>Royal Citadel (Level {lv})</b>\n<color=#FFE45E>Pusat Kerajaan  •  Klik untuk Upgrade & Ekspansi [C]</color>";
            }

            if (id == CivilizationManager.SiloBuildingKey && InventoryManager.Instance != null)
            {
                return $"<b>Royal Silo (Gudang Hasil Panen)</b>\n<color=#8FF089>Terisi: {InventoryManager.Instance.SiloUsed}/{InventoryManager.Instance.SiloCapacity}  •  Klik untuk Detail Gudang</color>";
            }

            if (id == CivilizationManager.BarnBuildingKey && InventoryManager.Instance != null)
            {
                return $"<b>Grand Barn (Gudang Material & Produk)</b>\n<color=#8FF089>Terisi: {InventoryManager.Instance.BarnUsed}/{InventoryManager.Instance.BarnCapacity}  •  Klik untuk Detail Gudang</color>";
            }

            if (id == CivilizationManager.CottageObjectId)
            {
                return $"<b>{obj.DisplayName}</b>\n<color=#A6DCFF>Menyediakan +6 Populasi Warga Desa  •  Klik untuk Info</color>";
            }

            if (id == CivilizationManager.BarracksBuildingKey)
            {
                int pwr = BarracksBuilding.Instance != null ? BarracksBuilding.Instance.GetAvailableCombatPower() : 0;
                return $"<b>{obj.DisplayName}</b>\n<color=#FF9E8A>Combat Power Siaga: {pwr}  •  Klik untuk Latih & Ekspedisi [M]</color>";
            }

            if (id == CivilizationManager.PortalBuildingKey)
            {
                return $"<b>{obj.DisplayName}</b>\n<color=#D6B4FF>Perdagangan Antar-Dunia & Impor  •  Klik untuk Buka [T]</color>";
            }

            return $"<b>{obj.DisplayName}</b> ({obj.EffectiveSize.x}x{obj.EffectiveSize.y})\n<color=#D8CCA8>Klik untuk berinteraksi dengan bangunan</color>";
        }

        private void ShowCursorTooltipAt(Vector2 screenPos, string richText, Color bgColor, float width, float height)
        {
            if (!_cursorTooltipGo.activeSelf)
            {
                _cursorTooltipGo.SetActive(true);
            }

            _cursorTooltipBg.color = bgColor;
            _cursorTooltipText.text = richText;
            _cursorTooltipRect.sizeDelta = new Vector2(width, height);

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_worldCanvasRect, screenPos + new Vector2(22f, -18f), null, out Vector2 localPt))
            {
                // Jaga agar kartu tooltip tidak keluar dari tepi kanan atau bawah layar monitor
                Vector2 halfCanvas = _worldCanvasRect.rect.size * 0.5f;
                localPt.x = Mathf.Min(localPt.x, halfCanvas.x - width - 12f);
                localPt.y = Mathf.Max(localPt.y, -halfCanvas.y + height + 12f);
                _cursorTooltipRect.anchoredPosition = localPt;
            }
        }

        private void HideHoverAndTooltip()
        {
            if (_cursorTooltipGo != null && _cursorTooltipGo.activeSelf)
            {
                _cursorTooltipGo.SetActive(false);
            }

            if (_hoverRing != null && _hoverRing.gameObject.activeSelf)
            {
                _hoverRing.gameObject.SetActive(false);
            }
        }

        #endregion

        #region Event Handlers

        private void HandlePlotPlanted(CropPlot plot, CropDefinition crop)
        {
            if (plot == null)
            {
                return;
            }

            StartPunchInternal(plot.transform, 0.18f, 0.25f);
            SpawnSparklesInternal(plot.transform.position + Vector3.up * 0.25f, new Color(0.56f, 0.86f, 0.36f), 6);
            ProceduralSfxManager.Play(SfxType.Plant);
        }

        private void HandlePlotHarvested(CropPlot plot, CropDefinition crop)
        {
            if (plot == null)
            {
                return;
            }

            StartPunchInternal(plot.transform, 0.22f, 0.30f);
            SpawnSparklesInternal(plot.transform.position + Vector3.up * 0.45f, new Color(1f, 0.86f, 0.25f), 12);
            ProceduralSfxManager.Play(SfxType.Harvest);

            if (crop != null)
            {
                SpawnPopupInternal(
                    plot.transform.position + Vector3.up * 0.75f,
                    $"+{crop.harvestYield} {crop.name}  +{crop.xpReward} XP",
                    new Color(1f, 0.92f, 0.35f));
            }
        }

        private void HandlePlotTapped(CropPlot plot)
        {
            if (plot == null)
            {
                return;
            }

            StartPunchInternal(plot.transform, 0.14f, 0.22f);
            SetHighlightInternal(plot.Placeable, false);
            ProceduralSfxManager.Play(SfxType.UiTap);
        }

        private void HandleProductionSelected(ProductionBuilding building)
        {
            if (building == null)
            {
                if (_selectedTarget != null && UIManager.Instance != null && UIManager.Instance.ActivePopup == ActivePopupType.None)
                {
                    SetHighlightInternal(null, false);
                }
                return;
            }

            StartPunchInternal(building.transform, 0.13f, 0.26f);
            SetHighlightInternal(building.Placeable, true);
            ProceduralSfxManager.Play(SfxType.UiTap);
        }

        private void HandleBarracksClicked(BarracksBuilding barracks)
        {
            if (barracks == null)
            {
                return;
            }

            StartPunchInternal(barracks.transform, 0.12f, 0.26f);
            SetHighlightInternal(barracks.GetComponent<PlaceableObject>(), true);
            ProceduralSfxManager.Play(SfxType.UiTap);
        }

        private void HandlePortalClicked(TradingCaravan portal)
        {
            if (portal == null)
            {
                return;
            }

            StartPunchInternal(portal.transform, 0.12f, 0.26f);
            SetHighlightInternal(portal.GetComponent<PlaceableObject>(), true);
            ProceduralSfxManager.Play(SfxType.UiTap);
        }

        private void HandleObjectPlaced(PlaceableObject obj, Vector2Int gridPos)
        {
            if (obj == null)
            {
                return;
            }

            StartPunchInternal(obj.transform, 0.24f, 0.34f);
            SpawnSparklesInternal(obj.transform.position + Vector3.up * 0.35f, new Color(0.95f, 0.90f, 0.72f), 14);
            SpawnPopupInternal(obj.transform.position + Vector3.up * 1.3f, $"{obj.DisplayName} Dibangun!", new Color(0.68f, 1f, 0.65f));
            ProceduralSfxManager.Play(SfxType.BuildPlace);
        }

        private void HandlePlacementModeChanged(bool isPlacing)
        {
            if (isPlacing)
            {
                SetHighlightInternal(null, false);
            }
        }

        private void HandleCoinsChanged(int newCoins)
        {
            if (_lastKnownCoins >= 0 && newCoins > _lastKnownCoins)
            {
                ProceduralSfxManager.Play(SfxType.Coin, 0.75f);
            }

            _lastKnownCoins = newCoins;
        }

        private void HandleStorageFull(StorageType type)
        {
            ProceduralSfxManager.Play(SfxType.Error);
        }

        private void HandleCitadelLevelUp(int newLevel)
        {
            ProceduralSfxManager.Play(SfxType.UpgradeFanfare);
            Vector3 pos = new Vector3(33f, 0f, 35f);
            PlaceableObject[] all = FindObjectsByType<PlaceableObject>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].ObjectId == "bld_citadel")
                {
                    pos = all[i].transform.position;
                    StartPunchInternal(all[i].transform, 0.22f, 0.40f);
                    break;
                }
            }

            SpawnSparklesInternal(pos + Vector3.up * 2.2f, new Color(1f, 0.88f, 0.28f), 24);
            SpawnPopupInternal(pos + Vector3.up * 3.4f, $"CITADEL NAIK LEVEL {newLevel}!", new Color(1f, 0.92f, 0.32f));
        }

        private void HandleBuildingUpgraded(string key, int newLevel)
        {
            ProceduralSfxManager.Play(SfxType.UpgradeFanfare);
        }

        private void HandleZoneUnlocked(ExpansionZoneConfig zone)
        {
            ProceduralSfxManager.Play(SfxType.UpgradeFanfare);
            if (zone != null)
            {
                float cx = zone.gridOrigin.x + zone.gridSize.x * 0.5f;
                float cz = zone.gridOrigin.y + zone.gridSize.y * 0.5f;
                Vector3 center = new Vector3(cx, WorldTerrainSampler.SampleHeight(cx, cz) + 0.5f, cz);
                SpawnSparklesInternal(center, new Color(0.55f, 1f, 0.65f), 20);
                SpawnPopupInternal(center + Vector3.up * 1.2f, $"{zone.displayName} Terbuka!", new Color(0.62f, 1f, 0.68f));
            }
        }

        #endregion

        #region Direct 3D Tap on Citadel, Storage & Civic Buildings

        private void HandleDirectWorldBuildingTap()
        {
            if (_gridManager != null && _gridManager.IsPlacing)
            {
                return;
            }

            if (!TryGetTapUpPosition(out Vector2 screenPos))
            {
                return;
            }

            if (_camController != null && _camController.IsDragging)
            {
                return;
            }

            if (IsPointerOverUi(screenPos))
            {
                return;
            }

            if (_mainCam == null)
            {
                _mainCam = Camera.main;
                if (_mainCam == null)
                {
                    return;
                }
            }

            Ray ray = _mainCam.ScreenPointToRay(screenPos);
            if (!Physics.Raycast(ray, out RaycastHit hit, 260f))
            {
                if (UIManager.Instance == null || UIManager.Instance.ActivePopup == ActivePopupType.None)
                {
                    SetHighlightInternal(null, false);
                }
                return;
            }

            PlaceableObject placeable = hit.collider.GetComponentInParent<PlaceableObject>();
            if (placeable == null || placeable.IsPreview)
            {
                return;
            }

            string id = placeable.ObjectId;
            if (id == CivilizationManager.SiloBuildingKey || id == CivilizationManager.BarnBuildingKey)
            {
                StartPunchInternal(placeable.transform, 0.14f, 0.28f);
                SetHighlightInternal(placeable, true);
                ProceduralSfxManager.Play(SfxType.UiTap);
                UIManager.Instance?.OpenStorageWarehousePopup();
                return;
            }

            if (id == "bld_citadel" || id == CivilizationManager.CottageObjectId || id == "bld_grand_manor")
            {
                StartPunchInternal(placeable.transform, 0.14f, 0.28f);
                SetHighlightInternal(placeable, true);
                ProceduralSfxManager.Play(SfxType.UiTap);
                UIManager.Instance?.OpenCivilizationPopup();
                return;
            }

            if (id == MiningAndSmithingManager.MineShaftBuildingId ||
                id == MiningAndSmithingManager.DeepQuarryBuildingId ||
                id == MiningAndSmithingManager.OreSmelterBuildingId ||
                id == MiningAndSmithingManager.ArmorSmithyBuildingId)
            {
                StartPunchInternal(placeable.transform, 0.14f, 0.28f);
                SetHighlightInternal(placeable, true);
                ProceduralSfxManager.Play(SfxType.UiTap);
                UIManager.Instance?.OpenMiningSmithingPopup();
                return;
            }

            if (id == "bld_fountain" || id == "bld_tavern" || id == "bld_townhouse" ||
                id == "bld_market_stall" || id == "bld_watchtower" || id == "bld_gryphon_coop" ||
                id == "bld_stone_well" || id == "bld_grand_windmill")
            {
                StartPunchInternal(placeable.transform, 0.15f, 0.28f);
                SpawnSparklesInternal(placeable.transform.position + Vector3.up * 1.4f, new Color(1f, 0.90f, 0.38f), 8);
                ProceduralSfxManager.Play(SfxType.UiTap);

                string bannerMsg = placeable.DisplayName;
                if (id == "bld_fountain") bannerMsg = "Alun-Alun Air Mancur • Warga berkumpul dengan gembira!";
                else if (id == "bld_stone_well") bannerMsg = "Sumur Batu Desa • Air mata air pegunungan yang jernih!";
                else if (id == "bld_grand_windmill") bannerMsg = "Kincir Angin Raya • Menggiling gandum lembah sepanjang hari!";
                else if (id == "bld_tavern") bannerMsg = "Guildhall & Inn • Tempat singgah petualang & saudagar!";
                else if (id == "bld_market_stall") bannerMsg = "Pasar Desa • Jual hasil olahan terbaikmu di Portal [T]!";
                else if (id == "bld_gryphon_coop") bannerMsg = "Kandang Feather-Gryphon • Peternakan kebanggaan desa!";
                else if (id == "bld_watchtower") bannerMsg = "Menara Penjaga • Mengawasi perbatasan lembah!";

                SpawnPopupInternal(placeable.transform.position + Vector3.up * 2.1f, bannerMsg, new Color(1f, 0.95f, 0.72f));
            }
        }

        private bool TryGetTapUpPosition(out Vector2 releasePos)
        {
            releasePos = default;

            if (EnhancedTouch.activeTouches.Count > 0)
            {
                if (EnhancedTouch.activeTouches.Count > 1)
                {
                    _pointerTracking = false;
                    return false;
                }

                EnhancedTouch t = EnhancedTouch.activeTouches[0];
                if (t.phase == InputTouchPhase.Began)
                {
                    _pointerTracking = true;
                    _pointerDownPos = t.screenPosition;
                }
                else if (_pointerTracking && t.phase == InputTouchPhase.Ended)
                {
                    _pointerTracking = false;
                    if (Vector2.Distance(_pointerDownPos, t.screenPosition) <= 16f)
                    {
                        releasePos = t.screenPosition;
                        return true;
                    }
                }
                return false;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return false;
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                _pointerTracking = true;
                _pointerDownPos = mouse.position.ReadValue();
            }
            else if (_pointerTracking && mouse.leftButton.wasReleasedThisFrame)
            {
                _pointerTracking = false;
                Vector2 up = mouse.position.ReadValue();
                if (Vector2.Distance(_pointerDownPos, up) <= 16f)
                {
                    releasePos = up;
                    return true;
                }
            }

            return false;
        }

        private bool IsPointerOverUi(Vector2 screenPos)
        {
            if (EventSystem.current == null)
            {
                return false;
            }

            PointerEventData eventData = new PointerEventData(EventSystem.current) { position = screenPos };
            _uiHits.Clear();
            EventSystem.current.RaycastAll(eventData, _uiHits);
            return _uiHits.Count > 0;
        }

        #endregion

        #region Internal Animations (Bounce, Popups, Sparkles, Selection & Hover Rings)

        private void StartPunchInternal(Transform target, float intensity, float duration)
        {
            for (int i = _activePunches.Count - 1; i >= 0; i--)
            {
                if (_activePunches[i].target == target)
                {
                    target.localScale = _activePunches[i].baseScale;
                    _activePunches.RemoveAt(i);
                }
            }

            _activePunches.Add(new ScalePunchState
            {
                target = target,
                baseScale = target.localScale,
                elapsed = 0f,
                duration = Mathf.Max(0.1f, duration),
                intensity = intensity
            });
        }

        private void UpdateScalePunches(float dt)
        {
            for (int i = _activePunches.Count - 1; i >= 0; i--)
            {
                ScalePunchState p = _activePunches[i];
                if (p.target == null)
                {
                    _activePunches.RemoveAt(i);
                    continue;
                }

                p.elapsed += dt;
                float t = Mathf.Clamp01(p.elapsed / p.duration);
                if (t >= 1f)
                {
                    p.target.localScale = p.baseScale;
                    _activePunches.RemoveAt(i);
                    continue;
                }

                float wave = Mathf.Sin(t * Mathf.PI * 2.2f) * (1f - t);
                float sx = 1f + wave * p.intensity;
                float sy = 1f - wave * (p.intensity * 0.85f);
                float sz = 1f + wave * p.intensity;
                p.target.localScale = new Vector3(p.baseScale.x * sx, p.baseScale.y * sy, p.baseScale.z * sz);
            }
        }

        private void SetupWorldPopupCanvas()
        {
            GameObject canvasGo = new GameObject("WorldFloatingFeedbackCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            _worldPopupCanvas = canvasGo.GetComponent<Canvas>();
            _worldPopupCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _worldPopupCanvas.pixelPerfect = true;
            _worldPopupCanvas.sortingOrder = 6;
            _worldCanvasRect = canvasGo.GetComponent<RectTransform>();

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            GameObject bubblesGo = new GameObject("WorldOverheadBubbles", typeof(RectTransform));
            bubblesGo.transform.SetParent(canvasGo.transform, false);
            RectTransform bRt = bubblesGo.GetComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;
            _bubblesContainer = bubblesGo.transform;
        }

        private void SpawnPopupInternal(Vector3 worldPos, string text, Color color)
        {
            if (_worldPopupCanvas == null)
            {
                return;
            }

            GameObject go = new GameObject("FloatingPopup", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(_worldPopupCanvas.transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(560f, 48f);

            CanvasGroup cg = go.GetComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            Text uiText = go.AddComponent<Text>();
            uiText.font = _popupFont;
            uiText.fontSize = 19;
            uiText.fontStyle = FontStyle.Bold;
            uiText.alignment = TextAnchor.MiddleCenter;
            uiText.color = color;
            uiText.raycastTarget = false;
            uiText.text = text;

            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.10f, 0.05f, 0.02f, 0.94f);
            outline.effectDistance = new Vector2(1f, -1f);

            _activePopups.Add(new FloatingPopupItem
            {
                rect = rt,
                group = cg,
                worldStart = worldPos,
                elapsed = 0f,
                duration = 1.45f
            });

            PositionPopupOnScreen(_activePopups[_activePopups.Count - 1]);
        }

        private void UpdateFloatingPopups(float dt)
        {
            if (_mainCam == null)
            {
                _mainCam = Camera.main;
            }

            for (int i = _activePopups.Count - 1; i >= 0; i--)
            {
                FloatingPopupItem item = _activePopups[i];
                if (item.rect == null)
                {
                    _activePopups.RemoveAt(i);
                    continue;
                }

                item.elapsed += dt;
                float t = Mathf.Clamp01(item.elapsed / item.duration);
                if (t >= 1f)
                {
                    Destroy(item.rect.gameObject);
                    _activePopups.RemoveAt(i);
                    continue;
                }

                item.group.alpha = t < 0.65f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.65f) / 0.35f);
                float popScale = t < 0.15f ? Mathf.Lerp(0.65f, 1.12f, t / 0.15f) : Mathf.Lerp(1.12f, 1f, Mathf.Clamp01((t - 0.15f) / 0.2f));
                item.rect.localScale = Vector3.one * popScale;
                PositionPopupOnScreen(item);
            }
        }

        private void PositionPopupOnScreen(FloatingPopupItem item)
        {
            if (_mainCam == null || _worldCanvasRect == null)
            {
                return;
            }

            float t = Mathf.Clamp01(item.elapsed / item.duration);
            Vector3 worldPos = item.worldStart + Vector3.up * (t * 1.45f);
            Vector3 screenPos = _mainCam.WorldToScreenPoint(worldPos);

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_worldCanvasRect, screenPos, null, out Vector2 localPt))
            {
                item.rect.anchoredPosition = localPt;
            }
        }

        private void SetupSelectionAndHoverRings()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Mesh ringMesh = ProceduralMeshBuilder.CreateFlatRingMesh(0.78f, 0.94f, 36);

            // 1. Gold Active Selection Ring
            GameObject selGo = new GameObject("SelectionHighlightRing", typeof(MeshFilter), typeof(MeshRenderer));
            selGo.transform.SetParent(transform, false);
            selGo.GetComponent<MeshFilter>().sharedMesh = ringMesh;
            Material selMat = new Material(shader) { color = new Color(1f, 0.86f, 0.26f, 0.94f) };
            selMat.SetColor("_BaseColor", selMat.color);
            MeshRenderer selMr = selGo.GetComponent<MeshRenderer>();
            selMr.sharedMaterial = selMat;
            selMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            selMr.receiveShadows = false;
            _selectionRing = selGo.transform;
            _selectionRing.gameObject.SetActive(false);

            // 2. Soft Sky-Cyan Hover Ring (mengikuti kursor mouse di PC)
            GameObject hovGo = new GameObject("MouseHoverHighlightRing", typeof(MeshFilter), typeof(MeshRenderer));
            hovGo.transform.SetParent(transform, false);
            hovGo.GetComponent<MeshFilter>().sharedMesh = ringMesh;
            Material hovMat = new Material(shader) { color = new Color(0.45f, 0.94f, 1.0f, 0.85f) };
            hovMat.SetColor("_BaseColor", hovMat.color);
            MeshRenderer hovMr = hovGo.GetComponent<MeshRenderer>();
            hovMr.sharedMaterial = hovMat;
            hovMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hovMr.receiveShadows = false;
            _hoverRing = hovGo.transform;
            _hoverRing.gameObject.SetActive(false);
        }

        private void SetHighlightInternal(PlaceableObject placeable, bool focusCamera)
        {
            if (placeable == null)
            {
                _selectedTarget = null;
                if (_selectionRing != null)
                {
                    _selectionRing.gameObject.SetActive(false);
                }
                return;
            }

            _selectedTarget = placeable.transform;
            Vector2Int sz = placeable.EffectiveSize;
            _selectedFootprint = new Vector2(sz.x, sz.y);

            if (_selectionRing != null)
            {
                _selectionRing.gameObject.SetActive(true);
                _selectionRing.position = _selectedTarget.position + Vector3.up * 0.04f;
            }

            if (focusCamera && _camController != null)
            {
                _camController.FocusOnWorldPoint(placeable.transform.position, instant: false);
            }
        }

        private void UpdateSelectionRing(float dt)
        {
            if (_selectionRing == null || !_selectionRing.gameObject.activeSelf)
            {
                return;
            }

            if (_selectedTarget == null || (UIManager.Instance != null && UIManager.Instance.ActivePopup == ActivePopupType.None))
            {
                _selectionRing.gameObject.SetActive(false);
                _selectedTarget = null;
                return;
            }

            _selectionRing.position = Vector3.Lerp(_selectionRing.position, _selectedTarget.position + Vector3.up * 0.045f, dt * 16f);
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 4.5f) * 0.045f;
            float radiusX = Mathf.Max(0.75f, _selectedFootprint.x * 0.68f) * pulse;
            float radiusZ = Mathf.Max(0.75f, _selectedFootprint.y * 0.68f) * pulse;
            _selectionRing.localScale = new Vector3(radiusX, 1f, radiusZ);
            _selectionRing.Rotate(Vector3.up, dt * 18f, Space.World);
        }

        private void SetupSparkleMaterial()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _sparkleMat = new Material(s) { color = new Color(1f, 0.90f, 0.35f, 1f) };
            _sparkleMat.SetColor("_BaseColor", _sparkleMat.color);
        }

        private void SpawnSparklesInternal(Vector3 origin, Color color, int count)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material mat = new Material(s) { color = color };
            mat.SetColor("_BaseColor", color);

            for (int i = 0; i < count; i++)
            {
                GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = "Sparkle";
                p.transform.SetParent(transform, false);
                p.transform.position = origin + Random.insideUnitSphere * 0.25f;
                p.transform.rotation = Random.rotation;
                float size = Random.Range(0.08f, 0.16f);
                p.transform.localScale = Vector3.one * size;

                Collider col = p.GetComponent<Collider>();
                if (col != null)
                {
                    Destroy(col);
                }

                MeshRenderer mr = p.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }

                Vector3 dir = new Vector3(Random.Range(-1f, 1f), Random.Range(1.2f, 2.5f), Random.Range(-1f, 1f));
                _activeSparkles.Add(new SparkleParticle
                {
                    transform = p.transform,
                    velocity = dir * Random.Range(1.1f, 2.2f),
                    elapsed = 0f,
                    lifetime = Random.Range(0.45f, 0.75f),
                    startScale = Vector3.one * size
                });
            }
        }

        private void UpdateSparkles(float dt)
        {
            for (int i = _activeSparkles.Count - 1; i >= 0; i--)
            {
                SparkleParticle sp = _activeSparkles[i];
                if (sp.transform == null)
                {
                    _activeSparkles.RemoveAt(i);
                    continue;
                }

                sp.elapsed += dt;
                float t = Mathf.Clamp01(sp.elapsed / sp.lifetime);
                if (t >= 1f)
                {
                    Destroy(sp.transform.gameObject);
                    _activeSparkles.RemoveAt(i);
                    continue;
                }

                sp.velocity += Vector3.down * (4.8f * dt);
                sp.transform.position += sp.velocity * dt;
                sp.transform.Rotate(new Vector3(180f, 240f, 120f) * dt);
                sp.transform.localScale = Vector3.Lerp(sp.startScale, Vector3.zero, t);
            }
        }

        #endregion
    }
}
