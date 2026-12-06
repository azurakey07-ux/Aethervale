using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Aethervale.Civilization;
using Aethervale.Core;
using Aethervale.Grid;
using Aethervale.UI;
using Aethervale.Visuals;

namespace Aethervale.Farming
{
    public enum FarmingToolMode
    {
        None = 0,
        PlowField = 1,
        DigIrrigationCanal = 2
    }

    [Serializable]
    public class PlowedFieldRecord
    {
        public string id;
        public Vector3 minCorner;
        public Vector3 maxCorner;
        public string plantedCropId;
        public float growthProgress; // 0..1
        public float growDurationSeconds = 45f;
        public bool isIrrigated;
    }

    [Serializable]
    public class IrrigationCanalRecord
    {
        public string id;
        public Vector3 startPos;
        public Vector3 endPos;
        public bool hasWaterFlow;
    }

    [Serializable]
    internal class RealLifeFarmingSavePayload
    {
        public List<PlowedFieldRecord> fields = new List<PlowedFieldRecord>();
        public List<IrrigationCanalRecord> canals = new List<IrrigationCanalRecord>();
    }

    /// <summary>
    /// Sistem Pertanian Real-Life Aethervale 2.0:
    /// 1. [L] Bajak Lahan Bebas (click-drag area persegi panjang yang menyatu langsung dengan kontur terrain — NOL kotak kayu!).
    /// 2. [U] Gali Kanal Irigasi Air dari sungai/danau atau sambungkan dari sumur/kincir air (BFS propagasi aliran air nyata!).
    /// 3. Tanam bebas jenis bibit apa saja di atas tanah bajakan dengan visual tanaman 3D organik bergoyang angin (NOL kapsul kuning!).
    /// </summary>
    public sealed class RealLifeFarmingSystem : MonoBehaviour, ISaveableModule
    {
        public static RealLifeFarmingSystem Instance { get; private set; }

        [Header("Materials & Photogrammetry Foliage (Auto-wired oleh V2Builder)")]
        [SerializeField] private Material waterCanalMaterial;
        [SerializeField] private Material plowedSoilDryMat;
        [SerializeField] private Material plowedSoilWetMat;
        [SerializeField] private Material sproutFoliageMat;
        [SerializeField] private Material wheatGoldFoliageMat;
        [SerializeField] private Material berryFoliageMat;
        [SerializeField] private GameObject grassClumpPrefabA;
        [SerializeField] private GameObject grassClumpPrefabB;
        [SerializeField] private GameObject fernBushPrefab;
        [SerializeField] private LayerMask groundLayerMask = ~0;

        private readonly List<PlowedFieldRecord> _fields = new List<PlowedFieldRecord>();
        private readonly List<IrrigationCanalRecord> _canals = new List<IrrigationCanalRecord>();
        private readonly Dictionary<string, GameObject> _fieldObjects = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, MeshRenderer> _fieldSoilRenderers = new Dictionary<string, MeshRenderer>();
        private readonly Dictionary<string, Transform> _fieldCropRoots = new Dictionary<string, Transform>();
        private readonly Dictionary<string, GameObject> _canalObjects = new Dictionary<string, GameObject>();

        private Transform _farmRoot;
        private Transform _previewRoot;
        private Material _drySoilMat;
        private Material _wetSoilMat;
        private Material _canalBankMat;
        private Material _canalDryMat;
        private Material _previewValidMat;
        private Material _previewInvalidMat;
        private Material _sproutMat;
        private Material _wheatGoldMat;
        private Material _berryLeafMat;
        private Material _berryFruitMat;
        private Mesh _organicCropClusterMesh;
        private Camera _mainCam;

        private FarmingToolMode _mode = FarmingToolMode.None;
        private bool _hasAnchor;
        private Vector3 _anchorPos;
        private Vector3 _hoverPos;
        private float _irrigationCheckTimer;

        public FarmingToolMode ActiveMode => _mode;
        public IReadOnlyList<PlowedFieldRecord> PlowedFields => _fields;
        public IReadOnlyList<IrrigationCanalRecord> Canals => _canals;
        public string SaveModuleKey => "RealLifeFarming";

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

        public void ConfigureWaterMaterial(Material waterMat)
        {
            if (waterMat != null) waterCanalMaterial = waterMat;
        }

        public void ConfigurePhotogrammetryAssets(
            Material drySoil,
            Material wetSoil,
            Material sproutMat,
            Material wheatGoldMat,
            Material berryMat,
            GameObject grassA,
            GameObject grassB,
            GameObject fern)
        {
            if (drySoil != null) plowedSoilDryMat = drySoil;
            if (wetSoil != null) plowedSoilWetMat = wetSoil;
            if (sproutMat != null) sproutFoliageMat = sproutMat;
            if (wheatGoldMat != null) wheatGoldFoliageMat = wheatGoldMat;
            if (berryMat != null) berryFoliageMat = berryMat;
            if (grassA != null) grassClumpPrefabA = grassA;
            if (grassB != null) grassClumpPrefabB = grassB;
            if (fern != null) fernBushPrefab = fern;
        }

        public void StartPlowMode()
        {
            EnsureSetup();
            CancelOtherBuilders();
            _mode = FarmingToolMode.PlowField;
            _hasAnchor = false;
            ClearPreview();
            UIManager.Instance?.ShowToast("[L] Mode Bajak Lahan Bebas: Klik sudut A -> geser ke sudut B untuk membajak tanah alami! (Esc batal)", 3.5f);
        }

        public void StartCanalDigMode()
        {
            EnsureSetup();
            CancelOtherBuilders();
            _mode = FarmingToolMode.DigIrrigationCanal;
            _hasAnchor = false;
            ClearPreview();
            UIManager.Instance?.ShowToast("[U] Mode Gali Kanal Irigasi: Tarik parit dari tepi sungai/sumur menuju sawah bajakan! (Esc batal)", 3.5f);
        }

