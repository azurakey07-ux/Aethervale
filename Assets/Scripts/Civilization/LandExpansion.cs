using System;
using System.Collections.Generic;
using Aethervale.Core;
using Aethervale.Grid;
using UnityEngine;

namespace Aethervale.Civilization
{
    [Serializable]
    public class ExpansionZoneConfig
    {
        [Tooltip("Harus cocok dengan ID di economy_data.json (zone_east_meadow, zone_north_grove, zone_west_plateau).")]
        public string zoneId;
        public string displayName;
        public Vector2Int gridOrigin;
        public Vector2Int gridSize = new Vector2Int(6, 6);
        public int unlockCitadelLevel = 2;
        public int unlockCostCoins = 400;
        public int xpReward = 60;
        public List<ItemAmount> requiredMaterials = new List<ItemAmount>();
        [Tooltip("Opsional: GameObject pagar/kabut penutup area. Jika kosong, dibuatkan penutup visual otomatis.")]
        public GameObject lockedBarrierVisual;
        [HideInInspector]
        public bool isUnlocked;
    }

    [Serializable]
    public class LandExpansionSaveData
    {
        public List<string> unlockedZoneIds = new List<string>();
    }

    /// <summary>
    /// Mengelola zona ekspansi lahan terkunci pada GridManager.
    /// Area terkunci tidak dapat ditempati bangunan sebelum dibuka dengan biaya Koin,
    /// item khusus (Astral Boundary Deed + material Barn), dan level Citadel minimum.
    /// </summary>
    [DefaultExecutionOrder(-15)]
    public class LandExpansion : MonoBehaviour, ISaveableModule
    {
        public static LandExpansion Instance { get; private set; }

        [Header("Scene References")]
        [SerializeField] private GridManager gridManager;
        [SerializeField] private Transform barriersParent;

        [Header("Locked Zone Visuals")]
        [SerializeField] private bool createFallbackBarrierVisuals = true;
        [SerializeField] private Color lockedBarrierColor = new Color(0.14f, 0.17f, 0.22f, 0.55f);

        [Header("Expansion Zones (disinkronkan dari economy_data.json)")]
        [SerializeField] private List<ExpansionZoneConfig> zones = new List<ExpansionZoneConfig>();

        public string SaveModuleKey => "LandExpansions";
        public IReadOnlyList<ExpansionZoneConfig> Zones => zones;

        public event Action<ExpansionZoneConfig> OnZoneUnlocked;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            EnsureDefaultZonesAndSyncFromJson();
        }

        private void Start()
        {
            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }

            ApplyAllZoneStatesToGrid();

            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.RegisterModule(this);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void EnsureDefaultZonesAndSyncFromJson()
        {
            if (zones == null || zones.Count == 0)
            {
                zones = new List<ExpansionZoneConfig>
                {
                    new ExpansionZoneConfig
                    {
                        zoneId = "zone_east_meadow",
                        displayName = "East Sun-Meadow",
                        gridOrigin = new Vector2Int(38, 14),
                        gridSize = new Vector2Int(10, 12),
                        unlockCitadelLevel = 2,
                        unlockCostCoins = 400,
                        xpReward = 60
                    },
                    new ExpansionZoneConfig
                    {
                        zoneId = "zone_north_grove",
                        displayName = "North Starlight Grove",
                        gridOrigin = new Vector2Int(14, 38),
                        gridSize = new Vector2Int(16, 10),
                        unlockCitadelLevel = 3,
                        unlockCostCoins = 1200,
                        xpReward = 140
                    },
                    new ExpansionZoneConfig
                    {
                        zoneId = "zone_west_plateau",
                        displayName = "West Ember Plateau",
                        gridOrigin = new Vector2Int(0, 18),
                        gridSize = new Vector2Int(10, 14),
                        unlockCitadelLevel = 4,
                        unlockCostCoins = 2800,
                        xpReward = 260
                    }
                };
            }

            EconomyDatabase db = EconomyDatabase.Instance;
            if (db == null || !db.IsLoaded || db.Root.landExpansions == null)
            {
                return;
            }

            for (int i = 0; i < zones.Count; i++)
            {
                ExpansionZoneConfig zone = zones[i];
                for (int j = 0; j < db.Root.landExpansions.Length; j++)
                {
                    LandExpansionDefinition def = db.Root.landExpansions[j];
                    if (def.id == zone.zoneId)
                    {
                        zone.displayName = def.name;
                        zone.unlockCitadelLevel = def.unlockCitadelLevel;
                        zone.unlockCostCoins = def.unlockCostCoins;
                        zone.xpReward = def.xpReward;
                        zone.requiredMaterials.Clear();
                        if (def.requiredMaterials != null)
                        {
                            zone.requiredMaterials.AddRange(def.requiredMaterials);
                        }

                        break;
                    }
                }
            }
        }

