using System;
using System.Collections.Generic;
using Aethervale.Core;
using Aethervale.Farming;
using Aethervale.Grid;
using Aethervale.Production;
using UnityEngine;

namespace Aethervale.Civilization
{
    [Serializable]
    public class BuildingUpgradeRequirement
    {
        public string buildingKey;
        public string displayName;
        public int currentLevel;
        public int nextLevel;
        public int minCitadelLevel;
        public int coinCost;
        public int xpReward;
        public List<ItemAmount> materialCosts = new List<ItemAmount>();
    }

    [Serializable]
    public class BuildingLevelEntry
    {
        public string buildingKey;
        public int level;
    }

    [Serializable]
    public class PlacedCottageSaveEntry
    {
        public int gridX;
        public int gridY;
        public int rotationIndex;
        public bool wasDynamicallyPlaced;
    }

    [Serializable]
    public class PlacedCivicSaveEntry
    {
        public string objectId;
        public int gridX;
        public int gridY;
        public int rotationIndex;
    }

    [Serializable]
    public class CivilizationSaveData
    {
        public int citadelLevel = 1;
        public int armyPopulationUsed;
        public List<BuildingLevelEntry> buildingLevels = new List<BuildingLevelEntry>();
        public List<PlacedCottageSaveEntry> placedCottages = new List<PlacedCottageSaveEntry>();
        public List<PlacedCivicSaveEntry> placedCivicStructures = new List<PlacedCivicSaveEntry>();
    }

    /// <summary>
    /// Mengelola progresi peradaban:
    /// - Level Citadel (Town Hall) & validasi XP/Koin/Material Barn.
    /// - Populasi bersama dari Citadel + Peasant Cottage yang membatasi jumlah mesin produksi dan pasukan.
    /// - Syarat upgrade bangunan (Koin + Material Barn + Level Citadel minimum).
    /// Terintegrasi penuh dengan SaveSystem melalui ISaveableModule.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public class CivilizationManager : MonoBehaviour, ISaveableModule
    {
        public static CivilizationManager Instance { get; private set; }

        public const string CottageObjectId = "bld_cottage";
        public const string SiloBuildingKey = "bld_silo";
        public const string BarnBuildingKey = "bld_barn";
        public const string BarracksBuildingKey = "bld_barracks";
        public const string PortalBuildingKey = "bld_astral_portal";

        [Header("Scene References")]
        [SerializeField] private GridManager gridManager;

        [Header("Civilization Rules")]
        [Tooltip("Aktifkan validasi & pemotongan biaya bangun/batas populasi saat menempatkan bangunan baru di GridManager.")]
        [SerializeField] private bool enforceBuildCostsAndCaps = true;
        [SerializeField] private int fallbackPopulationPerCottage = 6;
        [SerializeField] private int fallbackMaxBuildingLevel = 5;

        private readonly Dictionary<string, int> _buildingLevels = new Dictionary<string, int>();
        private readonly List<PlaceableObject> _trackedCottages = new List<PlaceableObject>();
        private readonly HashSet<PlaceableObject> _dynamicCottages = new HashSet<PlaceableObject>();
        private readonly List<PlaceableObject> _dynamicCivicStructures = new List<PlaceableObject>();

        private int _citadelLevel = 1;
        private int _armyPopulationUsed;
        private int _populationPerCottage = 6;
        private int _cottageBuildCoins = 100;
        private readonly List<ItemAmount> _cottageBuildMaterials = new List<ItemAmount>();
        private bool _initialized;

        public string SaveModuleKey => "Civilization";

        public int CitadelLevel => _citadelLevel;
        public int MaxCitadelLevel
        {
            get
            {
                var levels = GetCitadelLevelsArray();
                return levels != null && levels.Length > 0 ? levels[levels.Length - 1].level : 5;
            }
        }

        public int CurrentXp => InventoryManager.Instance != null ? InventoryManager.Instance.TotalXp : 0;
        public CivilizationLevelDefinition CurrentLevelDef => GetCitadelLevelDef(_citadelLevel);
        public CivilizationLevelDefinition NextLevelDef => GetCitadelLevelDef(_citadelLevel + 1);

        public int BasePopulation => CurrentLevelDef != null ? CurrentLevelDef.basePopulation : 6;
        public int CottageCount => _trackedCottages.Count;
        public int MaxCottages => CurrentLevelDef != null ? CurrentLevelDef.maxCottages : 2;
        public int MaxCropPlots => CurrentLevelDef != null ? CurrentLevelDef.maxCropPlots : 8;
        public int PopulationPerCottage => _populationPerCottage;
        public int CottageBuildCoins => _cottageBuildCoins;
        public IReadOnlyList<ItemAmount> CottageBuildMaterials => _cottageBuildMaterials;

        public int MaxPopulation => BasePopulation + (CottageCount * _populationPerCottage) + CalculateBonusManorPopulation();
        public int WorkerPopulationUsed => CalculateWorkerPopulationUsed();
        public int ArmyPopulationUsed => _armyPopulationUsed;
        public int UsedPopulation => WorkerPopulationUsed + _armyPopulationUsed;
        public int FreePopulation => Mathf.Max(0, MaxPopulation - UsedPopulation);

        public event Action<int> OnCitadelLevelChanged;
        public event Action<int, int> OnPopulationChanged;
        public event Action<string, int> OnBuildingUpgraded;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            InitializeDefaults();
        }

