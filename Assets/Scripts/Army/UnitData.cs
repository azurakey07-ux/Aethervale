using System;
using System.Collections.Generic;
using Aethervale.Core;
using UnityEngine;

namespace Aethervale.Army
{
    /// <summary>
    /// Definisi tipe pasukan fantasi (Vanguard, Arcane Archer, Battlemage) beserta
    /// Combat Power, biaya populasi, waktu latih, biaya koin, dan kebutuhan logistik dari Barn.
    /// </summary>
    [Serializable]
    public class UnitData
    {
        public string unitId;
        public string displayName;
        public string role;
        public int combatPower = 10;
        public int populationCost = 2;
        public int trainTimeSeconds = 120;
        public int trainCostCoins = 40;
        public int xpReward = 25;
        public int unlockCitadelLevel = 1;
        public List<ItemAmount> logisticsCost = new List<ItemAmount>();

        public static UnitData FromDefinition(UnitDefinition def)
        {
            if (def == null)
            {
                return null;
            }

            UnitData data = new UnitData
            {
                unitId = def.id,
                displayName = string.IsNullOrEmpty(def.name) ? def.id : def.name,
                role = string.IsNullOrEmpty(def.role) ? "Infantry" : def.role,
                combatPower = Mathf.Max(1, def.combatPower),
                populationCost = Mathf.Max(1, def.populationCost),
                trainTimeSeconds = Mathf.Max(1, def.trainTimeSeconds),
                trainCostCoins = Mathf.Max(0, def.trainCostCoins),
                xpReward = Mathf.Max(0, def.xpReward),
                unlockCitadelLevel = Mathf.Max(1, def.unlockCitadelLevel),
                logisticsCost = new List<ItemAmount>()
            };

            if (def.logisticsCost != null)
            {
                for (int i = 0; i < def.logisticsCost.Length; i++)
                {
                    if (!string.IsNullOrEmpty(def.logisticsCost[i].itemId) && def.logisticsCost[i].quantity > 0)
                    {
                        data.logisticsCost.Add(def.logisticsCost[i]);
                    }
                }
            }

            return data;
        }
    }

    /// <summary>
    /// Opsional: ScriptableObject pembungkus UnitData untuk kustomisasi unit di Unity Editor.
    /// </summary>
    [CreateAssetMenu(fileName = "NewUnitAsset", menuName = "Aethervale/Army/Unit Asset")]
    public class UnitAsset : ScriptableObject
    {
        public UnitData unit = new UnitData();
    }

    /// <summary>
    /// Katalog loader unit pasukan dari economy_data.json (via EconomyDatabase)
    /// beserta dukungan pendaftaran UnitAsset kustom.
    /// </summary>
    public static class UnitCatalog
    {
        private static bool _initialized;
        private static readonly Dictionary<string, UnitData> UnitsById = new Dictionary<string, UnitData>();
        private static readonly List<UnitData> AllUnitsList = new List<UnitData>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _initialized = false;
            UnitsById.Clear();
            AllUnitsList.Clear();
        }

        public static void EnsureLoaded()
        {
            if (_initialized)
            {
                return;
            }

            ReloadFromDatabase();
        }

        public static void ReloadFromDatabase()
        {
            UnitsById.Clear();
            AllUnitsList.Clear();
            _initialized = true;

            EconomyDatabase db = EconomyDatabase.Instance;
            if (db == null || !db.IsLoaded || db.Root.units == null)
            {
                Debug.LogWarning("[UnitCatalog] Tidak ada data unit yang dimuat dari economy_data.json.");
                return;
            }

            for (int i = 0; i < db.Root.units.Length; i++)
            {
                UnitData unit = UnitData.FromDefinition(db.Root.units[i]);
                if (unit != null)
                {
                    RegisterInternal(unit);
                }
            }
        }

        public static void RegisterCustomUnit(UnitData unit)
        {
            EnsureLoaded();
            if (unit == null || string.IsNullOrEmpty(unit.unitId))
            {
                return;
            }

            RegisterInternal(unit);
        }

        public static UnitData GetUnit(string unitId)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(unitId))
            {
                return null;
            }

            return UnitsById.TryGetValue(unitId, out UnitData unit) ? unit : null;
        }

        public static IReadOnlyList<UnitData> GetAllUnits()
        {
            EnsureLoaded();
            return AllUnitsList;
        }

        private static void RegisterInternal(UnitData unit)
        {
            if (UnitsById.TryGetValue(unit.unitId, out UnitData existing))
            {
                AllUnitsList.Remove(existing);
            }

            UnitsById[unit.unitId] = unit;
            AllUnitsList.Add(unit);
        }
    }
}
