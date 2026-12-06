using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Aethervale.Core;
using Aethervale.Grid;
using Aethervale.UI;
using Aethervale.Visuals;

namespace Aethervale.Civilization
{
    public enum WallStylePreset
    {
        WoodPalisade = 0,
        StoneCurtain = 1
    }

    /// <summary>
    /// Sistem pembangunan tembok pertahanan & benteng bebas (angle-free click-drag) untuk Aethervale 2.0.
    /// Mendukung Palisade Kayu (Era 0-1), Stone Curtain Wall + Bastion (Era 2+), upgrade Gerbang [H], dan Save/Load penuh.
    /// </summary>
    public sealed class ModularWallBuilder : MonoBehaviour, ISaveableModule
    {
        public static ModularWallBuilder Instance { get; private set; }

        [Header("Wave 2 Prefabs (Optional — Fallback PBR Prosedural Otomatis Jika Kosong)")]
        [SerializeField] private GameObject stoneWallPrefab;
        [SerializeField] private GameObject stoneBastionPrefab;
        [SerializeField] private GameObject stoneGatehousePrefab;
        [SerializeField] private GameObject woodPalisadePrefab;

        [Header("Fallback Materials")]
        [SerializeField] private Material stoneFallbackMaterial;
        [SerializeField] private Material woodFallbackMaterial;
        [SerializeField] private Material ironFallbackMaterial;

        [Header("Geometry & Economy")]
        [SerializeField] private float segmentLength = 6.0f;
        [SerializeField] private float freeformSnapStep = 1.5f;
        [SerializeField] private float bastionSnapRadius = 2.4f;
        [SerializeField] private int palisadeCostPerSegment = 15;
        [SerializeField] private int stoneCostPerSegment = 40;
        [SerializeField] private int gateUpgradeCost = 75;
        [SerializeField] private LayerMask groundLayerMask = ~0;

        [Serializable]
        private class WallSegmentRecord
        {
            public string id;
            public WallStylePreset style;
            public Vector3 startPos;
            public Vector3 endPos;
            public bool isGatehouse;
        }

        [Serializable]
        private class WallSavePayload
        {
            public List<WallSegmentRecord> segments = new List<WallSegmentRecord>();
        }

        private readonly List<WallSegmentRecord> _records = new List<WallSegmentRecord>();
        private readonly Dictionary<string, GameObject> _spawnedSegmentGroups = new Dictionary<string, GameObject>();
        private readonly List<Vector3> _bastionPositions = new List<Vector3>();
        private readonly List<GameObject> _bastionObjects = new List<GameObject>();

        private Transform _wallsRoot;
        private Transform _previewRoot;
        private Material _previewValidMat;
        private Material _previewInvalidMat;

        private bool _isDrawingWall;
        private bool _hasAnchorPoint;
        private bool _isGateMode;
        private WallStylePreset _activeStyle = WallStylePreset.StoneCurtain;
        private Vector3 _anchorWorldPos;
        private Vector3 _hoverWorldPos;
        private Camera _mainCam;

        public bool IsWallModeActive => _isDrawingWall || _isGateMode;
        public WallStylePreset ActiveStyle => _activeStyle;
        public int BuiltSegmentCount => _records.Count;

        public string SaveModuleKey => "ModularWalls";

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
            EnsureRootsAndMaterials();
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

        public void ConfigurePrefabs(
            GameObject stoneWall,
            GameObject stoneBastion,
            GameObject stoneGatehouse,
            GameObject woodPalisade,
            Material stoneMat,
            Material woodMat,
            Material ironMat)
        {
            if (stoneWall != null) stoneWallPrefab = stoneWall;
            if (stoneBastion != null) stoneBastionPrefab = stoneBastion;
            if (stoneGatehouse != null) stoneGatehousePrefab = stoneGatehouse;
            if (woodPalisade != null) woodPalisadePrefab = woodPalisade;
            if (stoneMat != null) stoneFallbackMaterial = stoneMat;
            if (woodMat != null) woodFallbackMaterial = woodMat;
            if (ironMat != null) ironFallbackMaterial = ironMat;
        }

        public void ToggleWallMode()
        {
            if (_isDrawingWall)
            {
                CancelAllModes();
            }
            else
            {
                StartWallDrawing(_activeStyle);
            }
        }

