using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aethervale.Core
{
    public enum StorageType
    {
        Silo = 0,
        Barn = 1
    }

    [Serializable]
    public struct ItemAmount
    {
        public string itemId;
        public int quantity;

        public ItemAmount(string itemId, int quantity)
        {
            this.itemId = itemId;
            this.quantity = quantity;
        }
    }

    [Serializable]
    public struct UnitAmount
    {
        public string unitId;
        public int quantity;
    }

    [Serializable]
    public class StarterConfigData
    {
        public int startingCoins;
        public int startingGems;
        public int startingCitadelLevel;
        public int startingSiloCapacity;
        public int startingBarnCapacity;
        public int startingPlots;
        public int marketRotationSeconds;
        public float ambushCargoLossRatio;
        public int woundedRecoverySeconds;
        public ItemAmount[] starterItems;
        public UnitAmount[] starterUnits;
    }

    [Serializable]
    public class ItemDefinition
    {
        public string id;
        public string name;
        public string category;
        public string storageType;
        public int basePrice;
        public int xpOnCollect;
        public int unlockCitadelLevel;
        public string description;

        public StorageType ParsedStorageType =>
            string.Equals(storageType, "Silo", StringComparison.OrdinalIgnoreCase)
                ? StorageType.Silo
                : StorageType.Barn;
    }

    [Serializable]
    public class CropDefinition
    {
        public string id;
        public string name;
        public string harvestItemId;
        public int seedCostCoins;
        public int growTimeSeconds;
        public int harvestYield;
        public int xpReward;
        public int unlockCitadelLevel;
    }

    [Serializable]
    public class LivestockDefinition
    {
        public string id;
        public string name;
        public string penName;
        public int penBuildCostCoins;
        public int animalBuyCostCoins;
        public int maxAnimalsPerPen;
        public int gridWidth;
        public int gridHeight;
        public int produceTimeSeconds;
        public string outputItemId;
        public int outputYield;
        public int xpReward;
        public int unlockCitadelLevel;
        public ItemAmount[] feedIngredients;
    }

    [Serializable]
    public class ProductionBuildingDefinition
    {
        public string id;
        public string name;
        public int gridWidth;
        public int gridHeight;
        public int buildCostCoins;
        public int buildTimeSeconds;
        public int populationRequired;
        public int defaultQueueSlots;
        public int maxQueueSlots;
        public int[] slotUpgradeCostsGems;
        public int unlockCitadelLevel;
        public ItemAmount[] buildMaterials;
    }

    [Serializable]
    public class RecipeDefinition
    {
        public string id;
        public string name;
        public string buildingId;
        public string outputItemId;
        public int outputQuantity;
        public int craftTimeSeconds;
        public int xpReward;
        public int unlockCitadelLevel;
        public ItemAmount[] ingredients;
    }

    [Serializable]
    public class UnitDefinition
    {
        public string id;
        public string name;
        public string role;
        public int combatPower;
        public int populationCost;
        public int trainTimeSeconds;
        public int trainCostCoins;
        public int xpReward;
        public int unlockCitadelLevel;
        public ItemAmount[] logisticsCost;
    }

    [Serializable]
    public class WorldDemandExport
    {
        public string itemId;
        public float minMultiplier;
        public float maxMultiplier;
    }

    [Serializable]
    public class WorldAvailableImport
    {
        public string itemId;
        public int importPriceCoins;
        public int stockPerCycle;
        public int unlockCitadelLevel;
    }

    [Serializable]
    public class TradingWorldDefinition
    {
        public string id;
        public string name;
        public string theme;
        public int unlockCitadelLevel;
        public int travelTimeSeconds;
        public float baseAmbushRisk;
        public int minEscortPower;
        public int recommendedEscortPower;
        public int xpRewardPerTrade;
        public WorldDemandExport[] demandExports;
        public WorldAvailableImport[] availableImports;
    }

    [Serializable]
    public class CoreBuildingDefinition
    {
        public string id;
        public string name;
        public int gridWidth;
        public int gridHeight;
        public int baseBuildCostCoins;
        public int populationProvided;
        public int storageCapacityBonus;
        public int maxCount;
        public ItemAmount[] buildMaterials;
    }

    [Serializable]
    public class CivilizationLevelDefinition
    {
        public int level;
        public int requiredXp;
        public int upgradeCostCoins;
        public int maxCropPlots;
        public int maxCottages;
        public int basePopulation;
        public ItemAmount[] upgradeMaterials;
    }

    [Serializable]
    public class LandExpansionDefinition
    {
        public string id;
        public string name;
        public int unlockCitadelLevel;
        public int unlockCostCoins;
        public int tilesUnlocked;
        public int xpReward;
        public ItemAmount[] requiredMaterials;
    }

    [Serializable]
    public class ExpeditionDefinition
    {
        public string id;
        public string name;
        public int unlockCitadelLevel;
        public int durationSeconds;
        public int recommendedPower;
        public int rewardCoins;
        public int rewardXp;
        public ItemAmount[] rewardItems;
    }

    [Serializable]
    public class EconomyDataRoot
    {
        public string schemaVersion;
        public string gameTitle;
        public StarterConfigData starterConfig;
        public ItemDefinition[] items;
        public CropDefinition[] crops;
        public LivestockDefinition[] livestock;
        public ProductionBuildingDefinition[] productionBuildings;
        public RecipeDefinition[] recipes;
        public UnitDefinition[] units;
        public TradingWorldDefinition[] tradingWorlds;
        public CoreBuildingDefinition[] coreBuildings;
        public CivilizationLevelDefinition[] civilizationLevels;
        public LandExpansionDefinition[] landExpansions;
        public ExpeditionDefinition[] expeditions;
    }

    /// <summary>
    /// Loader & cache terpusat untuk Assets/Resources/Data/economy_data.json.
    /// Dipakai lintas modul (Inventory, Farming, Production, Civilization, Army, Trading).
    /// </summary>
    public class EconomyDatabase
    {
        public const string DefaultResourcePath = "Data/economy_data";

        private static EconomyDatabase _instance;
        public static EconomyDatabase Instance => _instance ?? (_instance = Load());

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticInstance()
        {
            _instance = null;
        }

        public EconomyDataRoot Root { get; private set; }
        public bool IsLoaded => Root != null;

        private readonly Dictionary<string, ItemDefinition> _itemsById = new Dictionary<string, ItemDefinition>();
        private readonly Dictionary<string, CropDefinition> _cropsById = new Dictionary<string, CropDefinition>();
        private readonly Dictionary<string, RecipeDefinition> _recipesById = new Dictionary<string, RecipeDefinition>();
        private readonly Dictionary<string, ProductionBuildingDefinition> _productionBuildingsById = new Dictionary<string, ProductionBuildingDefinition>();
        private readonly Dictionary<string, UnitDefinition> _unitsById = new Dictionary<string, UnitDefinition>();
        private readonly Dictionary<string, TradingWorldDefinition> _worldsById = new Dictionary<string, TradingWorldDefinition>();

        public static EconomyDatabase Load(string resourcePath = DefaultResourcePath)
        {
            EconomyDatabase db = new EconomyDatabase();
            TextAsset textAsset = Resources.Load<TextAsset>(resourcePath);
            if (textAsset == null)
            {
                Debug.LogError($"[EconomyDatabase] File JSON tidak ditemukan di Resources/{resourcePath}.json");
                return db;
            }

            db.ParseJson(textAsset.text);
            _instance = db;
            return db;
        }

        public static void Reload()
        {
            _instance = Load();
        }

        private void ParseJson(string json)
        {
            Root = JsonUtility.FromJson<EconomyDataRoot>(json);
            if (Root == null)
            {
                Debug.LogError("[EconomyDatabase] Gagal mem-parsing economy_data.json.");
                return;
            }

            _itemsById.Clear();
            if (Root.items != null)
            {
                for (int i = 0; i < Root.items.Length; i++)
                {
                    if (!string.IsNullOrEmpty(Root.items[i].id))
                    {
                        _itemsById[Root.items[i].id] = Root.items[i];
                    }
                }
            }

            _cropsById.Clear();
            if (Root.crops != null)
            {
                for (int i = 0; i < Root.crops.Length; i++)
                {
                    if (!string.IsNullOrEmpty(Root.crops[i].id))
                    {
                        _cropsById[Root.crops[i].id] = Root.crops[i];
                    }
                }
            }

            _recipesById.Clear();
            if (Root.recipes != null)
            {
                for (int i = 0; i < Root.recipes.Length; i++)
                {
                    if (!string.IsNullOrEmpty(Root.recipes[i].id))
                    {
                        _recipesById[Root.recipes[i].id] = Root.recipes[i];
                    }
                }
            }

            _productionBuildingsById.Clear();
            if (Root.productionBuildings != null)
            {
                for (int i = 0; i < Root.productionBuildings.Length; i++)
                {
                    if (!string.IsNullOrEmpty(Root.productionBuildings[i].id))
                    {
                        _productionBuildingsById[Root.productionBuildings[i].id] = Root.productionBuildings[i];
                    }
                }
            }

            _unitsById.Clear();
            if (Root.units != null)
            {
                for (int i = 0; i < Root.units.Length; i++)
                {
                    if (!string.IsNullOrEmpty(Root.units[i].id))
                    {
                        _unitsById[Root.units[i].id] = Root.units[i];
                    }
                }
            }

            _worldsById.Clear();
            if (Root.tradingWorlds != null)
            {
                for (int i = 0; i < Root.tradingWorlds.Length; i++)
                {
                    if (!string.IsNullOrEmpty(Root.tradingWorlds[i].id))
                    {
                        _worldsById[Root.tradingWorlds[i].id] = Root.tradingWorlds[i];
                    }
                }
            }
        }

        public ItemDefinition GetItem(string itemId)
        {
            return !string.IsNullOrEmpty(itemId) && _itemsById.TryGetValue(itemId, out ItemDefinition def) ? def : null;
        }

        public CropDefinition GetCrop(string cropId)
        {
            return !string.IsNullOrEmpty(cropId) && _cropsById.TryGetValue(cropId, out CropDefinition def) ? def : null;
        }

        public RecipeDefinition GetRecipe(string recipeId)
        {
            return !string.IsNullOrEmpty(recipeId) && _recipesById.TryGetValue(recipeId, out RecipeDefinition def) ? def : null;
        }

        public ProductionBuildingDefinition GetProductionBuilding(string buildingId)
        {
            return !string.IsNullOrEmpty(buildingId) && _productionBuildingsById.TryGetValue(buildingId, out ProductionBuildingDefinition def) ? def : null;
        }

        public UnitDefinition GetUnit(string unitId)
        {
            return !string.IsNullOrEmpty(unitId) && _unitsById.TryGetValue(unitId, out UnitDefinition def) ? def : null;
        }

        public TradingWorldDefinition GetTradingWorld(string worldId)
        {
            return !string.IsNullOrEmpty(worldId) && _worldsById.TryGetValue(worldId, out TradingWorldDefinition def) ? def : null;
        }

        public StorageType GetStorageType(string itemId)
        {
            ItemDefinition item = GetItem(itemId);
            return item != null ? item.ParsedStorageType : StorageType.Barn;
        }
    }
}