        private void OnEnable()
        {
            ProductionBuilding.CurrentCitadelLevelProvider = GetCurrentCitadelLevelSafe;
            ResolveGridManager();
            if (gridManager != null)
            {
                gridManager.OnObjectPlaced += HandleGridObjectPlaced;
                gridManager.OnObjectRemoved += HandleGridObjectRemoved;
                gridManager.PlacementValidator = ValidateGridPlacement;
                gridManager.OnPlacementCostCommit = CommitGridPlacementCost;
            }
        }

        private void Start()
        {
            ResolveGridManager();
            ScanSceneCottages();

            if (SaveSystem.Instance != null)
            {
                SaveSystem.Instance.RegisterModule(this);
            }

            NotifyPopulationChanged();
        }

        private void OnDisable()
        {
            if (ProductionBuilding.CurrentCitadelLevelProvider == GetCurrentCitadelLevelSafe)
            {
                ProductionBuilding.CurrentCitadelLevelProvider = null;
            }

            if (gridManager != null)
            {
                gridManager.OnObjectPlaced -= HandleGridObjectPlaced;
                gridManager.OnObjectRemoved -= HandleGridObjectRemoved;
                if (gridManager.PlacementValidator == ValidateGridPlacement)
                {
                    gridManager.PlacementValidator = null;
                }

                if (gridManager.OnPlacementCostCommit == CommitGridPlacementCost)
                {
                    gridManager.OnPlacementCostCommit = null;
                }
            }
        }

        private int GetCurrentCitadelLevelSafe()
        {
            return _citadelLevel;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void InitializeDefaults()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            _populationPerCottage = fallbackPopulationPerCottage;
            _cottageBuildMaterials.Clear();

            EconomyDatabase db = EconomyDatabase.Instance;
            if (db != null && db.IsLoaded)
            {
                if (db.Root.starterConfig != null)
                {
                    _citadelLevel = Mathf.Max(1, db.Root.starterConfig.startingCitadelLevel);
                    _armyPopulationUsed = CalculateStarterArmyPopulation(db);
                }

                if (db.Root.coreBuildings != null)
                {
                    for (int i = 0; i < db.Root.coreBuildings.Length; i++)
                    {
                        CoreBuildingDefinition cb = db.Root.coreBuildings[i];
                        if (cb != null && cb.id == CottageObjectId)
                        {
                            _populationPerCottage = Mathf.Max(1, cb.populationProvided);
                            _cottageBuildCoins = Mathf.Max(0, cb.baseBuildCostCoins);
                            if (cb.buildMaterials != null)
                            {
                                _cottageBuildMaterials.AddRange(cb.buildMaterials);
                            }

                            break;
                        }
                    }
                }
            }

            _buildingLevels[SiloBuildingKey] = 1;
            _buildingLevels[BarnBuildingKey] = 1;
            _buildingLevels[BarracksBuildingKey] = 1;
            _buildingLevels[PortalBuildingKey] = 1;
        }

        private static int CalculateStarterArmyPopulation(EconomyDatabase db)
        {
            int total = 0;
            if (db.Root.starterConfig == null || db.Root.starterConfig.starterUnits == null)
            {
                return 0;
            }

            for (int i = 0; i < db.Root.starterConfig.starterUnits.Length; i++)
            {
                UnitAmount ua = db.Root.starterConfig.starterUnits[i];
                UnitDefinition unitDef = db.GetUnit(ua.unitId);
                if (unitDef != null && ua.quantity > 0)
                {
                    total += unitDef.populationCost * ua.quantity;
                }
            }

            return total;
        }

