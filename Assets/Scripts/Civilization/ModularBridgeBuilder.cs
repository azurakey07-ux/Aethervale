using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Aethervale.Core;
using Aethervale.Grid;
using Aethervale.UI;

namespace Aethervale.Civilization
{
    public enum BridgeStylePreset
    {
        WoodFrontier = 0, // Era 0-1: Jembatan Kayu Oak
        StoneArch = 1,    // Era 2: Jembatan Batu Melengkung
        GrandViaduct = 2  // Era 3+: Viaduct Batu Megah + Pilar Lentera
    }

    public enum BridgeWidthPreset
    {
        Narrow = 0, // 4.2m
        Medium = 1, // 7.2m
        Wide = 2    // 11.2m
    }

    /// <summary>
    /// Sistem Jembatan Manual Bebas [J]:
    /// - Panjang bebas sesuai tarikan user (8m .. 160m), lebar 3 pilihan (4.2m / 7.2m / 11.2m), 3 gaya Era (Kayu / Batu / Viaduct).
    /// - Kedua ujung otomatis menanam abutment & ramp batu/kayu ke dalam daratan (NOL celah melayang!) dan pilar turun ke dasar sungai.
    /// - Mendaftarkan ketinggian dek jembatan ke WorldTerrainSampler sehingga warga, hewan, dan kafilah bisa melintas mulus.
    /// </summary>
    public sealed class ModularBridgeBuilder : MonoBehaviour, ISaveableModule
    {
        public static ModularBridgeBuilder Instance { get; private set; }

        [Header("Materials (Auto-wired oleh Builder atau Fallback PBR)")]
        [SerializeField] private Material stoneMaterial;
        [SerializeField] private Material deckCobbleMaterial;
        [SerializeField] private Material woodPlankMaterial;
        [SerializeField] private LayerMask groundLayerMask = ~0;

        [Serializable]
        private class BridgeRecord
        {
            public string id;
            public BridgeStylePreset style;
            public BridgeWidthPreset widthPreset;
            public Vector3 startPos;
            public Vector3 endPos;
            public float archRise;
        }

        [Serializable]
        private class BridgeSaveBundle
        {
            public List<BridgeRecord> bridges = new List<BridgeRecord>();
        }

        private readonly List<BridgeRecord> _records = new List<BridgeRecord>();
        private readonly List<GameObject> _spawnedBridges = new List<GameObject>();

        private Transform _bridgesRoot;
        private Transform _previewRoot;
        private Material _previewValidMat;
        private Material _previewInvalidMat;
        private Camera _mainCam;

        private bool _isDrawing;
        private bool _hasStart;
        private Vector3 _startPos;
        private Vector3 _hoverPos;
        private BridgeStylePreset _activeStyle = BridgeStylePreset.WoodFrontier;
        private BridgeWidthPreset _activeWidth = BridgeWidthPreset.Medium;