        public void CancelMode()
        {
            _mode = FarmingToolMode.None;
            _hasAnchor = false;
            ClearPreview();
        }

        public void SpawnStarterPlowedField(Vector3 minXZ, Vector3 maxXZ, string cropId = "crop_sunwheat")
        {
            EnsureSetup();
            PlowedFieldRecord rec = new PlowedFieldRecord
            {
                id = Guid.NewGuid().ToString("N"),
                minCorner = new Vector3(Mathf.Min(minXZ.x, maxXZ.x), 0f, Mathf.Min(minXZ.z, maxXZ.z)),
                maxCorner = new Vector3(Mathf.Max(minXZ.x, maxXZ.x), 0f, Mathf.Max(minXZ.z, maxXZ.z)),
                plantedCropId = cropId,
                growthProgress = 0.35f,
                growDurationSeconds = 40f
            };
            _fields.Add(rec);
            BuildPlowedFieldVisual(rec);
            RecomputeAllIrrigation();
        }

        public int PlantAllEmptyPlowedFields(string cropId)
        {
            EconomyDatabase db = EconomyDatabase.Instance;
            InventoryManager inv = InventoryManager.Instance;
            CropDefinition def = db != null ? db.GetCrop(cropId) : null;
            int seedCost = def != null ? def.seedCostCoins : 2;
            float duration = def != null ? Mathf.Max(18f, def.growTimeSeconds) : 40f;

            int planted = 0;
            for (int i = 0; i < _fields.Count; i++)
            {
                PlowedFieldRecord f = _fields[i];
                if (!string.IsNullOrEmpty(f.plantedCropId)) continue;
                if (inv != null && seedCost > 0 && !inv.CanAffordCoins(seedCost)) break;
                if (inv != null && seedCost > 0) inv.TrySpendCoins(seedCost);

                f.plantedCropId = cropId;
                f.growthProgress = 0.05f;
                f.growDurationSeconds = duration;
                RebuildFieldCrops(f);
                planted++;
            }
            if (planted > 0)
            {
                UIManager.Instance?.ShowToast($"Menanam {planted} lahan bajakan dengan {(def != null ? def.name : cropId)}!", 2.5f);
            }
            return planted;
        }

        public int HarvestAllReadyPlowedFields()
        {
            EconomyDatabase db = EconomyDatabase.Instance;
            InventoryManager inv = InventoryManager.Instance;
            int harvested = 0;

            for (int i = 0; i < _fields.Count; i++)
            {
                PlowedFieldRecord f = _fields[i];
                if (string.IsNullOrEmpty(f.plantedCropId) || f.growthProgress < 1f) continue;

                float area = Mathf.Max(9f, (f.maxCorner.x - f.minCorner.x) * (f.maxCorner.z - f.minCorner.z));
                int areaMult = Mathf.Clamp(Mathf.RoundToInt(area / 12f), 1, 8);
                CropDefinition def = db != null ? db.GetCrop(f.plantedCropId) : null;
                string itemId = def != null ? def.harvestItemId : "item_sunwheat";
                int qty = (def != null ? Mathf.Max(1, def.harvestYield) : 2) * areaMult;
                int xp = (def != null ? def.xpReward : 8) * areaMult;

                if (inv != null)
                {
                    if (!inv.HasSpaceFor(itemId, qty))
                    {
                        UIManager.Instance?.ShowToast("Silo penuh! Jual/olah hasil panen atau upgrade Silo dulu.", 2.6f);
                        break;
                    }
                    inv.TryAddItem(itemId, qty);
                    inv.AddXp(xp);
                }

                f.plantedCropId = string.Empty;
                f.growthProgress = 0f;
                RebuildFieldCrops(f);
                harvested++;
            }

            if (harvested > 0)
            {
                ProceduralSfxManager.Play(SfxType.Collect);
                UIManager.Instance?.ShowToast($"Panen berhasil dari {harvested} lahan bajakan!", 2.5f);
            }
            return harvested;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.lKey.wasPressedThisFrame)
                {
                    if (_mode == FarmingToolMode.PlowField) CancelMode();
                    else StartPlowMode();
                    return;
                }
                if (kb.uKey.wasPressedThisFrame)
                {
                    if (_mode == FarmingToolMode.DigIrrigationCanal) CancelMode();
                    else StartCanalDigMode();
                    return;
                }
                if (_mode != FarmingToolMode.None && kb.escapeKey.wasPressedThisFrame)
                {
                    CancelMode();
                    UIManager.Instance?.ShowToast("Mode alat pertanian dibatalkan.", 1.5f);
                    return;
                }
            }

            // Update pertumbuhan tanaman + animasi goyangan angin organik
            float dt = Time.deltaTime;
            float seasonGrowth = AethervaleWorldState.Instance != null
                ? SeasonGameplayModifiers.GetDefaults(AethervaleWorldState.Instance.CurrentSeason).cropGrowthMultiplier
                : 1.0f;

