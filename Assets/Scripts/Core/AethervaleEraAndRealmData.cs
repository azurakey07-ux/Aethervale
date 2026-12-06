using System;
using UnityEngine;

namespace Aethervale.Core
{
    /// <summary>
    /// Fase 0 Data-Driven Core: Definisi Era Peradaban (Era 0 -> Advance), 3 Lapisan Dunia
    /// (Permukaan, Underdark, & Arsip Lapisan Terdalam), 4 Musim Dinamis, serta struktur Politik/Diplomasi.
    /// Dipakai bersama oleh Fase 1-6 tanpa mengubah save/sistem v2 yang sedang aktif.
    /// </summary>
    public enum CivilizationEra
    {
        Era0_NomadCamp = 0,
        Era1_Hamlet = 1,
        Era2_WalledTown = 2,
        Era3_GrandBarony = 3,
        Era4_SovereignEmpire = 4
    }

    public enum WorldRealmLayer
    {
        Layer1_SurfaceOverworld = 0,
        Layer2_UnderdarkCaverns = 1,
        /// <summary>Diarsipkan untuk ekspansi masa depan sesuai Master Blueprint Fase 6+.</summary>
        Layer3_AbyssalCore_Archived = 2
    }

    public enum WorldSeason
    {
        Spring = 0,
        Summer = 1,
        Autumn = 2,
        Winter = 3
    }

    public enum DiplomaticStance
    {
        Allied = 0,
        Friendly = 1,
        Neutral = 2,
        Rival = 3,
        AtWar = 4,
        Vassal = 5
    }

    public enum InternalFactionType
    {
        MerchantGuild = 0,
        KnightlyOrder = 1,
        PeasantCouncil = 2,
        AetherCircle = 3
    }

    [Serializable]
    public struct SeasonGameplayModifiers
    {
        public WorldSeason season;
        public float cropGrowthMultiplier;
        public float foodPriceMultiplier;
        public float fuelDemandMultiplier;
        public float cavalrySpeedMultiplier;
        public bool riversFrozen;

        public static SeasonGameplayModifiers GetDefaults(WorldSeason s)
        {
            switch (s)
            {
                case WorldSeason.Spring:
                    return new SeasonGameplayModifiers { season = s, cropGrowthMultiplier = 1.15f, foodPriceMultiplier = 0.95f, fuelDemandMultiplier = 1.0f, cavalrySpeedMultiplier = 0.95f, riversFrozen = false };
                case WorldSeason.Summer:
                    return new SeasonGameplayModifiers { season = s, cropGrowthMultiplier = 1.30f, foodPriceMultiplier = 0.85f, fuelDemandMultiplier = 0.70f, cavalrySpeedMultiplier = 1.05f, riversFrozen = false };
                case WorldSeason.Autumn:
                    return new SeasonGameplayModifiers { season = s, cropGrowthMultiplier = 1.00f, foodPriceMultiplier = 1.05f, fuelDemandMultiplier = 1.15f, cavalrySpeedMultiplier = 1.00f, riversFrozen = false };
                case WorldSeason.Winter:
                    return new SeasonGameplayModifiers { season = s, cropGrowthMultiplier = 0.20f, foodPriceMultiplier = 2.10f, fuelDemandMultiplier = 2.40f, cavalrySpeedMultiplier = 0.78f, riversFrozen = true };
                default:
                    return new SeasonGameplayModifiers { season = s, cropGrowthMultiplier = 1f, foodPriceMultiplier = 1f, fuelDemandMultiplier = 1f, cavalrySpeedMultiplier = 1f, riversFrozen = false };
            }
        }
    }

    [Serializable]
    public struct EraDefinition
    {
        public CivilizationEra era;
        public string displayName;
        public int requiredPopulation;
        public int requiredCitadelLevel;
        public bool unlocksStoneWalls;
        public bool unlocksUnderdarkAccess;
    }

