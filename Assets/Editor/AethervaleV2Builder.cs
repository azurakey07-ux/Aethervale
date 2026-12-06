using System.Collections.Generic;
using System.IO;
using Aethervale.Army;
using Aethervale.Civilization;
using Aethervale.Core;
using Aethervale.Farming;
using Aethervale.Grid;
using Aethervale.Politics;
using Aethervale.Production;
using Aethervale.Trading;
using Aethervale.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Aethervale.EditorTools
{
    /// <summary>
    /// Builder utama Aethervale 2.0 (Full Baldur's Gate 3 Photorealistic PBR Edition):
    /// - Skala realistis 1 grid cell = 3.0m (kontinen 1,800m x 1,800m, kota 144m x 144m).
    /// - 100% Bangunan Hunyuan3D-2.1 Full PBR (.glb) di Assets/Prefabs/V2/ (menghapus semua bangunan kartun v1).
    /// - Terrain 5-layer 2K Poly Haven PBR + jalan cobble & tanah menyatu langsung di shader (0 RoadRibbon -> 0 bercak hitam!).
    /// - Jembatan Batu Viaduk melengkung halus kontinu, sungai refraktif HDRI, hutan pinus realistis & photogrammetry props.
    /// - 7 Spesies Hewan & Ternak BG3 PBR (24 ekor berkeliaran) + Warga 1.75m skala manusia + semua 7 sistem gameplay & HUD.
    /// - Menyimpan ke Assets/Scenes/Aethervale_v2.unity tanpa mengganggu SampleScene.unity (backup v1.0).
    /// </summary>
    public static class AethervaleV2Builder
    {
        private const string V2ScenePath = "Assets/Scenes/Aethervale_v2.unity";
        private const string V2PrefabDir = "Assets/Prefabs/V2";
        private const string V2MeshDir = "Assets/Data/Meshes_V2";
        private const string V2MatDir = "Assets/Data/Materials";

        private const float CellSizeV2 = 3.0f;
        private const float VerticalScaleV2 = 1.65f;

        // Jalur 10 Bangunan Baru Hunyuan3D-2.1 (Batch V2) + 3 Hero GLB yang sudah terverifikasi
        private const string GlbCitadel     = "Assets/Art/AethervaleV2/Buildings/bg3_citadel_keep.glb";
        private const string GlbTavern      = "Assets/Art/AethervaleV2/Buildings/bg3_guild_tavern.glb";
        private const string GlbForge       = "Assets/Art/AethervaleV2/Buildings/bg3_blacksmith_forge.glb";
        private const string GlbWindmill    = "Assets/Art/AethervaleV2/Buildings/bg3_windmill_tower.glb";
        private const string GlbWatchtower2 = "Assets/Art/AethervaleV2/Buildings/bg3_watchtower_v2.glb";
        private const string GlbGrandBarn   = "Assets/Art/AethervaleV2/Buildings/bg3_grand_barn.glb";
        private const string GlbTownhouse   = "Assets/Art/AethervaleV2/Buildings/bg3_merchant_townhouse.glb";
        private const string GlbBarracks    = "Assets/Art/AethervaleV2/Buildings/bg3_garrison_barracks.glb";
        private const string GlbMarketStall = "Assets/Art/AethervaleV2/Buildings/bg3_market_stall.glb";
        private const string GlbMineQuarry  = "Assets/Art/AethervaleV2/Buildings/bg3_mine_quarry.glb";

        // Wave 2 Full-PBR GLB Assets (Colab PRO L4 Batch — otomatis dipakai saat ter-import, fallback rapi jika belum)
        private const string V2CampaignEra0ScenePath = "Assets/Scenes/Aethervale_Campaign_Era0.unity";
        private const string GlbWave2StoneWall    = "Assets/Art/AethervaleV2/Wave2_Buildings/bg3_stone_wall_segment.glb";
        private const string GlbWave2Bastion      = "Assets/Art/AethervaleV2/Wave2_Buildings/bg3_stone_wall_bastion.glb";
        private const string GlbWave2Gatehouse    = "Assets/Art/AethervaleV2/Wave2_Buildings/bg3_stone_gatehouse.glb";
        private const string GlbWave2Palisade     = "Assets/Art/AethervaleV2/Wave2_Buildings/bg3_wood_palisade_wall.glb";
        private const string GlbWave2NomadTent    = "Assets/Art/AethervaleV2/Wave2_Buildings/bg3_nomad_tent.glb";
        private const string GlbWave2Campfire     = "Assets/Art/AethervaleV2/Wave2_Buildings/bg3_campfire_hub.glb";
        private const string GlbWave2Woodcutter   = "Assets/Art/AethervaleV2/Wave2_Buildings/bg3_woodcutter_camp.glb";
        private const string GlbWave2HunterLodge  = "Assets/Art/AethervaleV2/Wave2_Buildings/bg3_hunter_lodge.glb";
        private const string GlbWave2StoneDock    = "Assets/Art/AethervaleV2/Wave2_Buildings/bg3_stone_dock_pier.glb";
        private const string GlbWave2MerchantShip = "Assets/Art/AethervaleV2/Wave2_Buildings/bg3_merchant_cog_ship.glb";
        private const string GlbWave2CaravanWagon = "Assets/Art/AethervaleV2/Wave2_Buildings/bg3_caravan_wagon.glb";
        private const string GlbWave2GuildBank    = "Assets/Art/AethervaleV2/Wave2_Buildings/bg3_guild_bank_hall.glb";
        private const string GlbWave2OakTree      = "Assets/Art/AethervaleV2/Wave2_Buildings/bg3_ancient_gnarled_oak.glb";
        private const string GlbWave2Crystal      = "Assets/Art/AethervaleV2/Wave2_Buildings/bg3_cavern_crystal_outcrop.glb";
        private const string GlbWave2DwarvenGate  = "Assets/Art/AethervaleV2/Wave2_Buildings/bg3_underground_dwarven_gate.glb";

        // 4 Bangunan Produksi Spesialis Tambahan (Auto-mount GLB kustom dari Colab begitu tersedia di Assets/Art/Buildings/)
        private const string GlbCanalWatermill    = "Assets/Art/Buildings/canal_watermill_bakery.glb";
        private const string GlbApothConservatory = "Assets/Art/Buildings/apothecary_conservatory.glb";
        private const string GlbBeastSanctuary    = "Assets/Art/Buildings/aether_beast_sanctuary.glb";
        private const string GlbRelicArchive      = "Assets/Art/Buildings/scholars_relic_archive.glb";

        // 3+ Hero GLB siap pakai (juga menjadi fallback PBR realistis sebelum batch 17 GLB selesai!)
        private const string GlbHeroCottage    = "Assets/Art/BG3_HeroAssets/bg3_timber_cottage.glb";
        private const string GlbHeroArchway    = "Assets/Art/BG3_HeroAssets/bg3_ruined_archway.glb";
        private const string GlbHeroWaystone   = "Assets/Art/BG3_HeroAssets/bg3_mossy_waystone.glb";
        private const string GlbHeroWatchtower = "Assets/Art/Buildings/BG3_TestWatchtower/bg3_stone_watchtower.glb";

        // Poly Haven Photogrammetry 1K Props
        private const string PropBoulder     = "Assets/BG3_VerticalSlice/Models/boulder_01/boulder_01_1k.gltf";
        private const string PropDeadTrunk1  = "Assets/BG3_VerticalSlice/Models/dead_tree_trunk/dead_tree_trunk_1k.gltf";
        private const string PropDeadTrunk2  = "Assets/BG3_VerticalSlice/Models/dead_tree_trunk_02/dead_tree_trunk_02_1k.gltf";
        private const string PropFern        = "Assets/BG3_VerticalSlice/Models/fern_02/fern_02_1k.gltf";
        private const string PropGrass1      = "Assets/BG3_VerticalSlice/Models/grass_medium_01/grass_medium_01_1k.gltf";
        private const string PropGrass2      = "Assets/BG3_VerticalSlice/Models/grass_medium_02/grass_medium_02_1k.gltf";
        private const string PropBarrel      = "Assets/BG3_VerticalSlice/Models/barrel_03/barrel_03_1k.gltf";
        private const string PropTable       = "Assets/BG3_VerticalSlice/Models/WoodenTable_01/WoodenTable_01_1k.gltf";
        private const string PropLantern     = "Assets/BG3_VerticalSlice/Models/Lantern_01/Lantern_01_1k.gltf";

        private static int _v2NativeGlbLoadedCount;
        private static int _v2FallbackGlbCount;

        [MenuItem("Aethervale/Build Aethervale 2.0 (Full BG3 Edition)", false, 0)]
        public static void BuildAethervaleV2Scene()
        {
            BuildAethervaleV2SceneInternal(V2ScenePath, isEra0Campaign: false);
        }

        [MenuItem("Aethervale/Build Aethervale 2.0 — Campaign Era 0 (Start From Zero)", false, 1)]
        public static void BuildAethervaleV2CampaignEra0Scene()
        {
            BuildAethervaleV2SceneInternal(V2CampaignEra0ScenePath, isEra0Campaign: true);
        }

        [MenuItem("Aethervale/Build All V2 Scenes + Fase 0 Optimization", false, 2)]
        public static void BuildAllV2AndOptimizeBatch()
        {
            BuildAethervaleV2Scene();
            BuildAethervaleV2CampaignEra0Scene();
            AethervaleFase0Optimizer.RunFase0Optimization();
            Debug.Log("[Aethervale 2.0] Batch BuildAllV2AndOptimizeBatch SELESAI (Sandbox + Era 0 Campaign + Fase 0 Optimizer)!");
        }

        private static void BuildAethervaleV2SceneInternal(string targetScenePath, bool isEra0Campaign)
        {
            _v2NativeGlbLoadedCount = 0;
            _v2FallbackGlbCount = 0;

            EnsureFolder("Assets", "Scenes");
            EnsureFolder("Assets", "Prefabs");
            EnsureFolder("Assets/Prefabs", "V2");
            EnsureFolder("Assets", "Data");
            EnsureFolder("Assets/Data", "Materials");
            EnsureFolder("Assets/Data", "Meshes_V2");

            // 1. Buka atau buat scene baru Aethervale_v2.unity (SampleScene.unity tetap aman sebagai backup v1.0!)
            Scene v2Scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 2. Aktifkan skala dunia 2.0: 1 cell = 3.0m, kontinen 1,800m x 1,800m
            WorldTerrainSampler.SetWorldScale(CellSizeV2, VerticalScaleV2);

            // 3. Siapkan palet 2K Poly Haven PBR & material terrain/air khusus v2.0 (Era 0 = alam liar tanpa cobble kota!)
            AethervalePrefabArchitect.PaletteMaterials palette = AethervalePrefabArchitect.CreateOrUpdatePalette();
            Material terrainMatV2 = CreateOrUpdateV2TerrainMaterial(isEra0Campaign);
            Material waterMatV2 = TerrainAndNatureGenerator.CreateOrUpdateWaterMaterial();
            Material pineBarkMat = CreatePbrMaterial("V2_PineBark", "Assets/BG3_VerticalSlice/Textures/Foliage/FirBark", new Vector2(1f, 3f), 0.14f, 0.9f);
            Material pineTwigMat = CreatePineTwigMaterial();
            Material bridgeStoneMat = CreatePbrMaterial("V2_BridgeStone", "Assets/BG3_VerticalSlice/Textures/PropsAndArch/Arch_CastleStone", new Vector2(2f, 2f), 0.22f, 1.0f);
            Material bridgeDeckMat = CreateTerrainBackedPbrMat("V2_BridgeCobbleDeck", "Assets/BG3_VerticalSlice/Textures/Terrain/T3_MedievalCobble", new Vector2(2.5f, 8f), 0.26f);

            // 4. Bangun EnvironmentDecor + AethervaleWorldConfig (mengunci skala 3.0x di Edit & Play Mode!)
            GameObject envRoot = new GameObject("EnvironmentDecor");
            AethervaleWorldConfig worldConfig = envRoot.AddComponent<AethervaleWorldConfig>();
            worldConfig.Configure(CellSizeV2, VerticalScaleV2);

            BuildV2ContinentTerrain(envRoot.transform, terrainMatV2);
            BuildV2WaterSystem(envRoot.transform, waterMatV2);
            BuildV2Bg3ForestAndPhotogrammetry(envRoot.transform, pineBarkMat, pineTwigMat, isEra0Campaign);

            // 5. Pencahayaan Golden-Hour BG3, 2K HDRI Skybox, ACES Filmic Clamped Bloom (zero white blowout!)
            AethervaleSceneSetup.SetupPastoralLightingAndAtmosphere();
            TuneLightingForV2LargeScale();

            // 6. Bangun 23 Prefab V2 di Assets/Prefabs/V2/ (100% Hunyuan3D-2.1 PBR — ZERO bangunan kartun lama!)
            var prefabs = BuildAllV2Prefabs(palette, waterMatV2);

            // 7. Setup GridSystem (cellSize = 3.0m!) & PlacedObjects
            GameObject gridSystemGo = new GameObject("GridSystem");
            GridManager gridManager = gridSystemGo.AddComponent<GridManager>();
            GameObject placedGo = new GameObject("PlacedObjects");
            placedGo.transform.SetParent(gridSystemGo.transform, false);

            // 8. Setup Kamera Taktis Perspektif ala Baldur's Gate 3 (38 deg pitch, FOV 36, far 1800m)
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera mainCam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            mainCam.orthographic = false;
            mainCam.fieldOfView = 36f;
            mainCam.nearClipPlane = 0.5f;
            mainCam.farClipPlane = 1800f;
            mainCam.clearFlags = CameraClearFlags.Skybox;
            mainCam.transform.rotation = Quaternion.Euler(38f, 45f, 0f);

            Vector3 townCenter = new Vector3(24f * CellSizeV2, WorldTerrainSampler.SampleHeight(24f * CellSizeV2, 22f * CellSizeV2), 22f * CellSizeV2);
            mainCam.transform.position = townCenter - mainCam.transform.forward * 52f;

            UniversalAdditionalCameraData camUrp = mainCam.GetUniversalAdditionalCameraData();
            if (camUrp != null)
            {
                camUrp.renderPostProcessing = true;
                camUrp.renderShadows = true;
                camUrp.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }

            IsometricCameraController camController = camGo.AddComponent<IsometricCameraController>();
            ConfigureV2CameraInspector(camController, mainCam, gridManager);

            PlaceableObject[] allBuildable =
            {
                prefabs.cropPlot,
                prefabs.cottage,
                prefabs.bakery,
                prefabs.apothecary,
                prefabs.forge,
                prefabs.coop,
                prefabs.townhouse,
                prefabs.tavern,
                prefabs.watchtower,
                prefabs.marketStall,
                prefabs.fountain,
                prefabs.stoneWell,
                prefabs.mineShaft,
                prefabs.oreSmelter,
                prefabs.armorSmithy,
                prefabs.grandWindmill,
                prefabs.deepQuarry,
                prefabs.grandManor,
                prefabs.campfireHub,
                prefabs.nomadTent,
                prefabs.woodcutterCamp,
                prefabs.hunterLodge,
                prefabs.stoneDock,
                prefabs.guildBank,
                prefabs.dwarvenGate,
                prefabs.canalWatermill,
                prefabs.apothConservatory,
                prefabs.beastSanctuary,
                prefabs.relicArchive
            };
            ConfigureV2GridInspector(gridManager, mainCam, camController, placedGo.transform, allBuildable);

            // 9. Setup Semua Sistem Gameplay (WorldState, Atmosphere/Season BG3, Modular Walls, Inventory, Civilization, LandExpansion, Market, Expedition, Mining, Save, VillageLife V2)
            GameObject gameSystemsGo = new GameObject("GameSystems");
            AethervaleWorldState worldState = gameSystemsGo.AddComponent<AethervaleWorldState>();
            worldState.SetEra(isEra0Campaign ? CivilizationEra.Era0_NomadCamp : CivilizationEra.Era2_WalledTown);
            gameSystemsGo.AddComponent<Bg3AtmosphereAndSeasonController>();
            ModularWallBuilder wallBuilder = gameSystemsGo.AddComponent<ModularWallBuilder>();
            wallBuilder.ConfigurePrefabs(
                AssetDatabase.LoadAssetAtPath<GameObject>(GlbWave2StoneWall),
                AssetDatabase.LoadAssetAtPath<GameObject>(GlbWave2Bastion),
                AssetDatabase.LoadAssetAtPath<GameObject>(GlbWave2Gatehouse),
                AssetDatabase.LoadAssetAtPath<GameObject>(GlbWave2Palisade),
                palette.warmStone,
                palette.darkTimber,
                palette.slateStone);
            ModularBridgeBuilder bridgeBuilder = gameSystemsGo.AddComponent<ModularBridgeBuilder>();
            bridgeBuilder.ConfigureMaterials(bridgeStoneMat, bridgeDeckMat, palette.darkTimber);
            RealLifeFarmingSystem realFarming = gameSystemsGo.AddComponent<RealLifeFarmingSystem>();
            realFarming.ConfigureWaterMaterial(waterMatV2);
            GameObject photoGrassA = AssetDatabase.LoadAssetAtPath<GameObject>(PropGrass1);
            GameObject photoGrassB = AssetDatabase.LoadAssetAtPath<GameObject>(PropGrass2);
            GameObject photoFern = AssetDatabase.LoadAssetAtPath<GameObject>(PropFern);
            Material soilDryMat = CreateOrUpdatePlowedSoilMaterial("V2_PlowedSoil_Dry", wetness: 0.15f);
            Material soilWetMat = CreateOrUpdatePlowedSoilMaterial("V2_PlowedSoil_Wet", wetness: 0.85f);
            Material cropSproutMat = CreatePhotogrammetryCropMaterial("V2_CropSprout_Photo", photoGrassA, new Color(0.18f, 0.42f, 0.14f, 1f), new Color(0.42f, 0.72f, 0.24f, 1f), 0.10f);
            Material cropWheatMat = CreatePhotogrammetryCropMaterial("V2_CropWheatGold_Photo", photoGrassB != null ? photoGrassB : photoGrassA, new Color(0.48f, 0.50f, 0.18f, 1f), new Color(0.95f, 0.78f, 0.28f, 1f), 0.17f);
            Material cropBerryMat = CreatePhotogrammetryCropMaterial("V2_CropBerry_Photo", photoFern != null ? photoFern : photoGrassA, new Color(0.14f, 0.36f, 0.22f, 1f), new Color(0.28f, 0.76f, 0.84f, 1f), 0.08f);
            realFarming.ConfigurePhotogrammetryAssets(soilDryMat, soilWetMat, cropSproutMat, cropWheatMat, cropBerryMat, photoGrassA, photoGrassB, photoFern);
            if (!isEra0Campaign)
            {
                // Di Sandbox penuh, pasang jembatan batu yang 100% menancap ke kedua tebing sungai (NOL celah melayang!)
                bridgeBuilder.SpawnPrebuiltBridge(
                    new Vector3(72f, 0f, -8f),
                    new Vector3(72f, 0f, -56f),
                    BridgeStylePreset.StoneArch,
                    BridgeWidthPreset.Medium);
            }
            InventoryManager inventoryManager = gameSystemsGo.AddComponent<InventoryManager>();
            SaveSystem saveSystem = gameSystemsGo.AddComponent<SaveSystem>();
            CivilizationManager civManager = gameSystemsGo.AddComponent<CivilizationManager>();
            LandExpansion landExpansion = gameSystemsGo.AddComponent<LandExpansion>();
            gameSystemsGo.AddComponent<ExpeditionManager>();
            gameSystemsGo.AddComponent<WorldMarketManager>();
            gameSystemsGo.AddComponent<RealWorldEconomyEngine>();
            gameSystemsGo.AddComponent<DiplomacyAndPoliticsEngine>();
            PhysicalTradeRouteController tradeRoutes = gameSystemsGo.AddComponent<PhysicalTradeRouteController>();
            tradeRoutes.ConfigureVisuals(
                AssetDatabase.LoadAssetAtPath<GameObject>(GlbWave2CaravanWagon),
                AssetDatabase.LoadAssetAtPath<GameObject>(GlbWave2MerchantShip),
                palette.darkTimber,
                palette.creamPlaster);
            gameSystemsGo.AddComponent<MiningAndSmithingManager>();
            gameSystemsGo.AddComponent<ProceduralSfxManager>();
            gameSystemsGo.AddComponent<WorldFeedbackManager>();
            VillageLifeController villageLife = gameSystemsGo.AddComponent<VillageLifeController>();

            GameObject barriersHolder = new GameObject("ExpansionBarriers");
            barriersHolder.transform.SetParent(gameSystemsGo.transform, false);

            AethervaleSceneSetup.ConfigureSaveSystemInspector(saveSystem, inventoryManager, gridManager, prefabs.cropPlot);
            AethervaleSceneSetup.ConfigureCivilizationInspector(civManager, gridManager);
            ConfigureV2LandExpansionInspector(landExpansion, gridManager, barriersHolder.transform);
            ConfigureV2VillageLifeInspector(villageLife);

            // 10. Tempatkan Kota Aethervale 2.0 (Sandbox penuh vs Campaign Era 0 Nomad Camp dari nol!)
            if (isEra0Campaign)
            {
                PlaceEra0NomadCamp(placedGo.transform, prefabs);
            }
            else
            {
                PlaceStarterV2Settlement(placedGo.transform, prefabs);
            }

            // 11. EventSystem & Widescreen HUD Canvas (semua tombol, tab & quest aktif!)
            AethervaleSceneSetup.EnsureNewInputEventSystem();
            AethervaleSceneSetup.BuildPlayStoreHudCanvas();
            AethervaleSceneSetup.ConfigurePcDesktopPlayerSettings();

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(v2Scene, targetScenePath);
            AddSceneToBuildSettings(targetScenePath);

            // Arahkan Scene View langsung ke Alun-Alun Kota Aethervale 2.0
            if (SceneView.lastActiveSceneView != null)
            {
                Vector3 focus = new Vector3(72f, WorldTerrainSampler.SampleHeight(72f, 68f) + 4f, 68f);
                SceneView.lastActiveSceneView.LookAt(focus, Quaternion.Euler(34f, -38f, 0f), 96f);
                SceneView.lastActiveSceneView.Repaint();
            }

            int creatureGlbReady = CountExistingAssets(VillageLifeController.DefaultV2CreatureAssetPaths);
            Debug.Log(
                $"[Aethervale 2.0 BG3 Edition] Scene '{V2ScenePath}' selesai dibangun!\n" +
                $"- Skala Dunia: 1,800m x 1,800m (1 sel = 3.0m, 0 bangunan kartun v1, 0 RoadRibbon).\n" +
                $"- Bangunan Hunyuan3D-2.1 V2 unik dimuat: {_v2NativeGlbLoadedCount} | Pakai PBR Hero sementara: {_v2FallbackGlbCount}.\n" +
                $"- Hewan BG3 V2 terdeteksi: {creatureGlbReady}/7 spesies di Assets/Art/AethervaleV2/Creatures/.\n" +
                $"Tekan PLAY untuk menjelajah! Jika baru mengunduh paket 17 GLB dari Colab, klik ulang menu ini untuk update instan.");
        }

        #region Terrain, Water, Bridge & BG3 Forest

        private static Material CreateOrUpdateV2TerrainMaterial(bool isEra0Wilderness)
        {
            TerrainAndNatureGenerator.ConfigureBg3TerrainTextureImporters();
            Material baseMat = TerrainAndNatureGenerator.CreateOrUpdateTerrainMaterial();

            string v2MatPath = isEra0Wilderness
                ? V2MatDir + "/Terrain_V2_BG3_Era0.mat"
                : V2MatDir + "/Terrain_V2_BG3.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(v2MatPath);
            if (mat == null)
            {
                mat = new Material(baseMat);
                AssetDatabase.CreateAsset(mat, v2MatPath);
            }
            else
            {
                mat.CopyPropertiesFromMaterial(baseMat);
            }

            if (mat.HasProperty("_WorldScale")) mat.SetFloat("_WorldScale", CellSizeV2);
            if (mat.HasProperty("_FogParams")) mat.SetVector("_FogParams", new Vector4(360f, 1180f, 0.42f, 0.14f));
            if (mat.HasProperty("_SnowParams")) mat.SetVector("_SnowParams", new Vector4(24f, 44f, 0.0f, 0.92f));
            if (mat.HasProperty("_TownCobbleStrength")) mat.SetFloat("_TownCobbleStrength", isEra0Wilderness ? 0.0f : 1.0f);
            if (mat.HasProperty("_GrassBright")) mat.SetColor("_GrassBright", new Color(0.50f, 0.72f, 0.34f, 1f));
            if (mat.HasProperty("_GrassDeep")) mat.SetColor("_GrassDeep", new Color(0.28f, 0.49f, 0.22f, 1f));
            if (mat.HasProperty("_ForestMoss")) mat.SetColor("_ForestMoss", new Color(0.22f, 0.39f, 0.19f, 1f));
            if (mat.HasProperty("_GoldenMeadow")) mat.SetColor("_GoldenMeadow", new Color(0.68f, 0.66f, 0.32f, 1f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildV2ContinentTerrain(Transform envRoot, Material terrainMat)
        {
            GameObject terrainGroup = new GameObject("V2_ContinentTerrain_1800m");
            terrainGroup.transform.SetParent(envRoot, false);

            const int chunksPerSide = 8; // 8x8 = 64 chunk frustum-culled (GTX 1650 friendly!)
            const int quadsPerChunk = 36;
            float minX = WorldTerrainSampler.ActiveWorldMinX;
            float maxX = WorldTerrainSampler.ActiveWorldMaxX;
            float minZ = WorldTerrainSampler.ActiveWorldMinZ;
            float maxZ = WorldTerrainSampler.ActiveWorldMaxZ;
            float chunkW = (maxX - minX) / chunksPerSide;
            float chunkD = (maxZ - minZ) / chunksPerSide;

            for (int cx = 0; cx < chunksPerSide; cx++)
            {
                for (int cz = 0; cz < chunksPerSide; cz++)
                {
                    float x0 = minX + cx * chunkW;
                    float z0 = minZ + cz * chunkD;
                    Mesh chunkMesh = BuildTerrainChunkMesh(x0, z0, chunkW, chunkD, quadsPerChunk);
                    Mesh savedMesh = SaveV2Mesh($"V2_TerrainChunk_{cx}_{cz}", chunkMesh);

                    GameObject go = new GameObject($"TerrainChunk_{cx}_{cz}");
                    go.transform.SetParent(terrainGroup.transform, false);
                    go.isStatic = true;

                    MeshFilter mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = savedMesh;
                    MeshRenderer mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = terrainMat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;

                    MeshCollider mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = savedMesh;
                }
            }
        }

        private static Mesh BuildTerrainChunkMesh(float x0, float z0, float width, float depth, int quads)
        {
            int stride = quads + 1;
            Vector3[] verts = new Vector3[stride * stride];
            Vector3[] norms = new Vector3[stride * stride];
            Vector2[] uvs = new Vector2[stride * stride];
            int[] tris = new int[quads * quads * 6];

            for (int iz = 0; iz <= quads; iz++)
            {
                float tz = iz / (float)quads;
                float wz = z0 + tz * depth;
                for (int ix = 0; ix <= quads; ix++)
                {
                    float tx = ix / (float)quads;
                    float wx = x0 + tx * width;
                    int idx = iz * stride + ix;

                    float wy = WorldTerrainSampler.SampleHeight(wx, wz);
                    verts[idx] = new Vector3(wx, wy, wz);
                    norms[idx] = WorldTerrainSampler.SampleNormal(wx, wz);
                    uvs[idx] = new Vector2(wx * 0.08f, wz * 0.08f);
                }
            }

            int t = 0;
            for (int iz = 0; iz < quads; iz++)
            {
                for (int ix = 0; ix < quads; ix++)
                {
                    int i00 = iz * stride + ix;
                    int i10 = i00 + 1;
                    int i01 = i00 + stride;
                    int i11 = i01 + 1;

                    tris[t++] = i00;
                    tris[t++] = i01;
                    tris[t++] = i11;
                    tris[t++] = i00;
                    tris[t++] = i11;
                    tris[t++] = i10;
                }
            }

            Mesh m = new Mesh { indexFormat = IndexFormat.UInt16 };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private static void BuildV2WaterSystem(Transform envRoot, Material waterMat)
        {
            GameObject waterRoot = new GameObject("V2_WaterBodies");
            waterRoot.transform.SetParent(envRoot, false);

            // 1. Permukaan Sungai Berkelok + Lautan Teluk Zamrud (terpadu di ketinggian WaterLevelY)
            IReadOnlyList<Vector2> spline = WorldTerrainSampler.GetRiverSpline();
            IReadOnlyList<float> halfWidths = WorldTerrainSampler.GetRiverHalfWidths();
            float hs = CellSizeV2;
            float wy = WorldTerrainSampler.WaterLevelY;

            List<Vector3> verts = new List<Vector3>(spline.Count * 2 + 256);
            List<Vector3> norms = new List<Vector3>(spline.Count * 2 + 256);
            List<Vector2> uvs = new List<Vector2>(spline.Count * 2 + 256);
            List<int> tris = new List<int>(spline.Count * 6 + 512);

            float distAccum = 0f;
            for (int i = 0; i < spline.Count; i++)
            {
                Vector2 c = spline[i] * hs;
                Vector2 prev = spline[Mathf.Max(0, i - 1)] * hs;
                Vector2 next = spline[Mathf.Min(spline.Count - 1, i + 1)] * hs;
                Vector2 tangent = (next - prev).normalized;
                Vector2 perp = new Vector2(-tangent.y, tangent.x);

                if (i > 0) distAccum += Vector2.Distance(c, prev);
                float hw = halfWidths[i] * hs + 3.2f;

                Vector2 left = c - perp * hw;
                Vector2 right = c + perp * hw;

                verts.Add(new Vector3(left.x, wy, left.y));
                verts.Add(new Vector3(right.x, wy, right.y));
                norms.Add(Vector3.up);
                norms.Add(Vector3.up);
                uvs.Add(new Vector2(0f, distAccum * 0.05f));
                uvs.Add(new Vector2(1f, distAccum * 0.05f));

                if (i > 0)
                {
                    int r0 = (i - 1) * 2;
                    int r1 = i * 2;
                    tris.Add(r0);     tris.Add(r1);     tris.Add(r1 + 1);
                    tris.Add(r0);     tris.Add(r1 + 1); tris.Add(r0 + 1);
                }
            }

            // 2. Hamparan Laut Selatan & Timur (Teluk Zamrud) + Kolam-Kolam Alami
            AddWaterPlaneGrid(verts, norms, uvs, tris, 180f, 1080f, -720f, 240f, wy, 20, 20);
            AddWaterPlaneGrid(verts, norms, uvs, tris, -720f, 1080f, -720f, -155f, wy, 28, 12);
            AddWaterDisc(verts, norms, uvs, tris, WorldTerrainSampler.LilyPondWest * hs, WorldTerrainSampler.LilyPondWestRadius * hs + 2.5f, wy, 24);
            AddWaterDisc(verts, norms, uvs, tris, WorldTerrainSampler.LilyPondEast * hs, WorldTerrainSampler.LilyPondEastRadius * hs + 2.5f, wy, 24);
            AddWaterDisc(verts, norms, uvs, tris, WorldTerrainSampler.EmeraldHighlandLake * hs, WorldTerrainSampler.EmeraldHighlandLakeRadius * hs + 4f, wy, 28);
            AddWaterDisc(verts, norms, uvs, tris, WorldTerrainSampler.AutumnMaplePond * hs, WorldTerrainSampler.AutumnMaplePondRadius * hs + 3f, wy, 24);
            AddWaterDisc(verts, norms, uvs, tris, WorldTerrainSampler.HeadwaterPlungePool * hs, WorldTerrainSampler.HeadwaterPlungeRadius * hs + 3f, wy, 24);

            Mesh waterMesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            waterMesh.SetVertices(verts);
            waterMesh.SetNormals(norms);
            waterMesh.SetUVs(0, uvs);
            waterMesh.SetTriangles(tris, 0);
            waterMesh.RecalculateBounds();
            Mesh savedWater = SaveV2Mesh("V2_WaterSystemMesh", waterMesh);

            GameObject waterGo = new GameObject("V2_RefractiveRiverAndSea");
            waterGo.transform.SetParent(waterRoot.transform, false);
            waterGo.AddComponent<MeshFilter>().sharedMesh = savedWater;
            MeshRenderer mr = waterGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = waterMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static void AddWaterPlaneGrid(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            float minX, float maxX, float minZ, float maxZ, float y, int segX, int segZ)
        {
            int baseIdx = verts.Count;
            int stride = segX + 1;
            for (int iz = 0; iz <= segZ; iz++)
            {
                float wz = Mathf.Lerp(minZ, maxZ, iz / (float)segZ);
                for (int ix = 0; ix <= segX; ix++)
                {
                    float wx = Mathf.Lerp(minX, maxX, ix / (float)segX);
                    verts.Add(new Vector3(wx, y, wz));
                    norms.Add(Vector3.up);
                    uvs.Add(new Vector2(wx * 0.04f, wz * 0.04f));
                }
            }
            for (int iz = 0; iz < segZ; iz++)
            {
                for (int ix = 0; ix < segX; ix++)
                {
                    int i00 = baseIdx + iz * stride + ix;
                    int i10 = i00 + 1;
                    int i01 = i00 + stride;
                    int i11 = i01 + 1;
                    tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    tris.Add(i00); tris.Add(i11); tris.Add(i10);
                }
            }
        }

        private static void AddWaterDisc(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            Vector2 center, float radius, float y, int segs)
        {
            int centerIdx = verts.Count;
            verts.Add(new Vector3(center.x, y, center.y));
            norms.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f, 0.5f));

            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float cx = Mathf.Cos(a);
                float sz = Mathf.Sin(a);
                verts.Add(new Vector3(center.x + cx * radius, y, center.y + sz * radius));
                norms.Add(Vector3.up);
                uvs.Add(new Vector2(0.5f + cx * 0.5f, 0.5f + sz * 0.5f));
                if (i > 0)
                {
                    tris.Add(centerIdx);
                    tris.Add(centerIdx + i + 1);
                    tris.Add(centerIdx + i);
                }
            }
        }

        /// <summary>
        /// Jembatan Batu Viaduk BG3 Melengkung Halus Kontinu (36m span, lebar 9.6m) di (72, y, -24.6):
        /// Tidak ada kotak zig-zag/gergaji — seluruh dek & dinding pembatas (parapet) di-extrude mulus!
        /// </summary>
        private static void BuildV2SmoothViaductBridge(
            Transform envRoot, Material stoneMat, Material deckMat, AethervalePrefabArchitect.PaletteMaterials p)
        {
            GameObject bridgeRoot = new GameObject("V2_GrandArchedStoneViaduct");
            bridgeRoot.transform.SetParent(envRoot, false);

            float centerX = 24f * CellSizeV2;   // 72m
            float centerZ = -8.2f * CellSizeV2; // -24.6m
            float spanLength = 46.0f;
            float deckWidth = 9.4f;
            float bankNorth = WorldTerrainSampler.SampleHeight(centerX, centerZ + spanLength * 0.48f);
            float bankSouth = WorldTerrainSampler.SampleHeight(centerX, centerZ - spanLength * 0.48f);
            float baseBankY = Mathf.Max(WorldTerrainSampler.WaterLevelY + 0.85f, Mathf.Max(bankNorth, bankSouth));
            float archRise = 2.95f;

            bridgeRoot.transform.position = new Vector3(centerX, baseBankY, centerZ);

            Mesh bridgeMesh = BuildSmoothExtrudedViaductMesh(spanLength, deckWidth, archRise, 32);
            Mesh savedBridge = SaveV2Mesh("V2_SmoothStoneViaductMesh", bridgeMesh);

            GameObject body = new GameObject("SmoothStoneViaductBody");
            body.transform.SetParent(bridgeRoot.transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = savedBridge;
            MeshRenderer mr = body.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { deckMat, stoneMat };
            body.AddComponent<MeshCollider>().sharedMesh = savedBridge;

            // 4 Pilar Batu Kokoh tertanam hingga dasar sungai + 6 Lentera Besi Hangat di sepanjang parapet
            float[] pierZ = { -spanLength * 0.34f, -spanLength * 0.11f, spanLength * 0.11f, spanLength * 0.34f };
            for (int i = 0; i < pierZ.Length; i++)
            {
                float t = (pierZ[i] / spanLength) + 0.5f;
                float archY = Mathf.Sin(t * Mathf.PI) * archRise;
                float pierHeight = archY + baseBankY + 4.8f;
                GameObject pier = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pier.name = $"StonePier_{i}";
                pier.transform.SetParent(bridgeRoot.transform, false);
                pier.transform.localPosition = new Vector3(0f, archY - pierHeight * 0.5f - 0.35f, pierZ[i]);
                pier.transform.localScale = new Vector3(deckWidth + 0.65f, pierHeight, 1.85f);
                pier.GetComponent<MeshRenderer>().sharedMaterial = stoneMat;
            }

            GameObject lanternAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PropLantern);
            float[] postZ = { -spanLength * 0.42f, 0f, spanLength * 0.42f };
            for (int i = 0; i < postZ.Length; i++)
            {
                float t = (postZ[i] / spanLength) + 0.5f;
                float topParapetY = Mathf.Sin(t * Mathf.PI) * archRise + 1.25f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float px = side * (deckWidth * 0.5f - 0.35f);
                    GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    pillar.name = $"BridgeLanternPillar_{i}_{side}";
                    pillar.transform.SetParent(bridgeRoot.transform, false);
                    pillar.transform.localPosition = new Vector3(px, topParapetY + 0.35f, postZ[i]);
                    pillar.transform.localScale = new Vector3(0.72f, 0.90f, 0.72f);
                    Object.DestroyImmediate(pillar.GetComponent<Collider>());
                    pillar.GetComponent<MeshRenderer>().sharedMaterial = stoneMat;

                    if (lanternAsset != null)
                    {
                        GameObject lan = (GameObject)PrefabUtility.InstantiatePrefab(lanternAsset, bridgeRoot.transform);
                        lan.transform.localPosition = new Vector3(px, topParapetY + 0.80f, postZ[i]);
                        lan.transform.localScale = Vector3.one * 2.2f;
                        StripColliders(lan);
                    }
                    else
                    {
                        GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        orb.transform.SetParent(bridgeRoot.transform, false);
                        orb.transform.localPosition = new Vector3(px, topParapetY + 0.98f, postZ[i]);
                        orb.transform.localScale = Vector3.one * 0.42f;
                        Object.DestroyImmediate(orb.GetComponent<Collider>());
                        orb.GetComponent<MeshRenderer>().sharedMaterial = p.windowWarmGlow;
                    }
                }
            }
        }

        private static Mesh BuildSmoothExtrudedViaductMesh(float length, float width, float archRise, int segs)
        {
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> deckTris = new List<int>();
            List<int> stoneTris = new List<int>();

            float halfW = width * 0.5f;
            float parapetW = 0.58f;
            float parapetH = 1.15f;
            float deckThick = 1.15f;

            void AddSmoothStrip(Vector2 pA, Vector2 pB, bool isDeck, bool flipWinding = false)
            {
                int startIdx = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float z = Mathf.Lerp(-length * 0.5f, length * 0.5f, t);
                    float archY = Mathf.Sin(t * Mathf.PI) * archRise;

                    verts.Add(new Vector3(pA.x, archY + pA.y, z));
                    verts.Add(new Vector3(pB.x, archY + pB.y, z));
                    uvs.Add(new Vector2(0f, t * 4f));
                    uvs.Add(new Vector2(1f, t * 4f));

                    if (i > 0)
                    {
                        int r0 = startIdx + (i - 1) * 2;
                        int r1 = startIdx + i * 2;
                        List<int> target = isDeck ? deckTris : stoneTris;
                        if (!flipWinding)
                        {
                            target.Add(r0); target.Add(r1); target.Add(r1 + 1);
                            target.Add(r0); target.Add(r1 + 1); target.Add(r0 + 1);
                        }
                        else
                        {
                            target.Add(r0); target.Add(r1 + 1); target.Add(r1);
                            target.Add(r0); target.Add(r0 + 1); target.Add(r1 + 1);
                        }
                    }
                }
            }

            float innerX = halfW - parapetW;
            // Dek jalan cobble atas
            AddSmoothStrip(new Vector2(-innerX, 0f), new Vector2(innerX, 0f), true, false);
            // Bawah dek (arch belly)
            AddSmoothStrip(new Vector2(-halfW, -deckThick), new Vector2(halfW, -deckThick), false, true);
            // Parapet Kiri (atas, sisi dalam, sisi luar)
            AddSmoothStrip(new Vector2(-halfW, parapetH), new Vector2(-innerX, parapetH), false, false);
            AddSmoothStrip(new Vector2(-innerX, parapetH), new Vector2(-innerX, 0f), false, false);
            AddSmoothStrip(new Vector2(-halfW, -deckThick), new Vector2(-halfW, parapetH), false, false);
            // Parapet Kanan (atas, sisi dalam, sisi luar)
            AddSmoothStrip(new Vector2(innerX, parapetH), new Vector2(halfW, parapetH), false, false);
            AddSmoothStrip(new Vector2(innerX, 0f), new Vector2(innerX, parapetH), false, false);
            AddSmoothStrip(new Vector2(halfW, parapetH), new Vector2(halfW, -deckThick), false, false);

            Mesh m = new Mesh { subMeshCount = 2 };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(deckTris, 0);
            m.SetTriangles(stoneTris, 1);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static void BuildV2Bg3ForestAndPhotogrammetry(Transform envRoot, Material barkMat, Material twigMat, bool isEra0Campaign)
        {
            GameObject natureRoot = new GameObject("V2_BG3_ConiferForest_And_Props");
            natureRoot.transform.SetParent(envRoot, false);

            // 3 Variasi Pohon Pinus Realistis (14 tingkat cabang ranting 2K Poly Haven FirTwig — nol pohon bulat kartun!)
            Mesh[] pineMeshes =
            {
                SaveV2Mesh("V2_AlpinePine_A", BuildRealisticConiferMesh(101, 13.5f, 4.1f, 14)),
                SaveV2Mesh("V2_AlpinePine_B", BuildRealisticConiferMesh(207, 16.2f, 4.7f, 15)),
                SaveV2Mesh("V2_AlpinePine_C", BuildRealisticConiferMesh(319, 11.4f, 3.6f, 13))
            };

            System.Random rng = new System.Random(202620);
            int placedTrees = 0;
            for (int attempt = 0; attempt < 920 && placedTrees < 245; attempt++)
            {
                float wx = Mathf.Lerp(-360f, 540f, (float)rng.NextDouble());
                float wz = Mathf.Lerp(-320f, 560f, (float)rng.NextDouble());

                // Kosongkan inti pemukiman aktif kota (18..132, 0..126), jalan utama, & jembatan!
                if (wx > 10f && wx < 136f && wz > -4f && wz < 126f) continue;
                if (Mathf.Abs(wx - 72f) < 12f && wz > -85f && wz < 130f) continue;
                if (WorldTerrainSampler.IsNearBridgeDeck(wx, wz)) continue;

                float wy = WorldTerrainSampler.SampleHeight(wx, wz);
                if (wy < 0.85f || wy > 46f) continue;

                Vector3 n = WorldTerrainSampler.SampleNormal(wx, wz);
                if (Vector3.Angle(n, Vector3.up) > 30f) continue;

                GameObject tree = new GameObject($"BG3_ConiferPine_{placedTrees}");
                tree.transform.SetParent(natureRoot.transform, false);
                tree.transform.position = new Vector3(wx, wy - 0.25f, wz);
                tree.transform.rotation = Quaternion.Euler(
                    (float)(rng.NextDouble() * 4.0 - 2.0),
                    (float)(rng.NextDouble() * 360.0),
                    (float)(rng.NextDouble() * 4.0 - 2.0));
                float sc = 0.82f + (float)rng.NextDouble() * 0.56f;
                tree.transform.localScale = Vector3.one * sc;
                tree.isStatic = true;

                tree.AddComponent<MeshFilter>().sharedMesh = pineMeshes[placedTrees % pineMeshes.Length];
                MeshRenderer mr = tree.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { barkMat, twigMat };
                placedTrees++;
            }

            // Sebar Poly Haven 1K Photogrammetry Boulders, Fallen Logs, Ferns & Meadow Grass di sekitar lembah & sungai!
            GameObject boulderAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PropBoulder);
            GameObject trunk1Asset = AssetDatabase.LoadAssetAtPath<GameObject>(PropDeadTrunk1);
            GameObject trunk2Asset = AssetDatabase.LoadAssetAtPath<GameObject>(PropDeadTrunk2);
            GameObject fernAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PropFern);
            GameObject grass1Asset = AssetDatabase.LoadAssetAtPath<GameObject>(PropGrass1);
            GameObject grass2Asset = AssetDatabase.LoadAssetAtPath<GameObject>(PropGrass2);

            ScatterPhotogrammetryAsset(natureRoot.transform, boulderAsset, "BG3_Boulder", 75, 1.4f, 3.8f, -210f, 360f, -150f, 320f, rng, allowNearTownEdge: true);
            ScatterPhotogrammetryAsset(natureRoot.transform, trunk1Asset, "BG3_DeadLogA", 22, 1.6f, 2.8f, -180f, 310f, -120f, 290f, rng, allowNearTownEdge: false);
            ScatterPhotogrammetryAsset(natureRoot.transform, trunk2Asset, "BG3_DeadLogB", 18, 1.6f, 2.8f, -180f, 310f, -120f, 290f, rng, allowNearTownEdge: false);
            ScatterPhotogrammetryAsset(natureRoot.transform, fernAsset, "BG3_ForestFern", 65, 1.5f, 2.6f, -120f, 240f, -80f, 220f, rng, allowNearTownEdge: true);
            ScatterPhotogrammetryAsset(natureRoot.transform, grass1Asset, "BG3_MeadowGrassA", 75, 1.4f, 2.4f, -80f, 210f, -60f, 200f, rng, allowNearTownEdge: true);
            ScatterPhotogrammetryAsset(natureRoot.transform, grass2Asset, "BG3_MeadowGrassB", 65, 1.4f, 2.4f, -80f, 210f, -60f, 200f, rng, allowNearTownEdge: true);

            // Hias pinggir alun-alun & jembatan dengan Ruin Archways & Mossy Waystones Hunyuan3D-2.1 yang sudah jadi!
            PlaceGroundedLandmarkGlb(natureRoot.transform, GlbHeroArchway, "BG3_NorthTrailRuinArch", new Vector3(72f, 0f, 134f), 8.2f, 0f);
            PlaceGroundedLandmarkGlb(natureRoot.transform, GlbHeroArchway, "BG3_WestForestRuinArch", new Vector3(-24f, 0f, 78f), 7.8f, 65f);
            PlaceGroundedLandmarkGlb(natureRoot.transform, GlbHeroWaystone, "BG3_BridgeWaystoneEast", new Vector3(84f, 0f, -4f), 4.2f, -25f);
            PlaceGroundedLandmarkGlb(natureRoot.transform, GlbHeroWaystone, "BG3_CrystalTrailWaystone", new Vector3(-42f, 0f, 152f), 4.6f, 40f);

            // Wave 2 Landmarks (Posisi bersih: nol tumpang tindih dengan tenda/api unggun Era 0 & kapal mengapung rapi di perairan!)
            if (AssetDatabase.LoadAssetAtPath<GameObject>(GlbWave2OakTree) != null)
            {
                PlaceGroundedLandmarkGlb(natureRoot.transform, GlbWave2OakTree, "BG3_AncientOak_NorthMeadow", new Vector3(40f, 0f, 84f), 11.5f, 18f);
                PlaceGroundedLandmarkGlb(natureRoot.transform, GlbWave2OakTree, "BG3_AncientOak_WestHill", new Vector3(-18f, 0f, 96f), 12.8f, 112f);
                PlaceGroundedLandmarkGlb(natureRoot.transform, GlbWave2OakTree, "BG3_AncientOak_EastBank", new Vector3(118f, 0f, 44f), 10.6f, -45f);
            }
            if (!isEra0Campaign && AssetDatabase.LoadAssetAtPath<GameObject>(GlbWave2MerchantShip) != null)
            {
                GameObject shipHolder = new GameObject("BG3_MerchantCog_Harbor");
                shipHolder.transform.SetParent(natureRoot.transform, false);
                shipHolder.transform.position = new Vector3(122f, WorldTerrainSampler.WaterLevelY + 0.15f, -48f);
                shipHolder.transform.rotation = Quaternion.Euler(0f, 38f, 0f);
                shipHolder.isStatic = true;
                AttachNormalizedGlb(shipHolder.transform, GlbWave2MerchantShip, GlbWave2MerchantShip, null, 13.5f, 0f, true, 13.5f, Vector3.zero, countTowardsStats: false);
            }
            if (!isEra0Campaign && AssetDatabase.LoadAssetAtPath<GameObject>(GlbWave2CaravanWagon) != null)
            {
                PlaceGroundedLandmarkGlb(natureRoot.transform, GlbWave2CaravanWagon, "BG3_CaravanWagon_TownRoad", new Vector3(60f, 0f, 24f), 5.4f, -15f);
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(GlbWave2Crystal) != null)
            {
                PlaceGroundedLandmarkGlb(natureRoot.transform, GlbWave2Crystal, "BG3_CavernCrystal_NorthCave", new Vector3(-34f, 0f, 168f), 6.2f, 22f);
            }
        }

        private static void ScatterPhotogrammetryAsset(
            Transform parent, GameObject asset, string prefix, int targetCount,
            float minScale, float maxScale, float minX, float maxX, float minZ, float maxZ,
            System.Random rng, bool allowNearTownEdge)
        {
            if (asset == null) return;
            int placed = 0;
            for (int attempt = 0; attempt < targetCount * 6 && placed < targetCount; attempt++)
            {
                float wx = Mathf.Lerp(minX, maxX, (float)rng.NextDouble());
                float wz = Mathf.Lerp(minZ, maxZ, (float)rng.NextDouble());

                if (!allowNearTownEdge && wx > 8f && wx < 138f && wz > -6f && wz < 126f) continue;
                if (allowNearTownEdge && wx > 32f && wx < 116f && wz > 12f && wz < 108f) continue;
                if (WorldTerrainSampler.IsNearBridgeDeck(wx, wz)) continue;

                float wy = WorldTerrainSampler.SampleHeight(wx, wz);
                if (wy < 0.35f || wy > 36f) continue;

                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
                go.name = $"{prefix}_{placed}";
                go.transform.position = new Vector3(wx, wy - 0.08f, wz);
                go.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                go.transform.localScale = Vector3.one * Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble());
                go.isStatic = true;
                StripColliders(go);
                placed++;
            }
        }

        private static Mesh BuildRealisticConiferMesh(int seed, float height, float baseRadius, int tiers)
        {
            System.Random rng = new System.Random(seed);
            List<Vector3> verts = new List<Vector3>();
            List<Vector3> norms = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> barkTris = new List<int>();
            List<int> twigTris = new List<int>();

            // Batang kerucut halus (8 sisi)
            const int trunkSides = 8;
            const int trunkSegs = 6;
            float rBottom = Mathf.Max(0.28f, baseRadius * 0.11f);
            float rTop = 0.06f;

            for (int s = 0; s <= trunkSegs; s++)
            {
                float t = s / (float)trunkSegs;
                float y = t * height * 0.94f;
                float r = Mathf.Lerp(rBottom, rTop, Mathf.Pow(t, 0.85f));
                for (int i = 0; i <= trunkSides; i++)
                {
                    float a = (i / (float)trunkSides) * Mathf.PI * 2f;
                    Vector3 n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    verts.Add(new Vector3(n.x * r, y, n.z * r));
                    norms.Add(n);
                    uvs.Add(new Vector2(i / (float)trunkSides, t * 4f));
                }
            }
            int ringStride = trunkSides + 1;
            for (int s = 0; s < trunkSegs; s++)
            {
                for (int i = 0; i < trunkSides; i++)
                {
                    int i00 = s * ringStride + i;
                    int i10 = i00 + 1;
                    int i01 = i00 + ringStride;
                    int i11 = i01 + 1;
                    barkTris.Add(i00); barkTris.Add(i01); barkTris.Add(i11);
                    barkTris.Add(i00); barkTris.Add(i11); barkTris.Add(i10);
                }
            }

            // 13-15 tingkat dahan pinus menjuntai rapat (double-sided crossed bough cards memakai 2K FirTwig)
            for (int tier = 0; tier < tiers; tier++)
            {
                float t = tier / (float)(tiers - 1);
                float tierY = Mathf.Lerp(height * 0.18f, height * 0.96f, t);
                float profile = Mathf.Pow(1f - t * 0.88f, 0.78f);
                float boughLen = baseRadius * profile * (0.90f + (float)rng.NextDouble() * 0.25f);
                float boughW = boughLen * 0.78f;
                int boughs = Mathf.RoundToInt(Mathf.Lerp(7f, 4f, t));
                float angleOff = tier * 0.72f + (float)rng.NextDouble() * 0.5f;

                for (int b = 0; b < boughs; b++)
                {
                    float a = angleOff + (b / (float)boughs) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.25f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 right = new Vector3(-dir.z, 0f, dir.x);
                    float droop = Mathf.Lerp(-0.55f, 0.22f, t);
                    Vector3 tip = new Vector3(0f, tierY, 0f) + dir * boughLen + Vector3.up * (boughLen * droop);
                    Vector3 basePt = new Vector3(0f, tierY + 0.18f, 0f) + dir * 0.12f;

                    AddCrossedTwigCard(verts, norms, uvs, twigTris, basePt, tip, right, boughW * 0.5f, 0.34f);
                }
            }

            Mesh m = new Mesh { subMeshCount = 2 };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetUVs(0, uvs);
            m.SetTriangles(barkTris, 0);
            m.SetTriangles(twigTris, 1);
            m.RecalculateBounds();
            return m;
        }

        private static void AddCrossedTwigCard(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            Vector3 rootPt, Vector3 tipPt, Vector3 right, float halfWidth, float lift)
        {
            Vector3 mid = Vector3.Lerp(rootPt, tipPt, 0.5f);
            Vector3 upN = Vector3.up;

            // Kartu 1 (horizontal melengkung sedikit miring)
            int b0 = verts.Count;
            verts.Add(rootPt - right * (halfWidth * 0.38f));
            verts.Add(rootPt + right * (halfWidth * 0.38f));
            verts.Add(tipPt + right * halfWidth);
            verts.Add(tipPt - right * halfWidth);
            for (int k = 0; k < 4; k++) norms.Add(upN);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(1f, 1f));
            uvs.Add(new Vector2(0f, 1f));
            tris.Add(b0); tris.Add(b0 + 2); tris.Add(b0 + 1);
            tris.Add(b0); tris.Add(b0 + 3); tris.Add(b0 + 2);
            tris.Add(b0); tris.Add(b0 + 1); tris.Add(b0 + 2);
            tris.Add(b0); tris.Add(b0 + 2); tris.Add(b0 + 3);

            // Kartu 2 (miring V-shape untuk volume 3D lebat dari sudut kamera BG3!)
            int b1 = verts.Count;
            Vector3 tiltUp = Vector3.up * (halfWidth * lift);
            verts.Add(rootPt - right * (halfWidth * 0.25f) + tiltUp * 0.4f);
            verts.Add(rootPt + right * (halfWidth * 0.25f) - tiltUp * 0.4f);
            verts.Add(mid + right * (halfWidth * 0.82f) + tiltUp);
            verts.Add(tipPt - right * (halfWidth * 0.65f) - tiltUp * 0.6f);
            for (int k = 0; k < 4; k++) norms.Add(upN);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(1f, 1f));
            uvs.Add(new Vector2(0f, 1f));
            tris.Add(b1); tris.Add(b1 + 2); tris.Add(b1 + 1);
            tris.Add(b1); tris.Add(b1 + 3); tris.Add(b1 + 2);
            tris.Add(b1); tris.Add(b1 + 1); tris.Add(b1 + 2);
            tris.Add(b1); tris.Add(b1 + 2); tris.Add(b1 + 3);
        }

        #endregion

        #region V2 100% Hunyuan3D-2.1 PBR Building Prefabs (Assets/Prefabs/V2/)

        private struct V2PrefabSet
        {
            public PlaceableObject cropPlot, cottage, bakery, apothecary, forge, citadel, barracks, portal;
            public PlaceableObject silo, barn, coop, fountain, tavern, townhouse, marketStall, watchtower;
            public PlaceableObject stoneWell, mineShaft, oreSmelter, armorSmithy, grandWindmill, deepQuarry, grandManor;
            public PlaceableObject campfireHub, nomadTent, woodcutterCamp, hunterLodge, stoneDock, guildBank, dwarvenGate;
            public PlaceableObject canalWatermill, apothConservatory, beastSanctuary, relicArchive;
        }

        private static V2PrefabSet BuildAllV2Prefabs(AethervalePrefabArchitect.PaletteMaterials p, Material waterMat)
        {
            V2PrefabSet set = new V2PrefabSet();

            // 1. Ladang Tanaman 3m x 3m (1x1 sel)
            set.cropPlot = BuildV2CropPlotPrefab(V2PrefabDir + "/V2_CropPlot.prefab", p);

            // 2. Bangunan Utama & Produksi — 100% Hunyuan3D-2.1 Full PBR (.glb) sesuai skala BG3 3m/sel!
            set.citadel = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_Citadel.prefab", "bld_citadel", "Royal Citadel", new Vector2Int(4, 4), false,
                GlbCitadel, GlbHeroCottage, 11.4f, 0f, p, addWarmLantern: true, addBanners: true);

            set.grandManor = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_GrandManor.prefab", "bld_grand_manor", "Kastil Bangsawan Raya", new Vector2Int(4, 4), true,
                GlbCitadel, GlbTownhouse, 10.8f, 90f, p, addWarmLantern: true, fallback2: GlbHeroCottage);

            set.tavern = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_GuildTavern.prefab", "bld_tavern", "Aethervale Guildhall & Inn", new Vector2Int(3, 2), true,
                GlbTavern, GlbHeroCottage, 8.6f, 0f, p, addWarmLantern: true, addCourtyardProps: true);

            set.cottage = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_Cottage.prefab", CivilizationManager.CottageObjectId, "Peasant Cottage", new Vector2Int(2, 2), true,
                GlbHeroCottage, GlbHeroCottage, 5.7f, 0f, p, addWarmLantern: false);

            set.townhouse = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_Townhouse.prefab", "bld_townhouse", "Merchant Townhouse", new Vector2Int(2, 2), true,
                GlbTownhouse, GlbHeroCottage, 5.8f, 0f, p, addWarmLantern: false);

            set.bakery = BuildGlbProductionPrefab(
                V2PrefabDir + "/V2_ManaBakery.prefab", "bld_mana_bakery", "Mana Bakery", new Vector2Int(2, 2),
                GlbTownhouse, GlbHeroCottage, 5.8f, 90f, p, new Color(1f, 0.76f, 0.34f), 6.2f, addCourtyardProps: true);

            set.apothecary = BuildGlbProductionPrefab(
                V2PrefabDir + "/V2_ArcaneApothecary.prefab", "bld_arcane_apothecary", "Arcane Apothecary", new Vector2Int(2, 2),
                GlbHeroCottage, GlbHeroCottage, 5.6f, 180f, p, new Color(0.28f, 0.94f, 0.68f), 6.2f, addWaystoneAccent: true);

            set.forge = BuildGlbProductionPrefab(
                V2PrefabDir + "/V2_RunicForge.prefab", "bld_runic_forge", "Runic Forge", new Vector2Int(3, 2),
                GlbForge, GlbHeroCottage, 8.6f, 0f, p, new Color(1f, 0.45f, 0.14f), 6.8f, addWarmLantern: true);

            set.oreSmelter = BuildGlbProductionPrefab(
                V2PrefabDir + "/V2_OreSmelter.prefab", MiningAndSmithingManager.OreSmelterBuildingId, "Tungku Peleburan Bijih", new Vector2Int(3, 2),
                GlbForge, GlbHeroCottage, 8.4f, 180f, p, new Color(1f, 0.52f, 0.16f), 6.8f, addWarmLantern: true);

            set.armorSmithy = BuildGlbProductionPrefab(
                V2PrefabDir + "/V2_ArmorSmithy.prefab", MiningAndSmithingManager.ArmorSmithyBuildingId, "Bengkel Senjata & Armor", new Vector2Int(3, 3),
                GlbForge, GlbBarracks, 8.8f, 90f, p, new Color(1f, 0.62f, 0.25f), 7.2f, addWarmLantern: true, fallback2: GlbHeroCottage);

            set.grandWindmill = BuildV2WindmillPrefab(V2PrefabDir + "/V2_GrandWindmill.prefab", p);

            set.watchtower = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_Watchtower.prefab", "bld_watchtower", "Menara Penjaga Jembatan", new Vector2Int(2, 2), true,
                GlbWatchtower2, GlbHeroWatchtower, 5.5f, 0f, p, addWarmLantern: true, normalizeByHeight: true, targetHeight: 12.2f);

            set.barn = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_GrandBarn.prefab", CivilizationManager.BarnBuildingKey, "Grand Barn", new Vector2Int(3, 2), true,
                GlbGrandBarn, GlbHeroCottage, 8.6f, 0f, p, addCourtyardProps: true);

            set.silo = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_RoyalSilo.prefab", CivilizationManager.SiloBuildingKey, "Royal Silo", new Vector2Int(2, 2), true,
                GlbGrandBarn, GlbWatchtower2, 5.6f, 90f, p, fallback2: GlbHeroWatchtower);

            set.coop = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_GryphonCoop.prefab", "bld_gryphon_coop", "Feather-Gryphon Coop", new Vector2Int(2, 2), true,
                GlbGrandBarn, GlbHeroCottage, 5.5f, 180f, p);

            set.barracks = BuildV2BarracksPrefab(V2PrefabDir + "/V2_Barracks.prefab", p);

            set.marketStall = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_MarketStall.prefab", "bld_market_stall", "Pasar Alun-Alun", new Vector2Int(2, 1), true,
                GlbMarketStall, PropTable, 5.4f, 0f, p, addCourtyardProps: true);

            set.mineShaft = BuildGlbProductionPrefab(
                V2PrefabDir + "/V2_MineShaft.prefab", MiningAndSmithingManager.MineShaftBuildingId, "Pos Terowongan Tambang", new Vector2Int(2, 2),
                GlbMineQuarry, GlbHeroArchway, 5.8f, 0f, p, new Color(0.40f, 0.85f, 1f), 5.8f, addBoulderAccent: true);

            set.deepQuarry = BuildGlbProductionPrefab(
                V2PrefabDir + "/V2_DeepQuarry.prefab", MiningAndSmithingManager.DeepQuarryBuildingId, "Penggali Tambang Dalam", new Vector2Int(4, 3),
                GlbMineQuarry, GlbHeroArchway, 11.2f, 0f, p, new Color(0.45f, 0.90f, 1f), 7.0f, addBoulderAccent: true);

            set.portal = BuildV2AstralPortalPrefab(V2PrefabDir + "/V2_AstralPortal.prefab", p);
            set.fountain = BuildV2TownFountainPrefab(V2PrefabDir + "/V2_TownFountain.prefab", p, waterMat);
            set.stoneWell = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_StoneWell.prefab", "bld_stone_well", "Sumur Batu Desa", Vector2Int.one, true,
                GlbHeroWaystone, GlbHeroWaystone, 2.4f, 0f, p, normalizeByHeight: true, targetHeight: 3.1f);

            // Wave 2 Era 0–3 Settlement & Trade Prefabs (100% Hunyuan3D-2.1 Wave 2 GLB saat ter-import, fallback PBR rapi)
            set.campfireHub = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_CampfireHub.prefab", "bld_campfire_hub", "Api Unggun Perintis", Vector2Int.one, true,
                GlbWave2Campfire, GlbHeroWaystone, 2.8f, 0f, p, addWarmLantern: true);

            set.nomadTent = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_NomadTent.prefab", "bld_nomad_tent", "Tenda Perintis Nomad", new Vector2Int(2, 2), true,
                GlbWave2NomadTent, GlbMarketStall, 5.4f, 0f, p);

            set.woodcutterCamp = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_WoodcutterCamp.prefab", "bld_woodcutter_camp", "Kemah Penebang Kayu", new Vector2Int(2, 2), true,
                GlbWave2Woodcutter, GlbHeroCottage, 5.5f, 0f, p, addCourtyardProps: true);

            set.hunterLodge = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_HunterLodge.prefab", "bld_hunter_lodge", "Pondok Pemburu Rimba", new Vector2Int(2, 2), true,
                GlbWave2HunterLodge, GlbHeroCottage, 5.6f, 90f, p);

            set.stoneDock = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_StoneDock.prefab", "bld_stone_dock", "Dermaga Pelabuhan Batu", new Vector2Int(3, 2), true,
                GlbWave2StoneDock, GlbGrandBarn, 8.6f, 0f, p, addCourtyardProps: true);

            set.guildBank = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_GuildBank.prefab", "bld_guild_bank", "Balai Bank & Serikat Dagang", new Vector2Int(3, 3), true,
                GlbWave2GuildBank, GlbTownhouse, 8.8f, 0f, p, addWarmLantern: true, fallback2: GlbCitadel);

            set.dwarvenGate = BuildGlbBuildingPrefab(
                V2PrefabDir + "/V2_DwarvenGate.prefab", "bld_dwarven_gate", "Gerbang Lift Bawah Tanah", new Vector2Int(3, 3), true,
                GlbWave2DwarvenGate, GlbHeroArchway, 8.6f, 0f, p, addWarmLantern: true);

            // 4 Bangunan Produksi Spesialis Tambahan (Auto-pakai GLB Hunyuan3D-2.1 kustom begitu dikonversi, sementara pakai PBR BG3)
            set.canalWatermill = BuildGlbProductionPrefab(
                V2PrefabDir + "/V2_CanalWatermillBakery.prefab", "bld_canal_watermill_bakery", "Canal Watermill & Bakery", new Vector2Int(3, 2),
                GlbCanalWatermill, GlbWindmill, 8.4f, 0f, p, new Color(1f, 0.78f, 0.36f), 6.8f, addCourtyardProps: true, fallback2: GlbTownhouse);

            set.apothConservatory = BuildGlbProductionPrefab(
                V2PrefabDir + "/V2_ApothecaryConservatory.prefab", "bld_apothecary_conservatory", "Apothecary Conservatory", new Vector2Int(2, 2),
                GlbApothConservatory, GlbHeroCottage, 5.8f, 90f, p, new Color(0.28f, 0.94f, 0.72f), 6.4f, addWaystoneAccent: true, fallback2: GlbTownhouse);

            set.beastSanctuary = BuildGlbProductionPrefab(
                V2PrefabDir + "/V2_AetherBeastSanctuary.prefab", "bld_aether_beast_sanctuary", "Aether Beast Sanctuary", new Vector2Int(3, 3),
                GlbBeastSanctuary, GlbGrandBarn, 8.6f, 0f, p, new Color(0.45f, 0.85f, 1.0f), 7.0f, addCourtyardProps: true, fallback2: GlbHeroArchway);

            set.relicArchive = BuildGlbProductionPrefab(
                V2PrefabDir + "/V2_ScholarsRelicArchive.prefab", "bld_scholars_relic_archive", "Scholar's Relic Archive", new Vector2Int(2, 2),
                GlbRelicArchive, GlbWatchtower2, 5.8f, 0f, p, new Color(0.62f, 0.56f, 1.0f), 7.6f, addWarmLantern: true, fallback2: GlbCitadel);

            return set;
        }

        private static Material CreateOrUpdatePlowedSoilMaterial(string matName, float wetness)
        {
            string path = V2MatDir + "/" + matName + ".mat";
            Shader sh = Shader.Find("Aethervale/PlowedSoilPBR") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (sh != null)
            {
                mat.shader = sh;
            }

            Texture2D alb = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BG3_VerticalSlice/Textures/Terrain/T1_MudLeavesRoad_AlbedoHeight.png");
            Texture2D norm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BG3_VerticalSlice/Textures/Terrain/T1_MudLeavesRoad_Normal.png");
            Texture2D arm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BG3_VerticalSlice/Textures/Terrain/T1_MudLeavesRoad_ARM.png");
            if (alb != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
            if (norm != null && mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", norm);
            if (arm != null && mat.HasProperty("_ARMMap")) mat.SetTexture("_ARMMap", arm);
            if (mat.HasProperty("_Wetness")) mat.SetFloat("_Wetness", wetness);
            if (mat.HasProperty("_FurrowCount")) mat.SetFloat("_FurrowCount", 6.5f);
            if (mat.HasProperty("_EdgeFeather")) mat.SetFloat("_EdgeFeather", 0.16f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreatePhotogrammetryCropMaterial(string matName, GameObject sourceGltf, Color rootTint, Color tipTint, float windAmp)
        {
            string path = V2MatDir + "/" + matName + ".mat";
            Shader sh = Shader.Find("Aethervale/CropWindFoliage") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (sh != null)
            {
                mat.shader = sh;
            }

            if (sourceGltf != null)
            {
                MeshRenderer srcMr = sourceGltf.GetComponentInChildren<MeshRenderer>(true);
                if (srcMr != null && srcMr.sharedMaterial != null)
                {
                    Material sm = srcMr.sharedMaterial;
                    Texture baseTex = null;
                    if (sm.HasProperty("baseColorTexture")) baseTex = sm.GetTexture("baseColorTexture");
                    if (baseTex == null && sm.HasProperty("_BaseMap")) baseTex = sm.GetTexture("_BaseMap");
                    if (baseTex == null && sm.HasProperty("_MainTex")) baseTex = sm.GetTexture("_MainTex");
                    if (baseTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseTex);

                    Texture normTex = null;
                    if (sm.HasProperty("normalTexture")) normTex = sm.GetTexture("normalTexture");
                    if (normTex == null && sm.HasProperty("_BumpMap")) normTex = sm.GetTexture("_BumpMap");
                    if (normTex != null && mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", normTex);
                }
            }

            if (mat.HasProperty("_TintRoot")) mat.SetColor("_TintRoot", rootTint);
            if (mat.HasProperty("_TintTip")) mat.SetColor("_TintTip", tipTint);
            if (mat.HasProperty("_WindAmp")) mat.SetFloat("_WindAmp", windAmp);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.26f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static PlaceableObject BuildV2CropPlotPrefab(string path, AethervalePrefabArchitect.PaletteMaterials p)
        {
            GameObject root = new GameObject("V2_CropPlot");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            CropPlot plot = root.AddComponent<CropPlot>();
            TerrainConformingFarm slopeFarm = root.AddComponent<TerrainConformingFarm>();

            float s = CellSizeV2; // 3.0m
            BoxCollider bc = root.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.55f, 0f);
            bc.size = new Vector3(s * 0.96f, 1.15f, s * 0.96f);

            GameObject soilPivot = new GameObject("SoilBedPivot");
            soilPivot.transform.SetParent(root.transform, false);

            // Tanah bajakan 2K PBR dengan tepi lunak menyatu rumput Eropa (NOL kotak cokelat kaku!)
            Material soilWetMat = CreateOrUpdatePlowedSoilMaterial("V2_PlowedSoil_Wet", wetness: 0.85f);
            GameObject soilQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            soilQuad.name = "FeatheredPlowedSoil";
            soilQuad.transform.SetParent(soilPivot.transform, false);
            soilQuad.transform.localPosition = new Vector3(0f, 0.045f, 0f);
            soilQuad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            soilQuad.transform.localScale = new Vector3(s * 1.14f, s * 1.14f, 1f);
            Object.DestroyImmediate(soilQuad.GetComponent<Collider>());
            MeshRenderer soilRenderer = soilQuad.GetComponent<MeshRenderer>();
            soilRenderer.sharedMaterial = soilWetMat;
            soilRenderer.shadowCastingMode = ShadowCastingMode.Off;

            GameObject photoGrassA = AssetDatabase.LoadAssetAtPath<GameObject>(PropGrass1);
            GameObject photoGrassB = AssetDatabase.LoadAssetAtPath<GameObject>(PropGrass2);
            Material cropSproutMat = CreatePhotogrammetryCropMaterial("V2_CropSprout_Photo", photoGrassA, new Color(0.18f, 0.42f, 0.14f, 1f), new Color(0.42f, 0.72f, 0.24f, 1f), 0.10f);
            Material cropWheatMat = CreatePhotogrammetryCropMaterial("V2_CropWheatGold_Photo", photoGrassB != null ? photoGrassB : photoGrassA, new Color(0.48f, 0.50f, 0.18f, 1f), new Color(0.95f, 0.78f, 0.28f, 1f), 0.17f);

            GameObject emptyVis = new GameObject("EmptyVisual");
            emptyVis.transform.SetParent(root.transform, false);

            // GrowingVisual: Rumpun photogrammetry Poly Haven hijau segar bergoyang angin (NOL segitiga kaku!)
            GameObject growingVis = new GameObject("GrowingVisual");
            growingVis.transform.SetParent(root.transform, false);
            growingVis.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            System.Random rng = new System.Random(104729);
            for (int i = 0; i < 12; i++)
            {
                float rx = ((i % 4) - 1.5f) * 0.68f + (float)(rng.NextDouble() * 0.28 - 0.14);
                float rz = ((i / 4) - 1.0f) * 0.85f + (float)(rng.NextDouble() * 0.28 - 0.14);
                float sc = 1.15f + (float)rng.NextDouble() * 0.45f;
                SpawnPhotogrammetryCropClump(growingVis.transform, photoGrassA, cropSproutMat, new Vector3(rx, 0f, rz), new Vector3(sc, sc * 0.85f, sc), (float)(rng.NextDouble() * 360.0));
            }

            // ReadyVisual: Hamparan gandum emas photogrammetry padat bergelombang tertiup angin (Manor Lords / BG3 style!)
            GameObject readyVis = new GameObject("ReadyVisual");
            readyVis.transform.SetParent(root.transform, false);
            readyVis.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            for (int i = 0; i < 18; i++)
            {
                float rx = ((i % 4) - 1.5f) * 0.66f + (float)(rng.NextDouble() * 0.34 - 0.17);
                float rz = ((i / 4) - 2.0f) * 0.58f + (float)(rng.NextDouble() * 0.34 - 0.17);
                float sc = 1.55f + (float)rng.NextDouble() * 0.55f;
                GameObject src = (i % 2 == 0 || photoGrassB == null) ? photoGrassA : photoGrassB;
                SpawnPhotogrammetryCropClump(readyVis.transform, src, cropWheatMat, new Vector3(rx, 0f, rz), new Vector3(sc, sc * 1.45f, sc), (float)(rng.NextDouble() * 360.0));
            }

            slopeFarm.ConfigureReferences(soilPivot.transform, growingVis.transform, readyVis.transform, p.cobbleStone);
            ConfigureV2Placeable(placeable, "crop_plot", "Petak Ladang", Vector2Int.one, false, p);

            SerializedObject soPlot = new SerializedObject(plot);
            soPlot.FindProperty("emptyVisual").objectReferenceValue = emptyVis;
            soPlot.FindProperty("growingVisual").objectReferenceValue = growingVis;
            soPlot.FindProperty("readyVisual").objectReferenceValue = readyVis;
            soPlot.FindProperty("fallbackRenderer").objectReferenceValue = soilRenderer;
            soPlot.FindProperty("emptyColor").colorValue = new Color(0.45f, 0.30f, 0.18f, 1f);
            soPlot.FindProperty("growingColor").colorValue = new Color(0.38f, 0.32f, 0.18f, 1f);
            soPlot.FindProperty("readyColor").colorValue = new Color(0.52f, 0.38f, 0.18f, 1f);
            soPlot.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefabAsset(root, path);
        }

        private static PlaceableObject BuildGlbBuildingPrefab(
            string path, string id, string displayName, Vector2Int gridSize, bool canRotate,
            string primaryGlb, string fallbackGlb, float targetFootprintMeters, float yawDeg,
            AethervalePrefabArchitect.PaletteMaterials p,
            bool addWarmLantern = false, bool addCourtyardProps = false, bool addBanners = false,
            bool normalizeByHeight = false, float targetHeight = 8f, string fallback2 = null)
        {
            GameObject root = new GameObject(Path.GetFileNameWithoutExtension(path));
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();

            float worldW = gridSize.x * CellSizeV2;
            float worldD = gridSize.y * CellSizeV2;
            AddPrefabCollider(root, worldW, Mathf.Max(5.2f, targetHeight * 0.72f), worldD);

            AttachNormalizedGlb(root.transform, primaryGlb, fallbackGlb, fallback2, targetFootprintMeters, yawDeg, normalizeByHeight, targetHeight);

            if (addWarmLantern) AddAtmosphericLantern(root.transform, new Vector3(0f, 3.2f, -worldD * 0.42f), new Color(1f, 0.70f, 0.32f), 5.5f, 14f, p);
            if (addCourtyardProps) AddPhotogrammetryCourtyardCluster(root.transform, worldW, worldD);
            if (addBanners)
            {
                CreateBox(root.transform, "RoyalBannerL", new Vector3(-2.6f, 4.4f, -worldD * 0.44f), new Vector3(0.75f, 2.6f, 0.08f), p.bannerRoyalBlue);
                CreateBox(root.transform, "RoyalBannerR", new Vector3(2.6f, 4.4f, -worldD * 0.44f), new Vector3(0.75f, 2.6f, 0.08f), p.bannerRoyalBlue);
            }

            ConfigureV2Placeable(placeable, id, displayName, gridSize, canRotate, p);
            return SavePrefabAsset(root, path);
        }

        private static PlaceableObject BuildGlbProductionPrefab(
            string path, string id, string displayName, Vector2Int gridSize,
            string primaryGlb, string fallbackGlb, float targetFootprintMeters, float yawDeg,
            AethervalePrefabArchitect.PaletteMaterials p, Color lanternColor, float bubbleHeight,
            bool addWarmLantern = false, bool addCourtyardProps = false, bool addWaystoneAccent = false,
            bool addBoulderAccent = false, string fallback2 = null)
        {
            GameObject root = new GameObject(Path.GetFileNameWithoutExtension(path));
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            ProductionBuilding prod = root.AddComponent<ProductionBuilding>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();

            float worldW = gridSize.x * CellSizeV2;
            float worldD = gridSize.y * CellSizeV2;
            AddPrefabCollider(root, worldW, 6.2f, worldD);

            AttachNormalizedGlb(root.transform, primaryGlb, fallbackGlb, fallback2, targetFootprintMeters, yawDeg, false, 6f);

            // Lentera indikator khusus sebagai statusTintRenderer (agar mesh PBR bangunan tidak berubah warna oranye!)
            MeshRenderer statusLantern = CreateStatusLanternOrb(root.transform, new Vector3(worldW * 0.34f, 2.4f, -worldD * 0.40f), p.windowWarmGlow);
            if (addWarmLantern) AddAtmosphericLantern(root.transform, new Vector3(0f, 2.8f, -worldD * 0.36f), lanternColor, 4.8f, 12f, p);
            if (addCourtyardProps) AddPhotogrammetryCourtyardCluster(root.transform, worldW, worldD);

            if (addWaystoneAccent)
            {
                AttachNormalizedGlb(root.transform, GlbHeroWaystone, GlbHeroWaystone, null, 1.3f, 25f, true, 2.3f, new Vector3(-worldW * 0.36f, 0f, -worldD * 0.32f), countTowardsStats: false);
            }
            if (addBoulderAccent)
            {
                GameObject boulder = AssetDatabase.LoadAssetAtPath<GameObject>(PropBoulder);
                if (boulder != null)
                {
                    GameObject b = (GameObject)PrefabUtility.InstantiatePrefab(boulder, root.transform);
                    b.transform.localPosition = new Vector3(worldW * 0.32f, -0.1f, -worldD * 0.28f);
                    b.transform.localScale = Vector3.one * 2.4f;
                    StripColliders(b);
                }
            }

            // ChimneyTip marker untuk asap cerobong saat memproduksi
            GameObject chimney = new GameObject("ChimneyTip");
            chimney.transform.SetParent(root.transform, false);
            chimney.transform.localPosition = new Vector3(worldW * 0.18f, bubbleHeight - 0.6f, worldD * 0.12f);

            ConfigureV2Placeable(placeable, id, displayName, gridSize, true, p);

            SerializedObject soProd = new SerializedObject(prod);
            soProd.FindProperty("buildingId").stringValue = id;
            soProd.FindProperty("statusTintRenderer").objectReferenceValue = statusLantern;
            soProd.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject soEnh = new SerializedObject(enhancer);
            soEnh.FindProperty("statusBubbleHeight").floatValue = bubbleHeight;
            soEnh.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefabAsset(root, path);
        }

        private static void SpawnPhotogrammetryCropClump(Transform parent, GameObject gltfPrefab, Material overrideMat, Vector3 localPos, Vector3 scale, float yawDeg)
        {
            if (gltfPrefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(gltfPrefab, parent);
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            inst.transform.localScale = scale;
            MeshRenderer[] mrs = inst.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++)
            {
                if (mrs[i] == null) continue;
                if (overrideMat != null) mrs[i].sharedMaterial = overrideMat;
                mrs[i].shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static PlaceableObject BuildV2WindmillPrefab(string path, AethervalePrefabArchitect.PaletteMaterials p)
        {
            GameObject root = new GameObject("V2_GrandWindmill");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddPrefabCollider(root, 8.6f, 13.5f, 8.6f);

            AttachNormalizedGlb(root.transform, GlbWindmill, GlbWatchtower2, GlbHeroWatchtower, 6.2f, 0f, true, 13.2f);

            // Baling-baling kayu ek gelap + kain layar animasi berputar otomatis (WindmillRotorSpinner!)
            GameObject rotorHub = new GameObject("WindmillRotor");
            rotorHub.transform.SetParent(root.transform, false);
            rotorHub.transform.localPosition = new Vector3(0f, 9.2f, -2.55f);
            rotorHub.AddComponent<WindmillRotorSpinner>();

            CreatePrim(rotorHub.transform, PrimitiveType.Cylinder, "OakHub", Vector3.zero, new Vector3(0.85f, 0.45f, 0.85f), p.darkTimber)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            for (int i = 0; i < 4; i++)
            {
                GameObject blade = new GameObject($"WindmillSail_{i}");
                blade.transform.SetParent(rotorHub.transform, false);
                blade.transform.localRotation = Quaternion.Euler(0f, 0f, i * 90f);

                CreateBox(blade.transform, "Spar", new Vector3(0f, 2.75f, 0f), new Vector3(0.24f, 5.5f, 0.22f), p.darkTimber);
                CreateBox(blade.transform, "SailCanvas", new Vector3(0.68f, 3.15f, -0.05f), new Vector3(1.15f, 4.15f, 0.06f), p.sailCanvas);
                for (int rung = 0; rung < 5; rung++)
                {
                    CreateBox(blade.transform, $"Lattice_{rung}", new Vector3(0.62f, 1.45f + rung * 0.85f, 0.02f), new Vector3(1.22f, 0.09f, 0.09f), p.darkTimber);
                }
            }

            ConfigureV2Placeable(placeable, "bld_grand_windmill", "Kincir Angin Raya", new Vector2Int(3, 3), true, p);
            SerializedObject soEnh = new SerializedObject(enhancer);
            soEnh.FindProperty("statusBubbleHeight").floatValue = 13.8f;
            soEnh.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefabAsset(root, path);
        }

        private static PlaceableObject BuildV2BarracksPrefab(string path, AethervalePrefabArchitect.PaletteMaterials p)
        {
            GameObject root = new GameObject("V2_Barracks");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            BarracksBuilding barracks = root.AddComponent<BarracksBuilding>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddPrefabCollider(root, 8.8f, 7.6f, 8.8f);

            AttachNormalizedGlb(root.transform, GlbBarracks, GlbHeroCottage, null, 8.6f, 0f, false, 7.6f);
            MeshRenderer statusLantern = CreateStatusLanternOrb(root.transform, new Vector3(3.1f, 2.5f, -3.5f), p.bannerCrimson);
            AddAtmosphericLantern(root.transform, new Vector3(0f, 3.0f, -3.6f), new Color(1f, 0.56f, 0.22f), 5.0f, 13f, p);
            AddPhotogrammetryCourtyardCluster(root.transform, 9f, 9f);

            ConfigureV2Placeable(placeable, CivilizationManager.BarracksBuildingKey, "Warriors' Barracks", new Vector2Int(3, 3), true, p);
            SerializedObject soB = new SerializedObject(barracks);
            soB.FindProperty("statusTintRenderer").objectReferenceValue = statusLantern;
            soB.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject soEnh = new SerializedObject(enhancer);
            soEnh.FindProperty("statusBubbleHeight").floatValue = 8.4f;
            soEnh.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefabAsset(root, path);
        }

        private static PlaceableObject BuildV2AstralPortalPrefab(string path, AethervalePrefabArchitect.PaletteMaterials p)
        {
            GameObject root = new GameObject("V2_AstralPortal");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            TradingCaravan portal = root.AddComponent<TradingCaravan>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddPrefabCollider(root, 8.8f, 8.6f, 8.8f);

            // 100% Hunyuan3D-2.1 Gothic Ruined Archway + Runic Waystones yang sudah terverifikasi!
            AttachNormalizedGlb(root.transform, GlbHeroArchway, GlbHeroArchway, null, 8.2f, 0f, false, 8.4f, new Vector3(0f, 0f, 0.6f));
            AttachNormalizedGlb(root.transform, GlbHeroWaystone, GlbHeroWaystone, null, 2.2f, 28f, true, 4.4f, new Vector3(-3.3f, 0f, -2.0f), countTowardsStats: false);
            AttachNormalizedGlb(root.transform, GlbHeroWaystone, GlbHeroWaystone, null, 2.0f, -32f, true, 3.8f, new Vector3(3.3f, 0f, -2.0f), countTowardsStats: false);

            // Kristal Portal Berpendar Cyan + Cahaya Arcane Lembut
            GameObject crystal = CreatePrim(root.transform, PrimitiveType.Sphere, "PortalCoreCrystal", new Vector3(0f, 3.4f, 0.6f), new Vector3(1.1f, 2.2f, 0.35f), p.aetherCyanGlow);
            AddAtmosphericLantern(root.transform, new Vector3(0f, 3.5f, -0.3f), new Color(0.32f, 0.85f, 1.0f), 6.5f, 16f, p);

            ConfigureV2Placeable(placeable, CivilizationManager.PortalBuildingKey, "Astral Portal Dock", new Vector2Int(3, 3), true, p);
            SerializedObject soEnh = new SerializedObject(enhancer);
            soEnh.FindProperty("portalCoreCrystal").objectReferenceValue = crystal.transform;
            soEnh.FindProperty("statusBubbleHeight").floatValue = 9.0f;
            soEnh.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefabAsset(root, path);
        }

        private static PlaceableObject BuildV2TownFountainPrefab(string path, AethervalePrefabArchitect.PaletteMaterials p, Material waterMat)
        {
            GameObject root = new GameObject("V2_TownFountain");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            AddPrefabCollider(root, 5.6f, 4.4f, 5.6f);

            // Kolam Batu Pahat + Air Refraktif + Monolit Rune Hunyuan3D-2.1 di tengah alun-alun
            CreatePrim(root.transform, PrimitiveType.Cylinder, "BasinOuter", new Vector3(0f, 0.42f, 0f), new Vector3(5.2f, 0.42f, 5.2f), p.cobbleStone);
            CreatePrim(root.transform, PrimitiveType.Cylinder, "BasinWater", new Vector3(0f, 0.78f, 0f), new Vector3(4.3f, 0.08f, 4.3f), waterMat);
            AttachNormalizedGlb(root.transform, GlbHeroWaystone, GlbHeroWaystone, null, 2.2f, 0f, true, 4.3f, new Vector3(0f, 0.55f, 0f));
            AddAtmosphericLantern(root.transform, new Vector3(0f, 2.6f, 0f), new Color(0.45f, 0.88f, 1.0f), 4.0f, 11f, p);

            ConfigureV2Placeable(placeable, "bld_fountain", "Alun-Alun Air Mancur", new Vector2Int(2, 2), false, p);
            return SavePrefabAsset(root, path);
        }

        private static GameObject AttachNormalizedGlb(
            Transform parent, string primaryPath, string fallbackPath, string fallback2Path,
            float targetSpanXZ, float yawDeg, bool normalizeByHeight, float targetHeight,
            Vector3 localOffset = default, bool countTowardsStats = true)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(primaryPath);
            bool usedPrimary = asset != null;

            if (asset == null && !string.IsNullOrEmpty(fallbackPath))
                asset = AssetDatabase.LoadAssetAtPath<GameObject>(fallbackPath);
            if (asset == null && !string.IsNullOrEmpty(fallback2Path))
                asset = AssetDatabase.LoadAssetAtPath<GameObject>(fallback2Path);
            if (asset == null)
                return null;

            if (countTowardsStats)
            {
                if (usedPrimary) _v2NativeGlbLoadedCount++;
                else _v2FallbackGlbCount++;
            }

            GameObject holder = new GameObject("BG3_PBR_ModelPivot");
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localOffset;
            holder.transform.localRotation = Quaternion.identity;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, holder.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            StripColliders(inst);

            Renderer[] renderers = inst.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

                float scaleFactor = 1f;
                if (normalizeByHeight && b.size.y > 0.01f)
                {
                    scaleFactor = targetHeight / b.size.y;
                }
                else
                {
                    float maxXZ = Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
                    scaleFactor = targetSpanXZ / maxXZ;
                }
                inst.transform.localScale = Vector3.one * scaleFactor;

                // Hitung ulang bounds pasca-skala pada rotasi 0 agar presisi, lalu putar yawDeg setelahnya!
                b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                Vector3 centerDelta = holder.transform.InverseTransformPoint(b.center);
                float minYLocal = holder.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z)).y;
                inst.transform.localPosition = new Vector3(-centerDelta.x, -minYLocal - 0.08f, -centerDelta.z);
            }

            holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            return holder;
        }

        private static void PlaceGroundedLandmarkGlb(Transform parent, string glbPath, string name, Vector3 xzPos, float targetHeight, float yawDeg)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (asset == null) return;

            float wy = WorldTerrainSampler.SampleHeight(xzPos.x, xzPos.z);
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.position = new Vector3(xzPos.x, wy, xzPos.z);
            holder.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            holder.isStatic = true;

            AttachNormalizedGlb(holder.transform, glbPath, glbPath, null, targetHeight, 0f, true, targetHeight, Vector3.zero, countTowardsStats: false);
        }

        #endregion

        #region V2 Settlement Layout, Inspector Config & Lighting

        private static void PlaceEra0NomadCamp(Transform placedParent, V2PrefabSet prefabs)
        {
            PlaceV2Starter(prefabs.campfireHub, placedParent, "V2_Era0_CampfireHub", 22, 20, 0);
            PlaceV2Starter(prefabs.nomadTent, placedParent, "V2_Era0_NomadTent_A", 19, 22, 0);
            PlaceV2Starter(prefabs.nomadTent, placedParent, "V2_Era0_NomadTent_B", 24, 22, 90);
            PlaceV2Starter(prefabs.woodcutterCamp, placedParent, "V2_Era0_WoodcutterCamp", 18, 17, 0);
            PlaceV2Starter(prefabs.cropPlot, placedParent, "V2_Era0_StarterPlot_1", 21, 16, 0);
            PlaceV2Starter(prefabs.cropPlot, placedParent, "V2_Era0_StarterPlot_2", 23, 16, 0);
            PlaceV2Starter(prefabs.portal, placedParent, "V2_Era0_AstralPortal", 28, 20, 0);
        }

        private static void PlaceStarterV2Settlement(Transform placedParent, V2PrefabSet prefabs)
        {
            // 1. 10 Petak Ladang 3m x 3m (termasuk 4 Sawah Terasering Lereng Barat)
            int[,] farmCoords =
            {
                { 13, 13 }, { 14, 13 }, { 15, 13 },
                { 13, 15 }, { 14, 15 }, { 15, 15 },
                { -9, 13 }, { -8, 13 }, { -9, 14 }, { -8, 14 }
            };
            for (int i = 0; i < farmCoords.GetLength(0); i++)
            {
                PlaceV2Starter(prefabs.cropPlot, placedParent, $"V2_CropPlot_{farmCoords[i, 0]}_{farmCoords[i, 1]}", farmCoords[i, 0], farmCoords[i, 1], 0);
            }

            // A. Distrik Bukit Kastil & Bangsawan (Timur Laut)
            PlaceV2Starter(prefabs.citadel, placedParent, "V2_RoyalCitadel", 31, 33, 0);
            PlaceV2Starter(prefabs.watchtower, placedParent, "V2_CitadelTowerW", 28, 33, 0);
            PlaceV2Starter(prefabs.watchtower, placedParent, "V2_CitadelTowerE", 36, 33, 0);
            PlaceV2Starter(prefabs.townhouse, placedParent, "V2_NobleHouse", 35, 29, 3);
            PlaceV2Starter(prefabs.grandManor, placedParent, "V2_GrandManor", 40, 38, 0);

            // B. Alun-Alun Utama (24, 24), Air Mancur, Pasar, Guild Tavern & Pertokoan
            PlaceV2Starter(prefabs.fountain, placedParent, "V2_TownFountain", 23, 23, 0);
            PlaceV2Starter(prefabs.marketStall, placedParent, "V2_MarketNorth", 21, 26, 0);
            PlaceV2Starter(prefabs.marketStall, placedParent, "V2_MarketSouth", 25, 21, 0);
            PlaceV2Starter(prefabs.tavern, placedParent, "V2_GuildTavern", 27, 25, 0);
            PlaceV2Starter(prefabs.bakery, placedParent, "V2_ManaBakery", 27, 22, 0);
            PlaceV2Starter(prefabs.apothecary, placedParent, "V2_ArcaneApothecary", 19, 24, 0);
            PlaceV2Starter(prefabs.townhouse, placedParent, "V2_Townhouse_W", 19, 21, 1);
            PlaceV2Starter(prefabs.townhouse, placedParent, "V2_Townhouse_N", 23, 28, 2);
            PlaceV2Starter(prefabs.townhouse, placedParent, "V2_Townhouse_E", 30, 22, 3);
            PlaceV2Starter(prefabs.stoneWell, placedParent, "V2_StoneWell", 21, 22, 0);

            // C. Distrik Pandai Besi & Pemukiman Barat Laut
            PlaceV2Starter(prefabs.forge, placedParent, "V2_RunicForge", 15, 28, 0);
            PlaceV2Starter(prefabs.cottage, placedParent, "V2_PeasantCottage", 12, 28, 0);
            PlaceV2Starter(prefabs.townhouse, placedParent, "V2_Townhouse_NW", 12, 31, 1);
            PlaceV2Starter(prefabs.armorSmithy, placedParent, "V2_ArmorSmithy", 15, 32, 0);
            PlaceV2Starter(prefabs.oreSmelter, placedParent, "V2_OreSmelter", 9, 32, 0);

            // D. Distrik Pertanian, Grand Barn, Royal Silo, Windmill & Gryphon Coop
            PlaceV2Starter(prefabs.barn, placedParent, "V2_GrandBarn", 5, 11, 0);
            PlaceV2Starter(prefabs.silo, placedParent, "V2_RoyalSilo", 9, 11, 0);
            PlaceV2Starter(prefabs.coop, placedParent, "V2_GryphonCoop_W", 6, 8, 0);
            PlaceV2Starter(prefabs.coop, placedParent, "V2_GryphonCoop_E", 9, 8, 2);
            PlaceV2Starter(prefabs.grandWindmill, placedParent, "V2_GrandWindmill", 17, 10, 0);

            // E. Gerbang Jembatan Batu Selatan, Barak & Astral Portal Dock
            PlaceV2Starter(prefabs.barracks, placedParent, "V2_WarriorsBarracks", 18, 5, 0);
            PlaceV2Starter(prefabs.watchtower, placedParent, "V2_BridgeGateWest", 21, 2, 0);
            PlaceV2Starter(prefabs.watchtower, placedParent, "V2_BridgeGateEast", 25, 2, 0);
            PlaceV2Starter(prefabs.portal, placedParent, "V2_AstralPortal", 33, 5, 0);
            PlaceV2Starter(prefabs.tavern, placedParent, "V2_HarborInn", 37, 5, 0);

            // F. Pos Tambang Gua Kristal & Penginapan Lereng Bukit
            PlaceV2Starter(prefabs.townhouse, placedParent, "V2_HillsideManor", -14, 20, 1);
            PlaceV2Starter(prefabs.cottage, placedParent, "V2_SlopeCottage", 50, 28, 0);
            PlaceV2Starter(prefabs.watchtower, placedParent, "V2_PlateauOverlook", 48, 46, 0);
            PlaceV2Starter(prefabs.mineShaft, placedParent, "V2_MineShaft_Cave", -31, 68, 0);
            PlaceV2Starter(prefabs.deepQuarry, placedParent, "V2_DeepQuarry_Foothill", -25, 64, 0);
        }

        private static GameObject PlaceV2Starter(PlaceableObject prefab, Transform parent, string name, int gridX, int gridY, int rotQuarterTurns)
        {
            if (prefab == null) return null;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, parent);
            inst.name = name;

            PlaceableObject po = inst.GetComponent<PlaceableObject>();
            Vector2Int baseSz = po != null ? po.BaseSize : Vector2Int.one;
            Vector2Int effSz = (rotQuarterTurns % 2 == 1) ? new Vector2Int(baseSz.y, baseSz.x) : baseSz;

            float worldW = effSz.x * CellSizeV2;
            float worldD = effSz.y * CellSizeV2;
            float cx = (gridX + effSz.x * 0.5f) * CellSizeV2;
            float cz = (gridY + effSz.y * 0.5f) * CellSizeV2;

            float hx = Mathf.Max(0.8f, worldW * 0.45f);
            float hz = Mathf.Max(0.8f, worldD * 0.45f);
            float hMid = WorldTerrainSampler.SampleHeight(cx, cz);
            float maxCorner = Mathf.Max(hMid, Mathf.Max(
                Mathf.Max(WorldTerrainSampler.SampleHeight(cx - hx, cz - hz), WorldTerrainSampler.SampleHeight(cx + hx, cz - hz)),
                Mathf.Max(WorldTerrainSampler.SampleHeight(cx - hx, cz + hz), WorldTerrainSampler.SampleHeight(cx + hx, cz + hz))));

            bool isPlot = effSz.x == 1 && effSz.y == 1 && po != null && po.ObjectId == "crop_plot";
            Vector3 finalPos = new Vector3(cx, isPlot ? hMid : maxCorner, cz);
            inst.transform.position = finalPos;
            inst.transform.rotation = Quaternion.Euler(0f, rotQuarterTurns * 90f, 0f);

            ISlopeAdaptivePlacement adaptive = inst.GetComponent<ISlopeAdaptivePlacement>();
            if (adaptive != null)
            {
                adaptive.AdaptToTerrain(finalPos, new Vector2(worldW, worldD), rotQuarterTurns, false);
            }

            return inst;
        }

        private static void TuneLightingForV2LargeScale()
        {
            UniversalRenderPipelineAsset urpAsset = UniversalRenderPipeline.asset;
            if (urpAsset != null)
            {
                urpAsset.shadowDistance = Mathf.Max(urpAsset.shadowDistance, 260f);
                EditorUtility.SetDirty(urpAsset);
            }
        }

        private static void ConfigureV2CameraInspector(IsometricCameraController camController, Camera mainCam, GridManager gridManager)
        {
            SerializedObject so = new SerializedObject(camController);
            so.FindProperty("targetCamera").objectReferenceValue = mainCam;
            so.FindProperty("gridManager").objectReferenceValue = gridManager;
            so.FindProperty("autoSyncBoundsFromGrid").boolValue = true;
            so.FindProperty("defaultIsometricEuler").vector3Value = new Vector3(38f, 45f, 0f);
            so.FindProperty("defaultCameraDistance").floatValue = 52f;
            so.FindProperty("boundsPadding").floatValue = 24f;
            so.FindProperty("minZoom").floatValue = 14f;
            so.FindProperty("maxZoom").floatValue = 185f;
            so.FindProperty("mouseScrollZoomSpeed").floatValue = 6.5f;
            so.FindProperty("keyboardPanSpeed").floatValue = 52f;
            so.FindProperty("minMapBounds").vector2Value = new Vector2(-660f, -660f);
            so.FindProperty("maxMapBounds").vector2Value = new Vector2(1020f, 1020f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureV2GridInspector(
            GridManager gridManager, Camera mainCam, IsometricCameraController camController,
            Transform placedParent, PlaceableObject[] allBuildable)
        {
            SerializedObject so = new SerializedObject(gridManager);
            so.FindProperty("gridWidth").intValue = 48;
            so.FindProperty("gridHeight").intValue = 48;
            so.FindProperty("cellSize").floatValue = CellSizeV2;
            so.FindProperty("gridOrigin").vector3Value = Vector3.zero;
            so.FindProperty("buildableMinXZ").vector2Value = new Vector2(-660f, -660f);
            so.FindProperty("buildableMaxXZ").vector2Value = new Vector2(1020f, 1020f);
            so.FindProperty("maxAllowedSlopeDegrees").floatValue = 34f;
            so.FindProperty("maxBuildingHeightDrop").floatValue = 5.5f;
            so.FindProperty("maxCropHeightDrop").floatValue = 2.8f;
            so.FindProperty("mainCamera").objectReferenceValue = mainCam;
            so.FindProperty("cameraController").objectReferenceValue = camController;
            so.FindProperty("placedObjectsParent").objectReferenceValue = placedParent;
            so.FindProperty("autoRegisterSceneObjects").boolValue = true;
            so.FindProperty("drawGridGizmos").boolValue = false;

            SerializedProperty prefabsProp = so.FindProperty("testPlaceablePrefabs");
            prefabsProp.arraySize = allBuildable.Length;
            for (int i = 0; i < allBuildable.Length; i++)
            {
                prefabsProp.GetArrayElementAtIndex(i).objectReferenceValue = allBuildable[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureV2LandExpansionInspector(LandExpansion landExpansion, GridManager gridManager, Transform barriersParent)
        {
            SerializedObject so = new SerializedObject(landExpansion);
            so.FindProperty("gridManager").objectReferenceValue = gridManager;
            so.FindProperty("barriersParent").objectReferenceValue = barriersParent;
            so.FindProperty("createFallbackBarrierVisuals").boolValue = false; // Hindari pohon kotak kartun v1 di dunia PBR BG3!
            so.FindProperty("zones").ClearArray();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureV2VillageLifeInspector(VillageLifeController villageLife)
        {
            string[] villagerPaths =
            {
                "Assets/Art/Characters/MedievalVillager/medieval_villager.glb",
                "Assets/Art/Characters/MedievalVillager/medieval_villager_female.glb",
                "Assets/Art/Characters/MedievalVillager/medieval_farmer.glb",
                "Assets/Art/Characters/MedievalVillager/medieval_artisan.glb",
                "Assets/Art/Characters/MedievalVillager/medieval_baker.glb",
                "Assets/Art/Characters/MedievalVillager/medieval_apothecary.glb",
                "Assets/Art/Characters/MedievalVillager/medieval_blacksmith.glb",
                "Assets/Art/Characters/MedievalVillager/medieval_scholar.glb"
            };

            SerializedObject so = new SerializedObject(villageLife);
            SerializedProperty vProp = so.FindProperty("villagerModelPrefabs");
            vProp.ClearArray();
            int vIdx = 0;
            for (int i = 0; i < villagerPaths.Length; i++)
            {
                GameObject m = AssetDatabase.LoadAssetAtPath<GameObject>(villagerPaths[i]);
                if (m != null)
                {
                    vProp.InsertArrayElementAtIndex(vIdx);
                    vProp.GetArrayElementAtIndex(vIdx++).objectReferenceValue = m;
                }
            }

            // Pasang 7 slot hewan BG3 V2 (slot kosong otomatis fallback elegan di runtime saat belum ter-download!)
            SerializedProperty cProp = so.FindProperty("creatureModelPrefabs");
            cProp.ClearArray();
            string[] v2Creatures = VillageLifeController.DefaultV2CreatureAssetPaths;
            cProp.arraySize = v2Creatures.Length;
            for (int i = 0; i < v2Creatures.Length; i++)
            {
                cProp.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(v2Creatures[i]);
            }

            so.FindProperty("villagerCount").intValue = 20;
            so.FindProperty("villagerMoveSpeed").floatValue = 2.85f;
            so.FindProperty("villagerVisualScale").floatValue = 1.02f; // Tinggi realistis ~1.75m di kota skala 3m/sel!
            so.FindProperty("varyTunicColors").boolValue = true;
            so.FindProperty("spawnFantasyCreatures").boolValue = true;
            so.FindProperty("useV2Bg3Wildlife").boolValue = true;
            so.FindProperty("creatureVisualScale").floatValue = 1.0f;
            so.FindProperty("cloudClusterCount").intValue = 0; // Langit 2K HDRI asli (tanpa awan bola primitif!)
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion

        #region Helpers

        private static Material CreatePbrMaterial(string matName, string texPrefix, Vector2 tiling, float smoothness, float bumpScale)
        {
            string path = $"{V2MatDir}/{matName}.mat";
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = lit;
            }

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texPrefix}_Albedo.png");
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texPrefix}_Normal.png");
            Texture2D ms = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texPrefix}_MetallicSmoothness.png");

            if (albedo != null) { mat.SetTexture("_BaseMap", albedo); mat.SetTextureScale("_BaseMap", tiling); }
            if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.SetFloat("_BumpScale", bumpScale); mat.EnableKeyword("_NORMALMAP"); }
            if (ms != null) { mat.SetTexture("_MetallicGlossMap", ms); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); }
            mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateTerrainBackedPbrMat(string matName, string texPrefix, Vector2 tiling, float smoothness)
        {
            string path = $"{V2MatDir}/{matName}.mat";
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = lit;
            }

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texPrefix}_AlbedoHeight.png");
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texPrefix}_Normal.png");
            if (albedo != null) { mat.SetTexture("_BaseMap", albedo); mat.SetTextureScale("_BaseMap", tiling); }
            if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.SetFloat("_BumpScale", 1.0f); mat.EnableKeyword("_NORMALMAP"); }
            mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreatePineTwigMaterial()
        {
            const string path = V2MatDir + "/V2_PineTwigFoliage.mat";
            Shader foliageShader = Shader.Find("Aethervale/StylizedCrispFoliage") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(foliageShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = foliageShader;
            }

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BG3_VerticalSlice/Textures/Foliage/FirTwig_Albedo.png");
            if (albedo != null) mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", new Color(0.76f, 0.84f, 0.68f, 1f));
            if (mat.HasProperty("_DeepLeafColor")) mat.SetColor("_DeepLeafColor", new Color(0.18f, 0.28f, 0.17f, 1f));
            if (mat.HasProperty("_SubsurfaceColor")) mat.SetColor("_SubsurfaceColor", new Color(0.56f, 0.68f, 0.34f, 1f));
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.27f);
            if (mat.HasProperty("_WindAmplitude")) mat.SetFloat("_WindAmplitude", 0.045f);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void AddPhotogrammetryCourtyardCluster(Transform parent, float worldW, float worldD)
        {
            GameObject barrel = AssetDatabase.LoadAssetAtPath<GameObject>(PropBarrel);
            if (barrel != null)
            {
                GameObject b = (GameObject)PrefabUtility.InstantiatePrefab(barrel, parent);
                b.name = "BG3_CourtyardBarrel";
                b.transform.localPosition = new Vector3(-worldW * 0.34f, 0f, -worldD * 0.36f);
                b.transform.localScale = Vector3.one * 1.15f;
                StripColliders(b);
            }

            GameObject table = AssetDatabase.LoadAssetAtPath<GameObject>(PropTable);
            if (table != null && worldW >= 8f)
            {
                GameObject t = (GameObject)PrefabUtility.InstantiatePrefab(table, parent);
                t.name = "BG3_CourtyardTable";
                t.transform.localPosition = new Vector3(worldW * 0.30f, 0f, -worldD * 0.34f);
                t.transform.localScale = Vector3.one * 1.10f;
                StripColliders(t);
            }
        }

        private static void AddAtmosphericLantern(Transform parent, Vector3 localPos, Color col, float intensity, float range, AethervalePrefabArchitect.PaletteMaterials p)
        {
            GameObject lightGo = new GameObject("BG3_AtmosphereLight");
            lightGo.transform.SetParent(parent, false);
            lightGo.transform.localPosition = localPos;
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None; // Hemat shadow atlas GTX 1650!
        }

        private static MeshRenderer CreateStatusLanternOrb(Transform parent, Vector3 localPos, Material mat)
        {
            GameObject orb = CreatePrim(parent, PrimitiveType.Sphere, "StatusLanternOrb", localPos, Vector3.one * 0.42f, mat);
            return orb.GetComponent<MeshRenderer>();
        }

        private static void AddPrefabCollider(GameObject root, float w, float h, float d)
        {
            BoxCollider bc = root.GetComponent<BoxCollider>();
            if (bc == null) bc = root.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, h * 0.5f, 0f);
            bc.size = new Vector3(w * 0.94f, h, d * 0.94f);
        }

        private static void ConfigureV2Placeable(PlaceableObject placeable, string id, string displayName, Vector2Int size, bool canRotate, AethervalePrefabArchitect.PaletteMaterials p)
        {
            SerializedObject so = new SerializedObject(placeable);
            so.FindProperty("objectId").stringValue = id;
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("size").vector2IntValue = size;
            so.FindProperty("canRotate").boolValue = canRotate;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (id != "crop_plot")
            {
                SlopeAdaptiveFoundation f = placeable.gameObject.GetComponent<SlopeAdaptiveFoundation>();
                if (f == null) f = placeable.gameObject.AddComponent<SlopeAdaptiveFoundation>();
                f.SetStoneMaterial(p.cobbleStone);
            }
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
            => CreatePrim(parent, PrimitiveType.Cube, name, pos, scale, mat);

        private static GameObject CreatePrim(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            return go;
        }

        private static void StripColliders(GameObject go)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(c);
            }
        }

        private static PlaceableObject SavePrefabAsset(GameObject root, string path)
        {
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved.GetComponent<PlaceableObject>();
        }

        private static Mesh SaveV2Mesh(string meshName, Mesh generated)
        {
            generated.name = meshName;
            string path = $"{V2MeshDir}/{meshName}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(generated, path);
                return generated;
            }
            existing.Clear();
            existing.indexFormat = generated.indexFormat;
            existing.subMeshCount = generated.subMeshCount;
            existing.vertices = generated.vertices;
            existing.normals = generated.normals;
            existing.uv = generated.uv;
            for (int sm = 0; sm < generated.subMeshCount; sm++)
            {
                existing.SetTriangles(generated.GetTriangles(sm), sm);
            }
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(generated);
            return existing;
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var s in scenes)
            {
                if (string.Equals(s.path, scenePath, System.StringComparison.OrdinalIgnoreCase))
                {
                    s.enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    return;
                }
            }
            scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static int CountExistingAssets(string[] paths)
        {
            int count = 0;
            for (int i = 0; i < paths.Length; i++)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]) != null) count++;
            }
            return count;
        }

        private static void EnsureFolder(string parent, string folderName)
        {
            string full = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }

        #endregion
    }
}