            for (int i = 0; i < _fields.Count; i++)
            {
                PlowedFieldRecord f = _fields[i];
                if (string.IsNullOrEmpty(f.plantedCropId)) continue;

                if (f.growthProgress < 1f)
                {
                    float irrigationMult = f.isIrrigated ? 1.0f : 0.45f;
                    float prevStage = Mathf.Floor(f.growthProgress * 3f);
                    f.growthProgress = Mathf.Clamp01(f.growthProgress + (dt * irrigationMult * seasonGrowth) / Mathf.Max(15f, f.growDurationSeconds));
                    float newStage = Mathf.Floor(f.growthProgress * 3f);
                    if (newStage > prevStage || f.growthProgress >= 1f)
                    {
                        RebuildFieldCrops(f);
                    }
                }

                if (_fieldCropRoots.TryGetValue(f.id, out Transform cropRoot) && cropRoot != null)
                {
                    // Goyangan angin halus organik
                    float sway = Mathf.Sin(Time.time * 1.9f + i * 0.7f) * 3.8f;
                    cropRoot.localRotation = Quaternion.Euler(sway * 0.45f, 0f, sway);
                }
            }

            _irrigationCheckTimer += dt;
            if (_irrigationCheckTimer >= 2.5f)
            {
                _irrigationCheckTimer = 0f;
                RecomputeAllIrrigation();
            }