    /// <summary>
    /// Jam Dunia & Status Era/Lapisan/Musim terpusat untuk Aethervale 2.0 (Fase 0-6).
    /// </summary>
    [DefaultExecutionOrder(-18)]
    public class AethervaleWorldState : MonoBehaviour
    {
        public static AethervaleWorldState Instance { get; private set; }

        [Header("Active Progression & World Layer")]
        [SerializeField] private CivilizationEra currentEra = CivilizationEra.Era2_WalledTown;
        [SerializeField] private WorldRealmLayer activeRealm = WorldRealmLayer.Layer1_SurfaceOverworld;
        [SerializeField] private WorldSeason currentSeason = WorldSeason.Autumn;
        [SerializeField, Range(0f, 24f)] private float timeOfDayHours = 15.5f; // Golden hour BG3 default
        [SerializeField] private bool advanceDayNightCycle = false;
        [SerializeField] private float dayLengthRealSeconds = 600f;

        public CivilizationEra CurrentEra => currentEra;
        public WorldRealmLayer ActiveRealm => activeRealm;
        public WorldSeason CurrentSeason => currentSeason;
        public float TimeOfDayHours => timeOfDayHours;
        public SeasonGameplayModifiers ActiveSeasonModifiers => SeasonGameplayModifiers.GetDefaults(currentSeason);

        public event Action<CivilizationEra> OnEraChanged;
        public event Action<WorldSeason> OnSeasonChanged;
        public event Action<WorldRealmLayer> OnRealmLayerChanged;

        public static readonly EraDefinition[] DefaultEras =
        {
            new EraDefinition { era = CivilizationEra.Era0_NomadCamp,       displayName = "Era 0: Perkemahan Perintis", requiredPopulation = 0,   requiredCitadelLevel = 1, unlocksStoneWalls = false, unlocksUnderdarkAccess = false },
            new EraDefinition { era = CivilizationEra.Era1_Hamlet,          displayName = "Era 1: Dusun Kayu",          requiredPopulation = 10,  requiredCitadelLevel = 1, unlocksStoneWalls = false, unlocksUnderdarkAccess = false },
            new EraDefinition { era = CivilizationEra.Era2_WalledTown,      displayName = "Era 2: Kota Bertembok",      requiredPopulation = 24,  requiredCitadelLevel = 2, unlocksStoneWalls = true,  unlocksUnderdarkAccess = false },
            new EraDefinition { era = CivilizationEra.Era3_GrandBarony,     displayName = "Era 3: Kadipaten Agung",     requiredPopulation = 60,  requiredCitadelLevel = 3, unlocksStoneWalls = true,  unlocksUnderdarkAccess = true  },
            new EraDefinition { era = CivilizationEra.Era4_SovereignEmpire, displayName = "Era 4: Kekaisaran Aether",   requiredPopulation = 140, requiredCitadelLevel = 5, unlocksStoneWalls = true,  unlocksUnderdarkAccess = true  }
        };

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!advanceDayNightCycle || dayLengthRealSeconds <= 1f) return;
            timeOfDayHours = (timeOfDayHours + (24f / dayLengthRealSeconds) * Time.deltaTime) % 24f;
        }

        public void SetEra(CivilizationEra era)
        {
            if (currentEra == era) return;
            currentEra = era;
            OnEraChanged?.Invoke(currentEra);
        }

        public void SetSeason(WorldSeason season)
        {
            if (currentSeason == season) return;
            currentSeason = season;
            OnSeasonChanged?.Invoke(currentSeason);
        }

        public bool TrySetActiveRealm(WorldRealmLayer targetLayer)
        {
            if (targetLayer == WorldRealmLayer.Layer3_AbyssalCore_Archived)
            {
                Debug.LogWarning("[AethervaleWorldState] Layer 3 (Abyssal Core) masih diarsipkan untuk ekspansi masa depan.");
                return false;
            }
            if (activeRealm == targetLayer) return true;
            activeRealm = targetLayer;
            OnRealmLayerChanged?.Invoke(activeRealm);
            return true;
        }
    }
}