        public void StartWallDrawing(WallStylePreset style)
        {
            EnsureRootsAndMaterials();
            _activeStyle = style;
            _isDrawingWall = true;
            _isGateMode = false;
            _hasAnchorPoint = false;

            GridManager gm = FindAnyObjectByType<GridManager>();
            if (gm != null && gm.IsPlacing)
            {
                gm.CancelPlacement();
            }

            string label = style == WallStylePreset.WoodPalisade ? "Palisade Kayu (15 Koin/seg)" : "Tembok Batu Benteng (40 Koin/seg)";
            UIManager.Instance?.ShowToast($"[V] Mode Tembok Bebas: {label} | Klik titik awal -> geser & klik titik akhir | Klik Kanan/Esc batal", 3.5f);
        }

        public void StartGateUpgradeMode()
        {
            EnsureRootsAndMaterials();
            _isDrawingWall = false;
            _hasAnchorPoint = false;
            _isGateMode = true;
            ClearPreview();
            UIManager.Instance?.ShowToast($"[H] Klik segmen tembok mana saja untuk ubah jadi Gerbang Benteng ({gateUpgradeCost} Koin).", 3.2f);
        }

        public void CancelAllModes()
        {
            _isDrawingWall = false;
            _isGateMode = false;
            _hasAnchorPoint = false;
            ClearPreview();
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.vKey.wasPressedThisFrame)
                {
                    ToggleWallMode();
                    return;
                }

                if (kb.hKey.wasPressedThisFrame)
                {
                    if (!TryUpgradeSegmentUnderPointer())
                    {
                        StartGateUpgradeMode();
                    }
                    return;
                }

                if (_isDrawingWall && kb.rKey.wasPressedThisFrame)
                {
                    _activeStyle = _activeStyle == WallStylePreset.StoneCurtain
                        ? WallStylePreset.WoodPalisade
                        : WallStylePreset.StoneCurtain;
                    string modeName = _activeStyle == WallStylePreset.WoodPalisade ? "Palisade Kayu (15 Koin)" : "Tembok Batu (40 Koin)";
                    UIManager.Instance?.ShowToast($"Ganti material tembok -> {modeName}", 2.2f);
                }

                if ((_isDrawingWall || _isGateMode) && kb.escapeKey.wasPressedThisFrame)
                {
                    CancelAllModes();
                    UIManager.Instance?.ShowToast("Mode pembangunan tembok dibatalkan.", 1.6f);
                    return;
                }
            }

            if (!_isDrawingWall && !_isGateMode)
            {
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            Vector2 screenPos = mouse.position.ReadValue();
            if (mouse.rightButton.wasPressedThisFrame)
            {
                if (_hasAnchorPoint)
                {
                    _hasAnchorPoint = false;
                    ClearPreview();
                    UIManager.Instance?.ShowToast("Titik awal tembok di-reset. Klik titik awal baru atau Esc untuk keluar.", 2.0f);
                }
                else
                {
                    CancelAllModes();
                }
                return;
            }

            if (UIInputGuard.IsPointerOverUI(screenPos))
            {
                return;
            }

            if (_isGateMode)
            {
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    TryUpgradeSegmentUnderPointer();
                }
                return;
            }

            if (!TryScreenToSnappedTerrain(screenPos, out Vector3 snappedPos))
            {
                ClearPreview();
                return;
            }