        private void ResolveGridManager()
        {
            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }
        }

        private void ScanSceneCottages()
        {
            _trackedCottages.Clear();
            PlaceableObject[] allObjects = FindObjectsByType<PlaceableObject>();
            for (int i = 0; i < allObjects.Length; i++)
            {
                PlaceableObject obj = allObjects[i];
                if (obj != null && !obj.IsPreview && obj.ObjectId == CottageObjectId && !_trackedCottages.Contains(obj))
                {
                    _trackedCottages.Add(obj);
                }
            }
        }

        #region Citadel Level Progression

        public bool CanUpgradeCitadel(out string reason)
        {
            reason = string.Empty;
            CivilizationLevelDefinition next = NextLevelDef;
            if (next == null)
            {
                reason = $"Citadel sudah mencapai level maksimal (Lv {MaxCitadelLevel}).";
                return false;
            }

            if (CurrentXp < next.requiredXp)
            {
                reason = $"XP belum cukup (butuh {next.requiredXp} XP, saat ini {CurrentXp} XP).";
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                if (!inv.CanAffordCoins(next.upgradeCostCoins))
                {
                    reason = $"Koin tidak cukup (butuh {next.upgradeCostCoins}, punya {inv.Coins}).";
                    return false;
                }

                if (next.upgradeMaterials != null && next.upgradeMaterials.Length > 0 && !inv.HasItems(next.upgradeMaterials))
                {
                    reason = "Material upgrade di Barn belum mencukupi.";
                    return false;
                }
            }

            return true;
        }

        public bool TryUpgradeCitadel()
        {
            if (!CanUpgradeCitadel(out string reason))
            {
                Debug.LogWarning($"[Civilization] Gagal upgrade Citadel: {reason}");
                return false;
            }

            CivilizationLevelDefinition next = NextLevelDef;
            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                if (!inv.TrySpendCoins(next.upgradeCostCoins))
                {
                    return false;
                }

                if (next.upgradeMaterials != null && next.upgradeMaterials.Length > 0 && !inv.TryConsumeItems(next.upgradeMaterials))
                {
                    inv.AddCoins(next.upgradeCostCoins);
                    return false;
                }
            }

            _citadelLevel = next.level;
            OnCitadelLevelChanged?.Invoke(_citadelLevel);
            NotifyPopulationChanged();

            Debug.Log($"[Civilization] Citadel naik ke Level {_citadelLevel}! Max Populasi: {MaxPopulation}, Max Petak: {MaxCropPlots}, Max Cottage: {MaxCottages}.");
            return true;
        }

        private CivilizationLevelDefinition[] GetCitadelLevelsArray()
        {
            EconomyDatabase db = EconomyDatabase.Instance;
            return db != null && db.IsLoaded ? db.Root.civilizationLevels : null;
        }

        public CivilizationLevelDefinition GetCitadelLevelDef(int level)
        {
            var levels = GetCitadelLevelsArray();
            if (levels == null)
            {
                return null;
            }

            for (int i = 0; i < levels.Length; i++)
            {
                if (levels[i].level == level)
                {
                    return levels[i];
                }
            }

            return null;
        }

        #endregion

        #region Population & Building Placement Validation

        public bool HasPopulationFor(int requiredPopulation)
        {
            return requiredPopulation <= 0 || FreePopulation >= requiredPopulation;
        }

        /// <summary>
        /// Memeriksa apakah pasukan baru dapat direkrut berdasarkan level Citadel & sisa populasi.
        /// Dipakai oleh BarracksBuilding pada Modul 6.
        /// </summary>
        public bool CanRecruitUnit(int populationCost, int requiredCitadelLevel, out string reason)
        {
            reason = string.Empty;
            if (_citadelLevel < requiredCitadelLevel)
            {
                reason = $"Membutuhkan Citadel Lv {requiredCitadelLevel}.";
                return false;
            }

            if (!HasPopulationFor(populationCost))
            {
                reason = $"Populasi tidak cukup (butuh {populationCost}, sisa {FreePopulation}). Bangun Cottage atau upgrade Citadel.";
                return false;
            }

            return true;
        }

        public bool TryReserveArmyPopulation(int populationCost)
        {
            if (!HasPopulationFor(populationCost))
            {
                return false;
            }

            _armyPopulationUsed += Mathf.Max(0, populationCost);
            NotifyPopulationChanged();
            return true;
        }

        public void ReleaseArmyPopulation(int populationCost)
        {
            _armyPopulationUsed = Mathf.Max(0, _armyPopulationUsed - Mathf.Max(0, populationCost));
            NotifyPopulationChanged();
        }

        public void SetArmyPopulationUsed(int totalArmyPopulation)
        {
            _armyPopulationUsed = Mathf.Max(0, totalArmyPopulation);
            NotifyPopulationChanged();
        }

        private int CalculateWorkerPopulationUsed()
        {
            int total = 0;
            IReadOnlyList<ProductionBuilding> buildings = ProductionBuilding.AllBuildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                ProductionBuilding b = buildings[i];
                if (b != null && (b.Placeable == null || !b.Placeable.IsPreview))
                {
                    total += b.PopulationRequired;
                }
            }

            return total;
        }

        /// <summary>
        /// Validasi sebelum GridManager menempatkan objek baru (cek Citadel Lv, Populasi, Batas Bangunan, Koin & Material).
        /// </summary>
        public string ValidateGridPlacement(PlaceableObject previewObj)
        {
            if (!enforceBuildCostsAndCaps || previewObj == null)
            {
                return string.Empty;
            }

            string id = previewObj.ObjectId;
            InventoryManager inv = InventoryManager.Instance;

            // 1. Cek batas petak lahan
            if (id == "crop_plot" || previewObj.GetComponent<CropPlot>() != null)
            {
                int placedPlots = CountPlacedCropPlots();
                if (placedPlots >= MaxCropPlots)
                {
                    return $"Batas petak lahan penuh ({placedPlots}/{MaxCropPlots}). Upgrade Citadel untuk membuka slot baru.";
                }

                return string.Empty;
            }

            // 2. Cek Peasant Cottage
            if (id == CottageObjectId)
            {
                if (CottageCount >= MaxCottages)
                {
                    return $"Batas Peasant Cottage untuk Citadel Lv {_citadelLevel} penuh ({CottageCount}/{MaxCottages}).";
                }

                if (inv != null)
                {
                    if (!inv.CanAffordCoins(_cottageBuildCoins))
                    {
                        return $"Koin tidak cukup untuk Peasant Cottage (butuh {_cottageBuildCoins} Koin).";
                    }

                    if (_cottageBuildMaterials.Count > 0 && !inv.HasItems(_cottageBuildMaterials))
                    {
                        return "Material Barn tidak cukup untuk membangun Peasant Cottage (butuh 2x Skywood Timber).";
                    }
                }

                return string.Empty;
            }

            // 3. Cek Mesin Produksi (level Citadel, Populasi pekerja, Koin & Material)
            ProductionBuilding prod = previewObj.GetComponent<ProductionBuilding>();
            if (prod != null)
            {
                ProductionBuildingDefinition def = EconomyDatabase.Instance.GetProductionBuilding(prod.BuildingId);
                if (def != null)
                {
                    if (_citadelLevel < def.unlockCitadelLevel)
                    {
                        return $"{def.name} membutuhkan Citadel Lv {def.unlockCitadelLevel}.";
                    }

                    if (!HasPopulationFor(def.populationRequired))
                    {
                        return $"Populasi tidak cukup untuk {def.name} (butuh {def.populationRequired}, sisa {FreePopulation}). Bangun Peasant Cottage terlebih dahulu.";
                    }

                    if (inv != null)
                    {
                        if (!inv.CanAffordCoins(def.buildCostCoins))
                        {
                            return $"Koin tidak cukup untuk membangun {def.name} (butuh {def.buildCostCoins} Koin).";
                        }

                        if (def.buildMaterials != null && def.buildMaterials.Length > 0 && !inv.HasItems(def.buildMaterials))
                        {
                            return $"Material Barn tidak cukup untuk membangun {def.name}.";
                        }
                    }
                }
            }

            // 4. Cek Bangunan Kota Abad Pertengahan & Peternakan Bebas
            int civicCoins = GetCivicBuildingCoinCost(id);
            if (civicCoins > 0 && inv != null && !inv.CanAffordCoins(civicCoins))
            {
                return $"Koin tidak cukup untuk membangun {previewObj.DisplayName} (butuh {civicCoins} Koin).";
            }

            return string.Empty;
        }

        public static int GetCivicBuildingCoinCost(string objectId)
        {
            switch (objectId)
            {
                case "bld_stone_well": return 45;
                case "bld_market_stall": return 60;
                case "bld_fountain": return 80;
                case "bld_gryphon_coop": return 110;
                case "bld_townhouse": return 140;
                case "bld_mine_shaft": return 150;
                case "bld_watchtower": return 160;
                case "bld_tavern": return 200;
                case "bld_ore_smelter": return 240;
                case "bld_grand_windmill": return 260;
                case "bld_armor_smithy": return 320;
                case "bld_deep_quarry": return 380;
                case "bld_grand_manor": return 480;
                case "bld_canal_watermill_bakery": return 160;
                case "bld_apothecary_conservatory": return 240;
                case "bld_aether_beast_sanctuary": return 300;
                case "bld_scholars_relic_archive": return 360;
                case "bld_campfire_hub": return 15;
                case "bld_nomad_tent": return 25;
                case "bld_woodcutter_camp": return 40;
                case "bld_hunter_lodge": return 55;
                case "bld_stone_dock": return 180;
                case "bld_guild_bank": return 340;
                case "bld_dwarven_gate": return 520;
                case "bld_wood_palisade": return 15;
                case "bld_stone_wall": return 40;
                case "bld_wall_bastion": return 65;
                case "bld_stone_gate": return 95;
                default: return 0;
            }
        }

        private int CalculateBonusManorPopulation()
        {
            int bonus = 0;
            for (int i = 0; i < _dynamicCivicStructures.Count; i++)
            {
                PlaceableObject po = _dynamicCivicStructures[i];
                if (po == null || po.IsPreview) continue;
                if (po.ObjectId == "bld_grand_manor") bonus += 14;
                else if (po.ObjectId == "bld_townhouse") bonus += 4;
                else if (po.ObjectId == "bld_nomad_tent") bonus += 3;
            }

            return bonus;
        }

        private void CommitGridPlacementCost(PlaceableObject placedObj)
        {
            if (!enforceBuildCostsAndCaps || placedObj == null)
            {
                return;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv == null)
            {
                return;
            }

            if (placedObj.ObjectId == CottageObjectId)
            {
                inv.TrySpendCoins(_cottageBuildCoins);
                if (_cottageBuildMaterials.Count > 0)
                {
                    inv.TryConsumeItems(_cottageBuildMaterials);
                }

                _dynamicCottages.Add(placedObj);
                return;
            }

            ProductionBuilding prod = placedObj.GetComponent<ProductionBuilding>();
            if (prod != null)
            {
                ProductionBuildingDefinition def = EconomyDatabase.Instance.GetProductionBuilding(prod.BuildingId);
                if (def != null)
                {
                    inv.TrySpendCoins(def.buildCostCoins);
                    if (def.buildMaterials != null && def.buildMaterials.Length > 0)
                    {
                        inv.TryConsumeItems(def.buildMaterials);
                    }
                }

                return;
            }

            int civicCoins = GetCivicBuildingCoinCost(placedObj.ObjectId);
            if (civicCoins > 0)
            {
                inv.TrySpendCoins(civicCoins);
                if (!_dynamicCivicStructures.Contains(placedObj))
                {
                    _dynamicCivicStructures.Add(placedObj);
                }

                if (placedObj.ObjectId == "bld_grand_manor"
                    || placedObj.ObjectId == "bld_townhouse"
                    || placedObj.ObjectId == "bld_nomad_tent")
                {
                    NotifyPopulationChanged();
                }
            }
        }

        private void HandleGridObjectPlaced(PlaceableObject obj, Vector2Int origin)
        {
            if (obj == null)
            {
                return;
            }

            if (obj.ObjectId == CottageObjectId && !_trackedCottages.Contains(obj))
            {
                _trackedCottages.Add(obj);
                NotifyPopulationChanged();
            }
            else if (obj.GetComponent<ProductionBuilding>() != null)
            {
                NotifyPopulationChanged();
            }
        }

        private void HandleGridObjectRemoved(PlaceableObject obj)
        {
            if (obj == null)
            {
                return;
            }

            if (_trackedCottages.Remove(obj))
            {
                _dynamicCottages.Remove(obj);
                NotifyPopulationChanged();
            }
            else if (obj.GetComponent<ProductionBuilding>() != null)
            {
                NotifyPopulationChanged();
            }
        }

        private static int CountPlacedCropPlots()
        {
            int count = 0;
            IReadOnlyList<CropPlot> plots = CropPlot.AllPlots;
            for (int i = 0; i < plots.Count; i++)
            {
                if (plots[i] != null && (plots[i].Placeable == null || !plots[i].Placeable.IsPreview))
                {
                    count++;
                }
            }

            return count;
        }

        public void NotifyPopulationChanged()
        {
            OnPopulationChanged?.Invoke(UsedPopulation, MaxPopulation);
            SyncWorldEra();
        }

        public void SyncWorldEra()
        {
            AethervaleWorldState world = AethervaleWorldState.Instance;
            if (world == null) return;

            CivilizationEra target = CivilizationEra.Era0_NomadCamp;
            int maxPop = MaxPopulation;
            if (maxPop >= 140 && _citadelLevel >= 5) target = CivilizationEra.Era4_SovereignEmpire;
            else if (maxPop >= 60 && _citadelLevel >= 3) target = CivilizationEra.Era3_GrandBarony;
            else if (maxPop >= 24 && _citadelLevel >= 2) target = CivilizationEra.Era2_WalledTown;
            else if (maxPop >= 10) target = CivilizationEra.Era1_Hamlet;

            if (world.CurrentEra != target)
            {
                world.SetEra(target);
            }
        }

        #endregion

        #region Building Upgrade Requirements (Koin + Material Barn + Min Citadel Level)

        public int GetBuildingLevel(string buildingKey)
        {
            if (string.IsNullOrEmpty(buildingKey))
            {
                return 1;
            }

            return _buildingLevels.TryGetValue(buildingKey, out int lv) ? lv : 1;
        }

        /// <summary>
        /// Menghitung syarat upgrade level berikutnya untuk bangunan inti (Silo, Barn, Barracks, Astral Portal).
        /// </summary>
        public BuildingUpgradeRequirement GetNextBuildingUpgradeRequirement(string buildingKey)
        {
            int currentLv = GetBuildingLevel(buildingKey);
            if (currentLv >= fallbackMaxBuildingLevel)
            {
                return null;
            }

            int nextLv = currentLv + 1;
            BuildingUpgradeRequirement req = new BuildingUpgradeRequirement
            {
                buildingKey = buildingKey,
                displayName = ResolveBuildingDisplayName(buildingKey),
                currentLevel = currentLv,
                nextLevel = nextLv,
                minCitadelLevel = Mathf.Min(MaxCitadelLevel, nextLv),
                coinCost = 150 * nextLv * nextLv / 2,
                xpReward = 25 * nextLv,
                materialCosts = new List<ItemAmount>()
            };

            if (buildingKey == SiloBuildingKey)
            {
                req.materialCosts.Add(new ItemAmount("item_skywood_timber", 2 * nextLv));
                req.materialCosts.Add(new ItemAmount("item_iron_ore", nextLv));
                if (nextLv >= 3)
                {
                    req.materialCosts.Add(new ItemAmount("item_frost_crystal", nextLv - 1));
                }
            }
            else if (buildingKey == BarnBuildingKey)
            {
                req.materialCosts.Add(new ItemAmount("item_iron_ore", 2 * nextLv));
                req.materialCosts.Add(new ItemAmount("item_skywood_timber", nextLv));
                if (nextLv >= 3)
                {
                    req.materialCosts.Add(new ItemAmount("item_frost_crystal", nextLv - 1));
                }
            }
            else
            {
                req.materialCosts.Add(new ItemAmount("item_iron_ore", 2 * nextLv));
                req.materialCosts.Add(new ItemAmount("item_skywood_timber", 2 * nextLv));
                if (nextLv >= 4)
                {
                    req.materialCosts.Add(new ItemAmount("item_ember_steel", nextLv - 1));
                }
            }

            return req;
        }

        public bool CanMeetUpgradeRequirement(int minCitadelLevel, int coinCost, IReadOnlyList<ItemAmount> materialCosts, out string reason)
        {
            reason = string.Empty;
            if (_citadelLevel < minCitadelLevel)
            {
                reason = $"Membutuhkan Citadel minimal Lv {minCitadelLevel} (saat ini Lv {_citadelLevel}).";
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                if (!inv.CanAffordCoins(coinCost))
                {
                    reason = $"Koin tidak cukup (butuh {coinCost}, punya {inv.Coins}).";
                    return false;
                }

                if (materialCosts != null && materialCosts.Count > 0 && !inv.HasItems(materialCosts))
                {
                    reason = "Material upgrade di Barn belum mencukupi.";
                    return false;
                }
            }

            return true;
        }

        public bool CanUpgradeBuilding(string buildingKey, out BuildingUpgradeRequirement req, out string reason)
        {
            req = GetNextBuildingUpgradeRequirement(buildingKey);
            if (req == null)
            {
                reason = $"{ResolveBuildingDisplayName(buildingKey)} sudah di level maksimal.";
                return false;
            }

            return CanMeetUpgradeRequirement(req.minCitadelLevel, req.coinCost, req.materialCosts, out reason);
        }

        public bool TryUpgradeBuilding(string buildingKey)
        {
            if (!CanUpgradeBuilding(buildingKey, out BuildingUpgradeRequirement req, out string reason))
            {
                Debug.LogWarning($"[Civilization] Gagal upgrade {buildingKey}: {reason}");
                return false;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                if (!inv.TrySpendCoins(req.coinCost))
                {
                    return false;
                }

                if (req.materialCosts.Count > 0 && !inv.TryConsumeItems(req.materialCosts))
                {
                    inv.AddCoins(req.coinCost);
                    return false;
                }

                if (buildingKey == SiloBuildingKey)
                {
                    inv.ExpandCapacity(StorageType.Silo, GetStorageUpgradeBonus(SiloBuildingKey, 25));
                }
                else if (buildingKey == BarnBuildingKey)
                {
                    inv.ExpandCapacity(StorageType.Barn, GetStorageUpgradeBonus(BarnBuildingKey, 30));
                }

                inv.AddXp(req.xpReward);
            }

            _buildingLevels[buildingKey] = req.nextLevel;
            OnBuildingUpgraded?.Invoke(buildingKey, req.nextLevel);
            Debug.Log($"[Civilization] {req.displayName} berhasil di-upgrade ke Level {req.nextLevel} (+{req.xpReward} XP)!");
            return true;
        }

        private static int GetStorageUpgradeBonus(string buildingId, int fallback)
        {
            EconomyDatabase db = EconomyDatabase.Instance;
            if (db != null && db.IsLoaded && db.Root.coreBuildings != null)
            {
                for (int i = 0; i < db.Root.coreBuildings.Length; i++)
                {
                    if (db.Root.coreBuildings[i].id == buildingId && db.Root.coreBuildings[i].storageCapacityBonus > 0)
                    {
                        return db.Root.coreBuildings[i].storageCapacityBonus;
                    }
                }
            }

            return fallback;
        }

        private static string ResolveBuildingDisplayName(string buildingKey)
        {
            EconomyDatabase db = EconomyDatabase.Instance;
            if (db != null && db.IsLoaded && db.Root.coreBuildings != null)
            {
                for (int i = 0; i < db.Root.coreBuildings.Length; i++)
                {
                    if (db.Root.coreBuildings[i].id == buildingKey)
                    {
                        return db.Root.coreBuildings[i].name;
                    }
                }
            }

            return buildingKey;
        }

        #endregion

        #region ISaveableModule (SaveSystem Integration)

        public string ExportModuleJson()
        {
            CivilizationSaveData saveData = new CivilizationSaveData
            {
                citadelLevel = _citadelLevel,
                armyPopulationUsed = _armyPopulationUsed,
                buildingLevels = new List<BuildingLevelEntry>(_buildingLevels.Count),
                placedCottages = new List<PlacedCottageSaveEntry>(_trackedCottages.Count)
            };

            foreach (KeyValuePair<string, int> pair in _buildingLevels)
            {
                saveData.buildingLevels.Add(new BuildingLevelEntry
                {
                    buildingKey = pair.Key,
                    level = pair.Value
                });
            }

            for (int i = 0; i < _trackedCottages.Count; i++)
            {
                PlaceableObject cottage = _trackedCottages[i];
                if (cottage == null || cottage.IsPreview)
                {
                    continue;
                }

                Vector2Int pos = cottage.IsPlaced
                    ? cottage.OriginGridPosition
                    : new Vector2Int(Mathf.RoundToInt(cottage.transform.position.x), Mathf.RoundToInt(cottage.transform.position.z));

                saveData.placedCottages.Add(new PlacedCottageSaveEntry
                {
                    gridX = pos.x,
                    gridY = pos.y,
                    rotationIndex = cottage.RotationIndex,
                    wasDynamicallyPlaced = _dynamicCottages.Contains(cottage)
                });
            }

            for (int i = 0; i < _dynamicCivicStructures.Count; i++)
            {
                PlaceableObject civic = _dynamicCivicStructures[i];
                if (civic == null || civic.IsPreview || !civic.IsPlaced)
                {
                    continue;
                }

                saveData.placedCivicStructures.Add(new PlacedCivicSaveEntry
                {
                    objectId = civic.ObjectId,
                    gridX = civic.OriginGridPosition.x,
                    gridY = civic.OriginGridPosition.y,
                    rotationIndex = civic.RotationIndex
                });
            }

            return JsonUtility.ToJson(saveData);
        }

        public void ImportModuleJson(string json, double offlineElapsedSeconds)
        {
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            CivilizationSaveData saveData = JsonUtility.FromJson<CivilizationSaveData>(json);
            if (saveData == null)
            {
                return;
            }

            _citadelLevel = Mathf.Clamp(saveData.citadelLevel, 1, MaxCitadelLevel);
            _armyPopulationUsed = Mathf.Max(0, saveData.armyPopulationUsed);

            if (saveData.buildingLevels != null)
            {
                for (int i = 0; i < saveData.buildingLevels.Count; i++)
                {
                    BuildingLevelEntry entry = saveData.buildingLevels[i];
                    if (!string.IsNullOrEmpty(entry.buildingKey))
                    {
                        _buildingLevels[entry.buildingKey] = Mathf.Max(1, entry.level);
                    }
                }
            }

            RestoreDynamicCottages(saveData.placedCottages);
            RestoreDynamicCivicStructures(saveData.placedCivicStructures);
            ScanSceneCottages();

            OnCitadelLevelChanged?.Invoke(_citadelLevel);
            NotifyPopulationChanged();
            Debug.Log($"[Civilization] Data peradaban dimuat: Citadel Lv {_citadelLevel}, Populasi {UsedPopulation}/{MaxPopulation} ({CottageCount} Cottage).");
        }

        private void RestoreDynamicCottages(List<PlacedCottageSaveEntry> savedCottages)
        {
            if (savedCottages == null || savedCottages.Count == 0)
            {
                return;
            }

            ResolveGridManager();
            if (gridManager == null)
            {
                return;
            }

            PlaceableObject cottagePrefab = gridManager.FindPrefabByObjectId(CottageObjectId);
            if (cottagePrefab == null)
            {
                return;
            }

            for (int i = 0; i < savedCottages.Count; i++)
            {
                PlacedCottageSaveEntry entry = savedCottages[i];
                if (!entry.wasDynamicallyPlaced)
                {
                    continue;
                }

                Vector2Int pos = new Vector2Int(entry.gridX, entry.gridY);
                PlaceableObject existing = gridManager.GetOccupant(pos);
                if (existing != null && existing.ObjectId == CottageObjectId)
                {
                    _dynamicCottages.Add(existing);
                    continue;
                }

                PlaceableObject spawned = Instantiate(cottagePrefab);
                spawned.SetRotationIndex(entry.rotationIndex);
                if (gridManager.TryPlaceObject(spawned, pos))
                {
                    spawned.name = $"Cottage_{pos.x}_{pos.y}";
                    _dynamicCottages.Add(spawned);
                }
                else
                {
                    Destroy(spawned.gameObject);
                }
            }
        }

        private void RestoreDynamicCivicStructures(List<PlacedCivicSaveEntry> savedCivics)
        {
            if (savedCivics == null || savedCivics.Count == 0)
            {
                return;
            }

            ResolveGridManager();
            if (gridManager == null)
            {
                return;
            }

            for (int i = 0; i < savedCivics.Count; i++)
            {
                PlacedCivicSaveEntry entry = savedCivics[i];
                if (string.IsNullOrEmpty(entry.objectId))
                {
                    continue;
                }

                Vector2Int pos = new Vector2Int(entry.gridX, entry.gridY);
                PlaceableObject existing = gridManager.GetOccupant(pos);
                if (existing != null && existing.ObjectId == entry.objectId)
                {
                    if (!_dynamicCivicStructures.Contains(existing))
                    {
                        _dynamicCivicStructures.Add(existing);
                    }

                    continue;
                }

                PlaceableObject prefab = gridManager.FindPrefabByObjectId(entry.objectId);
                if (prefab == null)
                {
                    continue;
                }

                PlaceableObject spawned = Instantiate(prefab);
                spawned.SetRotationIndex(entry.rotationIndex);
                if (gridManager.TryPlaceObject(spawned, pos))
                {
                    spawned.name = $"{entry.objectId}_{pos.x}_{pos.y}";
                    _dynamicCivicStructures.Add(spawned);
                }
                else
                {
                    Destroy(spawned.gameObject);
                }
            }
        }

        #endregion
    }
}