        public bool IsBridgeModeActive => _isDrawing;
        public BridgeStylePreset ActiveStyle => _activeStyle;
        public BridgeWidthPreset ActiveWidth => _activeWidth;
        public string SaveModuleKey => "ModularBridges";

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            EnsureSetup();
            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.RegisterModule(this);
            }
        }

        private void OnDestroy()
        {
            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.UnregisterModule(this);
            }
        }

        public void ConfigureMaterials(Material stone, Material deckCobble, Material wood)
        {
            if (stone != null) stoneMaterial = stone;
            if (deckCobble != null) deckCobbleMaterial = deckCobble;
            if (wood != null) woodPlankMaterial = wood;
        }

        public static float GetWidthMeters(BridgeWidthPreset preset)
        {
            switch (preset)
            {
                case BridgeWidthPreset.Narrow: return 4.2f;
                case BridgeWidthPreset.Wide: return 11.2f;
                case BridgeWidthPreset.Medium:
                default: return 7.2f;
            }
        }

        public static int GetCostPerSegment(BridgeStylePreset style, BridgeWidthPreset width)
        {
            int baseCost = style == BridgeStylePreset.WoodFrontier ? 16 : (style == BridgeStylePreset.StoneArch ? 36 : 62);
            float wMult = width == BridgeWidthPreset.Narrow ? 0.75f : (width == BridgeWidthPreset.Wide ? 1.45f : 1.0f);
            return Mathf.RoundToInt(baseCost * wMult);
        }

        public void StartBridgeDrawing(BridgeStylePreset style, BridgeWidthPreset width)
        {
            EnsureSetup();
            _activeStyle = style;
            _activeWidth = width;
            _isDrawing = true;
            _hasStart = false;

            ModularWallBuilder.Instance?.CancelAllModes();
            GridManager gm = FindAnyObjectByType<GridManager>();
            if (gm != null && gm.IsPlacing) gm.CancelPlacement();

            UIManager.Instance?.ShowToast(
                $"[J] Jembatan Manual: {GetStyleLabel(_activeStyle)} ({GetWidthMeters(_activeWidth):F1}m) | Klik tepi darat A -> tarik ke tepi B | [R] Gaya | [1/2/3] Lebar | Esc batal",
                4.0f);
        }

        public void ToggleBridgeMode()
        {
            if (_isDrawing) CancelMode();
            else StartBridgeDrawing(_activeStyle, _activeWidth);
        }

        public void CancelMode()
        {
            _isDrawing = false;
            _hasStart = false;
            ClearPreview();
        }

        /// <summary>
        /// Dipakai oleh AethervaleV2Builder (Sandbox) atau save loader untuk membangun jembatan yang 100% menancap ke daratan.
        /// </summary>
        public void SpawnPrebuiltBridge(Vector3 startXZ, Vector3 endXZ, BridgeStylePreset style, BridgeWidthPreset width)
        {
            EnsureSetup();
            Vector3 s = GroundedPoint(startXZ);
            Vector3 e = GroundedPoint(endXZ);
            BridgeRecord rec = new BridgeRecord
            {
                id = Guid.NewGuid().ToString("N"),
                style = style,
                widthPreset = width,
                startPos = s,
                endPos = e,
                archRise = ComputeRecommendedArch(s, e, style)
            };
            _records.Add(rec);
            BuildBridgeMeshObject(rec);
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.jKey.wasPressedThisFrame)
                {
                    ToggleBridgeMode();
                    return;
                }

                if (_isDrawing)
                {
                    if (kb.escapeKey.wasPressedThisFrame)
                    {
                        CancelMode();
                        UIManager.Instance?.ShowToast("Mode Jembatan Manual dibatalkan.", 1.6f);
                        return;
                    }
                    if (kb.rKey.wasPressedThisFrame)
                    {
                        _activeStyle = (BridgeStylePreset)(((int)_activeStyle + 1) % 3);
                        UIManager.Instance?.ShowToast($"Gaya Jembatan -> {GetStyleLabel(_activeStyle)}", 2.0f);
                    }
                    if (kb.digit1Key.wasPressedThisFrame) { _activeWidth = BridgeWidthPreset.Narrow; UIManager.Instance?.ShowToast("Lebar Jembatan -> Sempit (4.2m)", 1.8f); }
                    if (kb.digit2Key.wasPressedThisFrame) { _activeWidth = BridgeWidthPreset.Medium; UIManager.Instance?.ShowToast("Lebar Jembatan -> Sedang (7.2m)", 1.8f); }
                    if (kb.digit3Key.wasPressedThisFrame) { _activeWidth = BridgeWidthPreset.Wide; UIManager.Instance?.ShowToast("Lebar Jembatan -> Lebar (11.2m)", 1.8f); }
                }
            }

            if (!_isDrawing) return;

            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 screenPos = mouse.position.ReadValue();

            if (mouse.rightButton.wasPressedThisFrame)
            {
                if (_hasStart)
                {
                    _hasStart = false;
                    ClearPreview();
                    UIManager.Instance?.ShowToast("Titik awal jembatan di-reset. Klik tepi darat baru atau Esc batal.", 2.0f);
                }
                else
                {
                    CancelMode();
                }
                return;
            }

            if (UIInputGuard.IsPointerOverUI(screenPos)) return;
            if (!TryScreenToWorld(screenPos, out Vector3 worldPt))
            {
                ClearPreview();
                return;
            }

            _hoverPos = GroundedPoint(worldPt);
            RefreshPreview();

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (!_hasStart)
                {
                    if (_hoverPos.y < WorldTerrainSampler.WaterLevelY - 0.1f)
                    {
                        UIManager.Instance?.ShowToast("Titik awal jembatan harus berada di tepi daratan (bukan di dasar sungai)!", 2.4f);
                        return;
                    }
                    _startPos = _hoverPos;
                    _hasStart = true;
                }
                else
                {
                    CommitBridge(_startPos, _hoverPos);
                }
            }
        }

        private void CommitBridge(Vector3 a, Vector3 b)
        {
            if (!ValidateBridge(a, b, out int segs, out int totalCost, out string failMsg))
            {
                UIManager.Instance?.ShowToast(failMsg, 2.6f);
                return;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null && totalCost > 0)
            {
                inv.TrySpendCoins(totalCost);
            }

            BridgeRecord rec = new BridgeRecord
            {
                id = Guid.NewGuid().ToString("N"),
                style = _activeStyle,
                widthPreset = _activeWidth,
                startPos = a,
                endPos = b,
                archRise = ComputeRecommendedArch(a, b, _activeStyle)
            };
            _records.Add(rec);
            BuildBridgeMeshObject(rec);

            _hasStart = false;
            ClearPreview();
            UIManager.Instance?.ShowToast(
                $"Jembatan {GetStyleLabel(rec.style)} ({Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)):F0}m × {GetWidthMeters(rec.widthPreset):F1}m) dibangun (-{totalCost} Koin)!",
                3.2f);
        }

        private bool ValidateBridge(Vector3 a, Vector3 b, out int segments, out int totalCost, out string failMsg)
        {
            float span = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            segments = Mathf.Max(2, Mathf.CeilToInt(span / 8.0f));
            totalCost = segments * GetCostPerSegment(_activeStyle, _activeWidth);

            if (span < 8f)
            {
                failMsg = "Bentang jembatan terlalu pendek (minimal 8 meter).";
                return false;
            }
            if (span > 180f)
            {
                failMsg = "Bentang jembatan terlalu panjang (maksimal 180 meter).";
                return false;
            }
            if (b.y < WorldTerrainSampler.WaterLevelY - 0.1f)
            {
                failMsg = "Ujung jembatan harus menjejak ke daratan seberang!";
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null && !inv.CanAffordCoins(totalCost))
            {
                failMsg = $"Koin tidak cukup (butuh {totalCost} Koin untuk bentang {span:F0}m).";
                return false;
            }

            failMsg = string.Empty;
            return true;
        }

        private static float ComputeRecommendedArch(Vector3 a, Vector3 b, BridgeStylePreset style)
        {
            float span = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            float midBaseY = (a.y + b.y) * 0.5f;
            float minWaterClearance = Mathf.Max(0f, (WorldTerrainSampler.WaterLevelY + 2.1f) - midBaseY);
            float baseArch = style == BridgeStylePreset.WoodFrontier
                ? Mathf.Clamp(span * 0.045f, 0.8f, 2.2f)
                : (style == BridgeStylePreset.StoneArch ? Mathf.Clamp(span * 0.065f, 1.5f, 4.2f) : Mathf.Clamp(span * 0.085f, 2.4f, 6.5f));
            return Mathf.Max(baseArch, minWaterClearance);
        }

        private void BuildBridgeMeshObject(BridgeRecord rec)
        {
            EnsureSetup();
            WorldTerrainSampler.RegisterDynamicBridge(rec.startPos, rec.endPos, GetWidthMeters(rec.widthPreset), rec.archRise);

            Vector3 delta = rec.endPos - rec.startPos;
            Vector3 flatDelta = new Vector3(delta.x, 0f, delta.z);
            float span = flatDelta.magnitude;
            if (span < 1f) return;

            Vector3 fwd = flatDelta.normalized;
            Quaternion yaw = Quaternion.LookRotation(fwd, Vector3.up);
            float width = GetWidthMeters(rec.widthPreset);
            bool isWood = rec.style == BridgeStylePreset.WoodFrontier;

            GameObject root = new GameObject($"PlayerBridge_{rec.style}_{Mathf.RoundToInt(span)}m");
            root.transform.SetParent(_bridgesRoot, false);
            _spawnedBridges.Add(root);

            Material mainMat = isWood ? woodPlankMaterial : stoneMaterial;
            Material roadMat = isWood ? woodPlankMaterial : deckCobbleMaterial;

            // 1. Auto-Abutment & Ramp Tanah/Batu yang menanam 5m ke dalam kedua tebing (ZERO FLOATING!)
            BuildBankAbutment(root.transform, rec.startPos, -fwd, width, mainMat, isWood);
            BuildBankAbutment(root.transform, rec.endPos, fwd, width, mainMat, isWood);

            // 2. Dek Melengkung Halus + Parapet/Pagar Samping + Collider
            int slices = Mathf.Clamp(Mathf.CeilToInt(span / 3.2f), 6, 48);
            float sliceLen = span / slices;
            for (int i = 0; i < slices; i++)
            {
                float t0 = i / (float)slices;
                float t1 = (i + 1) / (float)slices;
                float tMid = (t0 + t1) * 0.5f;

                Vector3 p0 = EvalDeckPos(rec, t0);
                Vector3 p1 = EvalDeckPos(rec, t1);
                Vector3 pMid = (p0 + p1) * 0.5f;
                Vector3 segDir = (p1 - p0).normalized;
                Quaternion segRot = Quaternion.LookRotation(segDir, Vector3.up);
                float segLen = Vector3.Distance(p0, p1) + 0.18f;

                // Badan dek & jalan
                GameObject deck = CreatePart(PrimitiveType.Cube, $"Deck_{i}", root.transform, pMid - Vector3.up * 0.35f, new Vector3(width, 0.72f, segLen), roadMat, segRot, keepCollider: true);
                if (!isWood)
                {
                    // Arch stone soffit under deck
                    CreatePart(PrimitiveType.Cube, $"Soffit_{i}", root.transform, pMid - Vector3.up * 0.85f, new Vector3(width * 0.94f, 0.55f, segLen), mainMat, segRot, keepCollider: false);
                }

                // Parapet / Pagar kiri-kanan
                float railH = isWood ? 0.85f : (rec.style == BridgeStylePreset.GrandViaduct ? 1.25f : 1.05f);
                float railW = isWood ? 0.24f : 0.48f;
                Vector3 right = Vector3.Cross(Vector3.up, segDir).normalized;
                CreatePart(PrimitiveType.Cube, $"RailL_{i}", root.transform, pMid - right * (width * 0.5f - railW * 0.5f) + Vector3.up * (railH * 0.5f), new Vector3(railW, railH, segLen), mainMat, segRot, keepCollider: false);
                CreatePart(PrimitiveType.Cube, $"RailR_{i}", root.transform, pMid + right * (width * 0.5f - railW * 0.5f) + Vector3.up * (railH * 0.5f), new Vector3(railW, railH, segLen), mainMat, segRot, keepCollider: false);
                _ = deck;
            }

            // 3. Pilar Batu/Kayu Menancap Sampai Dasar Sungai (tidak pernah gantung!)
            int pierCount = Mathf.Clamp(Mathf.FloorToInt(span / 11f), 1, 12);
            for (int p = 1; p <= pierCount; p++)
            {
                float t = p / (float)(pierCount + 1);
                Vector3 deckPt = EvalDeckPos(rec, t);
                float bedY = WorldTerrainSampler.SampleHeight(deckPt.x, deckPt.z) - 2.6f;
                float pierH = Mathf.Max(2.5f, deckPt.y - bedY);
                Vector3 pierCenter = new Vector3(deckPt.x, bedY + pierH * 0.5f, deckPt.z);

                if (isWood)
                {
                    Vector3 right = yaw * Vector3.right;
                    CreatePart(PrimitiveType.Cylinder, $"WoodPostL_{p}", root.transform, pierCenter - right * (width * 0.36f), new Vector3(0.55f, pierH * 0.5f, 0.55f), woodPlankMaterial, Quaternion.identity, keepCollider: false);
                    CreatePart(PrimitiveType.Cylinder, $"WoodPostR_{p}", root.transform, pierCenter + right * (width * 0.36f), new Vector3(0.55f, pierH * 0.5f, 0.55f), woodPlankMaterial, Quaternion.identity, keepCollider: false);
                }
                else
                {
                    CreatePart(PrimitiveType.Cube, $"StonePier_{p}", root.transform, pierCenter, new Vector3(width * 0.92f, pierH, 2.2f), stoneMaterial, yaw, keepCollider: false);
                }
            }

            // 4. Menara Pilar Gerbang Jembatan untuk GrandViaduct / StoneArch
            if (!isWood)
            {
                Vector3 right = yaw * Vector3.right;
                float postH = rec.style == BridgeStylePreset.GrandViaduct ? 3.8f : 2.1f;
                Vector3[] ends = { rec.startPos, rec.endPos };
                for (int eIdx = 0; eIdx < ends.Length; eIdx++)
                {
                    Vector3 ep = ends[eIdx];
                    CreatePart(PrimitiveType.Cube, $"PylonL_{eIdx}", root.transform, ep - right * (width * 0.52f) + Vector3.up * (postH * 0.5f - 0.5f), new Vector3(1.1f, postH, 1.1f), stoneMaterial, yaw, keepCollider: false);
                    CreatePart(PrimitiveType.Cube, $"PylonR_{eIdx}", root.transform, ep + right * (width * 0.52f) + Vector3.up * (postH * 0.5f - 0.5f), new Vector3(1.1f, postH, 1.1f), stoneMaterial, yaw, keepCollider: false);
                }
            }
        }

        private void BuildBankAbutment(Transform parent, Vector3 bankPt, Vector3 inlandDir, float width, Material mat, bool isWood)
        {
            Quaternion rot = Quaternion.LookRotation(inlandDir, Vector3.up);
            // Ramp miring 5.5m masuk ke daratan + fondasi dalam 4m ke bawah agar 100% menyatu ke lereng sungai!
            Vector3 rampStart = bankPt;
            Vector3 rampEnd = bankPt + inlandDir * 5.2f;
            rampEnd.y = WorldTerrainSampler.SampleHeight(rampEnd.x, rampEnd.z) - 0.25f;
            Vector3 mid = (rampStart + rampEnd) * 0.5f;
            Vector3 rampDir = (rampEnd - rampStart).normalized;
            Quaternion rampRot = Quaternion.LookRotation(rampDir, Vector3.up);

            CreatePart(PrimitiveType.Cube, "BankRamp", parent, mid - Vector3.up * 0.35f, new Vector3(width * 1.04f, 0.85f, Vector3.Distance(rampStart, rampEnd) + 0.6f), isWood ? woodPlankMaterial : deckCobbleMaterial, rampRot, keepCollider: true);
            CreatePart(PrimitiveType.Cube, "BankAbutmentFoundation", parent, bankPt + inlandDir * 1.4f - Vector3.up * 2.2f, new Vector3(width * 1.08f, 4.4f, 4.8f), mat, rot, keepCollider: false);
        }

        private static Vector3 EvalDeckPos(BridgeRecord rec, float t)
        {
            Vector3 p = Vector3.Lerp(rec.startPos, rec.endPos, t);
            p.y += Mathf.Sin(t * Mathf.PI) * rec.archRise;
            return p;
        }

        private void RefreshPreview()
        {
            ClearPreview();
            EnsureSetup();

            if (!_hasStart)
            {
                bool ok = _hoverPos.y >= WorldTerrainSampler.WaterLevelY - 0.1f;
                SpawnGhostMarker(_hoverPos, GetWidthMeters(_activeWidth), ok ? _previewValidMat : _previewInvalidMat);
                return;
            }

            bool valid = ValidateBridge(_startPos, _hoverPos, out _, out _, out _);
            Material m = valid ? _previewValidMat : _previewInvalidMat;
            float w = GetWidthMeters(_activeWidth);
            SpawnGhostMarker(_startPos, w, m);
            SpawnGhostMarker(_hoverPos, w, m);

            float arch = ComputeRecommendedArch(_startPos, _hoverPos, _activeStyle);
            BridgeRecord tmp = new BridgeRecord { startPos = _startPos, endPos = _hoverPos, archRise = arch };
            int steps = 14;
            for (int i = 0; i < steps; i++)
            {
                Vector3 a = EvalDeckPos(tmp, i / (float)steps);
                Vector3 b = EvalDeckPos(tmp, (i + 1) / (float)steps);
                Vector3 mid = (a + b) * 0.5f;
                Vector3 dir = (b - a).normalized;
                if (dir.sqrMagnitude < 0.001f) continue;
                CreatePart(PrimitiveType.Cube, $"Prev_{i}", _previewRoot, mid, new Vector3(w, 0.6f, Vector3.Distance(a, b) + 0.1f), m, Quaternion.LookRotation(dir, Vector3.up), keepCollider: false);
            }
        }

        private void SpawnGhostMarker(Vector3 pos, float width, Material mat)
        {
            CreatePart(PrimitiveType.Cylinder, "EndAnchor", _previewRoot, pos + Vector3.up * 1.2f, new Vector3(width * 0.45f, 1.2f, width * 0.45f), mat, Quaternion.identity, keepCollider: false);
        }

        private void ClearPreview()
        {
            if (_previewRoot == null) return;
            for (int i = _previewRoot.childCount - 1; i >= 0; i--) Destroy(_previewRoot.GetChild(i).gameObject);
        }

        private bool TryScreenToWorld(Vector2 screenPos, out Vector3 worldPos)
        {
            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null) { worldPos = Vector3.zero; return false; }

            Ray ray = _mainCam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 1600f, groundLayerMask))
            {
                worldPos = hit.point;
                return true;
            }
            Plane p = new Plane(Vector3.up, Vector3.zero);
            if (p.Raycast(ray, out float enter) && enter > 0f)
            {
                worldPos = ray.GetPoint(enter);
                return true;
            }
            worldPos = Vector3.zero;
            return false;
        }

        private static Vector3 GroundedPoint(Vector3 raw)
        {
            return new Vector3(raw.x, WorldTerrainSampler.SampleHeight(raw.x, raw.z), raw.z);
        }

        private void EnsureSetup()
        {
            if (_bridgesRoot == null)
            {
                GameObject existing = GameObject.Find("PlayerBridges");
                _bridgesRoot = existing != null ? existing.transform : new GameObject("PlayerBridges").transform;
            }
            if (_previewRoot == null)
            {
                GameObject pr = new GameObject("BridgeDrawPreview");
                pr.transform.SetParent(_bridgesRoot, false);
                _previewRoot = pr.transform;
            }

            if (stoneMaterial == null) stoneMaterial = MakeMat("BridgeStoneRuntime", new Color(0.54f, 0.51f, 0.46f), 0.24f);
            if (deckCobbleMaterial == null) deckCobbleMaterial = MakeMat("BridgeDeckRuntime", new Color(0.46f, 0.44f, 0.40f), 0.20f);
            if (woodPlankMaterial == null) woodPlankMaterial = MakeMat("BridgeWoodRuntime", new Color(0.42f, 0.29f, 0.17f), 0.18f);
            if (_previewValidMat == null) _previewValidMat = MakeUnlit(new Color(0.20f, 0.88f, 0.45f, 0.55f));
            if (_previewInvalidMat == null) _previewInvalidMat = MakeUnlit(new Color(0.95f, 0.24f, 0.20f, 0.55f));
        }

        private static GameObject CreatePart(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion rot, bool keepCollider)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            if (!keepCollider)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            return go;
        }

        private static Material MakeMat(string name, Color col, float smooth)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(sh) { name = name, enableInstancing = true };
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        private static Material MakeUnlit(Color col)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            Material m = new Material(sh);
            m.SetColor("_BaseColor", col);
            return m;
        }

        public static string GetStyleLabel(BridgeStylePreset style)
        {
            switch (style)
            {
                case BridgeStylePreset.WoodFrontier: return "Jembatan Kayu Era 0–1";
                case BridgeStylePreset.GrandViaduct: return "Grand Viaduct Batu Era 3+";
                case BridgeStylePreset.StoneArch:
                default: return "Jembatan Batu Lengkung Era 2";
            }
        }

        #region ISaveableModule

        public string ExportModuleJson()
        {
            BridgeSaveBundle b = new BridgeSaveBundle();
            b.bridges.AddRange(_records);
            return JsonUtility.ToJson(b);
        }

        public void ImportModuleJson(string json, double offlineElapsedSeconds)
        {
            if (string.IsNullOrEmpty(json)) return;
            BridgeSaveBundle b = JsonUtility.FromJson<BridgeSaveBundle>(json);
            if (b == null || b.bridges == null) return;

            for (int i = 0; i < _spawnedBridges.Count; i++)
            {
                if (_spawnedBridges[i] != null) Destroy(_spawnedBridges[i]);
            }
            _spawnedBridges.Clear();
            _records.Clear();
            WorldTerrainSampler.ClearDynamicBridges();

            for (int i = 0; i < b.bridges.Count; i++)
            {
                BridgeRecord rec = b.bridges[i];
                if (rec == null) continue;
                _records.Add(rec);
                BuildBridgeMeshObject(rec);
            }
        }

        #endregion
    }
}
