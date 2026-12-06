using Aethervale.Army;
using Aethervale.Civilization;
using Aethervale.Core;
using Aethervale.Farming;
using Aethervale.Grid;
using Aethervale.Production;
using Aethervale.Trading;
using Aethervale.UI;
using Aethervale.Visuals;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aethervale.EditorTools
{
    /// <summary>
    /// Tool otomatis satu klik di menu atas Unity:
    /// Aethervale -> Setup Full Prototype Scene (Modul 1 - 7)
    /// Membangun seluruh dunia fantasi bergaya Ghibli/Storybook Eropa + Interaktivitas Dunia + Play Store Mobile UI.
    /// </summary>
    public static class AethervaleSceneSetup
    {
        private const string CropPlotPrefabPath = "Assets/Prefabs/CropPlot_Test.prefab";
        private const string ManaBakeryPrefabPath = "Assets/Prefabs/ManaBakery_Test.prefab";
        private const string ArcaneApothecaryPrefabPath = "Assets/Prefabs/ArcaneApothecary_Test.prefab";
        private const string RunicForgePrefabPath = "Assets/Prefabs/RunicForge_Test.prefab";
        private const string CottagePrefabPath = "Assets/Prefabs/Cottage_Test.prefab";
        private const string CitadelPrefabPath = "Assets/Prefabs/Citadel_Test.prefab";
        private const string BarracksPrefabPath = "Assets/Prefabs/Barracks_Test.prefab";
        private const string AstralPortalPrefabPath = "Assets/Prefabs/AstralPortal_Test.prefab";
        private const string RoyalSiloPrefabPath = "Assets/Prefabs/RoyalSilo_Test.prefab";
        private const string GrandBarnPrefabPath = "Assets/Prefabs/GrandBarn_Test.prefab";
        private const string GryphonCoopPrefabPath = "Assets/Prefabs/GryphonCoop_Test.prefab";
        private const string TownFountainPrefabPath = "Assets/Prefabs/TownFountain_Test.prefab";
        private const string GuildTavernPrefabPath = "Assets/Prefabs/GuildTavern_Test.prefab";
        private const string TownhousePrefabPath = "Assets/Prefabs/Townhouse_Test.prefab";
        private const string MarketStallPrefabPath = "Assets/Prefabs/MarketStall_Test.prefab";
        private const string GateWatchtowerPrefabPath = "Assets/Prefabs/GateWatchtower_Test.prefab";
        private const string StoneWellPrefabPath = "Assets/Prefabs/StoneWell_Test.prefab";
        private const string MineShaftPrefabPath = "Assets/Prefabs/MineShaft_Test.prefab";
        private const string OreSmelterPrefabPath = "Assets/Prefabs/OreSmelter_Test.prefab";
        private const string ArmorSmithyPrefabPath = "Assets/Prefabs/RoyalArmorSmithy_Test.prefab";
        private const string GrandWindmillPrefabPath = "Assets/Prefabs/GrandWindmill_Test.prefab";
        private const string DeepQuarryPrefabPath = "Assets/Prefabs/DeepQuarry_Test.prefab";
        private const string GrandManorPrefabPath = "Assets/Prefabs/GrandNobleManor_Test.prefab";
        private const string CanalWatermillBakeryPrefabPath = "Assets/Prefabs/CanalWatermillBakery_Test.prefab";
        private const string ApothecaryConservatoryPrefabPath = "Assets/Prefabs/ApothecaryConservatory_Test.prefab";
        private const string AetherBeastSanctuaryPrefabPath = "Assets/Prefabs/AetherBeastSanctuary_Test.prefab";
        private const string ScholarsRelicArchivePrefabPath = "Assets/Prefabs/ScholarsRelicArchive_Test.prefab";

        [MenuItem("Aethervale/Setup Full Prototype Scene (Modul 1 - 7)", false, 1)]
        public static void SetupPrototypeScene()
        {
            // Pastikan skala dunia kembali ke 1.0 saat membangun SampleScene v1.0
            WorldTerrainSampler.SetWorldScale(1.0f, 1.0f);

            // Pastikan selalu berjalan di SampleScene.unity agar tidak menumpuk di atas BG3_WildernessVerticalSlice!
            const string mainScenePath = "Assets/Scenes/SampleScene.unity";
            Scene activeScene = SceneManager.GetActiveScene();
            if (!string.Equals(activeScene.path, mainScenePath, System.StringComparison.OrdinalIgnoreCase) &&
                System.IO.File.Exists(System.IO.Path.GetFullPath(mainScenePath)))
            {
                EditorSceneManager.OpenScene(mainScenePath, OpenSceneMode.Single);
            }

            // Bersihkan objek BG3 Vertical Slice jika sempat tercampur ke SampleScene
            string[] strayBg3Names = { "BG3_WildernessWorld", "BG3_MedievalOutpost", "BG3_PhotogrammetryNature", "Sun_GoldenHourKeyLight", "GlobalVolume_BG3_ACES" };
            foreach (string strayName in strayBg3Names)
            {
                GameObject stray = GameObject.Find(strayName);
                if (stray != null) Object.DestroyImmediate(stray);
            }

            EnsureFolder("Assets", "Prefabs");

            // 1. Buat Palet Shader Stylized & Mesh Atap/Plinth Prosedural
            AethervalePrefabArchitect.PaletteMaterials palette = AethervalePrefabArchitect.CreateOrUpdatePalette();
            AethervalePrefabArchitect.SharedProceduralMeshes meshes = AethervalePrefabArchitect.CreateOrUpdateMeshes();

            // 2. Bersihkan plane Ground lama agar raycast langsung mengenai MeshCollider 16 Chunk Terrain 528x528m
            GameObject legacyGround = GameObject.Find("Ground");
            if (legacyGround != null)
            {
                Object.DestroyImmediate(legacyGround);
            }

            // 3. Bangun Terrain Pegunungan 3D, Sungai Berkelok, Jembatan Viaduk, Pohon 3D Bercabang & Batu Tebing
            GameObject envDecor = FindOrCreateRootObject("EnvironmentDecor");
            envDecor.transform.position = Vector3.zero;
            ClearChildren(envDecor.transform);
            TerrainAndNatureGenerator.BuildSculptedWorld(envDecor.transform, palette, meshes);

            // 4. Pencahayaan Matahari Hangat, Langit Cerah, & Atmosfer Ghibli
            SetupPastoralLightingAndAtmosphere();

            // 5. Bangun 16 Prefab Bangunan & Landmark Desa Isometrik
            PlaceableObject cropPlotPrefab = AethervalePrefabArchitect.BuildCropPlotPrefab(CropPlotPrefabPath, palette);
            PlaceableObject bakeryPrefab = AethervalePrefabArchitect.BuildBakeryPrefab(ManaBakeryPrefabPath, palette, meshes);
            PlaceableObject apothecaryPrefab = AethervalePrefabArchitect.BuildApothecaryPrefab(ArcaneApothecaryPrefabPath, palette, meshes);
            PlaceableObject forgePrefab = AethervalePrefabArchitect.BuildRunicForgePrefab(RunicForgePrefabPath, palette, meshes);
            PlaceableObject cottagePrefab = AethervalePrefabArchitect.BuildCottagePrefab(CottagePrefabPath, palette, meshes);
            PlaceableObject citadelPrefab = AethervalePrefabArchitect.BuildCitadelPrefab(CitadelPrefabPath, palette, meshes);
            PlaceableObject barracksPrefab = AethervalePrefabArchitect.BuildBarracksPrefab(BarracksPrefabPath, palette, meshes);
            PlaceableObject portalPrefab = AethervalePrefabArchitect.BuildPortalPrefab(AstralPortalPrefabPath, palette, meshes);
            PlaceableObject siloPrefab = AethervalePrefabArchitect.BuildRoyalSiloPrefab(RoyalSiloPrefabPath, palette, meshes);
            PlaceableObject barnPrefab = AethervalePrefabArchitect.BuildGrandBarnPrefab(GrandBarnPrefabPath, palette, meshes);
            PlaceableObject coopPrefab = AethervalePrefabArchitect.BuildGryphonCoopPrefab(GryphonCoopPrefabPath, palette, meshes);
            PlaceableObject fountainPrefab = AethervalePrefabArchitect.BuildTownFountainPrefab(TownFountainPrefabPath, palette, meshes);
            PlaceableObject tavernPrefab = AethervalePrefabArchitect.BuildGuildTavernPrefab(GuildTavernPrefabPath, palette, meshes);
            PlaceableObject townhousePrefab = AethervalePrefabArchitect.BuildTownhousePrefab(TownhousePrefabPath, palette, meshes);
            PlaceableObject marketStallPrefab = AethervalePrefabArchitect.BuildMarketStallPrefab(MarketStallPrefabPath, palette);
            PlaceableObject watchtowerPrefab = AethervalePrefabArchitect.BuildGateWatchtowerPrefab(GateWatchtowerPrefabPath, palette, meshes);
            PlaceableObject stoneWellPrefab = AethervalePrefabArchitect.BuildStoneWellPrefab(StoneWellPrefabPath, palette, meshes);
            PlaceableObject mineShaftPrefab = AethervalePrefabArchitect.BuildMineShaftPrefab(MineShaftPrefabPath, palette, meshes);
            PlaceableObject oreSmelterPrefab = AethervalePrefabArchitect.BuildOreSmelterPrefab(OreSmelterPrefabPath, palette, meshes);
            PlaceableObject armorSmithyPrefab = AethervalePrefabArchitect.BuildArmorSmithyPrefab(ArmorSmithyPrefabPath, palette, meshes);
            PlaceableObject grandWindmillPrefab = AethervalePrefabArchitect.BuildGrandWindmillPrefab(GrandWindmillPrefabPath, palette, meshes);
            PlaceableObject deepQuarryPrefab = AethervalePrefabArchitect.BuildDeepQuarryPrefab(DeepQuarryPrefabPath, palette, meshes);
            PlaceableObject grandManorPrefab = AethervalePrefabArchitect.BuildGrandManorPrefab(GrandManorPrefabPath, palette, meshes);
            PlaceableObject canalWatermillBakeryPrefab = AethervalePrefabArchitect.BuildCanalWatermillBakeryPrefab(CanalWatermillBakeryPrefabPath, palette, meshes);
            PlaceableObject apothecaryConservatoryPrefab = AethervalePrefabArchitect.BuildApothecaryConservatoryPrefab(ApothecaryConservatoryPrefabPath, palette, meshes);
            PlaceableObject aetherBeastSanctuaryPrefab = AethervalePrefabArchitect.BuildAetherBeastSanctuaryPrefab(AetherBeastSanctuaryPrefabPath, palette, meshes);
            PlaceableObject scholarsRelicArchivePrefab = AethervalePrefabArchitect.BuildScholarsRelicArchivePrefab(ScholarsRelicArchivePrefabPath, palette, meshes);

            // 5. Setup GridSystem & PlacedObjects
            GameObject gridSystemGo = FindOrCreateRootObject("GridSystem");
            gridSystemGo.transform.position = Vector3.zero;
            GridManager gridManager = GetOrAddComponent<GridManager>(gridSystemGo);

            Transform placedParent = gridSystemGo.transform.Find("PlacedObjects");
            if (placedParent == null)
            {
                GameObject placedGo = new GameObject("PlacedObjects");
                placedGo.transform.SetParent(gridSystemGo.transform, false);
                placedParent = placedGo.transform;
            }
            else
            {
                ClearChildren(placedParent);
            }

            // 6. Setup Main Camera Isometrik (Sky Blue Backdrop + Shadow Rendering)
            Camera mainCam = Camera.main ?? Object.FindAnyObjectByType<Camera>();
            if (mainCam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }

            mainCam.orthographic = true;
            mainCam.orthographicSize = 15.5f;
            mainCam.nearClipPlane = -165f;
            mainCam.farClipPlane = 960f;
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = new Color(0.54f, 0.78f, 0.96f, 1f);
            mainCam.transform.rotation = Quaternion.Euler(35.264f, 45f, 0f);
            Vector3 initialFocus = new Vector3(24.0f, WorldTerrainSampler.SampleHeight(24.0f, 21.5f), 21.5f);
            mainCam.transform.position = initialFocus - mainCam.transform.forward * 68f;

            UniversalAdditionalCameraData camUrp = mainCam.GetUniversalAdditionalCameraData();
            if (camUrp != null)
            {
                camUrp.renderPostProcessing = true;
                camUrp.renderShadows = true;
                camUrp.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }

            IsometricCameraController camController = GetOrAddComponent<IsometricCameraController>(mainCam.gameObject);
            ConfigureCameraInspector(camController, mainCam, gridManager);

            // 7. Hubungkan Inspector GridManager Skala Open-World 528x528m (18 Prefab Variasi Ukuran 1x1 – 4x4!)
            PlaceableObject[] allBuildablePrefabs =
            {
                cropPlotPrefab,
                cottagePrefab,
                bakeryPrefab,
                apothecaryPrefab,
                forgePrefab,
                coopPrefab,
                townhousePrefab,
                tavernPrefab,
                watchtowerPrefab,
                marketStallPrefab,
                fountainPrefab,
                stoneWellPrefab,
                mineShaftPrefab,
                oreSmelterPrefab,
                armorSmithyPrefab,
                grandWindmillPrefab,
                deepQuarryPrefab,
                grandManorPrefab,
                canalWatermillBakeryPrefab,
                apothecaryConservatoryPrefab,
                aetherBeastSanctuaryPrefab,
                scholarsRelicArchivePrefab
            };

            ConfigureGridInspector(
                gridManager,
                mainCam,
                camController,
                placedParent,
                allBuildablePrefabs);

            // 8. Setup GameSystems + Sistem Interaktivitas Dunia (SFX, Feedback Juice, Mining & Smithing, Villagers & Clouds!)
            GameObject gameSystemsGo = FindOrCreateRootObject("GameSystems");
            gameSystemsGo.transform.position = Vector3.zero;
            ClearChildren(gameSystemsGo.transform);

            InventoryManager inventoryManager = GetOrAddComponent<InventoryManager>(gameSystemsGo);
            SaveSystem saveSystem = GetOrAddComponent<SaveSystem>(gameSystemsGo);
            CivilizationManager civManager = GetOrAddComponent<CivilizationManager>(gameSystemsGo);
            LandExpansion landExpansion = GetOrAddComponent<LandExpansion>(gameSystemsGo);
            GetOrAddComponent<ExpeditionManager>(gameSystemsGo);
            GetOrAddComponent<WorldMarketManager>(gameSystemsGo);
            GetOrAddComponent<MiningAndSmithingManager>(gameSystemsGo);

            GetOrAddComponent<ProceduralSfxManager>(gameSystemsGo);
            GetOrAddComponent<WorldFeedbackManager>(gameSystemsGo);
            VillageLifeController villageLife = GetOrAddComponent<VillageLifeController>(gameSystemsGo);

            DebugStatusOverlay debugOverlay = gameSystemsGo.GetComponent<DebugStatusOverlay>();
            if (debugOverlay != null)
            {
                debugOverlay.enabled = false;
            }

            GameObject barriersHolder = new GameObject("ExpansionBarriers");
            barriersHolder.transform.SetParent(gameSystemsGo.transform, false);

            ConfigureSaveSystemInspector(saveSystem, inventoryManager, gridManager, cropPlotPrefab);
            ConfigureCivilizationInspector(civManager, gridManager);
            ConfigureLandExpansionInspector(landExpansion, gridManager, barriersHolder.transform);
            ConfigureVillageLifeInspector(villageLife);

            // 9. Taruh 6 Petak Ladang Lembah + 4 Sawah Terasering Lereng Bukit (Menunjukkan Adaptasi Kemiringan!)
            int[,] starterCoords =
            {
                { 13, 13 }, { 14, 13 }, { 15, 13 },
                { 13, 15 }, { 14, 15 }, { 15, 15 },
                { -9, 13 }, { -8, 13 }, { -9, 14 }, { -8, 14 }
            };

            for (int i = 0; i < starterCoords.GetLength(0); i++)
            {
                int gx = starterCoords[i, 0];
                int gy = starterCoords[i, 1];
                PlaceStarterInstance(cropPlotPrefab, placedParent, $"CropPlot_{gx}_{gy}", new Vector3(gx + 0.5f, 0f, gy + 0.5f));
            }

            // 10. Tata Kota Abad Pertengahan 24 Bangunan di Lembah 48x48 (Bebas bentrok dari 3 Zona Ekspansi Terkunci!)
            // A. Distrik Bukit Kastil & Bangsawan (Timur Laut)
            PlaceStarterInstance(citadelPrefab, placedParent, "Citadel_31_33", new Vector3(33f, 0f, 35f));
            PlaceStarterInstance(watchtowerPrefab, placedParent, "CitadelTowerW_28_33", new Vector3(29f, 0f, 34f));
            PlaceStarterInstance(watchtowerPrefab, placedParent, "CitadelTowerE_36_33", new Vector3(37f, 0f, 34f));
            PlaceStarterRotated(townhousePrefab, placedParent, "NobleManor_35_29", new Vector3(36f, 0f, 30f), 3);

            // B. Alun-Alun Utama (24, 24), Air Mancur, Pasar Kembar, Penginapan & Pertokoan
            PlaceStarterInstance(fountainPrefab, placedParent, "TownFountain_23_23", new Vector3(24f, 0f, 24f));
            PlaceStarterInstance(marketStallPrefab, placedParent, "MarketNorth_21_26", new Vector3(22f, 0f, 26.5f));
            PlaceStarterInstance(marketStallPrefab, placedParent, "MarketSouth_25_21", new Vector3(26f, 0f, 21.5f));
            PlaceStarterInstance(tavernPrefab, placedParent, "GuildTavern_27_25", new Vector3(28.5f, 0f, 26f));
            PlaceStarterInstance(bakeryPrefab, placedParent, "ManaBakery_27_22", new Vector3(28f, 0f, 23f));
            PlaceStarterInstance(apothecaryPrefab, placedParent, "ArcaneApothecary_19_24", new Vector3(20f, 0f, 25f));
            PlaceStarterRotated(townhousePrefab, placedParent, "Townhouse_19_21", new Vector3(20f, 0f, 22f), 1);
            PlaceStarterRotated(townhousePrefab, placedParent, "Townhouse_23_28", new Vector3(24f, 0f, 29f), 2);
            PlaceStarterRotated(townhousePrefab, placedParent, "Townhouse_30_22", new Vector3(31f, 0f, 23f), 3);

            // C. Lorong Pengrajin Besi & Pemukiman Barat Laut
            PlaceStarterInstance(forgePrefab, placedParent, "RunicForge_15_28", new Vector3(16.5f, 0f, 29f));
            PlaceStarterInstance(cottagePrefab, placedParent, "PeasantCottage_12_28", new Vector3(13f, 0f, 29f));
            PlaceStarterRotated(townhousePrefab, placedParent, "Townhouse_12_31", new Vector3(13f, 0f, 32f), 1);

            // D. Distrik Pertanian, Lumbung Barn, Menara Silo & Peternakan Gryphon Barat Daya
            PlaceStarterInstance(barnPrefab, placedParent, "GrandBarn_5_11", new Vector3(6.5f, 0f, 12f));
            PlaceStarterInstance(siloPrefab, placedParent, "RoyalSilo_9_11", new Vector3(10f, 0f, 12f));
            PlaceStarterInstance(coopPrefab, placedParent, "GryphonCoop_6_8", new Vector3(7f, 0f, 9f));
            PlaceStarterRotated(coopPrefab, placedParent, "GryphonCoop_9_8", new Vector3(10f, 0f, 9f), 2);

            // E. Gerbang Kembar Jembatan Selatan, Garnisun Barak & Pelabuhan Udara Portal Tenggara
            PlaceStarterInstance(barracksPrefab, placedParent, "WarriorsBarracks_18_5", new Vector3(19.5f, 0f, 6.5f));
            PlaceStarterInstance(watchtowerPrefab, placedParent, "BridgeGateWest_21_2", new Vector3(22f, 0f, 3f));
            PlaceStarterInstance(watchtowerPrefab, placedParent, "BridgeGateEast_25_2", new Vector3(26f, 0f, 3f));
            GameObject portalInstance = PlaceStarterInstance(portalPrefab, placedParent, "AstralPortal_33_5", new Vector3(34.5f, 0f, 6.5f));
            PlaceStarterInstance(tavernPrefab, placedParent, "HarborCustomsInn_37_5", new Vector3(38.5f, 0f, 6f));

            // F. Pos Lereng, Plateau, Distrik Tempa Senjata/Armor & Pos Tambang Gua Kristal!
            PlaceStarterRotated(townhousePrefab, placedParent, "HillsideManor_Neg14_20", new Vector3(-13f, 0f, 21f), 1);
            PlaceStarterInstance(cottagePrefab, placedParent, "SlopeCottage_50_28", new Vector3(51f, 0f, 29f));
            PlaceStarterInstance(watchtowerPrefab, placedParent, "PlateauOverlook_48_46", new Vector3(49f, 0f, 47f));
            PlaceStarterInstance(stoneWellPrefab, placedParent, "StoneWell_21_22", new Vector3(21.5f, 0f, 22.5f));
            PlaceStarterInstance(armorSmithyPrefab, placedParent, "ArmorSmithy_16_33", new Vector3(16.5f, 0f, 33.5f));
            PlaceStarterInstance(oreSmelterPrefab, placedParent, "OreSmelter_9_32", new Vector3(9.5f, 0f, 32f));
            PlaceStarterInstance(grandWindmillPrefab, placedParent, "GrandWindmill_18_11", new Vector3(18.5f, 0f, 11.5f));
            PlaceStarterInstance(grandManorPrefab, placedParent, "GrandManor_40_38", new Vector3(41f, 0f, 39f));
            PlaceStarterInstance(mineShaftPrefab, placedParent, "MineShaft_CaveOutpost", new Vector3(-31f, 0f, 69f));
            PlaceStarterInstance(deepQuarryPrefab, placedParent, "DeepQuarry_CaveFoothill", new Vector3(-25f, 0f, 65.5f));

            // 11. Setup EventSystem & Play Store Mobile HUD Canvas
            EnsureNewInputEventSystem();
            GameObject oldBubbles = GameObject.Find("BuildingStatusBubblesCanvas");
            if (oldBubbles != null)
            {
                Object.DestroyImmediate(oldBubbles);
            }

            GameObject canvasGo = BuildPlayStoreHudCanvas();

            AssetDatabase.SaveAssets();
            ConfigurePcDesktopPlayerSettings();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = portalInstance != null ? portalInstance : GameObject.Find("EnvironmentDecor");

            if (SceneView.lastActiveSceneView != null)
            {
                Vector3 townFocus = new Vector3(24f, WorldTerrainSampler.SampleHeight(24f, 18f) + 2f, 18f);
                SceneView.lastActiveSceneView.LookAt(townFocus, Quaternion.Euler(32f, -35f, 0f), 46f);
                SceneView.lastActiveSceneView.Repaint();
            }

            Debug.Log("[Aethervale BG3 2K PBR Edition] Dunia 1056m PBR 5-Layer, Jalan Cobble PBR, HDRI + ACES Filmic, & 4 Hero GLB Hunyuan3D-2.1 siap! Tekan PLAY untuk bermain.");
        }

        [MenuItem("Aethervale/Upgrade Active Terrain & Lighting to BG3 2K PBR (Fast)", false, 2)]
        public static void UpgradeActiveTerrainToBg3PbrFast()
        {
            AethervalePrefabArchitect.CreateOrUpdatePalette();
            TerrainAndNatureGenerator.CreateOrUpdateTerrainMaterial();
            TerrainAndNatureGenerator.CreateOrUpdateWaterMaterial();
            TerrainAndNatureGenerator.CreateOrUpdateBlendedRoadMaterial(true, null);
            TerrainAndNatureGenerator.CreateOrUpdateBlendedRoadMaterial(false, null);
            SetupPastoralLightingAndAtmosphere();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.Repaint();
            Debug.Log("[Aethervale BG3 PBR] Seluruh Terrain 5-Layer, Air Refraktif, Jalan, Material Bangunan/Pohon 2K PBR, HDRI Skybox & ACES Tonemapping berhasil di-upgrade!");
        }

        [MenuItem("Aethervale/Rebuild Visuals & Play Store UI Now", false, 3)]
        public static void RebuildVisualsShortcut()
        {
            SetupPrototypeScene();
        }

        [MenuItem("Aethervale/Switch Platform to PC (Windows x64) & Configure Desktop", false, 3)]
        public static void SwitchPlatformToPcWindows64()
        {
            ConfigurePcDesktopPlayerSettings();
            EditorSceneManager.SaveOpenScenes();

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
            {
                Debug.Log("[Aethervale PC] Mengalihkan Build Target Unity dari Android ke Windows Standalone 64-bit (PC/Laptop)...");
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            }
            else
            {
                Debug.Log("[Aethervale PC] Build Target sudah aktif di Windows Standalone 64-bit (PC/Laptop)!");
            }
        }

        internal static void ConfigurePcDesktopPlayerSettings()
        {
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.allowFullscreenSwitch = true;
        }

        [MenuItem("Aethervale/Delete Save File", false, 20)]
        public static void DeleteSaveFileFromMenu()
        {
            string path = System.IO.Path.Combine(Application.persistentDataPath, "aethervale_save.json");
            if (System.IO.File.Exists(path))
            {
                System.IO.File.Delete(path);
                Debug.Log($"[Aethervale Setup] File save dihapus: {path}");
            }
            else
            {
                Debug.Log($"[Aethervale Setup] Belum ada file save di: {path}");
            }
        }

        internal static void SetupPastoralLightingAndAtmosphere()
        {
            // Aktifkan Quality PC (Forward+, HDR, SSAO, Soft Shadows) jika tersedia
            int pcIdx = System.Array.IndexOf(QualitySettings.names, "PC");
            if (pcIdx >= 0 && QualitySettings.GetQualityLevel() != pcIdx)
            {
                QualitySettings.SetQualityLevel(pcIdx, true);
            }

            Light sun = Object.FindAnyObjectByType<Light>();
            if (sun == null)
            {
                GameObject lightGo = new GameObject("Directional Light");
                sun = lightGo.AddComponent<Light>();
            }

            // Pencahayaan Golden-Hour ala Baldur's Gate 3 + Soft Shadows (terkalibrasi Linear ACES tanpa overexposure)
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.93f, 0.82f, 1f);
            sun.intensity = 1.42f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.78f;
            sun.shadowBias = 0.03f;
            sun.shadowNormalBias = 0.32f;
            sun.transform.rotation = Quaternion.Euler(36f, -42f, 0f);

            UniversalAdditionalLightData lightUrp = sun.GetUniversalAdditionalLightData();
            if (lightUrp != null)
            {
                lightUrp.usePipelineSettings = true;
            }

            UniversalRenderPipelineAsset urpAsset = UniversalRenderPipeline.asset;
            if (urpAsset != null)
            {
                urpAsset.supportsHDR = true;
                urpAsset.supportsCameraDepthTexture = true;
                urpAsset.supportsCameraOpaqueTexture = true;
                urpAsset.shadowDistance = Mathf.Max(urpAsset.shadowDistance, 160f);
                EditorUtility.SetDirty(urpAsset);
            }

            // Pasang 2K Poly Haven HDRI Skybox untuk refleksi air, pantai basah & ambient PBR realistis
            const string hdriPath = "Assets/BG3_VerticalSlice/HDRI/autumn_field_puresky_2k.hdr";
            Texture2D hdri = AssetDatabase.LoadAssetAtPath<Texture2D>(hdriPath);
            if (hdri != null)
            {
                EnsureFolder("Assets/Data", "Materials");
                const string skyMatPath = "Assets/Data/Materials/Sky_AethervaleHDRI.mat";
                Shader skyShader = Shader.Find("Skybox/Panoramic");
                Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyMatPath);
                if (skyMat == null)
                {
                    skyMat = new Material(skyShader);
                    AssetDatabase.CreateAsset(skyMat, skyMatPath);
                }
                else if (skyShader != null)
                {
                    skyMat.shader = skyShader;
                }
                skyMat.SetTexture("_MainTex", hdri);
                skyMat.SetFloat("_Exposure", 0.78f);
                skyMat.SetFloat("_Rotation", 132f);
                EditorUtility.SetDirty(skyMat);

                RenderSettings.skybox = skyMat;
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 0.68f;
                RenderSettings.reflectionIntensity = 0.90f;
            }
            else
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.58f, 0.76f, 0.94f, 1f);
                RenderSettings.ambientEquatorColor = new Color(0.84f, 0.85f, 0.78f, 1f);
                RenderSettings.ambientGroundColor = new Color(0.40f, 0.36f, 0.28f, 1f);
            }

            RenderSettings.sun = sun;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.fog = false; // Kabut jarak & puncak gunung dihitung presisi world-space di shader agar kamera ortografis & perspektif tetap tajam!

            // Hapus Realtime ReflectionProbe lama yang belum di-bake (penyebab bercak pantulan hitam di Edit Mode!)
            GameObject oldProbe = GameObject.Find("Aethervale_WorldReflectionProbe");
            if (oldProbe != null) Object.DestroyImmediate(oldProbe);

            // Setup URP Global Volume ACES Filmic ala Baldur's Gate 3 (Bloom di-clamp agar HDRI matahari tidak menyilaukan!)
            EnsureFolder("Assets", "Data");
            const string profilePath = "Assets/Data/AethervaleAtmosphereVolume.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            profile.components.RemoveAll(c => c == null);

            Tonemapping tonemap = GetOrAddVolumeSubAsset<Tonemapping>(profile);
            tonemap.active = true;
            tonemap.mode.Override(TonemappingMode.ACES);

            ColorAdjustments colorAdj = GetOrAddVolumeSubAsset<ColorAdjustments>(profile);
            colorAdj.active = true;
            colorAdj.postExposure.Override(-0.08f);
            colorAdj.contrast.Override(11.0f);
            colorAdj.saturation.Override(5.0f);
            colorAdj.colorFilter.Override(new Color(1.0f, 0.99f, 0.96f, 1f));

            Bloom bloom = GetOrAddVolumeSubAsset<Bloom>(profile);
            bloom.active = true;
            bloom.threshold.Override(1.80f);
            bloom.intensity.Override(0.06f);
            bloom.scatter.Override(0.42f);
            bloom.clamp.Override(2.0f);
            bloom.highQualityFiltering.Override(false);

            Vignette vignette = GetOrAddVolumeSubAsset<Vignette>(profile);
            vignette.active = true;
            vignette.intensity.Override(0.15f);
            vignette.smoothness.Override(0.42f);

            EditorUtility.SetDirty(profile);

            GameObject volGo = FindOrCreateRootObject("GlobalAtmosphereVolume");
            volGo.layer = 0; // Default layer agar terbaca oleh volumeLayerMask Main Camera
            Volume globalVol = GetOrAddComponent<Volume>(volGo);
            globalVol.isGlobal = true;
            globalVol.priority = 1f;
            globalVol.weight = 1f;
            globalVol.sharedProfile = profile;

            DynamicGI.UpdateEnvironment();
        }

        internal static T GetOrAddVolumeSubAsset<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T comp) || comp == null)
            {
                comp = profile.Add<T>(true);
            }
            comp.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            if (!AssetDatabase.Contains(comp) && AssetDatabase.Contains(profile))
            {
                AssetDatabase.AddObjectToAsset(comp, profile);
            }
            return comp;
        }

        private static GameObject PlaceStarterInstance(PlaceableObject prefab, Transform parent, string name, Vector3 pos)
        {
            return PlaceStarterRotated(prefab, parent, name, pos, 0);
        }

        private static GameObject PlaceStarterRotated(PlaceableObject prefab, Transform parent, string name, Vector3 pos, int rotQuarterTurns)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, parent);
            instance.name = name;
            PlaceableObject po = instance.GetComponent<PlaceableObject>();
            if (po != null)
            {
                po.SetRotationIndex(rotQuarterTurns);
                ConformStarterToTerrain(instance, po, pos, rotQuarterTurns);
            }
            else
            {
                pos.y = WorldTerrainSampler.SampleHeight(pos.x, pos.z);
                instance.transform.position = pos;
                instance.transform.rotation = Quaternion.Euler(0f, rotQuarterTurns * 90f, 0f);
            }

            return instance;
        }

        private static void ConformStarterToTerrain(GameObject instance, PlaceableObject po, Vector3 centerPos, int rotQuarterTurns)
        {
            Vector2Int size = po.EffectiveSize;
            Vector2 worldSize = new Vector2(size.x, size.y);
            instance.transform.position = new Vector3(centerPos.x, WorldTerrainSampler.SampleHeight(centerPos.x, centerPos.z), centerPos.z);

            ISlopeAdaptivePlacement[] adapters = instance.GetComponents<ISlopeAdaptivePlacement>();
            for (int i = 0; i < adapters.Length; i++)
            {
                adapters[i].AdaptToTerrain(centerPos, worldSize, rotQuarterTurns, false);
            }
        }

        #region Play Store Mobile UGUI Canvas Builder

        internal static void EnsureNewInputEventSystem()
        {
            EventSystem existing = Object.FindAnyObjectByType<EventSystem>();
            GameObject esGo;
            if (existing != null)
            {
                esGo = existing.gameObject;
                StandaloneInputModule legacy = esGo.GetComponent<StandaloneInputModule>();
                if (legacy != null)
                {
                    Object.DestroyImmediate(legacy);
                }
            }
            else
            {
                esGo = new GameObject("EventSystem");
                esGo.AddComponent<EventSystem>();
            }

            if (esGo.GetComponent<InputSystemUIInputModule>() == null)
            {
                esGo.AddComponent<InputSystemUIInputModule>();
            }
        }

        internal static GameObject BuildPlayStoreHudCanvas()
        {
            GameObject existing = GameObject.Find("GameHUDCanvas");
            if (existing != null)
            {
                Object.DestroyImmediate(existing);
            }

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            ProceduralUISpriteFactory.ClearCache();

            GameObject canvasGo = new GameObject("GameHUDCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            UIManager uiManager = canvasGo.AddComponent<UIManager>();
            canvasGo.AddComponent<KingdomQuestAndHudWidget>();

            // 1. TOP PIXEL-PERFECT HD STRATEGY RESOURCE BAR (1920x1080 Native Crisp Glyphs!)
            GameObject topHud = new GameObject("TopHUDPanel", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            topHud.transform.SetParent(canvasGo.transform, false);
            RectTransform topRt = topHud.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0.5f, 1f);
            topRt.anchorMax = new Vector2(0.5f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = new Vector2(0f, -8f);
            topRt.sizeDelta = new Vector2(1680f, 52f);

            HorizontalLayoutGroup topLayout = topHud.GetComponent<HorizontalLayoutGroup>();
            topLayout.padding = new RectOffset(6, 6, 3, 3);
            topLayout.spacing = 8f;
            topLayout.childAlignment = TextAnchor.MiddleCenter;
            topLayout.childControlWidth = true;
            topLayout.childControlHeight = true;
            topLayout.childForceExpandWidth = true;
            topLayout.childForceExpandHeight = true;

            // Citadel Crest + XP Progress Bar Pill (clickable!)
            Button citadelCrestBtn;
            Image xpFillImg;
            Text citadelTxt = CreateBarResourcePill(
                topHud.transform,
                "CitadelCrestPill",
                UiIconType.Shield,
                new Color(0.20f, 0.54f, 0.88f, 1f),
                "Lv.1 • 0/100 XP",
                new Color(0.98f, 0.78f, 0.20f, 1f),
                font,
                1.35f,
                out xpFillImg,
                out citadelCrestBtn);

            Text popTxt = CreateIconResourcePill(topHud.transform, "PopulationPill", UiIconType.Population, new Color(0.76f, 0.44f, 0.22f, 1f), "11/18", Color.white, font, 0.85f);
            Text coinsTxt = CreateIconResourcePill(topHud.transform, "CoinsPill", UiIconType.Coin, new Color(0.90f, 0.62f, 0.12f, 1f), "240", new Color(1f, 0.94f, 0.58f, 1f), font, 0.95f);
            Text gemsTxt = CreateIconResourcePill(topHud.transform, "GemsPill", UiIconType.Gem, new Color(0.16f, 0.68f, 0.88f, 1f), "22", new Color(0.68f, 0.96f, 1f, 1f), font, 0.82f);

            Image siloFillImg;
            Text siloTxt = CreateBarResourcePill(
                topHud.transform,
                "SiloPill",
                UiIconType.Wheat,
                new Color(0.38f, 0.68f, 0.22f, 1f),
                "Silo 10/120",
                new Color(0.34f, 0.82f, 0.30f, 1f),
                font,
                1.08f,
                out siloFillImg,
                out _);

            Image barnFillImg;
            Text barnTxt = CreateBarResourcePill(
                topHud.transform,
                "BarnPill",
                UiIconType.Barn,
                new Color(0.82f, 0.34f, 0.22f, 1f),
                "Barn 10/160",
                new Color(0.34f, 0.82f, 0.30f, 1f),
                font,
                1.08f,
                out barnFillImg,
                out _);

            Text armyTxt = CreateIconResourcePill(topHud.transform, "ArmyPowerPill", UiIconType.Sword, new Color(0.76f, 0.24f, 0.24f, 1f), "Pwr 30", new Color(1f, 0.82f, 0.78f, 1f), font, 0.90f);

            // Sound Toggle Pill Button with 256x256 HD Sound Icon
            Button soundBtn = CreateDockTabButton(topHud.transform, "SoundToggleBtn", "SFX: ON", UiIconType.Sound, new Color(0.42f, 0.30f, 0.20f, 0.98f), font, out GameObject soundBadge);
            soundBadge.SetActive(false);
            soundBtn.GetComponent<LayoutElement>().flexibleWidth = 0.78f;
            Text soundTxt = soundBtn.transform.Find("Label").GetComponent<Text>();

            // 2. TOAST NOTIFICATION RIBBON (Crisp Pixel-Perfect)
            GameObject toastGo = CreateSlicedPanel(canvasGo.transform, "ToastBanner", ProceduralUISpriteFactory.GetPlayStoreButtonSprite(), new Color(0.20f, 0.56f, 0.24f, 0.97f));
            RectTransform toastRt = toastGo.GetComponent<RectTransform>();
            toastRt.anchorMin = new Vector2(0.5f, 1f);
            toastRt.anchorMax = new Vector2(0.5f, 1f);
            toastRt.pivot = new Vector2(0.5f, 1f);
            toastRt.anchoredPosition = new Vector2(0f, -72f);
            toastRt.sizeDelta = new Vector2(790f, 48f);
            Text toastTxt = CreateShadowedText(toastGo.transform, "ToastText", "Notifikasi", 17, Color.white, TextAnchor.MiddleCenter, font, 14f);

            // 3. PLACEMENT CONTROL TRAY (Saat mode pasang bangunan aktif di PC)
            GameObject placeBar = CreateSlicedPanel(canvasGo.transform, "PlacementControlBar", ProceduralUISpriteFactory.GetWoodWindowSprite(), Color.white);
            RectTransform placeRt = placeBar.GetComponent<RectTransform>();
            placeRt.anchorMin = new Vector2(0.5f, 0f);
            placeRt.anchorMax = new Vector2(0.5f, 0f);
            placeRt.pivot = new Vector2(0.5f, 0f);
            placeRt.anchoredPosition = new Vector2(0f, 84f);
            placeRt.sizeDelta = new Vector2(1060f, 64f);

            HorizontalLayoutGroup placeLayout = placeBar.AddComponent<HorizontalLayoutGroup>();
            placeLayout.padding = new RectOffset(18, 18, 9, 10);
            placeLayout.spacing = 10f;
            placeLayout.childAlignment = TextAnchor.MiddleCenter;
            placeLayout.childControlWidth = true;
            placeLayout.childControlHeight = true;
            placeLayout.childForceExpandWidth = false;

            GameObject hintGo = new GameObject("PlacementHint", typeof(RectTransform), typeof(LayoutElement));
            hintGo.transform.SetParent(placeBar.transform, false);
            hintGo.GetComponent<LayoutElement>().flexibleWidth = 1f;
            Text placeHintTxt = hintGo.AddComponent<Text>();
            placeHintTxt.font = font;
            placeHintTxt.fontSize = 15;
            placeHintTxt.fontStyle = FontStyle.Bold;
            placeHintTxt.color = new Color(0.24f, 0.16f, 0.09f, 1f);
            placeHintTxt.alignment = TextAnchor.MiddleLeft;
            placeHintTxt.text = "Mode Penempatan Grid PC";

            Button rotateBtn = CreatePlayStoreButton(placeBar.transform, "RotateBtn", "Putar [R]", new Color(0.20f, 0.58f, 0.90f, 1f), 118f, font, out _);
            Button confirmBtn = CreatePlayStoreButton(placeBar.transform, "ConfirmBtn", "Pasang", new Color(0.28f, 0.74f, 0.24f, 1f), 112f, font, out _);
            Button cancelBtn = CreatePlayStoreButton(placeBar.transform, "CancelBtn", "Batal [Esc]", new Color(0.86f, 0.28f, 0.25f, 1f), 124f, font, out _);

            // 4. BOTTOM COMMAND DOCK (7 Tombol Utama Termasuk Tambang & Tempa [G]!)
            GameObject bottomDock = new GameObject("BottomNavBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            bottomDock.transform.SetParent(canvasGo.transform, false);
            RectTransform bottomRt = bottomDock.GetComponent<RectTransform>();
            bottomRt.anchorMin = new Vector2(0.5f, 0f);
            bottomRt.anchorMax = new Vector2(0.5f, 0f);
            bottomRt.pivot = new Vector2(0.5f, 0f);
            bottomRt.anchoredPosition = new Vector2(-215f, 12f);
            bottomRt.sizeDelta = new Vector2(1280f, 62f);

            HorizontalLayoutGroup bottomLayout = bottomDock.GetComponent<HorizontalLayoutGroup>();
            bottomLayout.padding = new RectOffset(6, 6, 3, 3);
            bottomLayout.spacing = 8f;
            bottomLayout.childControlWidth = true;
            bottomLayout.childControlHeight = true;
            bottomLayout.childForceExpandWidth = true;
            bottomLayout.childForceExpandHeight = true;

            Button farmBtn = CreateDockTabButton(bottomDock.transform, "FarmNavBtn", "Ladang [F]", UiIconType.Wheat, new Color(0.28f, 0.68f, 0.22f, 1f), font, out GameObject farmBadge);
            Button buildBtn = CreateDockTabButton(bottomDock.transform, "BuildNavBtn", "Bangun [B]", UiIconType.Hammer, new Color(0.90f, 0.54f, 0.12f, 1f), font, out GameObject buildBadge);
            buildBadge.SetActive(false);
            Button forgeBtn = CreateDockTabButton(bottomDock.transform, "ForgeNavBtn", "Tempa [G]", UiIconType.Anvil, new Color(0.84f, 0.40f, 0.14f, 1f), font, out GameObject forgeBadge);
            forgeBadge.SetActive(false);
            Button civBtn = CreateDockTabButton(bottomDock.transform, "CivNavBtn", "Kerajaan [C]", UiIconType.Shield, new Color(0.18f, 0.54f, 0.88f, 1f), font, out GameObject civBadge);
            Button armyBtn = CreateDockTabButton(bottomDock.transform, "ArmyNavBtn", "Pasukan [M]", UiIconType.Sword, new Color(0.82f, 0.26f, 0.24f, 1f), font, out GameObject armyBadge);
            Button tradeBtn = CreateDockTabButton(bottomDock.transform, "TradingNavBtn", "Portal [T]", UiIconType.Portal, new Color(0.50f, 0.32f, 0.82f, 1f), font, out GameObject tradeBadge);
            Button saveBtn = CreateDockTabButton(bottomDock.transform, "SaveNavBtn", "Simpan [F5]", UiIconType.Save, new Color(0.46f, 0.34f, 0.22f, 1f), font, out GameObject saveBadge);
            saveBadge.SetActive(false);

            // 4b. PC KEYBOARD & MOUSE CONTROLS GUIDE BAR (Pojok Kanan Bawah)
            GameObject pcGuide = CreateSlicedPanel(canvasGo.transform, "PcControlsGuide", ProceduralUISpriteFactory.GetDarkGlassHudSprite(), Color.white);
            RectTransform pcGuideRt = pcGuide.GetComponent<RectTransform>();
            pcGuideRt.anchorMin = new Vector2(1f, 0f);
            pcGuideRt.anchorMax = new Vector2(1f, 0f);
            pcGuideRt.pivot = new Vector2(1f, 0f);
            pcGuideRt.anchoredPosition = new Vector2(-16f, 12f);
            pcGuideRt.sizeDelta = new Vector2(490f, 58f);
            CreateShadowedText(
                pcGuide.transform,
                "GuideText",
                "WASD / Klik-Kanan: Kamera  •  Q/E: Putar  •  [G]: Tambang & Tempa\n[I]: Gudang  •  [P / F1-F3]: Waktu  •  Shift+Klik: Bangun Beruntun",
                12,
                new Color(0.99f, 0.94f, 0.80f, 1f),
                TextAnchor.MiddleCenter,
                font,
                8f);

            // 5. MODAL BACKDROP DIMMER
            GameObject backdropGo = new GameObject("PopupBackdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            backdropGo.transform.SetParent(canvasGo.transform, false);
            RectTransform bdRt = backdropGo.GetComponent<RectTransform>();
            bdRt.anchorMin = Vector2.zero;
            bdRt.anchorMax = Vector2.one;
            bdRt.offsetMin = Vector2.zero;
            bdRt.offsetMax = Vector2.zero;
            backdropGo.GetComponent<Image>().color = new Color(0.05f, 0.03f, 0.02f, 0.64f);
            Button backdropBtn = backdropGo.GetComponent<Button>();

            // 6. ROYAL WALNUT & GOLD INNER STRATEGY DASHBOARD WINDOW (Crisp 1380x860 @ 1080p)
            GameObject popupRoot = CreateSlicedPanel(canvasGo.transform, "PopupRootPanel", ProceduralUISpriteFactory.GetWoodWindowSprite(), Color.white);
            RectTransform popupRt = popupRoot.GetComponent<RectTransform>();
            popupRt.anchorMin = new Vector2(0.5f, 0.5f);
            popupRt.anchorMax = new Vector2(0.5f, 0.5f);
            popupRt.pivot = new Vector2(0.5f, 0.5f);
            popupRt.anchoredPosition = new Vector2(0f, 6f);
            popupRt.sizeDelta = new Vector2(1380f, 860f);

            VerticalLayoutGroup popupVlg = popupRoot.AddComponent<VerticalLayoutGroup>();
            popupVlg.padding = new RectOffset(26, 26, 22, 24);
            popupVlg.spacing = 10f;
            popupVlg.childControlWidth = true;
            popupVlg.childControlHeight = true;
            popupVlg.childForceExpandWidth = true;
            popupVlg.childForceExpandHeight = false;

            // Warm Royal Terracotta/Gold Header Ribbon
            GameObject headerBar = CreateSlicedPanel(popupRoot.transform, "HeaderRibbon", ProceduralUISpriteFactory.GetPlayStoreButtonSprite(), new Color(0.82f, 0.38f, 0.16f, 1f));
            LayoutElement headerLe = headerBar.AddComponent<LayoutElement>();
            headerLe.minHeight = 56f;
            HorizontalLayoutGroup headerHlg = headerBar.AddComponent<HorizontalLayoutGroup>();
            headerHlg.padding = new RectOffset(18, 12, 6, 8);
            headerHlg.spacing = 12f;
            headerHlg.childAlignment = TextAnchor.MiddleCenter;
            headerHlg.childControlWidth = true;
            headerHlg.childControlHeight = true;
            headerHlg.childForceExpandWidth = false;

            GameObject titleGo = new GameObject("PopupTitleText", typeof(RectTransform), typeof(LayoutElement));
            titleGo.transform.SetParent(headerBar.transform, false);
            titleGo.GetComponent<LayoutElement>().flexibleWidth = 1f;
            Text popupTitleTxt = titleGo.AddComponent<Text>();
            popupTitleTxt.font = font;
            popupTitleTxt.fontSize = 23;
            popupTitleTxt.fontStyle = FontStyle.Bold;
            popupTitleTxt.color = new Color(1f, 0.98f, 0.90f, 1f);
            popupTitleTxt.alignment = TextAnchor.MiddleLeft;
            popupTitleTxt.text = "Panel Kerajaan";
            Shadow titleShadow = titleGo.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0.18f, 0.06f, 0.01f, 0.85f);
            titleShadow.effectDistance = new Vector2(1f, -1f);

            Button closeBtn = CreatePlayStoreButton(headerBar.transform, "CloseBtn", "✕", new Color(0.88f, 0.24f, 0.22f, 1f), 52f, font, out _);

            // Obsidian-Gold Info Strip
            GameObject liveStatusBox = CreateSlicedPanel(popupRoot.transform, "LiveStatusBox", ProceduralUISpriteFactory.GetDarkGlassHudSprite(), Color.white);
            LayoutElement liveLe = liveStatusBox.AddComponent<LayoutElement>();
            liveLe.minHeight = 56f;
            Text popupLiveTxt = CreateShadowedText(liveStatusBox.transform, "LiveStatusText", "Status", 15, new Color(1f, 0.96f, 0.84f, 1f), TextAnchor.MiddleLeft, font, 16f);

            // ScrollView for dynamic parchment cards & 2-column grids
            GameObject scrollGo = CreateSlicedPanel(popupRoot.transform, "PopupScrollView", ProceduralUISpriteFactory.GetRoundedRectSprite(), new Color(0.92f, 0.86f, 0.75f, 0.92f));
            ScrollRect scrollRect = scrollGo.AddComponent<ScrollRect>();
            LayoutElement scrollLe = scrollGo.AddComponent<LayoutElement>();
            scrollLe.flexibleHeight = 1f;
            scrollLe.minHeight = 520f;

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewport.transform.SetParent(scrollGo.transform, false);
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.01f);
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(6f, 6f);
            vpRt.offsetMax = new Vector2(-6f, -6f);

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = Vector2.zero;

            VerticalLayoutGroup contentVlg = content.GetComponent<VerticalLayoutGroup>();
            contentVlg.padding = new RectOffset(12, 12, 10, 16);
            contentVlg.spacing = 9f;
            contentVlg.childControlWidth = true;
            contentVlg.childControlHeight = true;
            contentVlg.childForceExpandWidth = true;
            contentVlg.childForceExpandHeight = false;

            ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.viewport = vpRt;
            scrollRect.content = contentRt;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.scrollSensitivity = 38f;

            // Wire all SerializedFields on UIManager
            SerializedObject soUi = new SerializedObject(uiManager);
            soUi.FindProperty("coinsText").objectReferenceValue = coinsTxt;
            soUi.FindProperty("gemsText").objectReferenceValue = gemsTxt;
            soUi.FindProperty("citadelText").objectReferenceValue = citadelTxt;
            soUi.FindProperty("populationText").objectReferenceValue = popTxt;
            soUi.FindProperty("siloText").objectReferenceValue = siloTxt;
            soUi.FindProperty("barnText").objectReferenceValue = barnTxt;
            soUi.FindProperty("armyPowerText").objectReferenceValue = armyTxt;

            soUi.FindProperty("xpFillImage").objectReferenceValue = xpFillImg;
            soUi.FindProperty("siloFillImage").objectReferenceValue = siloFillImg;
            soUi.FindProperty("barnFillImage").objectReferenceValue = barnFillImg;
            soUi.FindProperty("citadelCrestButton").objectReferenceValue = citadelCrestBtn;
            soUi.FindProperty("soundToggleButton").objectReferenceValue = soundBtn;
            soUi.FindProperty("soundToggleText").objectReferenceValue = soundTxt;

            soUi.FindProperty("toastBanner").objectReferenceValue = toastGo;
            soUi.FindProperty("toastText").objectReferenceValue = toastTxt;
            soUi.FindProperty("placementControlBar").objectReferenceValue = placeBar;
            soUi.FindProperty("placementHintText").objectReferenceValue = placeHintTxt;

            soUi.FindProperty("popupBackdrop").objectReferenceValue = backdropGo;
            soUi.FindProperty("popupBackdropButton").objectReferenceValue = backdropBtn;
            soUi.FindProperty("popupRootPanel").objectReferenceValue = popupRoot;
            soUi.FindProperty("popupTitleText").objectReferenceValue = popupTitleTxt;
            soUi.FindProperty("popupLiveStatusText").objectReferenceValue = popupLiveTxt;
            soUi.FindProperty("popupContentContainer").objectReferenceValue = content.transform;
            soUi.FindProperty("popupCloseButton").objectReferenceValue = closeBtn;

            soUi.FindProperty("farmNavButton").objectReferenceValue = farmBtn;
            soUi.FindProperty("buildNavButton").objectReferenceValue = buildBtn;
            soUi.FindProperty("forgeNavButton").objectReferenceValue = forgeBtn;
            soUi.FindProperty("civNavButton").objectReferenceValue = civBtn;
            soUi.FindProperty("armyNavButton").objectReferenceValue = armyBtn;
            soUi.FindProperty("tradingNavButton").objectReferenceValue = tradeBtn;
            soUi.FindProperty("saveNavButton").objectReferenceValue = saveBtn;

            soUi.FindProperty("farmAlertBadge").objectReferenceValue = farmBadge;
            soUi.FindProperty("civAlertBadge").objectReferenceValue = civBadge;
            soUi.FindProperty("armyAlertBadge").objectReferenceValue = armyBadge;
            soUi.FindProperty("tradingAlertBadge").objectReferenceValue = tradeBadge;

            soUi.FindProperty("rotatePlacementButton").objectReferenceValue = rotateBtn;
            soUi.FindProperty("confirmPlacementButton").objectReferenceValue = confirmBtn;
            soUi.FindProperty("cancelPlacementButton").objectReferenceValue = cancelBtn;
            soUi.FindProperty("uiFont").objectReferenceValue = font;
            soUi.ApplyModifiedPropertiesWithoutUndo();

            backdropGo.SetActive(false);
            popupRoot.SetActive(false);
            toastGo.SetActive(false);
            placeBar.SetActive(false);

            return canvasGo;
        }

        private static GameObject CreateSlicedPanel(Transform parent, string name, Sprite sprite, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            return go;
        }

        private static Text CreateIconResourcePill(
            Transform parent,
            string name,
            UiIconType iconType,
            Color badgeColor,
            string defaultVal,
            Color textColor,
            Font font,
            float flexWidth)
        {
            GameObject pill = CreateSlicedPanel(parent, name, ProceduralUISpriteFactory.GetDarkGlassHudSprite(), Color.white);
            LayoutElement le = pill.AddComponent<LayoutElement>();
            le.flexibleWidth = flexWidth;

            // Left circular HD 256x256 icon medallion
            GameObject med = new GameObject("Medallion", typeof(RectTransform), typeof(Image));
            med.transform.SetParent(pill.transform, false);
            RectTransform medRt = med.GetComponent<RectTransform>();
            medRt.anchorMin = new Vector2(0f, 0.5f);
            medRt.anchorMax = new Vector2(0f, 0.5f);
            medRt.pivot = new Vector2(0f, 0.5f);
            medRt.anchoredPosition = new Vector2(6f, 0f);
            medRt.sizeDelta = new Vector2(36f, 36f);
            Image medImg = med.GetComponent<Image>();
            medImg.sprite = ProceduralUISpriteFactory.GetCircleBadgeSprite();
            medImg.preserveAspect = true;
            medImg.color = badgeColor;

            GameObject ic = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            ic.transform.SetParent(med.transform, false);
            RectTransform icRt = ic.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.12f, 0.12f);
            icRt.anchorMax = new Vector2(0.88f, 0.88f);
            icRt.offsetMin = Vector2.zero;
            icRt.offsetMax = Vector2.zero;
            Image icImg = ic.GetComponent<Image>();
            icImg.sprite = ProceduralUISpriteFactory.GetIconSprite(iconType);
            icImg.preserveAspect = true;

            GameObject txtGo = new GameObject("ValueText", typeof(RectTransform));
            txtGo.transform.SetParent(pill.transform, false);
            RectTransform rt = txtGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(46f, 3f);
            rt.offsetMax = new Vector2(-8f, -3f);

            Text txt = txtGo.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = 15;
            txt.fontStyle = FontStyle.Bold;
            txt.color = textColor;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.text = defaultVal;

            Shadow sh = txtGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0.06f, 0.03f, 0.01f, 0.88f);
            sh.effectDistance = new Vector2(1f, -1f);
            return txt;
        }

        private static Text CreateBarResourcePill(
            Transform parent,
            string name,
            UiIconType iconType,
            Color badgeColor,
            string defaultVal,
            Color fillColor,
            Font font,
            float flexWidth,
            out Image fillImage,
            out Button optionalButton)
        {
            Text txt = CreateIconResourcePill(parent, name, iconType, badgeColor, defaultVal, Color.white, font, flexWidth);
            Transform pill = txt.transform.parent;
            txt.GetComponent<RectTransform>().offsetMin = new Vector2(46f, 11f);

            optionalButton = pill.gameObject.AddComponent<Button>();
            pill.gameObject.AddComponent<UIButtonJuice>();

            GameObject barBg = new GameObject("BarTrack", typeof(RectTransform), typeof(Image));
            barBg.transform.SetParent(pill, false);
            RectTransform barRt = barBg.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(1f, 0f);
            barRt.pivot = new Vector2(0.5f, 0f);
            barRt.anchoredPosition = new Vector2(18f, 6f);
            barRt.sizeDelta = new Vector2(-52f, 6f);
            barBg.GetComponent<Image>().color = new Color(0.06f, 0.04f, 0.02f, 0.90f);

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(barBg.transform, false);
            RectTransform fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;

            fillImage = fillGo.GetComponent<Image>();
            fillImage.sprite = ProceduralUISpriteFactory.GetWhiteSprite();
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillAmount = 0.25f;
            fillImage.color = fillColor;
            return txt;
        }

        private static Button CreateDockTabButton(
            Transform parent,
            string name,
            string label,
            UiIconType iconType,
            Color bgColor,
            Font font,
            out GameObject alertBadge)
        {
            GameObject go = CreateSlicedPanel(parent, name, ProceduralUISpriteFactory.GetPlayStoreButtonSprite(), bgColor);
            Button btn = go.AddComponent<Button>();
            go.AddComponent<UIButtonJuice>();
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;

            // High-Def 256x256 Icon on left
            GameObject ic = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            ic.transform.SetParent(go.transform, false);
            RectTransform icRt = ic.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0f, 0.5f);
            icRt.anchorMax = new Vector2(0f, 0.5f);
            icRt.pivot = new Vector2(0f, 0.5f);
            icRt.anchoredPosition = new Vector2(8f, 1f);
            icRt.sizeDelta = new Vector2(30f, 30f);
            Image icImg = ic.GetComponent<Image>();
            icImg.sprite = ProceduralUISpriteFactory.GetIconSprite(iconType);
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            // Crisp Pixel-Perfect Label
            GameObject txtGo = new GameObject("Label", typeof(RectTransform));
            txtGo.transform.SetParent(go.transform, false);
            RectTransform txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(40f, 4f);
            txtRt.offsetMax = new Vector2(-6f, -3f);

            Text txt = txtGo.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = 14;
            txt.fontStyle = FontStyle.Bold;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.text = label;
            txt.raycastTarget = false;

            Shadow sh = txtGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0.12f, 0.05f, 0.01f, 0.85f);
            sh.effectDistance = new Vector2(1f, -1f);

            // Red Notification Dot (!) in top-right corner
            alertBadge = new GameObject("AlertBadge", typeof(RectTransform), typeof(Image));
            alertBadge.transform.SetParent(go.transform, false);
            RectTransform bRt = alertBadge.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(1f, 1f);
            bRt.anchorMax = new Vector2(1f, 1f);
            bRt.pivot = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = new Vector2(-8f, -6f);
            bRt.sizeDelta = new Vector2(24f, 24f);
            Image bImg = alertBadge.GetComponent<Image>();
            bImg.sprite = ProceduralUISpriteFactory.GetCircleBadgeSprite();
            bImg.color = new Color(0.95f, 0.20f, 0.18f, 1f);
            bImg.raycastTarget = false;

            CreateShadowedText(alertBadge.transform, "Bang", "!", 14, Color.white, TextAnchor.MiddleCenter, font, 0f);
            alertBadge.SetActive(false);

            return btn;
        }

        private static Button CreatePlayStoreButton(Transform parent, string name, string label, Color bgColor, float fixedWidth, Font font, out Text labelOut)
        {
            GameObject go = CreateSlicedPanel(parent, name, ProceduralUISpriteFactory.GetPlayStoreButtonSprite(), bgColor);
            Button btn = go.AddComponent<Button>();
            go.AddComponent<UIButtonJuice>();
            LayoutElement le = go.AddComponent<LayoutElement>();
            if (fixedWidth > 0f)
            {
                le.minWidth = fixedWidth;
                le.preferredWidth = fixedWidth;
                le.flexibleWidth = 0f;
            }
            else
            {
                le.flexibleWidth = 1f;
            }

            labelOut = CreateShadowedText(go.transform, "Text", label, 15, Color.white, TextAnchor.MiddleCenter, font, 8f);
            return btn;
        }

        private static Text CreateShadowedText(Transform parent, string name, string content, int fontSize, Color color, TextAnchor align, Font font, float padX = 6f)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, 2f);
            rt.offsetMax = new Vector2(-padX, -2f);

            Text txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.color = color;
            txt.alignment = align;
            txt.text = content;
            txt.raycastTarget = false;

            Shadow sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0.10f, 0.05f, 0.02f, 0.85f);
            sh.effectDistance = new Vector2(1f, -1f);
            return txt;
        }

        #endregion

        #region Inspector Config & Helpers

        private static void ConfigureCameraInspector(IsometricCameraController camController, Camera mainCam, GridManager gridManager)
        {
            SerializedObject so = new SerializedObject(camController);
            so.FindProperty("targetCamera").objectReferenceValue = mainCam;
            so.FindProperty("gridManager").objectReferenceValue = gridManager;
            so.FindProperty("autoSyncBoundsFromGrid").boolValue = true;
            so.FindProperty("defaultCameraDistance").floatValue = 82f;
            so.FindProperty("boundsPadding").floatValue = 12f;
            so.FindProperty("minZoom").floatValue = 3.5f;
            so.FindProperty("maxZoom").floatValue = 128f;
            so.FindProperty("mouseScrollZoomSpeed").floatValue = 2.8f;
            so.FindProperty("keyboardPanSpeed").floatValue = 36f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureGridInspector(
            GridManager gridManager,
            Camera mainCam,
            IsometricCameraController camController,
            Transform placedParent,
            PlaceableObject[] allBuildable)
        {
            SerializedObject so = new SerializedObject(gridManager);
            so.FindProperty("gridWidth").intValue = 48;
            so.FindProperty("gridHeight").intValue = 48;
            so.FindProperty("cellSize").floatValue = 1f;
            so.FindProperty("gridOrigin").vector3Value = Vector3.zero;
            so.FindProperty("buildableMinXZ").vector2Value = new Vector2(-440f, -430f);
            so.FindProperty("buildableMaxXZ").vector2Value = new Vector2(568f, 578f);
            so.FindProperty("maxAllowedSlopeDegrees").floatValue = 34f;
            so.FindProperty("maxBuildingHeightDrop").floatValue = 2.85f;
            so.FindProperty("maxCropHeightDrop").floatValue = 1.65f;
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

        internal static void ConfigureSaveSystemInspector(
            SaveSystem saveSystem,
            InventoryManager inventoryManager,
            GridManager gridManager,
            PlaceableObject cropPlotPrefab)
        {
            SerializedObject so = new SerializedObject(saveSystem);
            so.FindProperty("inventoryManager").objectReferenceValue = inventoryManager;
            so.FindProperty("gridManager").objectReferenceValue = gridManager;
            so.FindProperty("cropPlotPrefab").objectReferenceValue = cropPlotPrefab;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void ConfigureCivilizationInspector(CivilizationManager civManager, GridManager gridManager)
        {
            SerializedObject so = new SerializedObject(civManager);
            so.FindProperty("gridManager").objectReferenceValue = gridManager;
            so.FindProperty("enforceBuildCostsAndCaps").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void ConfigureLandExpansionInspector(LandExpansion landExpansion, GridManager gridManager, Transform barriersParent)
        {
            SerializedObject so = new SerializedObject(landExpansion);
            so.FindProperty("gridManager").objectReferenceValue = gridManager;
            so.FindProperty("barriersParent").objectReferenceValue = barriersParent;
            so.FindProperty("createFallbackBarrierVisuals").boolValue = true;
            so.FindProperty("lockedBarrierColor").colorValue = new Color(0.24f, 0.44f, 0.28f, 0.34f);
            so.FindProperty("zones").ClearArray();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureVillageLifeInspector(VillageLifeController villageLife)
        {
            if (villageLife == null)
            {
                return;
            }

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

            string[] creaturePaths =
            {
                "Assets/Art/Creatures/FantasyCreatures/creature_feather_gryphon.glb",
                "Assets/Art/Creatures/FantasyCreatures/creature_mooncalf.glb",
                "Assets/Art/Creatures/FantasyCreatures/creature_sylvan_stag.glb",
                "Assets/Art/Creatures/FantasyCreatures/creature_aether_tortoise.glb"
            };

            SerializedObject so = new SerializedObject(villageLife);
            SerializedProperty modelsProp = so.FindProperty("villagerModelPrefabs");
            if (modelsProp != null)
            {
                modelsProp.ClearArray();
                int idx = 0;
                for (int i = 0; i < villagerPaths.Length; i++)
                {
                    GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(villagerPaths[i]);
                    if (model != null)
                    {
                        modelsProp.InsertArrayElementAtIndex(idx);
                        modelsProp.GetArrayElementAtIndex(idx++).objectReferenceValue = model;
                    }
                }
            }

            SerializedProperty creaturesProp = so.FindProperty("creatureModelPrefabs");
            if (creaturesProp != null)
            {
                creaturesProp.ClearArray();
                int cIdx = 0;
                for (int i = 0; i < creaturePaths.Length; i++)
                {
                    GameObject cModel = AssetDatabase.LoadAssetAtPath<GameObject>(creaturePaths[i]);
                    if (cModel != null)
                    {
                        creaturesProp.InsertArrayElementAtIndex(cIdx);
                        creaturesProp.GetArrayElementAtIndex(cIdx++).objectReferenceValue = cModel;
                    }
                }
            }

            SerializedProperty countProp = so.FindProperty("villagerCount");
            if (countProp != null)
            {
                countProp.intValue = 18;
            }

            SerializedProperty scaleProp = so.FindProperty("villagerVisualScale");
            if (scaleProp != null)
            {
                scaleProp.floatValue = 0.50f;
            }

            SerializedProperty varyProp = so.FindProperty("varyTunicColors");
            if (varyProp != null)
            {
                varyProp.boolValue = true;
            }

            SerializedProperty spawnCreaturesProp = so.FindProperty("spawnFantasyCreatures");
            if (spawnCreaturesProp != null)
            {
                spawnCreaturesProp.boolValue = true;
            }

            SerializedProperty creatureScaleProp = so.FindProperty("creatureVisualScale");
            if (creatureScaleProp != null)
            {
                creatureScaleProp.floatValue = 0.68f;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string parent, string folderName)
        {
            string fullPath = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(fullPath))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }

        private static GameObject FindOrCreateRootObject(string objectName)
        {
            GameObject existing = GameObject.Find(objectName);
            return existing != null ? existing : new GameObject(objectName);
        }

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            return comp != null ? comp : go.AddComponent<T>();
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(parent.GetChild(i).gameObject);
            }
        }

        private static void EnsurePrimitiveMeshOnObject(GameObject target, PrimitiveType primitiveType, Material material)
        {
            GameObject temp = GameObject.CreatePrimitive(primitiveType);

            MeshFilter srcFilter = temp.GetComponent<MeshFilter>();
            MeshFilter dstFilter = GetOrAddComponent<MeshFilter>(target);
            dstFilter.sharedMesh = srcFilter.sharedMesh;

            MeshRenderer dstRenderer = GetOrAddComponent<MeshRenderer>(target);
            dstRenderer.sharedMaterial = material;

            if (target.GetComponent<Collider>() == null)
            {
                MeshCollider mc = target.AddComponent<MeshCollider>();
                mc.sharedMesh = srcFilter.sharedMesh;
            }

            Object.DestroyImmediate(temp);
        }

        #endregion
    }
}