            HandleMouseInput();
        }

        private void HandleMouseInput()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 screenPos = mouse.position.ReadValue();

            if (_mode == FarmingToolMode.None)
            {
                // Klik langsung lahan bajakan untuk tanam / panen cepat!
                if (mouse.leftButton.wasPressedThisFrame && !UIInputGuard.IsPointerOverUI(screenPos))
                {
                    if (TryScreenToWorld(screenPos, out Vector3 pt))
                    {
                        TryInteractFieldAt(pt);
                    }
                }
                return;
            }

            if (mouse.rightButton.wasPressedThisFrame)
            {
                if (_hasAnchor) { _hasAnchor = false; ClearPreview(); }
                else CancelMode();
                return;
            }

            if (UIInputGuard.IsPointerOverUI(screenPos)) return;
            if (!TryScreenToWorld(screenPos, out Vector3 worldPt))
            {
                ClearPreview();
                return;
            }

            _hoverPos = new Vector3(worldPt.x, WorldTerrainSampler.SampleHeight(worldPt.x, worldPt.z), worldPt.z);
            RefreshPreview();

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (!_hasAnchor)
                {
                    _anchorPos = _hoverPos;
                    _hasAnchor = true;
                }
                else
                {
                    if (_mode == FarmingToolMode.PlowField) CommitPlowField(_anchorPos, _hoverPos);
                    else if (_mode == FarmingToolMode.DigIrrigationCanal) CommitCanal(_anchorPos, _hoverPos);
                    _hasAnchor = false;
                    ClearPreview();
                }
            }
        }

        private void TryInteractFieldAt(Vector3 worldPt)
        {
            for (int i = 0; i < _fields.Count; i++)
            {
                PlowedFieldRecord f = _fields[i];
                if (worldPt.x >= f.minCorner.x && worldPt.x <= f.maxCorner.x &&
                    worldPt.z >= f.minCorner.z && worldPt.z <= f.maxCorner.z)
                {
                    if (string.IsNullOrEmpty(f.plantedCropId))
                    {
                        string chosen = string.IsNullOrEmpty(CropPlot.SelectedCropId) ? "crop_sunwheat" : CropPlot.SelectedCropId;
                        EconomyDatabase db = EconomyDatabase.Instance;
                        CropDefinition def = db != null ? db.GetCrop(chosen) : null;
                        int cost = def != null ? def.seedCostCoins : 2;
                        InventoryManager inv = InventoryManager.Instance;
                        if (inv != null && cost > 0 && !inv.CanAffordCoins(cost))
                        {
                            UIManager.Instance?.ShowToast($"Koin tidak cukup untuk bibit ({cost} Koin).", 2.2f);
                            return;
                        }
                        if (inv != null && cost > 0) inv.TrySpendCoins(cost);
                        f.plantedCropId = chosen;
                        f.growthProgress = 0.05f;
                        f.growDurationSeconds = def != null ? Mathf.Max(18f, def.growTimeSeconds) : 40f;
                        RebuildFieldCrops(f);
                        string irLabel = f.isIrrigated ? "Teririgasi 100%" : "Kering 45% (gali kanal [U]!)";
                        UIManager.Instance?.ShowToast($"Ditanam {(def != null ? def.name : chosen)} ({irLabel})", 2.4f);
                    }
                    else if (f.growthProgress >= 1f)
                    {
                        HarvestAllReadyPlowedFields();
                    }
                    else
                    {
                        string irStatus = f.isIrrigated ? "Teririgasi (Tumbuh 100%)" : "Kering (45% — gali kanal [U] dari sungai!)";
                        UIManager.Instance?.ShowToast($"Pertumbuhan lahan: {Mathf.RoundToInt(f.growthProgress * 100f)}%  •  {irStatus}", 2.2f);
                    }
                    return;
                }
            }
        }

        private void CommitPlowField(Vector3 a, Vector3 b)
        {
            Vector3 minC = new Vector3(Mathf.Min(a.x, b.x), 0f, Mathf.Min(a.z, b.z));
            Vector3 maxC = new Vector3(Mathf.Max(a.x, b.x), 0f, Mathf.Max(a.z, b.z));
            float w = maxC.x - minC.x;
            float l = maxC.z - minC.z;
            if (w < 3f || l < 3f)
            {
                UIManager.Instance?.ShowToast("Area bajakan terlalu kecil (minimal 3m × 3m).", 2.2f);
                return;
            }
            if (w > 26f || l > 26f)
            {
                UIManager.Instance?.ShowToast("Area bajakan per petak maksimal 26m × 26m (boleh buat banyak petak bersebelahan).", 2.5f);
                return;
            }

            Vector3 mid = (minC + maxC) * 0.5f;
            if (WorldTerrainSampler.SampleHeight(mid.x, mid.z) <= WorldTerrainSampler.WaterLevelY + 0.15f)
            {
                UIManager.Instance?.ShowToast("Tidak bisa membajak di dalam air!", 2.2f);
                return;
            }

            int cost = Mathf.Max(8, Mathf.RoundToInt((w * l) * 0.35f));
            InventoryManager inv = InventoryManager.Instance;
            if (inv != null && !inv.CanAffordCoins(cost))
            {
                UIManager.Instance?.ShowToast($"Butuh {cost} Koin untuk membajak lahan {w:F0}×{l:F0}m.", 2.4f);
                return;
            }
            inv?.TrySpendCoins(cost);

            PlowedFieldRecord rec = new PlowedFieldRecord
            {
                id = Guid.NewGuid().ToString("N"),
                minCorner = minC,
                maxCorner = maxC,
                plantedCropId = string.Empty,
                growthProgress = 0f
            };
            _fields.Add(rec);
            BuildPlowedFieldVisual(rec);
            RecomputeAllIrrigation();

            string irMsg = rec.isIrrigated ? "Tanah LEMBAB (teririgasi sungai/kanal!)" : "Tanah KERING (gali kanal [U] dari sungai agar tumbuh 2× lebih cepat!)";
            UIManager.Instance?.ShowToast($"Lahan {w:F0}×{l:F0}m dibajak (-{cost} Koin)! {irMsg} — Klik lahan untuk menanam.", 3.4f);
        }

        private void CommitCanal(Vector3 a, Vector3 b)
        {
            float len = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            if (len < 4f)
            {
                UIManager.Instance?.ShowToast("Kanal irigasi terlalu pendek (minimal 4 meter).", 2.0f);
                return;
            }
            if (len > 120f)
            {
                UIManager.Instance?.ShowToast("Satu tarikan kanal maksimal 120m (bisa disambung lagi!).", 2.2f);
                return;
            }

            int cost = Mathf.Max(10, Mathf.RoundToInt(len * 0.9f));
            InventoryManager inv = InventoryManager.Instance;
            if (inv != null && !inv.CanAffordCoins(cost))
            {
                UIManager.Instance?.ShowToast($"Butuh {cost} Koin untuk menggali kanal {len:F0}m.", 2.4f);
                return;
            }
            inv?.TrySpendCoins(cost);

            IrrigationCanalRecord rec = new IrrigationCanalRecord
            {
                id = Guid.NewGuid().ToString("N"),
                startPos = a,
                endPos = b
            };
            _canals.Add(rec);
            BuildCanalVisual(rec);
            RecomputeAllIrrigation();

            string flowMsg = rec.hasWaterFlow ? "AIR MENGALIR DERAS! Lahan sekitar kini teririgasi." : "Parit masih kering — sambungkan ujungnya ke Sungai, Danau, atau Sumur!";
            UIManager.Instance?.ShowToast($"Kanal Irigasi {len:F0}m digali (-{cost} Koin): {flowMsg}", 3.2f);
        }

        public void RecomputeAllIrrigation()
        {
            List<Vector2> wellPoints = CollectWaterSourceBuildings();

            // 1. Seed kanal yang langsung menyentuh sungai/danau atau dekat sumur/kincir air
            for (int i = 0; i < _canals.Count; i++)
            {
                _canals[i].hasWaterFlow = IsCanalDirectlyFed(_canals[i], wellPoints);
            }

            // 2. Propagasi BFS antar-kanal yang tersambung (jarak ujung <= 6.5m)
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < 16)
            {
                changed = false;
                for (int i = 0; i < _canals.Count; i++)
                {
                    if (_canals[i].hasWaterFlow) continue;
                    for (int j = 0; j < _canals.Count; j++)
                    {
                        if (!_canals[j].hasWaterFlow) continue;
                        if (AreCanalsConnected(_canals[i], _canals[j], 6.5f))
                        {
                            _canals[i].hasWaterFlow = true;
                            changed = true;
                            break;
                        }
                    }
                }
            }

            // Refresh visual air kanal
            for (int i = 0; i < _canals.Count; i++)
            {
                if (_canalObjects.TryGetValue(_canals[i].id, out GameObject go) && go != null)
                {
                    Transform waterChild = go.transform.Find("CanalWaterStrip");
                    if (waterChild != null)
                    {
                        MeshRenderer mr = waterChild.GetComponent<MeshRenderer>();
                        if (mr != null)
                        {
                            mr.sharedMaterial = _canals[i].hasWaterFlow ? (waterCanalMaterial != null ? waterCanalMaterial : _wetSoilMat) : _canalDryMat;
                        }
                    }
                }
            }

            // 3. Evaluasi kelembaban setiap lahan bajakan
            for (int i = 0; i < _fields.Count; i++)
            {
                PlowedFieldRecord f = _fields[i];
                Vector2 center = new Vector2((f.minCorner.x + f.maxCorner.x) * 0.5f, (f.minCorner.z + f.maxCorner.z) * 0.5f);
                bool wet = IsPointNearNaturalWater(center, 18f);

                if (!wet)
                {
                    for (int w = 0; w < wellPoints.Count; w++)
                    {
                        if (Vector2.Distance(center, wellPoints[w]) <= 24f) { wet = true; break; }
                    }
                }
                if (!wet)
                {
                    for (int c = 0; c < _canals.Count; c++)
                    {
                        if (!_canals[c].hasWaterFlow) continue;
                        if (DistancePointToSegment2D(center, new Vector2(_canals[c].startPos.x, _canals[c].startPos.z), new Vector2(_canals[c].endPos.x, _canals[c].endPos.z)) <= 16f)
                        {
                            wet = true;
                            break;
                        }
                    }
                }

                f.isIrrigated = wet;
                if (_fieldSoilRenderers.TryGetValue(f.id, out MeshRenderer soilMr) && soilMr != null)
                {
                    soilMr.sharedMaterial = f.isIrrigated ? _wetSoilMat : _drySoilMat;
                }
            }
        }

        private static List<Vector2> CollectWaterSourceBuildings()
        {
            List<Vector2> list = new List<Vector2>();
            PlaceableObject[] all = FindObjectsByType<PlaceableObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                PlaceableObject po = all[i];
                if (po == null || po.IsPreview) continue;
                if (po.ObjectId == "bld_stone_well" || po.ObjectId == "bld_fountain" || po.ObjectId == "bld_canal_watermill_bakery")
                {
                    Vector3 p = po.transform.position;
                    list.Add(new Vector2(p.x, p.z));
                }
            }
            return list;
        }

        private static bool IsPointNearNaturalWater(Vector2 worldXZ, float maxDistWorld)
        {
            float h = WorldTerrainSampler.SampleHeight(worldXZ.x, worldXZ.y);
            if (h <= WorldTerrainSampler.WaterLevelY + 0.55f) return true;

            Vector2 basePt = worldXZ / WorldTerrainSampler.HorizontalScale;
            WorldTerrainSampler.GetClosestRiverInfo(basePt, out float riverDistBase, out float halfW);
            return (riverDistBase - halfW) * WorldTerrainSampler.HorizontalScale <= maxDistWorld;
        }

        private static bool IsCanalDirectlyFed(IrrigationCanalRecord c, List<Vector2> wells)
        {
            Vector2 a = new Vector2(c.startPos.x, c.startPos.z);
            Vector2 b = new Vector2(c.endPos.x, c.endPos.z);
            for (int s = 0; s <= 4; s++)
            {
                Vector2 pt = Vector2.Lerp(a, b, s * 0.25f);
                if (IsPointNearNaturalWater(pt, 12f)) return true;
                for (int w = 0; w < wells.Count; w++)
                {
                    if (Vector2.Distance(pt, wells[w]) <= 20f) return true;
                }
            }
            return false;
        }

        private static bool AreCanalsConnected(IrrigationCanalRecord a, IrrigationCanalRecord b, float tol)
        {
            Vector2 a0 = new Vector2(a.startPos.x, a.startPos.z);
            Vector2 a1 = new Vector2(a.endPos.x, a.endPos.z);
            Vector2 b0 = new Vector2(b.startPos.x, b.startPos.z);
            Vector2 b1 = new Vector2(b.endPos.x, b.endPos.z);
            return DistancePointToSegment2D(a0, b0, b1) <= tol ||
                   DistancePointToSegment2D(a1, b0, b1) <= tol ||
                   DistancePointToSegment2D(b0, a0, a1) <= tol ||
                   DistancePointToSegment2D(b1, a0, a1) <= tol;
        }

        private static float DistancePointToSegment2D(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            float t = lenSq > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        #region Terrain-Conforming Plowed Mesh, Canal Mesh & Organic Swaying Crops

        private void BuildPlowedFieldVisual(PlowedFieldRecord rec)
        {
            EnsureSetup();
            GameObject root = new GameObject($"PlowedField_{rec.id.Substring(0, 6)}");
            root.transform.SetParent(_farmRoot, false);
            _fieldObjects[rec.id] = root;

            // Subdivided terrain-conforming soil mesh dengan gelombang alur bajakan nyata!
            Mesh soilMesh = BuildFurrowedTerrainMesh(rec.minCorner, rec.maxCorner);
            MeshFilter mf = root.AddComponent<MeshFilter>();
            mf.sharedMesh = soilMesh;
            MeshRenderer mr = root.AddComponent<MeshRenderer>();
            mr.sharedMaterial = rec.isIrrigated ? _wetSoilMat : _drySoilMat;
            mr.receiveShadows = true;
            _fieldSoilRenderers[rec.id] = mr;

            GameObject cropHolder = new GameObject("OrganicCrops");
            cropHolder.transform.SetParent(root.transform, false);
            Vector3 center = (rec.minCorner + rec.maxCorner) * 0.5f;
            center.y = WorldTerrainSampler.SampleHeight(center.x, center.z);
            cropHolder.transform.position = center;
            _fieldCropRoots[rec.id] = cropHolder.transform;

            RebuildFieldCrops(rec);
        }

        private static Mesh BuildFurrowedTerrainMesh(Vector3 minC, Vector3 maxC)
        {
            float width = Mathf.Max(2f, maxC.x - minC.x);
            float length = Mathf.Max(2f, maxC.z - minC.z);
            int nx = Mathf.Clamp(Mathf.CeilToInt(width / 0.75f), 6, 36);
            int nz = Mathf.Clamp(Mathf.CeilToInt(length / 0.9f), 6, 36);

            Vector3[] verts = new Vector3[(nx + 1) * (nz + 1)];
            Vector2[] uvs = new Vector2[verts.Length];
            int[] tris = new int[nx * nz * 6];

            for (int iz = 0; iz <= nz; iz++)
            {
                float vz = iz / (float)nz;
                float wz = Mathf.Lerp(minC.z, maxC.z, vz);
                for (int ix = 0; ix <= nx; ix++)
                {
                    float vx = ix / (float)nx;
                    float wx = Mathf.Lerp(minC.x, maxC.x, vx);
                    float edgeFade = Mathf.Sin(vx * Mathf.PI) * Mathf.Sin(vz * Mathf.PI);
                    float furrowRidge = Mathf.Sin(vx * width * 3.8f) * 0.065f * Mathf.Clamp01(edgeFade * 2.5f);
                    float wy = WorldTerrainSampler.SampleHeight(wx, wz) + 0.045f + furrowRidge;
                    int idx = iz * (nx + 1) + ix;
                    verts[idx] = new Vector3(wx, wy, wz);
                    // Normalized 0..1 UVs supaya Aethervale/PlowedSoilPBR bisa melunakkan tepi tanah menyatu ke rumput!
                    uvs[idx] = new Vector2(vx, vz);
                }
            }

            int ti = 0;
            for (int iz = 0; iz < nz; iz++)
            {
                for (int ix = 0; ix < nx; ix++)
                {
                    int v0 = iz * (nx + 1) + ix;
                    int v1 = v0 + 1;
                    int v2 = v0 + (nx + 1);
                    int v3 = v2 + 1;
                    tris[ti++] = v0; tris[ti++] = v2; tris[ti++] = v1;
                    tris[ti++] = v1; tris[ti++] = v2; tris[ti++] = v3;
                }
            }

            Mesh m = new Mesh { name = "PlowedSoilFurrows" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private void RebuildFieldCrops(PlowedFieldRecord rec)
        {
            if (!_fieldCropRoots.TryGetValue(rec.id, out Transform cropRoot) || cropRoot == null) return;
            for (int i = cropRoot.childCount - 1; i >= 0; i--) Destroy(cropRoot.GetChild(i).gameObject);

            if (string.IsNullOrEmpty(rec.plantedCropId)) return;

            bool isBerry = rec.plantedCropId.ToLowerInvariant().Contains("berry") || rec.plantedCropId.ToLowerInvariant().Contains("vine");
            bool ready = rec.growthProgress >= 1f;
            float scaleY = Mathf.Lerp(0.42f, 1.35f, rec.growthProgress);
            Material mat = isBerry
                ? (berryFoliageMat != null ? berryFoliageMat : (ready ? _berryFruitMat : _berryLeafMat))
                : (ready
                    ? (wheatGoldFoliageMat != null ? wheatGoldFoliageMat : _wheatGoldMat)
                    : (sproutFoliageMat != null ? sproutFoliageMat : _sproutMat));

            GameObject photoPrefab = isBerry
                ? (fernBushPrefab != null ? fernBushPrefab : grassClumpPrefabA)
                : (ready ? (grassClumpPrefabB != null ? grassClumpPrefabB : grassClumpPrefabA) : grassClumpPrefabA);

            float stepX = 1.15f;
            float stepZ = 1.15f;
            int seedIdx = 0;

            for (float wx = rec.minCorner.x + 0.65f; wx <= rec.maxCorner.x - 0.55f; wx += stepX)
            {
                for (float wz = rec.minCorner.z + 0.65f; wz <= rec.maxCorner.z - 0.55f; wz += stepZ)
                {
                    seedIdx++;
                    float jx = Mathf.Sin(seedIdx * 12.7f + wx) * 0.28f;
                    float jz = Mathf.Cos(seedIdx * 19.3f + wz) * 0.28f;
                    float px = Mathf.Clamp(wx + jx, rec.minCorner.x + 0.35f, rec.maxCorner.x - 0.35f);
                    float pz = Mathf.Clamp(wz + jz, rec.minCorner.z + 0.35f, rec.maxCorner.z - 0.35f);
                    float py = WorldTerrainSampler.SampleHeight(px, pz) + 0.02f;
                    float randScale = 0.82f + Mathf.Abs(Mathf.Sin(seedIdx * 7.1f)) * 0.42f;
                    float randYaw = (px * 43f + pz * 71f) % 360f;

                    if (photoPrefab != null)
                    {
                        GameObject inst = Instantiate(photoPrefab, cropRoot);
                        inst.name = $"PhotoCrop_{seedIdx}";
                        inst.transform.position = new Vector3(px, py, pz);
                        inst.transform.rotation = Quaternion.Euler(0f, randYaw, 0f);
                        float baseMult = isBerry ? 1.35f : 1.75f;
                        inst.transform.localScale = new Vector3(baseMult * randScale, baseMult * scaleY * randScale, baseMult * randScale);
                        MeshRenderer[] mrs = inst.GetComponentsInChildren<MeshRenderer>(true);
                        for (int r = 0; r < mrs.Length; r++)
                        {
                            if (mrs[r] == null) continue;
                            if (mat != null) mrs[r].sharedMaterial = mat;
                            mrs[r].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        }
                    }
                    else
                    {
                        GameObject clump = new GameObject("CropClump");
                        clump.transform.SetParent(cropRoot, false);
                        clump.transform.position = new Vector3(px, py, pz);
                        clump.transform.rotation = Quaternion.Euler(0f, randYaw, 0f);
                        clump.transform.localScale = new Vector3(0.95f * randScale, scaleY * randScale, 0.95f * randScale);

                        clump.AddComponent<MeshFilter>().sharedMesh = _organicCropClusterMesh;
                        MeshRenderer mr = clump.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = mat;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
            }
        }

        private void BuildCanalVisual(IrrigationCanalRecord rec)
        {
            EnsureSetup();
            GameObject root = new GameObject($"IrrigationCanal_{rec.id.Substring(0, 6)}");
            root.transform.SetParent(_farmRoot, false);
            _canalObjects[rec.id] = root;

            Vector3 delta = rec.endPos - rec.startPos;
            float len = new Vector2(delta.x, delta.z).magnitude;
            int segs = Mathf.Clamp(Mathf.CeilToInt(len / 2.2f), 3, 56);

            // Buat 2 mesh kontinu mengikuti terrain: tanggul batu/tanah + pita air biru mengalir di tengah
            Mesh bankMesh = BuildRibbonMesh(rec.startPos, rec.endPos, segs, 1.95f, 0.14f, isWaterStrip: false);
            Mesh waterMesh = BuildRibbonMesh(rec.startPos, rec.endPos, segs, 1.25f, 0.19f, isWaterStrip: true);

            GameObject bankGo = new GameObject("CanalBanks");
            bankGo.transform.SetParent(root.transform, false);
            bankGo.AddComponent<MeshFilter>().sharedMesh = bankMesh;
            bankGo.AddComponent<MeshRenderer>().sharedMaterial = _canalBankMat;

            GameObject waterGo = new GameObject("CanalWaterStrip");
            waterGo.transform.SetParent(root.transform, false);
            waterGo.AddComponent<MeshFilter>().sharedMesh = waterMesh;
            waterGo.AddComponent<MeshRenderer>().sharedMaterial = rec.hasWaterFlow
                ? (waterCanalMaterial != null ? waterCanalMaterial : _wetSoilMat)
                : _canalDryMat;
        }

        private static Mesh BuildRibbonMesh(Vector3 start, Vector3 end, int segs, float width, float yOffset, bool isWaterStrip)
        {
            Vector3 dir = new Vector3(end.x - start.x, 0f, end.z - start.z).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized * (width * 0.5f);

            Vector3[] verts = new Vector3[(segs + 1) * 2];
            Vector2[] uvs = new Vector2[verts.Length];
            int[] tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                Vector3 c = Vector3.Lerp(start, end, t);
                Vector3 pL = c - right;
                Vector3 pR = c + right;
                pL.y = WorldTerrainSampler.SampleHeight(pL.x, pL.z) + yOffset;
                pR.y = WorldTerrainSampler.SampleHeight(pR.x, pR.z) + yOffset;
                verts[i * 2] = pL;
                verts[i * 2 + 1] = pR;
                uvs[i * 2] = new Vector2(0f, t * segs * (isWaterStrip ? 0.5f : 1f));
                uvs[i * 2 + 1] = new Vector2(1f, t * segs * (isWaterStrip ? 0.5f : 1f));
            }

            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int v0 = i * 2;
                tris[ti++] = v0; tris[ti++] = v0 + 2; tris[ti++] = v0 + 1;
                tris[ti++] = v0 + 1; tris[ti++] = v0 + 2; tris[ti++] = v0 + 3;
            }

            Mesh m = new Mesh { name = isWaterStrip ? "CanalWaterMesh" : "CanalBankMesh" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildOrganicCropClusterMesh()
        {
            // Rumpun 7 batang daun/bulir melengkung organik (NO capsules!)
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();
            List<Vector2> uvs = new List<Vector2>();

            for (int b = 0; b < 7; b++)
            {
                float angle = (b / 7f) * Mathf.PI * 2f + 0.3f;
                float r = b == 0 ? 0f : 0.34f;
                Vector3 basePos = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                Vector3 lean = new Vector3(Mathf.Cos(angle) * 0.24f, 0f, Mathf.Sin(angle) * 0.24f);
                Vector3 side = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 0.14f;
                float h = 0.85f + (b % 3) * 0.18f;

                int v0 = verts.Count;
                verts.Add(basePos - side);
                verts.Add(basePos + side);
                verts.Add(basePos + lean * 0.45f - side * 0.8f + Vector3.up * (h * 0.55f));
                verts.Add(basePos + lean * 0.45f + side * 0.8f + Vector3.up * (h * 0.55f));
                verts.Add(basePos + lean + Vector3.up * h);

                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
                uvs.Add(new Vector2(0, 0.55f)); uvs.Add(new Vector2(1, 0.55f));
                uvs.Add(new Vector2(0.5f, 1f));

                // Double-sided triangles so foliage looks lush from every isometric camera angle
                tris.Add(v0); tris.Add(v0 + 2); tris.Add(v0 + 1);
                tris.Add(v0 + 1); tris.Add(v0 + 2); tris.Add(v0 + 3);
                tris.Add(v0 + 2); tris.Add(v0 + 4); tris.Add(v0 + 3);

                tris.Add(v0); tris.Add(v0 + 1); tris.Add(v0 + 2);
                tris.Add(v0 + 1); tris.Add(v0 + 3); tris.Add(v0 + 2);
                tris.Add(v0 + 2); tris.Add(v0 + 3); tris.Add(v0 + 4);
            }

            Mesh mesh = new Mesh { name = "OrganicCropCluster" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        #endregion

        #region Preview & Helpers

        private void RefreshPreview()
        {
            ClearPreview();
            EnsureSetup();

            if (!_hasAnchor)
            {
                GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                dot.transform.SetParent(_previewRoot, false);
                dot.transform.position = _hoverPos + Vector3.up * 0.4f;
                dot.transform.localScale = new Vector3(1.4f, 0.4f, 1.4f);
                Destroy(dot.GetComponent<Collider>());
                dot.GetComponent<MeshRenderer>().sharedMaterial = _previewValidMat;
                return;
            }

            if (_mode == FarmingToolMode.PlowField)
            {
                Vector3 minC = new Vector3(Mathf.Min(_anchorPos.x, _hoverPos.x), 0f, Mathf.Min(_anchorPos.z, _hoverPos.z));
                Vector3 maxC = new Vector3(Mathf.Max(_anchorPos.x, _hoverPos.x), 0f, Mathf.Max(_anchorPos.z, _hoverPos.z));
                float w = maxC.x - minC.x;
                float l = maxC.z - minC.z;
                bool ok = w >= 3f && l >= 3f && w <= 26f && l <= 26f;
                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.transform.SetParent(_previewRoot, false);
                Vector3 mid = (minC + maxC) * 0.5f;
                mid.y = WorldTerrainSampler.SampleHeight(mid.x, mid.z) + 0.18f;
                box.transform.position = mid;
                box.transform.localScale = new Vector3(Mathf.Max(0.5f, w), 0.22f, Mathf.Max(0.5f, l));
                Destroy(box.GetComponent<Collider>());
                box.GetComponent<MeshRenderer>().sharedMaterial = ok ? _previewValidMat : _previewInvalidMat;
            }
            else if (_mode == FarmingToolMode.DigIrrigationCanal)
            {
                float len = Vector2.Distance(new Vector2(_anchorPos.x, _anchorPos.z), new Vector2(_hoverPos.x, _hoverPos.z));
                bool ok = len >= 4f && len <= 120f;
                Vector3 mid = (_anchorPos + _hoverPos) * 0.5f;
                mid.y = WorldTerrainSampler.SampleHeight(mid.x, mid.z) + 0.25f;
                Vector3 dir = new Vector3(_hoverPos.x - _anchorPos.x, 0f, _hoverPos.z - _anchorPos.z);
                if (dir.sqrMagnitude < 0.01f) return;
                GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.transform.SetParent(_previewRoot, false);
                bar.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(dir.normalized, Vector3.up));
                bar.transform.localScale = new Vector3(1.8f, 0.28f, len);
                Destroy(bar.GetComponent<Collider>());
                bar.GetComponent<MeshRenderer>().sharedMaterial = ok ? _previewValidMat : _previewInvalidMat;
            }
        }

        private void ClearPreview()
        {
            if (_previewRoot == null) return;
            for (int i = _previewRoot.childCount - 1; i >= 0; i--) Destroy(_previewRoot.GetChild(i).gameObject);
        }

        private static void CancelOtherBuilders()
        {
            ModularWallBuilder.Instance?.CancelAllModes();
            ModularBridgeBuilder.Instance?.CancelMode();
            GridManager gm = FindAnyObjectByType<GridManager>();
            if (gm != null && gm.IsPlacing) gm.CancelPlacement();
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

        private void EnsureSetup()
        {
            if (_farmRoot == null)
            {
                GameObject existing = GameObject.Find("RealLifeFarmsAndCanals");
                _farmRoot = existing != null ? existing.transform : new GameObject("RealLifeFarmsAndCanals").transform;
            }
            if (_previewRoot == null)
            {
                GameObject pr = new GameObject("FarmToolPreview");
                pr.transform.SetParent(_farmRoot, false);
                _previewRoot = pr.transform;
            }

            if (_drySoilMat == null) _drySoilMat = plowedSoilDryMat != null ? plowedSoilDryMat : MakeLit("DryPlowedSoil", new Color(0.42f, 0.31f, 0.20f), 0.08f);
            if (_wetSoilMat == null) _wetSoilMat = plowedSoilWetMat != null ? plowedSoilWetMat : MakeLit("WetIrrigatedSoil", new Color(0.22f, 0.14f, 0.08f), 0.34f);
            if (_canalBankMat == null) _canalBankMat = MakeLit("CanalStoneBank", new Color(0.38f, 0.34f, 0.28f), 0.18f);
            if (_canalDryMat == null) _canalDryMat = MakeLit("CanalDryTrench", new Color(0.28f, 0.22f, 0.16f), 0.10f);
            if (_sproutMat == null) _sproutMat = MakeLit("CropSproutGreen", new Color(0.24f, 0.58f, 0.20f), 0.15f);
            if (_wheatGoldMat == null) _wheatGoldMat = MakeLit("CropHarvestGold", new Color(0.84f, 0.68f, 0.22f), 0.18f);
            if (_berryLeafMat == null) _berryLeafMat = MakeLit("CropVineLeaf", new Color(0.18f, 0.48f, 0.24f), 0.20f);
            if (_berryFruitMat == null) _berryFruitMat = MakeLit("CropGlowberryFruit", new Color(0.26f, 0.72f, 0.88f), 0.42f);
            if (_previewValidMat == null) _previewValidMat = MakeUnlit(new Color(0.25f, 0.88f, 0.42f, 0.50f));
            if (_previewInvalidMat == null) _previewInvalidMat = MakeUnlit(new Color(0.92f, 0.25f, 0.22f, 0.50f));
            if (_organicCropClusterMesh == null) _organicCropClusterMesh = BuildOrganicCropClusterMesh();
        }

        private static Material MakeLit(string name, Color col, float smooth)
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

        #endregion

        #region ISaveableModule

        public string ExportModuleJson()
        {
            RealLifeFarmingSavePayload payload = new RealLifeFarmingSavePayload();
            payload.fields.AddRange(_fields);
            payload.canals.AddRange(_canals);
            return JsonUtility.ToJson(payload);
        }

        public void ImportModuleJson(string json, double offlineElapsedSeconds)
        {
            if (string.IsNullOrEmpty(json)) return;
            RealLifeFarmingSavePayload payload = JsonUtility.FromJson<RealLifeFarmingSavePayload>(json);
            if (payload == null) return;

            foreach (var kv in _fieldObjects) if (kv.Value != null) Destroy(kv.Value);
            foreach (var kv in _canalObjects) if (kv.Value != null) Destroy(kv.Value);
            _fieldObjects.Clear();
            _fieldSoilRenderers.Clear();
            _fieldCropRoots.Clear();
            _canalObjects.Clear();
            _fields.Clear();
            _canals.Clear();

            if (payload.canals != null)
            {
                for (int i = 0; i < payload.canals.Count; i++)
                {
                    _canals.Add(payload.canals[i]);
                    BuildCanalVisual(payload.canals[i]);
                }
            }
            if (payload.fields != null)
            {
                for (int i = 0; i < payload.fields.Count; i++)
                {
                    _fields.Add(payload.fields[i]);
                    BuildPlowedFieldVisual(payload.fields[i]);
                }
            }
            RecomputeAllIrrigation();
        }

        #endregion
    }
}
