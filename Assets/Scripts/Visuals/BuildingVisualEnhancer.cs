using System.Collections.Generic;
using Aethervale.Army;
using Aethervale.Farming;
using Aethervale.Grid;
using Aethervale.Production;
using Aethervale.Trading;
using Aethervale.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Aethervale.Visuals
{
    /// <summary>
    /// Pengendali animasi bangunan hidup & indikator balon status di atas atap (ala Hay Day / Clash of Clans):
    /// - Kincir angin berputar (Mana Bakery), kristal & Airship mengapung/berangkat (Astral Portal).
    /// - Kepulan asap cerobong saat bangunan sedang bekerja/melatih pasukan.
    /// - Floating Bubble interaktif di atas bangunan:
    ///   * Saat ada produk/ekspedisi/karavan siap klaim -> tombol emas mengambang (1-tap langsung klaim!).
    ///   * Saat sedang memproses -> progress bar mini & hitung mundur detik.
    /// </summary>
    public class BuildingVisualEnhancer : MonoBehaviour
    {
        private class SmokePuff
        {
            public Transform transform;
            public Vector3 startPos;
            public float elapsed;
            public float lifetime;
        }

        [Header("Animated Parts (Auto-detected by name if empty)")]
        [SerializeField] private Transform windmillRotor;
        [SerializeField] private Transform portalCoreCrystal;
        [SerializeField] private Transform dockedAirship;
        [SerializeField] private Transform chimneyTip;
        [SerializeField] private float statusBubbleHeight = 2.5f;

        private PlaceableObject _placeable;
        private ProductionBuilding _production;
        private BarracksBuilding _barracks;
        private TradingCaravan _portal;

        private Vector3 _airshipBaseLocalPos;
        private bool _hasAirshipBase;

        // Smoke emitter
        private readonly List<SmokePuff> _smokePuffs = new List<SmokePuff>();
        private float _smokeSpawnTimer;
        private Material _smokeMat;

        // Screen-space floating badge managed per building
        private static Canvas _sharedBubbleCanvas;
        private RectTransform _bubbleRoot;
        private Image _bubbleBg;
        private Text _bubbleText;
        private Image _progressBarBg;
        private Image _progressBarFill;
        private Button _bubbleButton;
        private Camera _mainCam;

        private void Awake()
        {
            _placeable = GetComponent<PlaceableObject>();
            _production = GetComponent<ProductionBuilding>();
            _barracks = GetComponent<BarracksBuilding>();
            _portal = GetComponent<TradingCaravan>();

            AutoResolveChildTransforms();
        }

        private void Start()
        {
            if (_placeable != null && _placeable.IsPreview)
            {
                return;
            }

            _mainCam = Camera.main;
            EnsureSharedBubbleCanvas();
            CreateBuildingBubbleUi();
            SetupSmokeMaterial();
        }

        private void OnDestroy()
        {
            if (_bubbleRoot != null)
            {
                Destroy(_bubbleRoot.gameObject);
            }

            for (int i = 0; i < _smokePuffs.Count; i++)
            {
                if (_smokePuffs[i].transform != null)
                {
                    Destroy(_smokePuffs[i].transform.gameObject);
                }
            }
        }

        private void Update()
        {
            if (_placeable != null && _placeable.IsPreview)
            {
                if (_bubbleRoot != null && _bubbleRoot.gameObject.activeSelf)
                {
                    _bubbleRoot.gameObject.SetActive(false);
                }
                return;
            }

            float dt = Time.deltaTime;
            AnimateBuildingParts(dt);
            UpdateChimneySmoke(dt);
            UpdateStatusBubble();
        }

        private void AutoResolveChildTransforms()
        {
            if (windmillRotor == null)
            {
                windmillRotor = FindDeepChild(transform, "WindmillRotor");
            }

            if (portalCoreCrystal == null)
            {
                portalCoreCrystal = FindDeepChild(transform, "PortalCore");
            }

            if (dockedAirship == null)
            {
                dockedAirship = FindDeepChild(transform, "TradeAirship");
            }

            if (chimneyTip == null)
            {
                chimneyTip = FindDeepChild(transform, "ChimneyTip");
            }

            if (dockedAirship != null)
            {
                _airshipBaseLocalPos = dockedAirship.localPosition;
                _hasAirshipBase = true;
            }
        }

        private void AnimateBuildingParts(float dt)
        {
            if (windmillRotor != null)
            {
                float speed = (_production != null && _production.IsWorking) ? 95f : 32f;
                windmillRotor.Rotate(Vector3.forward, speed * dt, Space.Self);
            }

            if (portalCoreCrystal != null)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 3.2f) * 0.06f;
                portalCoreCrystal.localScale = new Vector3(1.35f * pulse, 1.85f * pulse, 0.22f);
            }

            if (dockedAirship != null && _hasAirshipBase)
            {
                bool inTransit = false;
                if (_portal != null)
                {
                    for (int i = 0; i < _portal.ActiveCaravans.Count; i++)
                    {
                        if (_portal.ActiveCaravans[i].ParsedState == CaravanRunState.InTransit)
                        {
                            inTransit = true;
                            break;
                        }
                    }
                }

                Vector3 targetLocal = inTransit
                    ? _airshipBaseLocalPos + new Vector3(3.5f, 4.8f, 3.5f)
                    : _airshipBaseLocalPos + new Vector3(0f, Mathf.Sin(Time.time * 2.1f) * 0.16f, 0f);

                dockedAirship.localPosition = Vector3.Lerp(dockedAirship.localPosition, targetLocal, dt * 2.4f);
                dockedAirship.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.7f) * 2.5f, -25f, Mathf.Cos(Time.time * 1.4f) * 2.2f);
            }
        }

        private void SetupSmokeMaterial()
        {
            Shader s = Shader.Find("Aethervale/StylizedPastoralToon") ?? Shader.Find("Universal Render Pipeline/Lit");
            _smokeMat = new Material(s);
            Color c = new Color(0.96f, 0.95f, 0.92f, 1f);
            _smokeMat.SetColor("_BaseColor", c);
            _smokeMat.color = c;
        }

        private void UpdateChimneySmoke(float dt)
        {
            bool shouldEmit = false;
            if (_production != null && _production.IsWorking)
            {
                shouldEmit = true;
            }
            else if (_barracks != null && _barracks.ActiveQueueCount > 0)
            {
                shouldEmit = true;
            }

            if (shouldEmit && chimneyTip != null)
            {
                _smokeSpawnTimer -= dt;
                if (_smokeSpawnTimer <= 0f)
                {
                    _smokeSpawnTimer = 0.45f;
                    SpawnSmokePuff(chimneyTip.position);
                }
            }

            for (int i = _smokePuffs.Count - 1; i >= 0; i--)
            {
                SmokePuff puff = _smokePuffs[i];
                if (puff.transform == null)
                {
                    _smokePuffs.RemoveAt(i);
                    continue;
                }

                puff.elapsed += dt;
                float t = Mathf.Clamp01(puff.elapsed / puff.lifetime);
                if (t >= 1f)
                {
                    Destroy(puff.transform.gameObject);
                    _smokePuffs.RemoveAt(i);
                    continue;
                }

                puff.transform.position = puff.startPos + new Vector3(t * 0.45f + Mathf.Sin(t * 5f) * 0.08f, t * 1.35f, t * 0.2f);
                float scale = t < 0.4f ? Mathf.Lerp(0.12f, 0.34f, t / 0.4f) : Mathf.Lerp(0.34f, 0.02f, (t - 0.4f) / 0.6f);
                puff.transform.localScale = Vector3.one * scale;
            }
        }

        private void SpawnSmokePuff(Vector3 worldPos)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "ChimneySmoke";
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && _smokeMat != null)
            {
                mr.sharedMaterial = _smokeMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            go.transform.position = worldPos;
            go.transform.localScale = Vector3.one * 0.12f;

            _smokePuffs.Add(new SmokePuff
            {
                transform = go.transform,
                startPos = worldPos,
                elapsed = 0f,
                lifetime = 1.6f
            });
        }

        #region World-Space Status Bubble

        private static void EnsureSharedBubbleCanvas()
        {
            if (_sharedBubbleCanvas != null)
            {
                return;
            }

            GameObject existing = GameObject.Find("BuildingStatusBubblesCanvas");
            if (existing != null)
            {
                _sharedBubbleCanvas = existing.GetComponent<Canvas>();
                return;
            }

            GameObject go = new GameObject("BuildingStatusBubblesCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _sharedBubbleCanvas = go.GetComponent<Canvas>();
            _sharedBubbleCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _sharedBubbleCanvas.sortingOrder = 5; // Di bawah GameHUDCanvas (10) sehingga tertutup saat popup terbuka!

            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        private void CreateBuildingBubbleUi()
        {
            if (_production == null && _barracks == null && _portal == null)
            {
                return;
            }

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject root = new GameObject($"Bubble_{gameObject.name}", typeof(RectTransform), typeof(Image), typeof(Button));
            root.transform.SetParent(_sharedBubbleCanvas.transform, false);
            _bubbleRoot = root.GetComponent<RectTransform>();
            _bubbleRoot.sizeDelta = new Vector2(148f, 44f);

            _bubbleBg = root.GetComponent<Image>();
            _bubbleBg.sprite = ProceduralUISpriteFactory.GetRoundedRectSprite();
            _bubbleBg.type = Image.Type.Sliced;
            _bubbleBg.color = new Color(0.98f, 0.76f, 0.18f, 0.96f);

            Outline outline = root.AddComponent<Outline>();
            outline.effectColor = new Color(0.26f, 0.15f, 0.05f, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);

            _bubbleButton = root.GetComponent<Button>();
            _bubbleButton.onClick.AddListener(OnBubbleClicked);

            GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(root.transform, false);
            RectTransform txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(8f, 8f);
            txtRt.offsetMax = new Vector2(-8f, -4f);

            _bubbleText = txtGo.GetComponent<Text>();
            _bubbleText.font = font;
            _bubbleText.fontSize = 16;
            _bubbleText.fontStyle = FontStyle.Bold;
            _bubbleText.alignment = TextAnchor.MiddleCenter;
            _bubbleText.color = Color.white;
            _bubbleText.raycastTarget = false;

            Shadow txtShadow = txtGo.AddComponent<Shadow>();
            txtShadow.effectColor = new Color(0.18f, 0.10f, 0.04f, 0.9f);
            txtShadow.effectDistance = new Vector2(1.5f, -1.5f);

            // Mini Progress Bar at bottom of bubble
            GameObject barBgGo = new GameObject("ProgressBg", typeof(RectTransform), typeof(Image));
            barBgGo.transform.SetParent(root.transform, false);
            RectTransform barBgRt = barBgGo.GetComponent<RectTransform>();
            barBgRt.anchorMin = new Vector2(0f, 0f);
            barBgRt.anchorMax = new Vector2(1f, 0f);
            barBgRt.pivot = new Vector2(0.5f, 0f);
            barBgRt.anchoredPosition = new Vector2(0f, 4f);
            barBgRt.sizeDelta = new Vector2(-18f, 7f);
            _progressBarBg = barBgGo.GetComponent<Image>();
            _progressBarBg.color = new Color(0.12f, 0.10f, 0.08f, 0.7f);
            _progressBarBg.raycastTarget = false;

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(barBgGo.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            _progressBarFill = fillGo.GetComponent<Image>();
            _progressBarFill.sprite = ProceduralUISpriteFactory.GetWhiteSprite();
            _progressBarFill.type = Image.Type.Filled;
            _progressBarFill.fillMethod = Image.FillMethod.Horizontal;
            _progressBarFill.color = new Color(0.42f, 0.92f, 0.36f, 1f);
            _progressBarFill.raycastTarget = false;

            _bubbleRoot.gameObject.SetActive(false);
        }

        private void UpdateStatusBubble()
        {
            if (_bubbleRoot == null || _sharedBubbleCanvas == null)
            {
                return;
            }

            // Sembunyikan bubble dunia saat modal popup sedang terbuka atau sedang mode pasang bangunan
            if (UIManager.Instance != null && UIManager.Instance.ActivePopup != ActivePopupType.None)
            {
                if (_bubbleRoot.gameObject.activeSelf)
                {
                    _bubbleRoot.gameObject.SetActive(false);
                }
                return;
            }

            bool visible = false;
            bool isReadyBadge = false;
            float progress = 0f;
            string label = string.Empty;

            if (_production != null)
            {
                if (_production.CompletedCount > 0)
                {
                    visible = true;
                    isReadyBadge = true;
                    label = $"AMBIL ({_production.CompletedCount})!";
                }
                else if (_production.CurrentJob != null)
                {
                    visible = true;
                    double total = System.Math.Max(1.0, _production.CurrentJob.totalDurationSeconds);
                    progress = Mathf.Clamp01((float)(1.0 - (_production.CurrentJob.remainingSeconds / total)));
                    label = $"{Mathf.CeilToInt((float)_production.CurrentJob.remainingSeconds)}d";
                }
            }
            else if (_barracks != null)
            {
                ExpeditionManager exp = ExpeditionManager.Instance;
                bool expClaimable = false;
                if (exp != null)
                {
                    for (int i = 0; i < exp.ActiveRuns.Count; i++)
                    {
                        if (exp.ActiveRuns[i].ParsedState == ExpeditionRunState.CompletedAwaitingClaim)
                        {
                            expClaimable = true;
                            break;
                        }
                    }
                }

                if (expClaimable)
                {
                    visible = true;
                    isReadyBadge = true;
                    label = "EKSPEDISI!";
                }
                else if (_barracks.TrainingQueue.Count > 0)
                {
                    visible = true;
                    UnitTrainingJob job = _barracks.TrainingQueue[0];
                    double total = System.Math.Max(1.0, job.totalDurationSeconds);
                    progress = Mathf.Clamp01((float)(1.0 - (job.remainingSeconds / total)));
                    label = $"Latih {Mathf.CeilToInt((float)job.remainingSeconds)}d";
                }
            }
            else if (_portal != null && _portal.ActiveCaravans.Count > 0)
            {
                ActiveCaravanRun readyRun = null;
                ActiveCaravanRun transitRun = null;
                for (int i = 0; i < _portal.ActiveCaravans.Count; i++)
                {
                    if (_portal.ActiveCaravans[i].ParsedState == CaravanRunState.ArrivedAwaitingClaim)
                    {
                        readyRun = _portal.ActiveCaravans[i];
                        break;
                    }

                    if (transitRun == null)
                    {
                        transitRun = _portal.ActiveCaravans[i];
                    }
                }

                if (readyRun != null)
                {
                    visible = true;
                    isReadyBadge = true;
                    label = $"+{readyRun.finalPayoutCoins} KOIN!";
                }
                else if (transitRun != null)
                {
                    visible = true;
                    double total = System.Math.Max(1.0, transitRun.totalDurationSeconds);
                    progress = Mathf.Clamp01((float)(1.0 - (transitRun.remainingSeconds / total)));
                    label = $"Airship {Mathf.CeilToInt((float)transitRun.remainingSeconds)}d";
                }
            }

            if (!visible)
            {
                if (_bubbleRoot.gameObject.activeSelf)
                {
                    _bubbleRoot.gameObject.SetActive(false);
                }
                return;
            }

            if (!_bubbleRoot.gameObject.activeSelf)
            {
                _bubbleRoot.gameObject.SetActive(true);
            }

            _bubbleText.text = label;
            _progressBarBg.gameObject.SetActive(!isReadyBadge);
            if (!isReadyBadge)
            {
                _progressBarFill.fillAmount = progress;
                _bubbleBg.color = new Color(0.22f, 0.16f, 0.11f, 0.90f);
                _bubbleRoot.sizeDelta = new Vector2(132f, 44f);
            }
            else
            {
                _bubbleBg.color = new Color(0.96f, 0.68f, 0.14f, 0.98f);
                _bubbleRoot.sizeDelta = new Vector2(154f, 46f);
            }

            if (_mainCam == null)
            {
                _mainCam = Camera.main;
                if (_mainCam == null)
                {
                    return;
                }
            }

            float bob = isReadyBadge ? Mathf.Sin(Time.unscaledTime * 4.5f) * 6f : 0f;
            Vector3 screenPos = _mainCam.WorldToScreenPoint(transform.position + Vector3.up * statusBubbleHeight);
            RectTransform canvasRt = _sharedBubbleCanvas.GetComponent<RectTransform>();
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screenPos, null, out Vector2 localPt))
            {
                _bubbleRoot.anchoredPosition = localPt + new Vector2(0f, bob);
            }
        }

        private void OnBubbleClicked()
        {
            // 1-Tap Collect langsung dari balon di atas bangunan ala Hay Day!
            if (_production != null && _production.CompletedCount > 0)
            {
                int count = _production.TryCollectAllCompleted();
                if (count > 0)
                {
                    ProceduralSfxManager.Play(SfxType.Collect);
                    WorldFeedbackManager.Punch(transform, 0.20f, 0.30f);
                    WorldFeedbackManager.SpawnSparkles(transform.position + Vector3.up * 1.2f, new Color(1f, 0.88f, 0.28f), 14);
                    WorldFeedbackManager.SpawnPopup(transform.position + Vector3.up * 1.8f, $"+{count} Produk ke Barn!", new Color(0.58f, 1f, 0.62f));
                    if (UIManager.Instance != null)
                    {
                        UIManager.Instance.RefreshTopHud();
                    }
                }
                return;
            }

            if (_portal != null)
            {
                for (int i = 0; i < _portal.ActiveCaravans.Count; i++)
                {
                    ActiveCaravanRun run = _portal.ActiveCaravans[i];
                    if (run.ParsedState == CaravanRunState.ArrivedAwaitingClaim)
                    {
                        int coins = run.finalPayoutCoins;
                        if (_portal.TryClaimCaravan(run.caravanId))
                        {
                            ProceduralSfxManager.Play(SfxType.Collect);
                            WorldFeedbackManager.Punch(transform, 0.20f, 0.32f);
                            WorldFeedbackManager.SpawnSparkles(transform.position + Vector3.up * 1.5f, new Color(1f, 0.88f, 0.28f), 18);
                            WorldFeedbackManager.SpawnPopup(transform.position + Vector3.up * 2.2f, $"+{coins} Koin Trading!", new Color(1f, 0.90f, 0.30f));
                            if (UIManager.Instance != null)
                            {
                                UIManager.Instance.RefreshTopHud();
                            }
                            return;
                        }
                    }
                }

                if (UIManager.Instance != null)
                {
                    UIManager.Instance.OpenTradingPortalPopup();
                }
                return;
            }

            if (_barracks != null && UIManager.Instance != null)
            {
                UIManager.Instance.OpenBarracksPopup();
                return;
            }

            if (_production != null && UIManager.Instance != null)
            {
                UIManager.Instance.OpenProductionPopup(_production);
            }
        }

        private static Transform FindDeepChild(Transform parent, string targetName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name == targetName)
                {
                    return c;
                }

                Transform sub = FindDeepChild(c, targetName);
                if (sub != null)
                {
                    return sub;
                }
            }

            return null;
        }

        #endregion
    }
}