        public ExpansionZoneConfig GetZone(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId))
            {
                return null;
            }

            for (int i = 0; i < zones.Count; i++)
            {
                if (zones[i].zoneId == zoneId)
                {
                    return zones[i];
                }
            }

            return null;
        }

        public bool IsZoneUnlocked(string zoneId)
        {
            ExpansionZoneConfig zone = GetZone(zoneId);
            return zone != null && zone.isUnlocked;
        }

        public bool CanUnlockZone(string zoneId, out string reason)
        {
            reason = string.Empty;
            ExpansionZoneConfig zone = GetZone(zoneId);
            if (zone == null)
            {
                reason = $"Zona '{zoneId}' tidak ditemukan.";
                return false;
            }

            if (zone.isUnlocked)
            {
                reason = $"{zone.displayName} sudah terbuka.";
                return false;
            }

            CivilizationManager civ = CivilizationManager.Instance;
            if (civ != null)
            {
                return civ.CanMeetUpgradeRequirement(zone.unlockCitadelLevel, zone.unlockCostCoins, zone.requiredMaterials, out reason);
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                if (!inv.CanAffordCoins(zone.unlockCostCoins))
                {
                    reason = $"Koin tidak cukup (butuh {zone.unlockCostCoins}, punya {inv.Coins}).";
                    return false;
                }

                if (zone.requiredMaterials != null && zone.requiredMaterials.Count > 0 && !inv.HasItems(zone.requiredMaterials))
                {
                    reason = "Item khusus pembuka lahan di Barn belum mencukupi.";
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Membuka zona terkunci di peta grid setelah memotong biaya Koin dan item khusus dari Barn.
        /// </summary>
        public bool TryUnlockZone(string zoneId)
        {
            if (!CanUnlockZone(zoneId, out string reason))
            {
                Debug.LogWarning($"[LandExpansion] Gagal membuka '{zoneId}': {reason}");
                return false;
            }

            ExpansionZoneConfig zone = GetZone(zoneId);
            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                if (!inv.TrySpendCoins(zone.unlockCostCoins))
                {
                    return false;
                }

                if (zone.requiredMaterials != null && zone.requiredMaterials.Count > 0 && !inv.TryConsumeItems(zone.requiredMaterials))
                {
                    inv.AddCoins(zone.unlockCostCoins);
                    return false;
                }

                inv.AddXp(zone.xpReward);
            }

            zone.isUnlocked = true;
            ApplyZoneStateToGrid(zone);
            OnZoneUnlocked?.Invoke(zone);

            Debug.Log($"[LandExpansion] Zona '{zone.displayName}' ({zone.gridSize.x}x{zone.gridSize.y} tile) berhasil dibuka (+{zone.xpReward} XP)!");
            return true;
        }

        private void ApplyAllZoneStatesToGrid()
        {
            for (int i = 0; i < zones.Count; i++)
            {
                ApplyZoneStateToGrid(zones[i]);
            }
        }

        private void ApplyZoneStateToGrid(ExpansionZoneConfig zone)
        {
            if (zone == null)
            {
                return;
            }

            if (gridManager != null)
            {
                gridManager.SetAreaUnlocked(zone.gridOrigin, zone.gridSize, zone.isUnlocked);
            }

            if (!zone.isUnlocked && zone.lockedBarrierVisual == null && createFallbackBarrierVisuals && gridManager != null)
            {
                zone.lockedBarrierVisual = CreateFallbackBarrierPlate(zone);
            }

            if (zone.lockedBarrierVisual != null)
            {
                zone.lockedBarrierVisual.SetActive(!zone.isUnlocked);
            }
        }

        private GameObject CreateFallbackBarrierPlate(ExpansionZoneConfig zone)
        {
            GameObject groveRoot = new GameObject($"LockedZoneGrove_{zone.zoneId}");
            groveRoot.transform.SetParent(barriersParent != null ? barriersParent : transform, false);

            Vector3 center = gridManager.GridToWorldFootprintCenter(zone.gridOrigin, zone.gridSize);
            groveRoot.transform.position = center;

            Shader toon = Shader.Find("Aethervale/StylizedPastoralToon") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material postMat = new Material(toon) { color = new Color(0.36f, 0.24f, 0.15f) };
            postMat.SetColor("_BaseColor", postMat.color);
            Material rockMat = new Material(toon) { color = new Color(0.62f, 0.64f, 0.60f) };
            rockMat.SetColor("_BaseColor", rockMat.color);
            Material leafMid = new Material(toon) { color = new Color(0.30f, 0.60f, 0.24f) };
            leafMid.SetColor("_BaseColor", leafMid.color);
            if (leafMid.HasProperty("_WindAmplitude")) leafMid.SetFloat("_WindAmplitude", 0.035f);
            Material leafBright = new Material(toon) { color = new Color(0.44f, 0.72f, 0.26f) };
            leafBright.SetColor("_BaseColor", leafBright.color);
            if (leafBright.HasProperty("_WindAmplitude")) leafBright.SetFloat("_WindAmplitude", 0.045f);
            Material signBoardMat = new Material(toon) { color = new Color(0.88f, 0.74f, 0.48f) };
            signBoardMat.SetColor("_BaseColor", signBoardMat.color);

            float hx = zone.gridSize.x * gridManager.CellSize * 0.46f;
            float hz = zone.gridSize.y * gridManager.CellSize * 0.46f;

            // 4 Wooden Corner Boundary Stakes + Signpost (ala Hay Day Land Expansion!)
            Vector3[] corners =
            {
                new Vector3(-hx, 0.25f, -hz),
                new Vector3(hx, 0.25f, -hz),
                new Vector3(hx, 0.25f, hz),
                new Vector3(-hx, 0.25f, hz)
            };

            for (int i = 0; i < corners.Length; i++)
            {
                CreateDecorPart(groveRoot.transform, PrimitiveType.Cylinder, $"Stake_{i}", corners[i], new Vector3(0.12f, 0.25f, 0.12f), postMat);
            }

            // Wooden Expansion Signboard at front corner
            CreateDecorPart(groveRoot.transform, PrimitiveType.Cylinder, "SignPost", new Vector3(0f, 0.38f, -hz + 0.2f), new Vector3(0.10f, 0.38f, 0.10f), postMat);
            CreateDecorPart(groveRoot.transform, PrimitiveType.Cube, "SignBoard", new Vector3(0f, 0.68f, -hz + 0.2f), new Vector3(0.68f, 0.34f, 0.08f), signBoardMat);

            // Natural Wild Trees & Boulders inside locked zone (hilang otomatis saat wilayah dibuka!)
            Vector3[] treeOffsets =
            {
                new Vector3(-hx * 0.48f, 0f, -hz * 0.32f),
                new Vector3(hx * 0.45f, 0f, hz * 0.38f),
                new Vector3(-hx * 0.35f, 0f, hz * 0.45f),
                new Vector3(hx * 0.38f, 0f, -hz * 0.40f)
            };

            for (int i = 0; i < treeOffsets.Length; i++)
            {
                float s = 0.85f + (i % 2) * 0.24f;
                Vector3 tp = treeOffsets[i];
                CreateDecorPart(groveRoot.transform, PrimitiveType.Cylinder, $"WildTrunk_{i}", tp + new Vector3(0f, 0.45f * s, 0f), new Vector3(0.20f * s, 0.45f * s, 0.20f * s), postMat);
                // Tiered conifer boughs & multi-lobe crown
                for (int tier = 0; tier < 4; tier++)
                {
                    float tierW = (1.35f - tier * 0.26f) * s;
                    float tierY = (0.78f + tier * 0.36f) * s;
                    Material m = (tier % 2 == 0) ? leafMid : leafBright;
                    GameObject bough = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bough.name = $"PineTier_{i}_{tier}";
                    bough.transform.SetParent(groveRoot.transform, false);
                    bough.transform.localPosition = tp + new Vector3(0f, tierY, 0f);
                    bough.transform.localRotation = Quaternion.Euler(8f, tier * 37f + i * 25f, -6f);
                    bough.transform.localScale = new Vector3(tierW, 0.28f * s, tierW);
                    Collider col = bough.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                    MeshRenderer mr = bough.GetComponent<MeshRenderer>();
                    if (mr != null) mr.sharedMaterial = m;
                }
            }

            GameObject rock1 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rock1.name = "AngularRock_1";
            rock1.transform.SetParent(groveRoot.transform, false);
            rock1.transform.localPosition = new Vector3(0.25f, 0.16f, 0.12f);
            rock1.transform.localRotation = Quaternion.Euler(18f, 34f, 12f);
            rock1.transform.localScale = new Vector3(0.75f, 0.46f, 0.62f);
            if (rock1.GetComponent<Collider>() != null) Destroy(rock1.GetComponent<Collider>());
            rock1.GetComponent<MeshRenderer>().sharedMaterial = rockMat;

            return groveRoot;
        }

        private static void CreateDecorPart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
            }
        }

        #region ISaveableModule (SaveSystem Integration)

        public string ExportModuleJson()
        {
            LandExpansionSaveData saveData = new LandExpansionSaveData();
            for (int i = 0; i < zones.Count; i++)
            {
                if (zones[i].isUnlocked)
                {
                    saveData.unlockedZoneIds.Add(zones[i].zoneId);
                }
            }

            return JsonUtility.ToJson(saveData);
        }

        public void ImportModuleJson(string json, double offlineElapsedSeconds)
        {
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            LandExpansionSaveData saveData = JsonUtility.FromJson<LandExpansionSaveData>(json);
            if (saveData == null)
            {
                return;
            }

            HashSet<string> unlockedSet = new HashSet<string>(saveData.unlockedZoneIds ?? new List<string>());
            for (int i = 0; i < zones.Count; i++)
            {
                zones[i].isUnlocked = unlockedSet.Contains(zones[i].zoneId);
            }

            ApplyAllZoneStatesToGrid();
            Debug.Log($"[LandExpansion] Status ekspansi lahan dimuat ({unlockedSet.Count}/{zones.Count} zona terbuka).");
        }

        #endregion
    }
}