            _hoverWorldPos = snappedPos;
            RefreshWallPreview();

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (!_hasAnchorPoint)
                {
                    if (!IsTerrainBuildable(snappedPos))
                    {
                        UIManager.Instance?.ShowToast("Tidak bisa memulai tembok di dalam air sungai/laut!", 2.0f);
                        return;
                    }
                    _anchorWorldPos = snappedPos;
                    _hasAnchorPoint = true;
                }
                else
                {
                    float dist = Vector3.Distance(
                        new Vector3(_anchorWorldPos.x, 0f, _anchorWorldPos.z),
                        new Vector3(snappedPos.x, 0f, snappedPos.z));

                    if (dist < 2.2f)
                    {
                        UIManager.Instance?.ShowToast("Tarik lebih jauh (>= 2.5m) untuk membuat bentangan tembok.", 2.0f);
                        return;
                    }

                    CommitWallRun(_anchorWorldPos, snappedPos, _activeStyle);
                    _anchorWorldPos = snappedPos; // Chain continue secara mulus ala Anno / Total War!
                    RefreshWallPreview();
                }
            }
        }

        private bool TryScreenToSnappedTerrain(Vector2 screenPos, out Vector3 worldPos)
        {
            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null)
            {
                worldPos = Vector3.zero;
                return false;
            }

            Ray ray = _mainCam.ScreenPointToRay(screenPos);
            Vector3 rawHit;
            if (Physics.Raycast(ray, out RaycastHit hit, 1400f, groundLayerMask))
            {
                rawHit = hit.point;
            }
            else
            {
                Plane plane = new Plane(Vector3.up, Vector3.zero);
                if (!plane.Raycast(ray, out float enter) || enter <= 0f)
                {
                    worldPos = Vector3.zero;
                    return false;
                }
                rawHit = ray.GetPoint(enter);
            }

            // Snap ke bastion terdekat (2.4m) supaya tembok tersambung rapat menjadi benteng tertutup
            for (int i = 0; i < _bastionPositions.Count; i++)
            {
                Vector3 bp = _bastionPositions[i];
                float d = Vector2.Distance(new Vector2(rawHit.x, rawHit.z), new Vector2(bp.x, bp.z));
                if (d <= bastionSnapRadius)
                {
                    worldPos = bp;
                    return true;
                }
            }

            float sx = Mathf.Round(rawHit.x / freeformSnapStep) * freeformSnapStep;
            float sz = Mathf.Round(rawHit.z / freeformSnapStep) * freeformSnapStep;
            float sy = WorldTerrainSampler.SampleHeight(sx, sz);
            worldPos = new Vector3(sx, sy, sz);
            return true;
        }

        private static bool IsTerrainBuildable(Vector3 p)
        {
            return p.y > WorldTerrainSampler.WaterLevelY + 0.12f || WorldTerrainSampler.IsNearBridgeDeck(p.x, p.z);
        }

        private bool CanBuildWallRun(Vector3 startPos, Vector3 endPos, WallStylePreset style, out int segCount, out int totalCost, out string failMsg)
        {
            Vector2 delta2D = new Vector2(endPos.x - startPos.x, endPos.z - startPos.z);
            float dist = delta2D.magnitude;
            segCount = Mathf.Max(1, Mathf.RoundToInt(dist / segmentLength));
            int unitCost = style == WallStylePreset.WoodPalisade ? palisadeCostPerSegment : stoneCostPerSegment;
            totalCost = segCount * unitCost;

            for (int i = 0; i <= segCount; i++)
            {
                float t = i / (float)segCount;
                Vector3 sample = Vector3.Lerp(startPos, endPos, t);
                sample.y = WorldTerrainSampler.SampleHeight(sample.x, sample.z);
                if (!IsTerrainBuildable(sample))
                {
                    failMsg = "Lintasan tembok melewati perairan!";
                    return false;
                }
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null && !inv.CanAffordCoins(totalCost))
            {
                failMsg = $"Koin kurang ({totalCost} Koin untuk {segCount} segmen).";
                return false;
            }

            failMsg = string.Empty;
            return true;
        }

        private void CommitWallRun(Vector3 startPos, Vector3 endPos, WallStylePreset style)
        {
            if (!CanBuildWallRun(startPos, endPos, style, out int segCount, out int totalCost, out string failMsg))
            {
                UIManager.Instance?.ShowToast(failMsg, 2.4f);
                return;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null && totalCost > 0)
            {
                inv.TrySpendCoins(totalCost);
            }

            WallSegmentRecord rec = new WallSegmentRecord
            {
                id = Guid.NewGuid().ToString("N"),
                style = style,
                startPos = startPos,
                endPos = endPos,
                isGatehouse = false
            };
            _records.Add(rec);
            BuildWallRunVisuals(rec);

            UIManager.Instance?.ShowToast($"Benteng dibangun ({segCount} segmen, -{totalCost} Koin)! Klik titik berikutnya atau Klik Kanan untuk lepas.", 2.6f);
        }

        private bool TryUpgradeSegmentUnderPointer()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return false;
            if (!TryScreenToSnappedTerrain(mouse.position.ReadValue(), out Vector3 targetPos)) return false;

            WallSegmentRecord bestRec = null;
            float bestDist = 8.0f;
            for (int i = 0; i < _records.Count; i++)
            {
                WallSegmentRecord r = _records[i];
                if (r.isGatehouse) continue;
                Vector3 mid = (r.startPos + r.endPos) * 0.5f;
                float d = Vector2.Distance(new Vector2(targetPos.x, targetPos.z), new Vector2(mid.x, mid.z));
                if (d < bestDist)
                {
                    bestDist = d;
                    bestRec = r;
                }
            }

            if (bestRec == null)
            {
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null && !inv.CanAffordCoins(gateUpgradeCost))
            {
                UIManager.Instance?.ShowToast($"Butuh {gateUpgradeCost} Koin untuk membuat Gerbang Benteng.", 2.4f);
                return true;
            }
            if (inv != null)
            {
                inv.TrySpendCoins(gateUpgradeCost);
            }

            bestRec.isGatehouse = true;
            bestRec.style = WallStylePreset.StoneCurtain;
            if (_spawnedSegmentGroups.TryGetValue(bestRec.id, out GameObject oldGroup) && oldGroup != null)
            {
                Destroy(oldGroup);
                _spawnedSegmentGroups.Remove(bestRec.id);
            }

            BuildWallRunVisuals(bestRec);
            _isGateMode = false;
            UIManager.Instance?.ShowToast($"[H] Gerbang Benteng didirikan (-{gateUpgradeCost} Koin)! Unit dan kuda bisa melintas.", 2.8f);
            return true;
        }

        private void BuildWallRunVisuals(WallSegmentRecord rec)
        {
            EnsureRootsAndMaterials();
            EnsureBastionAt(rec.startPos, rec.style);
            EnsureBastionAt(rec.endPos, rec.style);

            GameObject runGroup = new GameObject($"WallRun_{rec.id.Substring(0, 6)}");
            runGroup.transform.SetParent(_wallsRoot, false);
            _spawnedSegmentGroups[rec.id] = runGroup;

            Vector3 dirXZ = new Vector3(rec.endPos.x - rec.startPos.x, 0f, rec.endPos.z - rec.startPos.z);
            float dist = dirXZ.magnitude;
            if (dist < 0.25f) return;

            int segCount = Mathf.Max(1, Mathf.RoundToInt(dist / segmentLength));
            float actualStep = dist / segCount;
            Quaternion yawRot = Quaternion.LookRotation(dirXZ.normalized, Vector3.up);
            int gateIdx = rec.isGatehouse ? segCount / 2 : -1;

            for (int i = 0; i < segCount; i++)
            {
                float tMid = (i + 0.5f) / segCount;
                Vector3 pos = Vector3.Lerp(rec.startPos, rec.endPos, tMid);
                pos.y = WorldTerrainSampler.SampleHeight(pos.x, pos.z);

                bool makeGate = (i == gateIdx);
                GameObject segGo = InstantiateWallPiece(rec.style, makeGate, actualStep, runGroup.transform);
                segGo.name = makeGate ? $"Gatehouse_{i}" : $"WallSeg_{i}";
                segGo.transform.SetPositionAndRotation(pos, yawRot);
                AddFoundationAndCollider(segGo, makeGate ? 2.4f : actualStep, makeGate);
            }
        }

        private void EnsureBastionAt(Vector3 pos, WallStylePreset style)
        {
            for (int i = 0; i < _bastionPositions.Count; i++)
            {
                if (Vector2.Distance(new Vector2(_bastionPositions[i].x, _bastionPositions[i].z), new Vector2(pos.x, pos.z)) <= 2.1f)
                {
                    return;
                }
            }

            Vector3 grounded = new Vector3(pos.x, WorldTerrainSampler.SampleHeight(pos.x, pos.z), pos.z);
            _bastionPositions.Add(grounded);

            GameObject bastion;
            if (style == WallStylePreset.StoneCurtain && stoneBastionPrefab != null)
            {
                bastion = Instantiate(stoneBastionPrefab, _wallsRoot);
            }
            else
            {
                bastion = BuildProceduralBastion(style, _wallsRoot);
            }
            bastion.name = $"WallBastion_{_bastionObjects.Count}";
            bastion.transform.position = grounded;
            AddFoundationAndCollider(bastion, 3.2f, false);
            _bastionObjects.Add(bastion);
        }

        private GameObject InstantiateWallPiece(WallStylePreset style, bool isGatehouse, float spanLength, Transform parent)
        {
            GameObject prefab = null;
            if (isGatehouse && stoneGatehousePrefab != null) prefab = stoneGatehousePrefab;
            else if (style == WallStylePreset.WoodPalisade && woodPalisadePrefab != null) prefab = woodPalisadePrefab;
            else if (style == WallStylePreset.StoneCurtain && stoneWallPrefab != null) prefab = stoneWallPrefab;

            if (prefab != null)
            {
                GameObject inst = Instantiate(prefab, parent);
                float stretchZ = Mathf.Clamp(spanLength / segmentLength, 0.55f, 1.8f);
                Vector3 ls = inst.transform.localScale;
                inst.transform.localScale = new Vector3(ls.x, ls.y, ls.z * stretchZ);
                return inst;
            }

            if (isGatehouse) return BuildProceduralGatehouse(spanLength, parent);
            if (style == WallStylePreset.WoodPalisade) return BuildProceduralPalisade(spanLength, parent);
            return BuildProceduralStoneCurtain(spanLength, parent);
        }

        private void RefreshWallPreview()
        {
            ClearPreview();
            EnsureRootsAndMaterials();

            Vector3 anchor = _hoverWorldPos;
            bool valid = IsTerrainBuildable(anchor);
            Material pMat = valid ? _previewValidMat : _previewInvalidMat;

            if (!_hasAnchorPoint)
            {
                SpawnPreviewMarker(anchor, 2.2f, 5.2f, pMat);
                return;
            }

            valid = CanBuildWallRun(_anchorWorldPos, _hoverWorldPos, _activeStyle, out int segCount, out _, out _);
            pMat = valid ? _previewValidMat : _previewInvalidMat;

            SpawnPreviewMarker(_anchorWorldPos, 2.4f, 5.4f, pMat);
            SpawnPreviewMarker(_hoverWorldPos, 2.4f, 5.4f, pMat);

            Vector3 dirXZ = new Vector3(_hoverWorldPos.x - _anchorWorldPos.x, 0f, _hoverWorldPos.z - _anchorWorldPos.z);
            float dist = dirXZ.magnitude;
            if (dist < 0.3f) return;

            float step = dist / segCount;
            Quaternion yaw = Quaternion.LookRotation(dirXZ.normalized, Vector3.up);
            float height = _activeStyle == WallStylePreset.WoodPalisade ? 3.2f : 4.6f;

            for (int i = 0; i < segCount; i++)
            {
                float tMid = (i + 0.5f) / segCount;
                Vector3 p = Vector3.Lerp(_anchorWorldPos, _hoverWorldPos, tMid);
                p.y = WorldTerrainSampler.SampleHeight(p.x, p.z) + height * 0.5f;

                GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = $"PreviewSeg_{i}";
                bar.transform.SetParent(_previewRoot, false);
                bar.transform.SetPositionAndRotation(p, yaw);
                bar.transform.localScale = new Vector3(1.5f, height, step * 0.96f);
                Destroy(bar.GetComponent<Collider>());
                MeshRenderer mr = bar.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = pMat;
            }
        }

        private void SpawnPreviewMarker(Vector3 worldPos, float radius, float height, Material mat)
        {
            GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.transform.SetParent(_previewRoot, false);
            cyl.transform.position = worldPos + Vector3.up * (height * 0.5f);
            cyl.transform.localScale = new Vector3(radius, height * 0.5f, radius);
            Destroy(cyl.GetComponent<Collider>());
            MeshRenderer mr = cyl.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = mat;
        }

        private void ClearPreview()
        {
            if (_previewRoot == null) return;
            for (int i = _previewRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(_previewRoot.GetChild(i).gameObject);
            }
        }

        private static void AddFoundationAndCollider(GameObject go, float span, bool isGatehouse)
        {
            if (go.GetComponent<SlopeAdaptiveFoundation>() == null)
            {
                go.AddComponent<SlopeAdaptiveFoundation>();
            }
            if (!isGatehouse && go.GetComponentInChildren<Collider>() == null)
            {
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 2.2f, 0f);
                bc.size = new Vector3(2.0f, 4.4f, Mathf.Max(2.2f, span));
            }
        }

        private void EnsureRootsAndMaterials()
        {
            if (_wallsRoot == null)
            {
                GameObject existing = GameObject.Find("FortificationWalls");
                _wallsRoot = existing != null ? existing.transform : new GameObject("FortificationWalls").transform;
            }
            if (_previewRoot == null)
            {
                GameObject pr = new GameObject("WallDrawPreview");
                pr.transform.SetParent(_wallsRoot, false);
                _previewRoot = pr.transform;
            }

            if (stoneFallbackMaterial == null) stoneFallbackMaterial = CreateRuntimePbrMat("Runtime_WallStone", new Color(0.56f, 0.54f, 0.50f, 1f), 0.25f);
            if (woodFallbackMaterial == null) woodFallbackMaterial = CreateRuntimePbrMat("Runtime_WallWood", new Color(0.42f, 0.29f, 0.18f, 1f), 0.18f);
            if (ironFallbackMaterial == null) ironFallbackMaterial = CreateRuntimePbrMat("Runtime_WallIron", new Color(0.22f, 0.24f, 0.27f, 1f), 0.58f, 0.85f);

            if (_previewValidMat == null) _previewValidMat = CreateGhostMat(new Color(0.22f, 0.88f, 0.42f, 0.48f));
            if (_previewInvalidMat == null) _previewInvalidMat = CreateGhostMat(new Color(0.95f, 0.25f, 0.22f, 0.48f));
        }

        private static Material CreateRuntimePbrMat(string name, Color col, float smooth, float metal = 0f)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(sh) { name = name, enableInstancing = true };
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        private static Material CreateGhostMat(Color col)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            Material m = new Material(sh);
            m.SetColor("_BaseColor", col);
            return m;
        }

        #region Procedural BG3 Fallback Geometry (Dipakai jika Wave 2 GLB belum diekstrak)

        private GameObject BuildProceduralStoneCurtain(float spanLength, Transform parent)
        {
            GameObject root = new GameObject("ProcStoneWall");
            root.transform.SetParent(parent, false);

            CreatePart(PrimitiveType.Cube, "Plinth", root.transform, new Vector3(0f, 0.5f, 0f), new Vector3(2.2f, 1.4f, spanLength), stoneFallbackMaterial);
            CreatePart(PrimitiveType.Cube, "Body", root.transform, new Vector3(0f, 2.3f, 0f), new Vector3(1.75f, 3.2f, spanLength), stoneFallbackMaterial);
            CreatePart(PrimitiveType.Cube, "TimberWalkway", root.transform, new Vector3(-0.35f, 3.85f, 0f), new Vector3(1.45f, 0.24f, spanLength), woodFallbackMaterial);

            int merlons = Mathf.Max(3, Mathf.RoundToInt(spanLength / 1.4f));
            for (int m = 0; m < merlons; m++)
            {
                float zOff = Mathf.Lerp(-spanLength * 0.42f, spanLength * 0.42f, merlons > 1 ? m / (float)(merlons - 1) : 0.5f);
                CreatePart(PrimitiveType.Cube, $"Merlon_{m}", root.transform, new Vector3(0.72f, 4.35f, zOff), new Vector3(0.45f, 0.95f, 0.85f), stoneFallbackMaterial);
            }
            return root;
        }

        private GameObject BuildProceduralPalisade(float spanLength, Transform parent)
        {
            GameObject root = new GameObject("ProcWoodPalisade");
            root.transform.SetParent(parent, false);

            CreatePart(PrimitiveType.Cube, "CrossBeamLow", root.transform, new Vector3(0f, 1.1f, 0f), new Vector3(0.55f, 0.26f, spanLength), woodFallbackMaterial);
            CreatePart(PrimitiveType.Cube, "CrossBeamTop", root.transform, new Vector3(0f, 2.35f, 0f), new Vector3(0.55f, 0.26f, spanLength), woodFallbackMaterial);

            int logs = Mathf.Max(6, Mathf.RoundToInt(spanLength / 0.55f));
            for (int i = 0; i < logs; i++)
            {
                float zOff = Mathf.Lerp(-spanLength * 0.48f, spanLength * 0.48f, logs > 1 ? i / (float)(logs - 1) : 0.5f);
                float h = 3.05f + Mathf.Sin(i * 1.7f) * 0.28f;
                CreatePart(PrimitiveType.Cylinder, $"Log_{i}", root.transform, new Vector3(0f, h * 0.5f - 0.1f, zOff), new Vector3(0.46f, h * 0.5f, 0.46f), woodFallbackMaterial);
            }
            return root;
        }

        private GameObject BuildProceduralBastion(WallStylePreset style, Transform parent)
        {
            GameObject root = new GameObject("ProcBastion");
            root.transform.SetParent(parent, false);
            if (style == WallStylePreset.WoodPalisade)
            {
                CreatePart(PrimitiveType.Cylinder, "TimberTower", root.transform, new Vector3(0f, 2.1f, 0f), new Vector3(2.2f, 2.2f, 2.2f), woodFallbackMaterial);
                CreatePart(PrimitiveType.Cube, "WatchDeck", root.transform, new Vector3(0f, 4.2f, 0f), new Vector3(2.8f, 0.35f, 2.8f), woodFallbackMaterial);
            }
            else
            {
                CreatePart(PrimitiveType.Cylinder, "StoneBastionBase", root.transform, new Vector3(0f, 2.5f, 0f), new Vector3(2.8f, 2.7f, 2.8f), stoneFallbackMaterial);
                CreatePart(PrimitiveType.Cylinder, "ParapetRim", root.transform, new Vector3(0f, 5.15f, 0f), new Vector3(3.1f, 0.45f, 3.1f), stoneFallbackMaterial);
                CreatePart(PrimitiveType.Cylinder, "RoofDeck", root.transform, new Vector3(0f, 4.95f, 0f), new Vector3(2.5f, 0.18f, 2.5f), woodFallbackMaterial);
            }
            return root;
        }

        private GameObject BuildProceduralGatehouse(float spanLength, Transform parent)
        {
            GameObject root = new GameObject("ProcGatehouse");
            root.transform.SetParent(parent, false);

            CreatePart(PrimitiveType.Cylinder, "LeftTurret", root.transform, new Vector3(0f, 3.1f, -spanLength * 0.34f), new Vector3(2.1f, 3.2f, 2.1f), stoneFallbackMaterial);
            CreatePart(PrimitiveType.Cylinder, "RightTurret", root.transform, new Vector3(0f, 3.1f, spanLength * 0.34f), new Vector3(2.1f, 3.2f, 2.1f), stoneFallbackMaterial);
            CreatePart(PrimitiveType.Cube, "GateArchLintel", root.transform, new Vector3(0f, 4.7f, 0f), new Vector3(2.6f, 1.8f, spanLength * 0.85f), stoneFallbackMaterial);
            CreatePart(PrimitiveType.Cube, "RaisedPortcullis", root.transform, new Vector3(0f, 3.55f, 0f), new Vector3(0.24f, 1.15f, spanLength * 0.46f), ironFallbackMaterial);
            return root;
        }

        private static GameObject CreatePart(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            return go;
        }

        #endregion

        #region ISaveableModule

        public string ExportModuleJson()
        {
            WallSavePayload payload = new WallSavePayload();
            payload.segments.AddRange(_records);
            return JsonUtility.ToJson(payload);
        }

        public void ImportModuleJson(string json, double offlineElapsedSeconds)
        {
            if (string.IsNullOrEmpty(json)) return;
            WallSavePayload payload = JsonUtility.FromJson<WallSavePayload>(json);
            if (payload == null || payload.segments == null) return;

            ClearAllWalls();
            for (int i = 0; i < payload.segments.Count; i++)
            {
                WallSegmentRecord rec = payload.segments[i];
                if (rec == null) continue;
                _records.Add(rec);
                BuildWallRunVisuals(rec);
            }
        }

        private void ClearAllWalls()
        {
            foreach (KeyValuePair<string, GameObject> kv in _spawnedSegmentGroups)
            {
                if (kv.Value != null) Destroy(kv.Value);
            }
            _spawnedSegmentGroups.Clear();

            for (int i = 0; i < _bastionObjects.Count; i++)
            {
                if (_bastionObjects[i] != null) Destroy(_bastionObjects[i]);
            }
            _bastionObjects.Clear();
            _bastionPositions.Clear();
            _records.Clear();
        }

        #endregion
    }
}
