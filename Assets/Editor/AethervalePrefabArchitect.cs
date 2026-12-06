using Aethervale.Army;
using Aethervale.Civilization;
using Aethervale.Farming;
using Aethervale.Grid;
using Aethervale.Production;
using Aethervale.Trading;
using Aethervale.Visuals;
using UnityEditor;
using UnityEngine;

namespace Aethervale.EditorTools
{
    /// <summary>
    /// Arsitek Prefab Bangunan Abad Pertengahan Detail Tinggi:
    /// - Menggunakan 6 tekstur prosedural medieval (Sirap Tanah Liat, Batu Pahat, Plester Kapur, Kayu Ek, Kaca Timah, Dedaunan).
    /// - Struktur khas rumah medieval Eropa: Lantai dasar batu pahat, lantai 2 menjorok (jettied overhang) ditopang siku kayu (corbels),
    ///   rangka kayu silang diagonal (fachwerk), jendela atap dormer, papan lis atap (bargeboards), daun jendela kayu, kanopi pintu,
    ///   cerobong batu berpipa tanah liat, tumpukan kayu bakar, tong kayu, serta benteng kastil bermenara sudut!
    /// </summary>
    public static class AethervalePrefabArchitect
    {
        private const string MaterialsFolder = "Assets/Data/Materials";
        private const string MeshesFolder = "Assets/Data/Meshes";

        public class PaletteMaterials
        {
            public Material grassMain;
            public Material grassHillLight;
            public Material grassHillDeep;
            public Material dirtPath;
            public Material cobbleStone;
            public Material riverWater;
            public Material soilRich;
            public Material creamPlaster;
            public Material warmStone;
            public Material slateStone;
            public Material citadelMarble;
            public Material darkTimber;
            public Material birchBark;
            public Material herringboneBrick;
            public Material terracottaRoof;
            public Material terracottaDeep;
            public Material slateBlueRoof;
            public Material mossTealRoof;
            public Material copperPatinaRoof;
            public Material royalGold;
            public Material windowWarmGlow;
            public Material emberGlow;
            public Material aetherCyanGlow;
            public Material potionEmeraldGlow;
            public Material bannerCrimson;
            public Material bannerRoyalBlue;
            public Material sailCanvas;
            public Material foliageBright;
            public Material foliageMid;
            public Material foliageDeep;
            public Material windBlessedCyanFoliage;
            public Material foliageAutumnGold;
            public Material foliageSakuraPink;
            public Material pineNeedleDeep;
            public Material pineNeedleFrost;
            public Material wildGrassCutout;
            public Material steppeReedsCutout;
            public Material orangeLichenRock;
            public Material terracottaMesaRock;
            public Material bleachedDriftwood;
            public Material courtyardFlagstone;
            public Material planedOak;
            public Material pastelRoseRoof;
            public Material ochreAmberRoof;
            public Material sageStripedAwning;
            public Material terracottaStripedAwning;
            public Material cropSprout;
            public Material cropGoldenWheat;
            public Material flowerYellow;
            public Material flowerBlue;
            public Material flowerCoral;
        }

        public class SharedProceduralMeshes
        {
            public Mesh smoothChamferBox;
            public Mesh plinth1x1;
            public Mesh plinth2x2;
            public Mesh plinth3x2;
            public Mesh plinth3x3;
            public Mesh plinth4x3;
            public Mesh plinth4x4;

            public Mesh roofGable2x2;
            public Mesh roofGableSmall;
            public Mesh roofGableDormer;
            public Mesh roofGable3x2;
            public Mesh roofGable3x3;
            public Mesh roofGable4x3;
            public Mesh roofGableCitadel;
            public Mesh roofSpire4;
            public Mesh roofSpire8;
            public Mesh roofWitchSpire12;
            public Mesh roofBellcast2x2;
            public Mesh roofBellcast3x2;
            public Mesh roofBellcast4x4;
            public Mesh stoneArchSmall;
            public Mesh stoneArchGrand;
            public Mesh octagonalTower;
            public Mesh storefrontAwningWide;
            public Mesh storefrontAwningCompact;
            public Mesh canalBridgeArch;
        }

        private const string Bg3ArchTexDir = "Assets/BG3_VerticalSlice/Textures/PropsAndArch";
        private const string Bg3TerrainTexDir = "Assets/BG3_VerticalSlice/Textures/Terrain";
        private const string Bg3FoliageTexDir = "Assets/BG3_VerticalSlice/Textures/Foliage";
        private const string Bg3TimberCottageGlb = "Assets/Art/BG3_HeroAssets/bg3_timber_cottage.glb";
        private const string Bg3RuinedArchwayGlb = "Assets/Art/BG3_HeroAssets/bg3_ruined_archway.glb";
        private const string Bg3WaystoneGlb = "Assets/Art/BG3_HeroAssets/bg3_mossy_waystone.glb";
        private const string Bg3WatchtowerGlb = "Assets/Art/Buildings/BG3_TestWatchtower/bg3_stone_watchtower.glb";
        private const string CanalWatermillBakeryGlb = "Assets/Art/Buildings/canal_watermill_bakery.glb";
        private const string ApothecaryConservatoryGlb = "Assets/Art/Buildings/apothecary_conservatory.glb";
        private const string AetherBeastSanctuaryGlb = "Assets/Art/Buildings/aether_beast_sanctuary.glb";
        private const string ScholarsRelicArchiveGlb = "Assets/Art/Buildings/scholars_relic_archive.glb";

        public static PaletteMaterials CreateOrUpdatePalette()
        {
            EnsureFolder("Assets", "Data");
            EnsureFolder("Assets/Data", "Materials");
            EnsureBg3PbrTextureImporters();

            ProceduralTextureGenerator.MedievalTextureSet tex = ProceduralTextureGenerator.GenerateOrLoadAll();

            Shader toon = Shader.Find("Aethervale/StylizedPastoralToon")
                       ?? Shader.Find("Universal Render Pipeline/Lit")
                       ?? Shader.Find("Standard");

            Shader crispFoliage = Shader.Find("Aethervale/StylizedCrispFoliage") ?? toon;

            // Load Real 2K Poly Haven Photogrammetry PBR Sets (Baldur's Gate 3 AAA Material Quality!)
            PbrTexSet castleStone = LoadArchPbr("Arch_CastleStone");
            PbrTexSet darkOak     = LoadArchPbr("Arch_DarkOak");
            PbrTexSet slateRoof   = LoadArchPbr("Arch_SlateClayRoof");
            PbrTexSet firBark     = LoadFoliagePbr("FirBark");
            PbrTexSet cobble      = LoadTerrainPbr("T3_MedievalCobble");
            PbrTexSet mudLoam     = LoadTerrainPbr("T1_MudLeavesRoad");
            PbrTexSet forestFloor = LoadTerrainPbr("T0_ForestFloor");
            PbrTexSet cliffRock   = LoadTerrainPbr("T2_CliffRock");

            PaletteMaterials p = new PaletteMaterials
            {
                // Ground & Village Floors (synced 100% with 2K PBR Terrain!)
                grassMain          = SavePbrMat("Ground_Grass", toon, new Color(0.68f, 0.76f, 0.56f), forestFloor, new Vector2(1.4f, 1.4f), 0.18f, 0f, 1.15f),
                grassHillLight     = SavePbrMat("Hill_GrassLight", toon, new Color(0.74f, 0.80f, 0.58f), forestFloor, new Vector2(1.4f, 1.4f), 0.18f, 0f, 1.15f),
                grassHillDeep      = SavePbrMat("Hill_GrassDeep", toon, new Color(0.52f, 0.62f, 0.44f), forestFloor, new Vector2(1.4f, 1.4f), 0.16f, 0f, 1.20f),
                dirtPath           = SavePbrMat("Village_DirtPath", toon, new Color(0.76f, 0.70f, 0.60f), mudLoam, new Vector2(1.6f, 1.6f), 0.24f, 0f, 1.25f),
                cobbleStone        = SavePbrMat("Village_Cobble", toon, new Color(0.84f, 0.81f, 0.76f), cobble, new Vector2(1.5f, 1.5f), 0.30f, 0f, 1.35f, groundMoss: 0.42f),
                courtyardFlagstone = SavePbrMat("Village_CourtyardFlagstone", toon, new Color(0.86f, 0.83f, 0.77f), cobble, new Vector2(1.4f, 1.4f), 0.28f, 0f, 1.35f, groundMoss: 0.28f),
                riverWater         = SaveMat("River_AzureWater", toon, new Color(0.14f, 0.26f, 0.28f), new Color(0.08f, 0.18f, 0.22f), null, Vector2.one, new Color(0.02f, 0.06f, 0.08f)),
                soilRich           = SavePbrMat("CropPlot_Soil", toon, new Color(0.56f, 0.46f, 0.36f), mudLoam, new Vector2(1.8f, 1.8f), 0.20f, 0f, 1.30f),

                // BG3 Weathered Medieval Masonry, Aged Plaster & Dark Oak Timber (ZERO glossy cartoon white!)
                creamPlaster       = SavePbrMat("Cottage_Wall", toon, new Color(0.74f, 0.69f, 0.60f), castleStone, new Vector2(1.1f, 1.1f), 0.16f, 0f, 0.45f, overrideAlbedo: tex.agedPlaster),
                warmStone          = SavePbrMat("ManaBakery_Stone", toon, new Color(0.82f, 0.78f, 0.71f), castleStone, new Vector2(1.5f, 1.3f), 0.26f, 0f, 1.35f, groundMoss: 0.35f),
                slateStone         = SavePbrMat("RunicForge_Slate", toon, new Color(0.58f, 0.59f, 0.60f), cliffRock, new Vector2(1.5f, 1.5f), 0.28f, 0f, 1.40f, groundMoss: 0.52f),
                citadelMarble      = SavePbrMat("Citadel_Marble", toon, new Color(0.78f, 0.76f, 0.72f), castleStone, new Vector2(1.6f, 1.5f), 0.32f, 0f, 1.30f, groundMoss: 0.22f),
                darkTimber         = SavePbrMat("Timber_DarkOak", toon, new Color(0.58f, 0.46f, 0.36f), darkOak, new Vector2(1.3f, 1.6f), 0.26f, 0f, 1.30f),
                planedOak          = SavePbrMat("Timber_PlanedOakWarm", toon, new Color(0.72f, 0.58f, 0.44f), darkOak, new Vector2(1.4f, 1.4f), 0.28f, 0f, 1.20f),
                birchBark          = SavePbrMat("Timber_SilverBirch", toon, new Color(0.76f, 0.72f, 0.66f), firBark, new Vector2(1.4f, 2.0f), 0.22f, 0f, 1.30f),
                herringboneBrick   = SavePbrMat("Wall_WarmBrick", toon, new Color(0.68f, 0.44f, 0.34f), castleStone, new Vector2(1.8f, 1.6f), 0.24f, 0f, 1.35f, groundMoss: 0.25f),

                // BG3 Authentic Slate, Aged Terracotta & Weathered Verdigris Roofs (NO neon pink/cyan/toy red!)
                terracottaRoof     = SavePbrMat("ManaBakery_Roof", toon, new Color(0.72f, 0.44f, 0.34f), slateRoof, new Vector2(1.4f, 1.4f), 0.34f, 0f, 1.40f),
                terracottaDeep     = SavePbrMat("Cottage_Roof", toon, new Color(0.58f, 0.35f, 0.28f), slateRoof, new Vector2(1.4f, 1.4f), 0.34f, 0f, 1.40f),
                pastelRoseRoof     = SavePbrMat("Workshop_PastelRoseRoof", toon, new Color(0.64f, 0.48f, 0.40f), slateRoof, new Vector2(1.4f, 1.4f), 0.32f, 0f, 1.40f),
                ochreAmberRoof     = SavePbrMat("Manor_OchreAmberRoof", toon, new Color(0.68f, 0.54f, 0.36f), slateRoof, new Vector2(1.4f, 1.4f), 0.34f, 0f, 1.40f),
                slateBlueRoof      = SavePbrMat("QuietTown_SlateBlueRoof", toon, new Color(0.42f, 0.48f, 0.54f), slateRoof, new Vector2(1.4f, 1.4f), 0.38f, 0f, 1.40f),
                mossTealRoof       = SavePbrMat("Apothecary_Roof", toon, new Color(0.38f, 0.48f, 0.42f), slateRoof, new Vector2(1.4f, 1.4f), 0.34f, 0f, 1.40f, groundMoss: 0.35f),
                copperPatinaRoof   = SavePbrMat("Royal_CopperPatina", toon, new Color(0.38f, 0.54f, 0.48f), slateRoof, new Vector2(1.4f, 1.4f), 0.44f, 0.38f, 1.25f),
                sageStripedAwning  = SaveMat("Awning_SageStriped", toon, new Color(0.46f, 0.54f, 0.46f), new Color(0.28f, 0.34f, 0.32f), tex.stripedAwning, new Vector2(1.2f, 1.0f)),
                terracottaStripedAwning = SaveMat("Awning_TerracottaStriped", toon, new Color(0.66f, 0.38f, 0.28f), new Color(0.40f, 0.24f, 0.22f), tex.stripedAwning, new Vector2(1.2f, 1.0f)),
                royalGold          = SaveMat("Citadel_Spire", toon, new Color(0.78f, 0.62f, 0.28f), new Color(0.48f, 0.38f, 0.20f), null, Vector2.one, new Color(0.06f, 0.04f, 0.01f), metallic: 0.85f, smoothness: 0.68f),

                // Warm Candlelit Windows, Forge Embers & Arcane Runic Accents
                windowWarmGlow     = SaveMat("Window_WarmGlow", toon, new Color(0.95f, 0.76f, 0.42f), Color.white, tex.leadedWindow, Vector2.one, new Color(0.95f, 0.58f, 0.18f)),
                emberGlow          = SaveMat("RunicForge_Ember", toon, new Color(0.92f, 0.38f, 0.10f), Color.white, null, Vector2.one, new Color(1.65f, 0.48f, 0.08f)),
                aetherCyanGlow     = SaveMat("Portal_AetherCore", toon, new Color(0.22f, 0.62f, 0.78f), Color.white, null, Vector2.one, new Color(0.35f, 0.92f, 1.25f)),
                potionEmeraldGlow  = SaveMat("Potion_EmeraldGlow", toon, new Color(0.24f, 0.68f, 0.42f), Color.white, null, Vector2.one, new Color(0.22f, 0.75f, 0.38f)),

                bannerCrimson      = SaveMat("Barracks_Banner", toon, new Color(0.56f, 0.16f, 0.15f), new Color(0.32f, 0.12f, 0.14f), tex.agedPlaster, Vector2.one, default, 0.04f, 3.0f),
                bannerRoyalBlue    = SaveMat("Citadel_BannerBlue", toon, new Color(0.18f, 0.30f, 0.48f), new Color(0.14f, 0.20f, 0.34f), tex.agedPlaster, Vector2.one, default, 0.04f, 2.8f),
                sailCanvas         = SaveMat("Windmill_SailCanvas", toon, new Color(0.76f, 0.72f, 0.62f), new Color(0.48f, 0.46f, 0.44f), tex.agedPlaster, Vector2.one),

                // Grounded Baldur's Gate 3 Act 1 Wilderness Foliage Palette (ZERO neon lime / bubblegum pink!)
                foliageBright          = SaveCrispFoliageMat("Foliage_Bright", crispFoliage, new Color(0.36f, 0.46f, 0.22f), new Color(0.14f, 0.22f, 0.10f), new Color(0.54f, 0.64f, 0.26f), tex.broadleafCutout512, 0.05f),
                foliageMid             = SaveCrispFoliageMat("Foliage_Mid", crispFoliage, new Color(0.26f, 0.38f, 0.18f), new Color(0.10f, 0.18f, 0.09f), new Color(0.44f, 0.56f, 0.22f), tex.broadleafCutout512, 0.045f),
                foliageDeep            = SaveCrispFoliageMat("Foliage_Deep", crispFoliage, new Color(0.18f, 0.28f, 0.15f), new Color(0.08f, 0.14f, 0.08f), new Color(0.32f, 0.44f, 0.19f), tex.broadleafCutout512, 0.035f),
                windBlessedCyanFoliage = SaveCrispFoliageMat("Foliage_WindBlessedCyan", crispFoliage, new Color(0.24f, 0.40f, 0.36f), new Color(0.10f, 0.20f, 0.20f), new Color(0.36f, 0.56f, 0.48f), tex.broadleafCutout512, 0.050f),
                foliageAutumnGold      = SaveCrispFoliageMat("Foliage_AutumnGold", crispFoliage, new Color(0.66f, 0.42f, 0.16f), new Color(0.36f, 0.18f, 0.07f), new Color(0.82f, 0.58f, 0.22f), tex.broadleafCutout512, 0.05f),
                foliageSakuraPink      = SaveCrispFoliageMat("Foliage_SakuraBlossom", crispFoliage, new Color(0.62f, 0.34f, 0.22f), new Color(0.34f, 0.16f, 0.10f), new Color(0.76f, 0.46f, 0.26f), tex.broadleafCutout512, 0.05f),
                pineNeedleDeep         = SaveCrispFoliageMat("Foliage_PineNeedlesDeep", crispFoliage, new Color(0.22f, 0.32f, 0.18f), new Color(0.08f, 0.14f, 0.09f), new Color(0.36f, 0.48f, 0.22f), tex.coniferCutout512, 0.035f),
                pineNeedleFrost        = SaveCrispFoliageMat("Foliage_PineNeedlesFrost", crispFoliage, new Color(0.26f, 0.38f, 0.28f), new Color(0.11f, 0.18f, 0.14f), new Color(0.40f, 0.54f, 0.36f), tex.coniferCutout512, 0.035f),
                wildGrassCutout        = SaveCrispFoliageMat("Flora_WildGrassButtercup", crispFoliage, new Color(0.38f, 0.48f, 0.22f), new Color(0.16f, 0.24f, 0.10f), new Color(0.58f, 0.66f, 0.26f), tex.wildGrassButtercup512, 0.060f),
                steppeReedsCutout      = SaveCrispFoliageMat("Flora_SteppeReeds", crispFoliage, new Color(0.56f, 0.52f, 0.26f), new Color(0.32f, 0.28f, 0.14f), new Color(0.72f, 0.64f, 0.32f), tex.steppeReeds512, 0.065f),
                orangeLichenRock       = SavePbrMat("Rock_OrangeCoastalLichen", toon, new Color(0.72f, 0.54f, 0.36f), cliffRock, new Vector2(1.6f, 1.6f), 0.24f, 0f, 1.45f, groundMoss: 0.48f),
                terracottaMesaRock     = SavePbrMat("Rock_TerracottaMesa", toon, new Color(0.70f, 0.46f, 0.34f), cliffRock, new Vector2(1.8f, 1.8f), 0.24f, 0f, 1.45f, groundMoss: 0.25f),
                bleachedDriftwood      = SavePbrMat("Wood_BleachedDriftwood", toon, new Color(0.62f, 0.56f, 0.48f), firBark, new Vector2(1.5f, 2.0f), 0.22f, 0f, 1.35f),

                cropSprout             = SaveMat("Crop_SproutGreen", toon, new Color(0.34f, 0.52f, 0.22f), new Color(0.20f, 0.34f, 0.16f), tex.foliageLeaves, Vector2.one, default, 0.05f, 2.6f),
                cropGoldenWheat        = SaveMat("Crop_GoldenReady", toon, new Color(0.78f, 0.62f, 0.24f), new Color(0.52f, 0.40f, 0.16f), null, Vector2.one, new Color(0.05f, 0.03f, 0.01f), 0.06f, 2.6f),

                flowerYellow           = SaveMat("Flower_Yellow", toon, new Color(0.84f, 0.70f, 0.24f), Color.white, null, Vector2.one, default, 0.035f, 2.5f),
                flowerBlue             = SaveMat("Flower_SkyBlue", toon, new Color(0.38f, 0.52f, 0.74f), Color.white, null, Vector2.one, default, 0.035f, 2.5f),
                flowerCoral            = SaveMat("Flower_Coral", toon, new Color(0.76f, 0.38f, 0.30f), Color.white, null, Vector2.one, default, 0.035f, 2.5f)
            };

            SavePbrMat("Barracks_Fort", toon, new Color(0.72f, 0.69f, 0.64f), castleStone, new Vector2(1.8f, 1.8f), 0.28f, 0f, 1.40f, groundMoss: 0.38f);
            SavePbrMat("Portal_Obsidian", toon, new Color(0.46f, 0.46f, 0.50f), cliffRock, new Vector2(1.8f, 1.8f), 0.36f, 0.12f, 1.45f, groundMoss: 0.45f);

            return p;
        }

        private static Mesh _cachedSmoothBoxMesh;

        public static SharedProceduralMeshes CreateOrUpdateMeshes()
        {
            EnsureFolder("Assets", "Data");
            EnsureFolder("Assets/Data", "Meshes");

            _cachedSmoothBoxMesh = SaveMeshAsset("SmoothChamferBox_Unit", ProceduralMeshBuilder.CreateSmoothChamferedBoxMesh(Vector3.one, 0.048f));

            return new SharedProceduralMeshes
            {
                smoothChamferBox = _cachedSmoothBoxMesh,
                plinth1x1 = SaveMeshAsset("Plinth_1x1", ProceduralMeshBuilder.CreateFlagstoneCourtyardBaseMesh(0.96f, 0.96f, 0.16f, 11)),
                plinth2x2 = SaveMeshAsset("Plinth_2x2", ProceduralMeshBuilder.CreateFlagstoneCourtyardBaseMesh(1.96f, 1.96f, 0.18f, 22)),
                plinth3x2 = SaveMeshAsset("Plinth_3x2", ProceduralMeshBuilder.CreateFlagstoneCourtyardBaseMesh(2.96f, 1.96f, 0.18f, 32)),
                plinth3x3 = SaveMeshAsset("Plinth_3x3", ProceduralMeshBuilder.CreateFlagstoneCourtyardBaseMesh(2.96f, 2.96f, 0.20f, 33)),
                plinth4x3 = SaveMeshAsset("Plinth_4x3", ProceduralMeshBuilder.CreateFlagstoneCourtyardBaseMesh(3.96f, 2.96f, 0.22f, 43)),
                plinth4x4 = SaveMeshAsset("Plinth_4x4", ProceduralMeshBuilder.CreateFlagstoneCourtyardBaseMesh(3.96f, 3.96f, 0.24f, 44)),

                roofGable2x2 = SaveMeshAsset("RoofGable_2x2", ProceduralMeshBuilder.CreateGabledRoofMesh(1.88f, 0.98f, 1.94f, 0.08f)),
                roofGableSmall = SaveMeshAsset("RoofGable_Small", ProceduralMeshBuilder.CreateGabledRoofMesh(1.16f, 0.62f, 1.30f, 0.06f)),
                roofGableDormer = SaveMeshAsset("RoofGable_Dormer", ProceduralMeshBuilder.CreateGabledRoofMesh(0.60f, 0.36f, 0.66f, 0.04f)),
                roofGable3x2 = SaveMeshAsset("RoofGable_3x2", ProceduralMeshBuilder.CreateGabledRoofMesh(1.96f, 1.05f, 2.78f, 0.08f)),
                roofGable3x3 = SaveMeshAsset("RoofGable_3x3", ProceduralMeshBuilder.CreateGabledRoofMesh(2.28f, 1.12f, 2.74f, 0.08f)),
                roofGable4x3 = SaveMeshAsset("RoofGable_4x3", ProceduralMeshBuilder.CreateGabledRoofMesh(2.50f, 1.18f, 3.64f, 0.09f)),
                roofGableCitadel = SaveMeshAsset("RoofGable_Citadel", ProceduralMeshBuilder.CreateGabledRoofMesh(2.44f, 1.28f, 3.44f, 0.09f)),
                roofSpire4 = SaveMeshAsset("RoofSpire_4", ProceduralMeshBuilder.CreateSpireRoofMesh(0.72f, 0.72f, 1.32f, 4)),
                roofSpire8 = SaveMeshAsset("RoofSpire_8", ProceduralMeshBuilder.CreateSpireRoofMesh(0.92f, 0.92f, 1.85f, 14)),
                roofWitchSpire12 = SaveMeshAsset("RoofWitchSpire_12", ProceduralMeshBuilder.CreateWitchHatSpireMesh(0.96f, 0.96f, 2.15f, 16, 1.62f)),
                roofBellcast2x2 = SaveMeshAsset("RoofBellcast_2x2", ProceduralMeshBuilder.CreateBellcastHipRoofMesh(1.92f, 1.04f, 1.92f, 0.46f)),
                roofBellcast3x2 = SaveMeshAsset("RoofBellcast_3x2", ProceduralMeshBuilder.CreateBellcastHipRoofMesh(2.00f, 1.16f, 2.88f, 0.54f)),
                roofBellcast4x4 = SaveMeshAsset("RoofBellcast_4x4", ProceduralMeshBuilder.CreateBellcastHipRoofMesh(3.50f, 1.36f, 2.54f, 0.52f)),
                stoneArchSmall = SaveMeshAsset("StoneArch_Small", ProceduralMeshBuilder.CreateStoneArchwayMesh(1.14f, 1.34f, 0.36f, 0.26f, 14)),
                stoneArchGrand = SaveMeshAsset("StoneArch_Grand", ProceduralMeshBuilder.CreateStoneArchwayMesh(2.18f, 2.68f, 0.56f, 0.42f, 16)),
                octagonalTower = SaveMeshAsset("OctagonalTower_8", ProceduralMeshBuilder.CreateOctagonalPrismMesh(0.68f, 0.68f, 1.85f, 0.90f, 12)),
                storefrontAwningWide = SaveMeshAsset("StorefrontAwning_Wide", ProceduralMeshBuilder.CreateSlopedPlankAwningMesh(1.42f, 0.32f, 0.48f)),
                storefrontAwningCompact = SaveMeshAsset("StorefrontAwning_Compact", ProceduralMeshBuilder.CreateSlopedPlankAwningMesh(0.96f, 0.26f, 0.40f)),
                canalBridgeArch = SaveMeshAsset("CanalBridge_SmoothArch", ProceduralMeshBuilder.CreateArchedCanalBridgeMesh(4.20f, 1.92f, 0.58f, 0.26f))
            };
        }

        #region 16 Detailed Medieval Prefab Builders

        public static PlaceableObject BuildCropPlotPrefab(string path, PaletteMaterials p)
        {
            GameObject root = new GameObject("CropPlot_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            CropPlot plot = root.AddComponent<CropPlot>();
            TerrainConformingFarm slopeFarm = root.AddComponent<TerrainConformingFarm>();

            AddColliderBox(root, new Vector3(0f, 0.24f, 0f), new Vector3(0.96f, 0.52f, 0.96f));

            // Pivot khusus tanah & pagar agar bisa miring menempel kontur lereng bukit!
            GameObject soilPivot = new GameObject("SoilBedPivot");
            soilPivot.transform.SetParent(root.transform, false);

            GameObject soilBase = AddBox(soilPivot.transform, "SoilBed", new Vector3(0f, 0.06f, 0f), new Vector3(0.92f, 0.12f, 0.92f), p.soilRich);
            MeshRenderer soilRenderer = soilBase.GetComponent<MeshRenderer>();

            for (int f = -1; f <= 1; f++)
            {
                AddBox(soilPivot.transform, $"Furrow_{f + 2}", new Vector3(f * 0.26f, 0.14f, 0f), new Vector3(0.17f, 0.06f, 0.80f), p.soilRich);
            }

            AddBox(soilPivot.transform, "RimN", new Vector3(0f, 0.09f, 0.45f), new Vector3(0.95f, 0.15f, 0.06f), p.darkTimber);
            AddBox(soilPivot.transform, "RimS", new Vector3(0f, 0.09f, -0.45f), new Vector3(0.95f, 0.15f, 0.06f), p.darkTimber);
            AddBox(soilPivot.transform, "RimE", new Vector3(0.45f, 0.09f, 0f), new Vector3(0.06f, 0.15f, 0.86f), p.darkTimber);
            AddBox(soilPivot.transform, "RimW", new Vector3(-0.45f, 0.09f, 0f), new Vector3(0.06f, 0.15f, 0.86f), p.darkTimber);

            GameObject emptyVis = new GameObject("EmptyVisual");
            emptyVis.transform.SetParent(root.transform, false);

            GameObject growingVis = new GameObject("GrowingVisual");
            growingVis.transform.SetParent(root.transform, false);
            growingVis.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            for (int gx = -1; gx <= 1; gx++)
            {
                for (int gz = -1; gz <= 1; gz++)
                {
                    Vector3 pos = new Vector3(gx * 0.26f, 0.14f, gz * 0.24f);
                    AddPrimitive(growingVis.transform, PrimitiveType.Capsule, "Shoot", pos, new Vector3(0.09f, 0.16f, 0.09f), p.cropSprout);
                }
            }

            GameObject readyVis = new GameObject("ReadyVisual");
            readyVis.transform.SetParent(root.transform, false);
            readyVis.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            for (int gx = -1; gx <= 1; gx++)
            {
                for (int gz = -1; gz <= 1; gz++)
                {
                    Vector3 pos = new Vector3(gx * 0.26f, 0f, gz * 0.26f);
                    AddPrimitive(readyVis.transform, PrimitiveType.Cylinder, "Stalk", pos + new Vector3(0f, 0.25f, 0f), new Vector3(0.045f, 0.25f, 0.045f), p.cropSprout);
                    AddPrimitive(readyVis.transform, PrimitiveType.Capsule, "WheatEar", pos + new Vector3(0f, 0.52f, 0f), new Vector3(0.14f, 0.18f, 0.14f), p.cropGoldenWheat);
                }
            }

            slopeFarm.ConfigureReferences(soilPivot.transform, growingVis.transform, readyVis.transform, p.cobbleStone);
            ConfigurePlaceable(placeable, "crop_plot", "Petak Ladang", Vector2Int.one, false, p);

            SerializedObject soPlot = new SerializedObject(plot);
            soPlot.FindProperty("emptyVisual").objectReferenceValue = emptyVis;
            soPlot.FindProperty("growingVisual").objectReferenceValue = growingVis;
            soPlot.FindProperty("readyVisual").objectReferenceValue = readyVis;
            soPlot.FindProperty("fallbackRenderer").objectReferenceValue = soilRenderer;
            soPlot.FindProperty("emptyColor").colorValue = new Color(0.45f, 0.30f, 0.18f, 1f);
            soPlot.FindProperty("growingColor").colorValue = new Color(0.38f, 0.32f, 0.18f, 1f);
            soPlot.FindProperty("readyColor").colorValue = new Color(0.52f, 0.38f, 0.18f, 1f);
            soPlot.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(root, path);
        }

        /// <summary>
        /// 1. Peasant Cottage (2x2): Rumah Pengrajin & Pergola Kayu L-Courtyard dengan Lis Batu Krem Halus, Atap Rose-Terakota & Keranjang Bunga Gantung (Gambar 1 & 7!).
        /// </summary>
        public static PlaceableObject BuildCottagePrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("Cottage_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            AddColliderBox(root, new Vector3(0f, 1.25f, 0f), new Vector3(1.88f, 2.5f, 1.88f));

            Material courtyardMat = p.courtyardFlagstone != null ? p.courtyardFlagstone : p.cobbleStone;
            AddCustomMesh(root.transform, "FlagstoneCourtyardBase", m.plinth2x2, Vector3.zero, Quaternion.identity, Vector3.one, courtyardMat);

            // Gunakan sculpted BG3 Timber-Stone Cottage Full PBR (Hunyuan3D-2.1) jika tersedia!
            if (AttachScaledGlbModel(Bg3TimberCottageGlb, root.transform, "BG3_TimberCottage_PBR", 2.25f, 0.14f, 0f) == null)
            {
                AddJettiedMedievalBody(root.transform, new Vector3(-0.24f, 0f, 0.16f), new Vector3(1.22f, 0.74f, 1.38f), new Vector3(1.34f, 0.74f, 1.48f), p, out _);
                Material cottageRoofMat = p.terracottaDeep != null ? p.terracottaDeep : p.terracottaRoof;
                AddCustomMesh(root.transform, "SmoothBellcastGableRoof", m.roofGable2x2, new Vector3(-0.24f, 1.62f, 0.16f), Quaternion.identity, new Vector3(0.84f, 1.06f, 0.90f), cottageRoofMat);
                AddRoofGableBargeboards(root.transform, new Vector3(-0.24f, 1.62f, 0.16f), 1.58f, 1.04f, 1.74f, p.darkTimber);
                AddCustomMesh(root.transform, "StoneDoorArch", m.stoneArchSmall, new Vector3(-0.26f, 0.18f, -0.56f), Quaternion.identity, new Vector3(0.56f, 0.58f, 0.52f), p.warmStone);
                AddBox(root.transform, "OakDoor", new Vector3(-0.26f, 0.52f, -0.54f), new Vector3(0.38f, 0.66f, 0.06f), p.planedOak != null ? p.planedOak : p.darkTimber);
                AddShutteredWindow(root.transform, new Vector3(-0.24f, 1.34f, -0.60f), 0f, p);
                AddStoneChimneyWithPot(root.transform, new Vector3(-0.68f, 1.88f, 0.54f), 1.32f, p, out _);
            }

            ConfigurePlaceable(placeable, CivilizationManager.CottageObjectId, "Peasant Cottage", new Vector2Int(2, 2), true, p);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 2. Mana Bakery (2x2): Boulangerie 4K Beratap Sirap Terakota Melengkung, Kanopi Garis-Garis, Dormer & Oven Kubah!
        /// </summary>
        public static PlaceableObject BuildBakeryPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("ManaBakery_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            ProductionBuilding prod = root.AddComponent<ProductionBuilding>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddColliderBox(root, new Vector3(0f, 1.35f, 0f), new Vector3(1.9f, 2.7f, 1.9f));

            Material courtyardMat = p.courtyardFlagstone != null ? p.courtyardFlagstone : p.cobbleStone;
            AddCustomMesh(root.transform, "BakeryCourtyardBase", m.plinth2x2, Vector3.zero, Quaternion.identity, Vector3.one, courtyardMat);

            AddBox(root.transform, "StoneShopGround", new Vector3(-0.12f, 0.56f, 0.14f), new Vector3(1.38f, 0.76f, 1.34f), p.warmStone);
            GameObject upperLoft = AddBox(root.transform, "FachwerkLoft", new Vector3(-0.12f, 1.28f, 0.14f), new Vector3(1.48f, 0.72f, 1.44f), p.creamPlaster);
            MeshRenderer tintBody = upperLoft.GetComponent<MeshRenderer>();
            AddHalfTimberBeams(root.transform, new Vector3(-0.12f, 1.28f, 0.14f), new Vector3(1.50f, 0.72f, 1.46f), p.darkTimber, true);
            AddCustomMesh(root.transform, "BakeryBellcastRoof", m.roofBellcast2x2, new Vector3(-0.12f, 1.64f, 0.14f), Quaternion.identity, new Vector3(0.90f, 1.08f, 0.88f), p.terracottaRoof);
            AddRoofDormer(root.transform, new Vector3(0.18f, 1.96f, -0.34f), 0f, p, m);

            AddCustomMesh(root.transform, "MillTurret", m.octagonalTower, new Vector3(-0.48f, 0.18f, -0.38f), Quaternion.identity, new Vector3(0.56f, 1.12f, 0.56f), p.warmStone);
            AddCustomMesh(root.transform, "MillTurretCap", m.roofWitchSpire12, new Vector3(-0.48f, 2.24f, -0.38f), Quaternion.identity, new Vector3(0.46f, 0.52f, 0.46f), p.terracottaDeep);

            AddCustomMesh(root.transform, "OvenVaultArch", m.stoneArchSmall, new Vector3(0.62f, 0.18f, 0.24f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.62f, 0.68f, 0.85f), p.warmStone);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "CopperOvenDome", new Vector3(0.62f, 1.02f, 0.24f), new Vector3(0.56f, 0.42f, 0.64f), p.copperPatinaRoof);
            AddBox(root.transform, "OvenHearthGlow", new Vector3(0.62f, 0.48f, -0.14f), new Vector3(0.28f, 0.26f, 0.06f), p.emberGlow);
            AddStoneChimneyWithPot(root.transform, new Vector3(0.62f, 1.82f, 0.36f), 1.65f, p, out GameObject tip);
            tip.name = "ChimneyTip";

            AddCustomMesh(root.transform, "PatisserieStripedAwning", m.storefrontAwningCompact, new Vector3(0.22f, 1.04f, -0.52f), Quaternion.identity, Vector3.one, p.terracottaStripedAwning != null ? p.terracottaStripedAwning : p.bannerCrimson);
            AddBox(root.transform, "BreadCounter", new Vector3(0.22f, 0.38f, -0.72f), new Vector3(0.88f, 0.36f, 0.32f), p.planedOak != null ? p.planedOak : p.darkTimber);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "GoldenLoaf1", new Vector3(0.04f, 0.58f, -0.72f), new Vector3(0.22f, 0.14f, 0.16f), p.royalGold);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "GoldenLoaf2", new Vector3(0.36f, 0.58f, -0.72f), new Vector3(0.22f, 0.14f, 0.16f), p.royalGold);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "FlourSack", new Vector3(0.72f, 0.32f, -0.62f), new Vector3(0.28f, 0.28f, 0.24f), p.sailCanvas);

            GameObject rotor = new GameObject("WindmillRotor");
            rotor.transform.SetParent(root.transform, false);
            rotor.transform.localPosition = new Vector3(-0.48f, 1.98f, -0.82f);
            AddPrimitive(rotor.transform, PrimitiveType.Sphere, "Hub", Vector3.zero, Vector3.one * 0.20f, p.royalGold);
            for (int b = 0; b < 4; b++)
            {
                GameObject arm = new GameObject($"Blade_{b}");
                arm.transform.SetParent(rotor.transform, false);
                arm.transform.localRotation = Quaternion.Euler(0f, 0f, b * 90f);
                AddBox(arm.transform, "Spar", new Vector3(0f, 0.56f, 0f), new Vector3(0.05f, 1.08f, 0.05f), p.darkTimber);
                AddBox(arm.transform, "Sail", new Vector3(0.13f, 0.62f, -0.02f), new Vector3(0.24f, 0.78f, 0.03f), p.sailCanvas);
            }

            ConfigurePlaceable(placeable, "bld_mana_bakery", "Mana Bakery", new Vector2Int(2, 2), true, p);
            ConfigureProduction(prod, "bld_mana_bakery", tintBody);
            ConfigureEnhancer(enhancer, 2.95f);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 3. Arcane Apothecary (2x2): Toko Ramuan Sudut 2 Lantai dengan Kanopi Hijau-Sage Bergaris, Rak Botol Kaca, Papan Gantung, Balkon Kayu & Bola Giok Atap (Persis Gambar 5!).
        /// </summary>
        public static PlaceableObject BuildApothecaryPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("ArcaneApothecary_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            ProductionBuilding prod = root.AddComponent<ProductionBuilding>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddColliderBox(root, new Vector3(0f, 1.55f, 0f), new Vector3(1.9f, 3.1f, 1.9f));

            Material courtyardMat = p.courtyardFlagstone != null ? p.courtyardFlagstone : p.cobbleStone;
            AddCustomMesh(root.transform, "ApothecaryFlagstoneBase", m.plinth2x2, Vector3.zero, Quaternion.identity, Vector3.one, courtyardMat);

            Material warmOak = p.planedOak != null ? p.planedOak : p.darkTimber;
            AddBox(root.transform, "TimberShopGround", new Vector3(0.04f, 0.60f, 0.08f), new Vector3(1.36f, 0.84f, 1.36f), warmOak);
            GameObject upperSanctum = AddBox(root.transform, "UpperCreamPlasterFloor", new Vector3(0.04f, 1.40f, 0.08f), new Vector3(1.44f, 0.78f, 1.44f), p.creamPlaster);
            MeshRenderer tintBody = upperSanctum.GetComponent<MeshRenderer>();
            AddHalfTimberBeams(root.transform, new Vector3(0.04f, 1.40f, 0.08f), new Vector3(1.46f, 0.78f, 1.46f), p.darkTimber, false);

            AddCustomMesh(root.transform, "VariegatedBellcastRoof", m.roofBellcast2x2, new Vector3(0.04f, 1.78f, 0.08f), Quaternion.identity, new Vector3(0.88f, 0.98f, 0.88f), p.terracottaRoof);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "ApexJadeOrb", new Vector3(0.04f, 2.84f, 0.08f), Vector3.one * 0.22f, p.copperPatinaRoof);
            Vector3[] eaveOrbs =
            {
                new Vector3(-0.74f, 1.88f, -0.70f), new Vector3(0.82f, 1.88f, -0.70f),
                new Vector3(-0.74f, 1.88f,  0.86f), new Vector3(0.82f, 1.88f,  0.86f)
            };
            for (int eo = 0; eo < eaveOrbs.Length; eo++)
            {
                AddPrimitive(root.transform, PrimitiveType.Sphere, $"JadeEaveFinial_{eo}", eaveOrbs[eo], Vector3.one * 0.14f, p.copperPatinaRoof);
            }

            AddWoodenBalustradeBalcony(root.transform, new Vector3(0.04f, 1.06f, -0.72f), 0.88f, 0.28f, 0f, p);
            Material sageAwning = p.sageStripedAwning != null ? p.sageStripedAwning : p.mossTealRoof;
            AddCustomMesh(root.transform, "FrontSageAwning", m.storefrontAwningWide, new Vector3(0.04f, 1.02f, -0.58f), Quaternion.identity, new Vector3(0.92f, 1f, 0.95f), sageAwning);
            AddCustomMesh(root.transform, "SideSageAwning", m.storefrontAwningCompact, new Vector3(0.70f, 1.02f, 0.08f), Quaternion.Euler(0f, -90f, 0f), new Vector3(1.15f, 1f, 0.90f), sageAwning);

            AddHangingShopSign(root.transform, new Vector3(0.74f, 1.56f, -0.66f), p);
            for (int b = -2; b <= 2; b++)
            {
                Material bottleMat = (b % 2 == 0) ? p.aetherCyanGlow : p.potionEmeraldGlow;
                AddPrimitive(root.transform, PrimitiveType.Cylinder, $"ShopBottle_{b}", new Vector3(b * 0.22f, 0.56f, -0.64f), new Vector3(0.07f, 0.08f, 0.07f), bottleMat);
            }

            AddPottedTopiary(root.transform, new Vector3(-0.78f, 0.18f, -0.76f), 0.26f, p);
            AddPottedTopiary(root.transform, new Vector3(0.78f, 0.18f, 0.78f), 0.24f, p);
            AddBox(root.transform, "OutdoorTastingBench", new Vector3(-0.34f, 0.28f, -0.82f), new Vector3(0.56f, 0.18f, 0.22f), warmOak);

            AddStoneChimneyWithPot(root.transform, new Vector3(-0.56f, 1.98f, 0.56f), 1.15f, p, out GameObject tip);
            tip.name = "ChimneyTip";

            ConfigurePlaceable(placeable, "bld_arcane_apothecary", "Arcane Apothecary", new Vector2Int(2, 2), true, p);
            ConfigureProduction(prod, "bld_arcane_apothecary", tintBody);
            ConfigureEnhancer(enhancer, 3.35f);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 4. Runic Forge (3x2): Aula Tempa Dwarven-Medieval Beratap Tembaga, Kincir Air Samping, & Tungku Naga Lengkung!
        /// </summary>
        public static PlaceableObject BuildRunicForgePrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("RunicForge_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            ProductionBuilding prod = root.AddComponent<ProductionBuilding>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddColliderBox(root, new Vector3(0f, 1.35f, 0f), new Vector3(2.88f, 2.7f, 1.88f));

            AddCustomMesh(root.transform, "ForgePlinth", m.plinth3x2, Vector3.zero, Quaternion.identity, Vector3.one, p.cobbleStone);

            // Aula Batu Berpenopang (Buttressed Foundry Hall) + Atap Bellcast Tembaga Patina
            GameObject mainHall = AddBox(root.transform, "FoundryStoneHall", new Vector3(-0.48f, 0.82f, 0.12f), new Vector3(1.58f, 1.28f, 1.38f), p.warmStone);
            MeshRenderer hallRenderer = mainHall.GetComponent<MeshRenderer>();
            AddHalfTimberBeams(root.transform, new Vector3(-0.48f, 1.16f, 0.12f), new Vector3(1.62f, 0.62f, 1.42f), p.darkTimber, true);
            AddCustomMesh(root.transform, "CopperFoundryRoof", m.roofBellcast3x2, new Vector3(-0.48f, 1.46f, 0.12f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.78f, 0.96f, 0.62f), p.copperPatinaRoof);

            // Kincir Air Penumbuk Palu Tempa di Dinding Kiri
            GameObject wheel = new GameObject("ForgeWaterwheel");
            wheel.transform.SetParent(root.transform, false);
            wheel.transform.localPosition = new Vector3(-1.32f, 0.82f, 0.12f);
            AddPrimitive(wheel.transform, PrimitiveType.Cylinder, "WheelRim", Vector3.zero, new Vector3(1.05f, 0.08f, 1.05f), p.darkTimber).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            for (int sp = 0; sp < 4; sp++)
            {
                AddBox(wheel.transform, $"Spoke_{sp}", Vector3.zero, new Vector3(0.14f, 1.12f, 0.08f), p.darkTimber).transform.localRotation = Quaternion.Euler(sp * 45f, 0f, 0f);
            }

            // Tungku Peleburan Segi-Delapan & Mulut Api Lengkung di Sisi Kanan
            AddCustomMesh(root.transform, "RunicFurnaceTower", m.octagonalTower, new Vector3(0.76f, 0.18f, 0.24f), Quaternion.identity, new Vector3(0.84f, 1.02f, 0.84f), p.slateStone);
            AddCustomMesh(root.transform, "FurnaceFireArch", m.stoneArchSmall, new Vector3(0.76f, 0.18f, -0.28f), Quaternion.identity, new Vector3(0.62f, 0.62f, 0.45f), p.cobbleStone);
            AddBox(root.transform, "EmberCore", new Vector3(0.76f, 0.56f, -0.26f), new Vector3(0.44f, 0.52f, 0.08f), p.emberGlow);
            AddStoneChimneyWithPot(root.transform, new Vector3(0.76f, 2.24f, 0.24f), 0.95f, p, out GameObject tip);
            tip.name = "ChimneyTip";

            // Paron Kembar, Pedang Membara & Rak Tombak
            AddBox(root.transform, "AnvilStump", new Vector3(0.68f, 0.30f, -0.68f), new Vector3(0.28f, 0.26f, 0.28f), p.darkTimber);
            AddBox(root.transform, "HornedAnvil", new Vector3(0.68f, 0.48f, -0.68f), new Vector3(0.46f, 0.16f, 0.20f), p.slateStone);
            AddBox(root.transform, "HotRunicBlade", new Vector3(0.68f, 0.58f, -0.68f), new Vector3(0.36f, 0.03f, 0.07f), p.emberGlow);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "QuenchVat", new Vector3(1.14f, 0.36f, -0.62f), new Vector3(0.26f, 0.20f, 0.26f), p.darkTimber);

            ConfigurePlaceable(placeable, "bld_runic_forge", "Runic Forge", new Vector2Int(3, 2), true, p);
            ConfigureProduction(prod, "bld_runic_forge", hallRenderer);
            ConfigureEnhancer(enhancer, 3.05f);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 5. Royal Citadel (4x4): Kastil Katedral Agung — 4 Menara Segi-Delapan Beratap Witch-Spire Biru, Gerbang Lengkung 3D, Jendela Mawar & Menara Emas 6.8m!
        /// </summary>
        public static PlaceableObject BuildCitadelPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("Citadel_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            AddColliderBox(root, new Vector3(0f, 2.5f, 0f), new Vector3(3.9f, 5.0f, 3.9f));

            AddCustomMesh(root.transform, "OuterTerrace", m.plinth4x4, Vector3.zero, Quaternion.identity, Vector3.one, p.cobbleStone);
            AddBox(root.transform, "RoyalCourtyardPaving", new Vector3(0f, 0.27f, 0f), new Vector3(3.54f, 0.04f, 3.54f), p.citadelMarble);

            // 4 Menara Sudut Segi-Delapan (Octagonal Bastions) dengan Witch-Hat Spire Slate-Biru & Puncak Emas!
            Vector3[] towerCorners =
            {
                new Vector3(-1.46f, 0.26f, -1.42f),
                new Vector3(1.46f, 0.26f, -1.42f),
                new Vector3(-1.46f, 0.26f, 1.46f),
                new Vector3(1.46f, 0.26f, 1.46f)
            };

            for (int t = 0; t < towerCorners.Length; t++)
            {
                Vector3 tc = towerCorners[t];
                AddCustomMesh(root.transform, $"BastionOctagon_{t}", m.octagonalTower, tc, Quaternion.identity, new Vector3(0.64f, 1.08f, 0.64f), p.citadelMarble);
                AddCustomMesh(root.transform, $"BastionGallery_{t}", m.octagonalTower, tc + new Vector3(0f, 1.94f, 0f), Quaternion.Euler(0f, 22.5f, 0f), new Vector3(0.72f, 0.16f, 0.72f), p.darkTimber);
                AddCustomMesh(root.transform, $"BastionWitchSpire_{t}", m.roofWitchSpire12, tc + new Vector3(0f, 2.22f, 0f), Quaternion.identity, new Vector3(0.58f, 0.78f, 0.58f), p.slateBlueRoof);
                AddPrimitive(root.transform, PrimitiveType.Sphere, $"BastionGoldOrb_{t}", tc + new Vector3(0f, 3.92f, 0f), Vector3.one * 0.16f, p.royalGold);
            }

            // Dinding Benteng Ber-Crenellation (Curtain Walls + Merlons)
            AddBox(root.transform, "WallWest", new Vector3(-1.46f, 0.88f, 0.02f), new Vector3(0.28f, 1.24f, 2.55f), p.cobbleStone);
            AddBox(root.transform, "WallEast", new Vector3(1.46f, 0.88f, 0.02f), new Vector3(0.28f, 1.24f, 2.55f), p.cobbleStone);
            AddBox(root.transform, "WallNorth", new Vector3(0f, 0.88f, 1.46f), new Vector3(2.55f, 1.24f, 0.28f), p.cobbleStone);

            // Katedral & Istana Pusat Berpenopang Terbang + Jendela Mawar Menyala (Gothic Rose Window)
            AddBox(root.transform, "GreatHallKeep", new Vector3(0f, 1.52f, 0.20f), new Vector3(2.04f, 2.15f, 2.36f), p.citadelMarble);
            AddCustomMesh(root.transform, "GreatHallBellcastRoof", m.roofBellcast4x4, new Vector3(0f, 2.58f, 0.20f), Quaternion.identity, new Vector3(0.68f, 0.96f, 0.98f), p.slateBlueRoof);
            AddBox(root.transform, "TransverseTransept", new Vector3(0f, 1.42f, 0.24f), new Vector3(2.68f, 1.68f, 1.28f), p.creamPlaster);
            AddCustomMesh(root.transform, "TranseptCopperRoof", m.roofGableCitadel, new Vector3(0f, 2.26f, 0.24f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.58f, 0.78f, 0.86f), p.copperPatinaRoof);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "GothicRoseWindow", new Vector3(0f, 2.02f, -0.99f), new Vector3(0.72f, 0.04f, 0.72f), p.aetherCyanGlow).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Menara Mahkota Pusat (Soaring Octagonal Sovereign Belfry + Golden Crown Spire!)
            AddCustomMesh(root.transform, "SovereignCentralTower", m.octagonalTower, new Vector3(0f, 2.45f, 0.32f), Quaternion.identity, new Vector3(0.88f, 1.15f, 0.88f), p.citadelMarble);
            AddCustomMesh(root.transform, "GrandSovereignSpire", m.roofWitchSpire12, new Vector3(0f, 4.54f, 0.32f), Quaternion.identity, new Vector3(0.88f, 1.08f, 0.88f), p.terracottaRoof);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "GoldCrownFinial", new Vector3(0f, 6.88f, 0.32f), new Vector3(0.28f, 0.42f, 0.28f), p.royalGold);

            // Gerbang Lengkung Batu 3D Asli + Karpet Merah Kerajaan + Panji Kembar Biru/Emas
            AddCustomMesh(root.transform, "RoyalGateArch", m.stoneArchGrand, new Vector3(0f, 0.26f, -1.42f), Quaternion.identity, new Vector3(0.68f, 0.62f, 0.85f), p.citadelMarble);
            AddBox(root.transform, "RoyalRedCarpetStairs", new Vector3(0f, 0.20f, -1.78f), new Vector3(0.92f, 0.22f, 0.46f), p.bannerCrimson);
            AddBox(root.transform, "BannerLeft", new Vector3(-0.78f, 1.56f, -1.48f), new Vector3(0.26f, 0.88f, 0.05f), p.bannerRoyalBlue);
            AddBox(root.transform, "BannerRight", new Vector3(0.78f, 1.56f, -1.48f), new Vector3(0.26f, 0.88f, 0.05f), p.bannerRoyalBlue);

            ConfigurePlaceable(placeable, "bld_citadel", "Royal Citadel", new Vector2Int(4, 4), false, p);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 6. Warriors' Barracks (3x3): Benteng Ksatria Ber-Merlon, Menara Komando Segi-Delapan, Gerbang Lengkung & Lapangan Latihan Tempur!
        /// </summary>
        public static PlaceableObject BuildBarracksPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("Barracks_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            BarracksBuilding barracks = root.AddComponent<BarracksBuilding>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddColliderBox(root, new Vector3(0f, 1.55f, 0f), new Vector3(2.88f, 3.1f, 2.88f));

            AddCustomMesh(root.transform, "FortPlinth", m.plinth3x3, Vector3.zero, Quaternion.identity, Vector3.one, p.cobbleStone);

            // Benteng Utama Batu & Bata dengan Atap Limasan Bellcast Merah Tua
            GameObject keepBody = AddBox(root.transform, "GarrisonKeep", new Vector3(-0.32f, 0.92f, 0.42f), new Vector3(2.02f, 1.48f, 1.56f), p.warmStone);
            MeshRenderer hallRenderer = keepBody.GetComponent<MeshRenderer>();
            AddHalfTimberBeams(root.transform, new Vector3(-0.32f, 1.32f, 0.42f), new Vector3(2.06f, 0.64f, 1.60f), p.darkTimber, true);
            AddCustomMesh(root.transform, "KeepBellcastRoof", m.roofBellcast3x2, new Vector3(-0.32f, 1.66f, 0.42f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.84f, 0.98f, 0.78f), p.terracottaDeep);

            // Menara Komando Segi-Delapan Tinggi + Witch-Spire Crimson & Panji Perang
            AddCustomMesh(root.transform, "CommandOctagonTower", m.octagonalTower, new Vector3(0.92f, 0.20f, 0.72f), Quaternion.identity, new Vector3(0.76f, 1.38f, 0.76f), p.cobbleStone);
            AddCustomMesh(root.transform, "CommandHoarding", m.octagonalTower, new Vector3(0.92f, 2.68f, 0.72f), Quaternion.Euler(0f, 22.5f, 0f), new Vector3(0.86f, 0.20f, 0.86f), p.darkTimber);
            AddCustomMesh(root.transform, "CommandSpire", m.roofWitchSpire12, new Vector3(0.92f, 3.04f, 0.72f), Quaternion.identity, new Vector3(0.68f, 0.78f, 0.68f), p.bannerCrimson);
            AddBox(root.transform, "CrimsonWarBanner", new Vector3(0.92f, 2.02f, 0.16f), new Vector3(0.32f, 0.92f, 0.05f), p.bannerCrimson);

            // Gerbang Lengkung Batu + Halaman Latihan Pedang & Panahan
            AddCustomMesh(root.transform, "SallyPortArch", m.stoneArchSmall, new Vector3(-0.32f, 0.20f, -0.42f), Quaternion.identity, new Vector3(0.78f, 0.76f, 0.65f), p.citadelMarble);
            BuildFenceSpan(root.transform, new Vector3(-1.26f, 0.18f, -1.24f), new Vector3(0.52f, 0.18f, -1.24f), p.darkTimber);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "DummyPost", new Vector3(-0.56f, 0.48f, -0.86f), new Vector3(0.10f, 0.32f, 0.10f), p.darkTimber);
            AddPrimitive(root.transform, PrimitiveType.Capsule, "DummyStraw", new Vector3(-0.56f, 0.66f, -0.86f), new Vector3(0.24f, 0.22f, 0.24f), p.royalGold);
            AddBox(root.transform, "DummyArms", new Vector3(-0.56f, 0.70f, -0.86f), new Vector3(0.52f, 0.07f, 0.07f), p.darkTimber);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "ArcheryBullseye", new Vector3(0.58f, 0.62f, -0.92f), new Vector3(0.48f, 0.05f, 0.48f), p.bannerCrimson).transform.localRotation = Quaternion.Euler(78f, -20f, 0f);

            AddStoneChimneyWithPot(root.transform, new Vector3(-1.06f, 2.05f, 0.82f), 1.15f, p, out GameObject tip);
            tip.name = "ChimneyTip";

            ConfigurePlaceable(placeable, CivilizationManager.BarracksBuildingKey, "Warriors' Barracks", new Vector2Int(3, 3), true, p);
            SerializedObject soB = new SerializedObject(barracks);
            soB.FindProperty("statusTintRenderer").objectReferenceValue = hallRenderer;
            soB.ApplyModifiedPropertiesWithoutUndo();
            ConfigureEnhancer(enhancer, 3.85f);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 7. Astral Portal Dock (3x3): Gerbang Lengkung Stargate Marmer Berukir Emas, Menara Navigator Kubah Tembaga & Kapal Udara Sky-Galleon!
        /// </summary>
        public static PlaceableObject BuildPortalPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("AstralPortal_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            TradingCaravan portal = root.AddComponent<TradingCaravan>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddColliderBox(root, new Vector3(0f, 1.65f, 0f), new Vector3(2.88f, 3.3f, 2.88f));

            AddCustomMesh(root.transform, "DockPlinth", m.plinth3x3, Vector3.zero, Quaternion.identity, Vector3.one, p.cobbleStone);

            // BG3 Ancient Gothic Waypoint Portal (Hunyuan3D-2.1 Gothic Ruined Archway + Runic Waystone + Arcane Vortex!)
            GameObject pbrGate = AttachScaledGlbModel(Bg3RuinedArchwayGlb, root.transform, "BG3_AncientPortalArch", 3.10f, 0.10f, 0f, new Vector3(-0.08f, 0f, 0.35f));
            GameObject pbrStele = AttachScaledGlbModel(Bg3WaystoneGlb, root.transform, "BG3_PortalRunicWaystone", 2.45f, 0.12f, 35f, new Vector3(-1.05f, 0f, -0.58f));

            if (pbrGate == null)
            {
                AddCustomMesh(root.transform, "CelestialStargateArch", m.stoneArchGrand, new Vector3(-0.12f, 0.20f, 0.56f), Quaternion.identity, new Vector3(0.98f, 0.98f, 0.95f), p.slateStone);
            }
            if (pbrStele == null)
            {
                AddCustomMesh(root.transform, "NavigatorTower", m.octagonalTower, new Vector3(-0.92f, 0.20f, -0.56f), Quaternion.identity, new Vector3(0.66f, 0.92f, 0.66f), p.warmStone);
                AddCustomMesh(root.transform, "NavigatorCopperSpire", m.roofWitchSpire12, new Vector3(-0.92f, 1.88f, -0.56f), Quaternion.identity, new Vector3(0.58f, 0.68f, 0.58f), p.copperPatinaRoof);
            }

            // Pusaran portal arcane gelap di dalam lengkungan Gothic
            GameObject core = AddPrimitive(root.transform, PrimitiveType.Cylinder, "PortalCore", new Vector3(-0.08f, 1.42f, 0.35f), new Vector3(1.18f, 0.06f, 1.62f), p.aetherCyanGlow);
            core.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Dermaga kayu ek lapuk & lentera obor pemanggil kafilah dagang
            AddBox(root.transform, "SkyPierDeck", new Vector3(0.76f, 0.28f, -0.52f), new Vector3(1.15f, 0.14f, 1.42f), p.darkTimber);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "WaypointBrazierFlame", new Vector3(0.96f, 0.98f, -0.95f), new Vector3(0.20f, 0.24f, 0.20f), p.emberGlow);
            AddBox(root.transform, "BrazierPillar", new Vector3(0.96f, 0.54f, -0.95f), new Vector3(0.24f, 0.68f, 0.24f), p.slateStone);

            ConfigurePlaceable(placeable, CivilizationManager.PortalBuildingKey, "Astral Portal Dock", new Vector2Int(3, 3), true, p);
            SerializedObject soP = new SerializedObject(portal);
            soP.FindProperty("portalGlowRenderer").objectReferenceValue = core.GetComponent<MeshRenderer>();
            soP.ApplyModifiedPropertiesWithoutUndo();
            ConfigureEnhancer(enhancer, 3.60f);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 8. Royal Silo (2x2): Menara Lumbung Gandum Segi-Delapan Berikat Besi, Atap Kerucut Melengkung & Elevator Katrol Gandum!
        /// </summary>
        public static PlaceableObject BuildRoyalSiloPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("RoyalSilo_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            AddColliderBox(root, new Vector3(0f, 1.65f, 0f), new Vector3(1.88f, 3.3f, 1.88f));

            AddCustomMesh(root.transform, "SiloPlinth", m.plinth2x2, Vector3.zero, Quaternion.identity, Vector3.one, p.cobbleStone);
            AddCustomMesh(root.transform, "StoneBaseOctagon", m.octagonalTower, new Vector3(-0.14f, 0.18f, 0.10f), Quaternion.identity, new Vector3(1.02f, 0.42f, 1.02f), p.warmStone);
            AddCustomMesh(root.transform, "PlasterGranaryDrum", m.octagonalTower, new Vector3(-0.14f, 0.94f, 0.10f), Quaternion.identity, new Vector3(0.94f, 0.88f, 0.94f), p.creamPlaster);

            for (int st = 0; st < 8; st++)
            {
                float ang = (st / 8f) * Mathf.PI * 2f;
                Vector3 spos = new Vector3(-0.14f + Mathf.Cos(ang) * 0.62f, 1.68f, 0.10f + Mathf.Sin(ang) * 0.62f);
                AddBox(root.transform, $"OakRib_{st}", spos, new Vector3(0.06f, 1.56f, 0.06f), p.darkTimber);
            }

            AddCustomMesh(root.transform, "FlaredWitchCap", m.roofWitchSpire12, new Vector3(-0.14f, 2.52f, 0.10f), Quaternion.identity, new Vector3(0.86f, 0.82f, 0.86f), p.terracottaRoof);
            AddRoofDormer(root.transform, new Vector3(-0.14f, 2.78f, -0.52f), 0f, p, m);

            // Menara Katrol Pengangkat Gandum di Samping Kanan
            AddBox(root.transform, "GrainElevatorShaft", new Vector3(0.56f, 1.08f, -0.22f), new Vector3(0.48f, 1.48f, 0.52f), p.herringboneBrick);
            AddCustomMesh(root.transform, "ElevatorHood", m.roofBellcast2x2, new Vector3(0.56f, 1.82f, -0.22f), Quaternion.identity, new Vector3(0.36f, 0.44f, 0.38f), p.slateBlueRoof);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "WheatSack1", new Vector3(0.56f, 0.32f, -0.66f), new Vector3(0.32f, 0.28f, 0.28f), p.royalGold);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "WheatSack2", new Vector3(0.24f, 0.28f, -0.72f), new Vector3(0.28f, 0.24f, 0.26f), p.sailCanvas);

            ConfigurePlaceable(placeable, CivilizationManager.SiloBuildingKey, "Royal Silo", new Vector2Int(2, 2), true, p);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 9. Grand Barn (3x2): Lumbung Katedral Gambrel Merah-Krem Beratap Bellcast Bertingkat + Menara Lentera Cupola Tengah!
        /// </summary>
        public static PlaceableObject BuildGrandBarnPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("GrandBarn_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            AddColliderBox(root, new Vector3(0f, 1.45f, 0f), new Vector3(2.88f, 2.9f, 1.88f));

            AddCustomMesh(root.transform, "BarnPlinth", m.plinth3x2, Vector3.zero, Quaternion.identity, Vector3.one, p.cobbleStone);
            AddBox(root.transform, "StoneLower", new Vector3(0f, 0.42f, 0.06f), new Vector3(2.52f, 0.50f, 1.56f), p.warmStone);
            AddBox(root.transform, "CrimsonBarnWalls", new Vector3(0f, 1.12f, 0.06f), new Vector3(2.46f, 0.92f, 1.52f), p.terracottaDeep);
            AddHalfTimberBeams(root.transform, new Vector3(0f, 1.12f, 0.06f), new Vector3(2.48f, 0.92f, 1.54f), p.creamPlaster, true);

            // Atap Gambrel Melengkung + Menara Ventilasi Cupola di Bubungan Tengah!
            AddCustomMesh(root.transform, "BarnBellcastRoof", m.roofBellcast3x2, new Vector3(0f, 1.56f, 0.06f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.96f, 1.08f, 0.98f), p.slateBlueRoof);
            AddCustomMesh(root.transform, "RidgeCupola", m.octagonalTower, new Vector3(0f, 2.52f, 0.06f), Quaternion.identity, new Vector3(0.36f, 0.28f, 0.36f), p.creamPlaster);
            AddCustomMesh(root.transform, "CupolaSpire", m.roofWitchSpire12, new Vector3(0f, 3.02f, 0.06f), Quaternion.identity, new Vector3(0.34f, 0.42f, 0.34f), p.copperPatinaRoof);

            // Gerbang Lengkung Lumbung + Hayloft Katrol + Gerobak Jerami Emas
            AddCustomMesh(root.transform, "BarnArchPortal", m.stoneArchSmall, new Vector3(0f, 0.18f, -0.72f), Quaternion.identity, new Vector3(0.92f, 0.82f, 0.35f), p.creamPlaster);
            AddBox(root.transform, "HayloftGable", new Vector3(0f, 1.86f, -0.58f), new Vector3(0.76f, 0.56f, 0.58f), p.creamPlaster);
            AddCustomMesh(root.transform, "HayloftRoof", m.roofGableSmall, new Vector3(0f, 2.14f, -0.58f), Quaternion.identity, new Vector3(0.80f, 0.72f, 0.68f), p.terracottaRoof);
            AddBox(root.transform, "GoldenHayBale1", new Vector3(-0.94f, 0.34f, -0.68f), new Vector3(0.42f, 0.30f, 0.32f), p.royalGold);
            AddWoodenHandcart(root.transform, new Vector3(0.96f, 0.22f, -0.68f), p);

            ConfigurePlaceable(placeable, CivilizationManager.BarnBuildingKey, "Grand Barn", new Vector2Int(3, 2), true, p);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 10. Feather-Gryphon Coop (2x2): Menara Sarang Segi-Delapan Berpanggung Kayu, Atap Kerucut Hijau & 3 Gryphon Bersayap Emas!
        /// </summary>
        public static PlaceableObject BuildGryphonCoopPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("GryphonCoop_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            AddColliderBox(root, new Vector3(0f, 1.15f, 0f), new Vector3(1.88f, 2.3f, 1.88f));

            AddCustomMesh(root.transform, "CoopPlinth", m.plinth2x2, Vector3.zero, Quaternion.identity, Vector3.one, p.dirtPath);
            AddBox(root.transform, "PastureTurf", new Vector3(0.22f, 0.19f, -0.18f), new Vector3(1.32f, 0.03f, 1.32f), p.grassHillLight);

            // Menara Dovecote Segi-Delapan di atas Panggung Kayu
            AddBox(root.transform, "TimberStilts", new Vector3(-0.42f, 0.36f, 0.38f), new Vector3(0.84f, 0.36f, 0.84f), p.darkTimber);
            AddCustomMesh(root.transform, "OctagonRoostHouse", m.octagonalTower, new Vector3(-0.42f, 0.54f, 0.38f), Quaternion.identity, new Vector3(0.72f, 0.56f, 0.72f), p.creamPlaster);
            AddCustomMesh(root.transform, "RoostWitchCap", m.roofWitchSpire12, new Vector3(-0.42f, 1.56f, 0.38f), Quaternion.identity, new Vector3(0.68f, 0.68f, 0.68f), p.mossTealRoof);
            AddBox(root.transform, "WoodenRamp", new Vector3(-0.14f, 0.38f, -0.16f), new Vector3(0.28f, 0.06f, 0.68f), p.darkTimber).transform.localRotation = Quaternion.Euler(22f, 25f, 0f);

            BuildFenceSpan(root.transform, new Vector3(-0.82f, 0.16f, -0.82f), new Vector3(0.82f, 0.16f, -0.82f), p.darkTimber);
            BuildFenceSpan(root.transform, new Vector3(0.82f, 0.16f, -0.82f), new Vector3(0.82f, 0.16f, 0.82f), p.darkTimber);

            BuildMiniGryphon(root.transform, new Vector3(0.22f, 0.34f, -0.32f), 35f, p);
            BuildMiniGryphon(root.transform, new Vector3(0.52f, 0.34f, 0.18f), -125f, p);
            BuildMiniGryphon(root.transform, new Vector3(-0.42f, 2.98f, 0.38f), 15f, p); // Bertengger di puncak menara!

            ConfigurePlaceable(placeable, "bld_gryphon_coop", "Feather-Gryphon Coop", new Vector2Int(2, 2), true, p);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 11. Town Fountain (2x2): Air Mancur Marmer Segi-Delapan 3 Tingkat dengan 4 Gapura Pancuran & Patung Phoenix Emas!
        /// </summary>
        public static PlaceableObject BuildTownFountainPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("TownFountain_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            AddColliderBox(root, new Vector3(0f, 1.15f, 0f), new Vector3(1.88f, 2.3f, 1.88f));

            AddCustomMesh(root.transform, "PlazaPlinth", m.plinth2x2, Vector3.zero, Quaternion.identity, Vector3.one, p.cobbleStone);
            AddCustomMesh(root.transform, "OctagonMarbleBasin", m.octagonalTower, new Vector3(0f, 0.18f, 0f), Quaternion.identity, new Vector3(1.24f, 0.20f, 1.24f), p.citadelMarble);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "AzurePool", new Vector3(0f, 0.56f, 0f), new Vector3(1.48f, 0.04f, 1.48f), p.riverWater, false);

            AddCustomMesh(root.transform, "FlutedPedestal", m.octagonalTower, new Vector3(0f, 0.56f, 0f), Quaternion.identity, new Vector3(0.34f, 0.48f, 0.34f), p.citadelMarble);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "MiddleChalice", new Vector3(0f, 1.38f, 0f), new Vector3(0.92f, 0.09f, 0.92f), p.citadelMarble);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "CyanSpringGlow", new Vector3(0f, 1.46f, 0f), new Vector3(0.76f, 0.04f, 0.76f), p.aetherCyanGlow, false);

            // Patung Phoenix Bersayap Emas di Puncak Air Mancur
            AddPrimitive(root.transform, PrimitiveType.Sphere, "GoldPhoenixBody", new Vector3(0f, 1.86f, 0f), new Vector3(0.24f, 0.44f, 0.24f), p.royalGold);
            AddBox(root.transform, "GoldPhoenixWings", new Vector3(0f, 1.96f, 0f), new Vector3(0.72f, 0.16f, 0.12f), p.royalGold).transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);

            ConfigurePlaceable(placeable, "bld_fountain", "Alun-Alun Air Mancur", new Vector2Int(2, 2), false, p);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 12. Guild Tavern (3x2): Aula Serikat & Penginapan Beratap Mansard Bellcast + Menara Lonceng Belakang, Kanopi Teras, Tangga Batu & Tiang Panji Matahari Merah (Gambar 2, 4, & 6!).
        /// </summary>
        public static PlaceableObject BuildGuildTavernPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("GuildTavern_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            AddColliderBox(root, new Vector3(0f, 1.5f, 0f), new Vector3(2.88f, 3.0f, 1.88f));

            Material courtyardMat = p.courtyardFlagstone != null ? p.courtyardFlagstone : p.cobbleStone;
            AddCustomMesh(root.transform, "TavernCourtyardPlinth", m.plinth3x2, Vector3.zero, Quaternion.identity, Vector3.one, courtyardMat);

            AddJettiedMedievalBody(root.transform, new Vector3(-0.18f, 0f, 0.12f), new Vector3(2.12f, 0.84f, 1.36f), new Vector3(2.26f, 0.86f, 1.48f), p, out _);
            AddCustomMesh(root.transform, "MainBellcastRoof", m.roofBellcast3x2, new Vector3(-0.18f, 1.86f, 0.12f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.84f, 1.08f, 0.94f), p.terracottaRoof);
            AddRoofDormer(root.transform, new Vector3(-0.56f, 2.22f, -0.34f), 0f, p, m);
            AddRoofDormer(root.transform, new Vector3(0.22f, 2.22f, -0.34f), 0f, p, m);

            // Menara Lonceng Tinggi Berpuncak Runcing di Samping Kanan Belakang (Persis Gambar 2, 3, & 4!)
            AddBox(root.transform, "BelfryStoneTower", new Vector3(0.98f, 1.24f, 0.32f), new Vector3(0.76f, 2.12f, 0.76f), p.warmStone);
            AddBox(root.transform, "BelfryLanternStage", new Vector3(0.98f, 2.52f, 0.32f), new Vector3(0.58f, 0.48f, 0.58f), p.creamPlaster);
            AddCustomMesh(root.transform, "BelfrySpire", m.roofWitchSpire12, new Vector3(0.98f, 2.76f, 0.32f), Quaternion.identity, new Vector3(0.52f, 0.72f, 0.52f), p.terracottaDeep);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "WeathervaneGold", new Vector3(0.98f, 4.32f, 0.32f), Vector3.one * 0.14f, p.royalGold);

            // Kanopi Serambi Kayu Bergaris + Balkon Lantai 2 + Tangga Batu + Tiang Panji Matahari Merah (Gambar 6!)
            AddWoodenBalustradeBalcony(root.transform, new Vector3(-0.18f, 1.06f, -0.68f), 1.62f, 0.30f, 0f, p);
            AddCustomMesh(root.transform, "TavernPorchAwning", m.storefrontAwningWide, new Vector3(-0.18f, 0.98f, -0.58f), Quaternion.identity, new Vector3(1.18f, 1f, 0.92f), p.terracottaStripedAwning != null ? p.terracottaStripedAwning : p.terracottaRoof);
            AddCustomMesh(root.transform, "TavernEntryArch", m.stoneArchSmall, new Vector3(-0.18f, 0.18f, -0.60f), Quaternion.identity, new Vector3(0.68f, 0.64f, 0.45f), p.warmStone);

            // Tiang Bendera Merah Lambang Matahari Emas di Pojok Kiri Pelataran (Gambar 6!)
            AddBox(root.transform, "SunBannerPole", new Vector3(-1.24f, 1.36f, -0.68f), new Vector3(0.08f, 2.40f, 0.08f), p.darkTimber);
            GameObject diamondFlag = AddBox(root.transform, "CrimsonSunDiamond", new Vector3(-1.24f, 2.28f, -0.68f), new Vector3(0.46f, 0.46f, 0.05f), p.bannerCrimson);
            diamondFlag.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "SunCrestGold", new Vector3(-1.24f, 2.28f, -0.71f), new Vector3(0.20f, 0.20f, 0.06f), p.royalGold);

            AddPrimitive(root.transform, PrimitiveType.Cylinder, "AleCask1", new Vector3(0.88f, 0.34f, -0.66f), new Vector3(0.26f, 0.20f, 0.26f), p.planedOak != null ? p.planedOak : p.darkTimber);
            AddStoneChimneyWithPot(root.transform, new Vector3(-1.02f, 2.34f, 0.48f), 1.25f, p, out _);

            ConfigurePlaceable(placeable, "bld_tavern", "Aethervale Guildhall & Inn", new Vector2Int(3, 2), true, p);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 13. Merchant Townhouse (2x2): Rumah Saudagar 4K Bentuk-L Beratap Bellcast Silang, Jendela Oriel Gantung, Balkon Kayu, Cupola Penunjuk Angin & Meja Pameran Depan (Persis Gambar 9!).
        /// </summary>
        public static PlaceableObject BuildTownhousePrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("Townhouse_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            AddColliderBox(root, new Vector3(0f, 1.65f, 0f), new Vector3(1.88f, 3.3f, 1.88f));

            Material courtyardMat = p.courtyardFlagstone != null ? p.courtyardFlagstone : p.cobbleStone;
            Material warmOak = p.planedOak != null ? p.planedOak : p.darkTimber;
            AddCustomMesh(root.transform, "MerchantFlagstoneBase", m.plinth2x2, Vector3.zero, Quaternion.identity, Vector3.one, courtyardMat);

            // Lantai 1 Kayu Serut & Etalase Toko + Lantai 2 Plester Krem Putih Halus Bentuk-L (Persis Gambar 9!)
            AddBox(root.transform, "GroundTimberShop", new Vector3(0.02f, 0.58f, 0.08f), new Vector3(1.42f, 0.80f, 1.40f), warmOak);
            AddBox(root.transform, "MainUpperPlasterWing", new Vector3(-0.18f, 1.44f, 0.14f), new Vector3(1.12f, 0.94f, 1.46f), p.creamPlaster);
            AddHalfTimberBeams(root.transform, new Vector3(-0.18f, 1.44f, 0.14f), new Vector3(1.14f, 0.94f, 1.48f), p.darkTimber, false);

            AddBox(root.transform, "CrossGableRightWing", new Vector3(0.36f, 1.44f, 0.24f), new Vector3(0.96f, 0.94f, 1.08f), p.creamPlaster);
            AddHalfTimberBeams(root.transform, new Vector3(0.36f, 1.44f, 0.24f), new Vector3(0.98f, 0.94f, 1.10f), p.darkTimber, false);

            // Atap Silang L-Plan Bellcast Terakota Hangat + Cupola Penunjuk Angin di Puncak Gable Kanan!
            AddCustomMesh(root.transform, "MainWingRoof", m.roofGable2x2, new Vector3(-0.18f, 1.90f, 0.14f), Quaternion.identity, new Vector3(0.72f, 1.04f, 0.86f), p.terracottaRoof);
            AddRoofGableBargeboards(root.transform, new Vector3(-0.18f, 1.90f, 0.14f), 1.36f, 1.02f, 1.66f, warmOak);

            AddCustomMesh(root.transform, "CrossGableRoof", m.roofGable2x2, new Vector3(0.28f, 1.90f, 0.24f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.68f, 1.02f, 0.72f), p.terracottaRoof);
            AddBox(root.transform, "GableCupolaLouver", new Vector3(0.78f, 2.98f, 0.24f), new Vector3(0.24f, 0.26f, 0.24f), warmOak);
            AddCustomMesh(root.transform, "CupolaCap", m.roofSpire4, new Vector3(0.78f, 3.12f, 0.24f), Quaternion.identity, new Vector3(0.22f, 0.22f, 0.22f), p.terracottaDeep);

            // Jendela Oriel Kayu Menjorok di Dinding Gable Kanan + Balkon Kayu Berpagar di Sudut Tengah (Persis Gambar 9!)
            AddOrielBayWindow(root.transform, new Vector3(0.84f, 1.56f, 0.24f), 90f, p, m);
            AddWoodenBalustradeBalcony(root.transform, new Vector3(0.22f, 1.08f, -0.46f), 0.74f, 0.34f, 0f, p);
            AddBushCluster(root.transform, new Vector3(0.22f, 1.18f, -0.46f), 0.16f, p.foliageBright, p.flowerYellow);

            // Atap Papan Kayu Miring Toko Lantai 1 + Meja Pameran Keramik, Bangku Depan, Tiang Tali Umbul-Umbul & Topiary!
            AddCustomMesh(root.transform, "LowerPlankShopRoof", m.storefrontAwningWide, new Vector3(0.32f, 0.98f, -0.48f), Quaternion.identity, new Vector3(0.82f, 1.05f, 0.95f), warmOak);
            AddBox(root.transform, "DisplayTable", new Vector3(0.08f, 0.28f, -0.76f), new Vector3(0.64f, 0.22f, 0.28f), warmOak);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "CeramicJarA", new Vector3(-0.06f, 0.44f, -0.76f), new Vector3(0.11f, 0.08f, 0.11f), p.creamPlaster);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "CeramicJarB", new Vector3(0.18f, 0.44f, -0.76f), new Vector3(0.10f, 0.09f, 0.10f), p.ochreAmberRoof != null ? p.ochreAmberRoof : p.royalGold);
            AddBox(root.transform, "StreetBench", new Vector3(-0.56f, 0.24f, -0.84f), new Vector3(0.54f, 0.14f, 0.18f), warmOak);
            AddPottedTopiary(root.transform, new Vector3(-0.80f, 0.18f, -0.36f), 0.25f, p);

            AddShutteredWindow(root.transform, new Vector3(-0.22f, 1.52f, -0.60f), 0f, p);
            AddStoneChimneyWithPot(root.transform, new Vector3(-0.58f, 2.52f, 0.56f), 1.15f, p, out _);

            ConfigurePlaceable(placeable, "bld_townhouse", "Merchant Townhouse", new Vector2Int(2, 2), true, p);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 14. Market Stall (2x1): Paviliun Bazar Kerajaan Beratap Tenda Lengkung & Lentera Gantung!
        /// </summary>
        public static PlaceableObject BuildMarketStallPrefab(string path, PaletteMaterials p)
        {
            GameObject root = new GameObject("MarketStall_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            AddColliderBox(root, new Vector3(0f, 0.85f, 0f), new Vector3(1.92f, 1.7f, 0.96f));

            AddBox(root.transform, "CobbleBase", new Vector3(0f, 0.06f, 0f), new Vector3(1.92f, 0.12f, 0.94f), p.cobbleStone);
            Mesh bellHip = ProceduralMeshBuilder.CreateBellcastHipRoofMesh(0.96f, 0.46f, 0.92f, 0.35f);
            Mesh savedCanopy = SaveMeshAsset("Market_PavilionCanopy", bellHip);

            for (int s = -1; s <= 1; s += 2)
            {
                float cx = s * 0.48f;
                AddBox(root.transform, $"Counter_{s}", new Vector3(cx, 0.36f, 0f), new Vector3(0.84f, 0.46f, 0.62f), p.darkTimber);
                AddBox(root.transform, $"CounterCloth_{s}", new Vector3(cx, 0.42f, -0.29f), new Vector3(0.76f, 0.32f, 0.06f), s < 0 ? p.bannerCrimson : p.bannerRoyalBlue);

                for (int px = -1; px <= 1; px += 2)
                {
                    for (int pz = -1; pz <= 1; pz += 2)
                    {
                        AddBox(root.transform, $"Post_{s}_{px}_{pz}", new Vector3(cx + px * 0.38f, 0.78f, pz * 0.28f), new Vector3(0.06f, 1.28f, 0.06f), p.darkTimber);
                    }
                }

                Material canopyMat = s < 0 ? p.bannerCrimson : p.bannerRoyalBlue;
                AddCustomMesh(root.transform, $"PavilionTent_{s}", savedCanopy, new Vector3(cx, 1.36f, 0f), Quaternion.identity, Vector3.one, canopyMat);
                AddPrimitive(root.transform, PrimitiveType.Sphere, $"GoldFinial_{s}", new Vector3(cx, 1.84f, 0f), Vector3.one * 0.11f, p.royalGold);

                AddPrimitive(root.transform, PrimitiveType.Sphere, $"GoodsA_{s}", new Vector3(cx - 0.18f, 0.64f, -0.06f), Vector3.one * 0.18f, p.royalGold);
                AddPrimitive(root.transform, PrimitiveType.Sphere, $"GoodsB_{s}", new Vector3(cx + 0.16f, 0.64f, -0.06f), Vector3.one * 0.18f, s < 0 ? p.flowerCoral : p.aetherCyanGlow);
            }

            ConfigurePlaceable(placeable, "bld_market_stall", "Pasar Alun-Alun", new Vector2Int(2, 1), true, p);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 15. Gate Watchtower (2x2): Menara Barbican Segi-Delapan Marmer, Balkon Machicolation Kayu, Witch-Spire Tinggi & Anglik Api!
        /// </summary>
        public static PlaceableObject BuildGateWatchtowerPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("GateWatchtower_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            AddColliderBox(root, new Vector3(0f, 2.0f, 0f), new Vector3(1.88f, 4.0f, 1.88f));

            AddCustomMesh(root.transform, "TowerPlinth", m.plinth2x2, Vector3.zero, Quaternion.identity, Vector3.one, p.cobbleStone);

            // Gunakan sculpted BG3 Medieval Stone Watchtower Full PBR (Hunyuan3D-2.1) — alas bundar dibenamkan rapi di bawah plinth!
            if (AttachScaledGlbModel(Bg3WatchtowerGlb, root.transform, "BG3_StoneWatchtower_PBR", 3.45f, -0.04f, 0f) == null)
            {
                AddCustomMesh(root.transform, "BatteredOctagonBase", m.octagonalTower, new Vector3(0f, 0.18f, 0f), Quaternion.identity, new Vector3(1.06f, 0.52f, 1.06f), p.cobbleStone);
                AddCustomMesh(root.transform, "MarbleOctagonShaft", m.octagonalTower, new Vector3(0f, 1.08f, 0f), Quaternion.identity, new Vector3(0.88f, 1.05f, 0.88f), p.warmStone);
                AddCustomMesh(root.transform, "TimberHoardingGallery", m.octagonalTower, new Vector3(0f, 2.86f, 0f), Quaternion.Euler(0f, 22.5f, 0f), new Vector3(1.08f, 0.28f, 1.08f), p.darkTimber);
                AddCustomMesh(root.transform, "BarbicanWitchSpire", m.roofWitchSpire12, new Vector3(0f, 3.36f, 0f), Quaternion.identity, new Vector3(0.92f, 0.96f, 0.92f), p.slateBlueRoof);
            }

            AddPrimitive(root.transform, PrimitiveType.Sphere, "WatchBrazierFlame", new Vector3(0.76f, 1.45f, -0.62f), new Vector3(0.18f, 0.22f, 0.18f), p.emberGlow);

            ConfigurePlaceable(placeable, "bld_watchtower", "Menara Penjaga Jembatan", new Vector2Int(2, 2), true, p);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 16. Stone Well (1x1): Sumur Harapan Segi-Delapan Berkanopi Witch-Cap Melengkung & Bunga Merambat!
        /// </summary>
        public static PlaceableObject BuildStoneWellPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("StoneWell_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            AddColliderBox(root, new Vector3(0f, 0.95f, 0f), new Vector3(0.94f, 1.90f, 0.94f));

            AddCustomMesh(root.transform, "WellPlinth", m.plinth1x1, Vector3.zero, Quaternion.identity, Vector3.one, p.cobbleStone);
            AddCustomMesh(root.transform, "OctagonWellCurb", m.octagonalTower, new Vector3(0f, 0.16f, 0f), Quaternion.identity, new Vector3(0.56f, 0.26f, 0.56f), p.citadelMarble);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "SpringWater", new Vector3(0f, 0.60f, 0f), new Vector3(0.58f, 0.03f, 0.58f), p.aetherCyanGlow, false);

            AddBox(root.transform, "PostL", new Vector3(-0.32f, 0.98f, 0f), new Vector3(0.08f, 0.84f, 0.08f), p.darkTimber);
            AddBox(root.transform, "PostR", new Vector3(0.32f, 0.98f, 0f), new Vector3(0.08f, 0.84f, 0.08f), p.darkTimber);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "WinchAxle", new Vector3(0f, 1.12f, 0f), new Vector3(0.06f, 0.34f, 0.06f), p.darkTimber).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "OakBucket", new Vector3(0f, 0.78f, 0f), new Vector3(0.18f, 0.10f, 0.18f), p.darkTimber);
            AddCustomMesh(root.transform, "FlaredWellWitchHood", m.roofWitchSpire12, new Vector3(0f, 1.34f, 0f), Quaternion.identity, new Vector3(0.52f, 0.46f, 0.52f), p.slateBlueRoof);
            AddBushCluster(root.transform, new Vector3(0.34f, 0.24f, -0.30f), 0.18f, p.foliageBright, p.flowerYellow);

            ConfigurePlaceable(placeable, "bld_stone_well", "Sumur Batu Desa", Vector2Int.one, true, p);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 17. Mine Shaft (2x2): Gapura Batu Tebing 3D, Menara Katrol Headframe Tambang, Rel Besi & Lori Kristal!
        /// </summary>
        public static PlaceableObject BuildMineShaftPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("MineShaft_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddColliderBox(root, new Vector3(0f, 1.35f, 0f), new Vector3(1.92f, 2.70f, 1.92f));

            AddCustomMesh(root.transform, "MinePlinth", m.plinth2x2, Vector3.zero, Quaternion.identity, Vector3.one, p.cobbleStone);

            // Tebing Batu + Gapura Terowongan Batu Lengkung 3D + Ruang Gelap
            AddBox(root.transform, "CliffBackdrop", new Vector3(0f, 0.96f, 0.34f), new Vector3(1.74f, 1.56f, 1.08f), p.slateStone);
            AddCustomMesh(root.transform, "TunnelStoneArch", m.stoneArchSmall, new Vector3(0f, 0.18f, -0.22f), Quaternion.identity, new Vector3(1.18f, 1.08f, 0.95f), p.warmStone);
            AddBox(root.transform, "AbyssCore", new Vector3(0f, 0.82f, -0.14f), new Vector3(0.88f, 1.16f, 0.12f), p.darkTimber);

            // Menara Katrol A-Frame Headframe di Atas Portal
            AddBox(root.transform, "HeadframeLegL", new Vector3(-0.46f, 1.62f, -0.28f), new Vector3(0.12f, 1.48f, 0.12f), p.darkTimber).transform.localRotation = Quaternion.Euler(14f, 0f, -12f);
            AddBox(root.transform, "HeadframeLegR", new Vector3(0.46f, 1.62f, -0.28f), new Vector3(0.12f, 1.48f, 0.12f), p.darkTimber).transform.localRotation = Quaternion.Euler(14f, 0f, 12f);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "SheavePulleyWheel", new Vector3(0f, 2.28f, -0.28f), new Vector3(0.48f, 0.05f, 0.48f), p.royalGold).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            // Rel Besi & Lori Penuh Emas + Kristal Mythril
            AddBox(root.transform, "RailL", new Vector3(-0.22f, 0.21f, -0.48f), new Vector3(0.05f, 0.05f, 1.04f), p.slateStone);
            AddBox(root.transform, "RailR", new Vector3(0.22f, 0.21f, -0.48f), new Vector3(0.05f, 0.05f, 1.04f), p.slateStone);
            AddBox(root.transform, "MinecartTub", new Vector3(0f, 0.42f, -0.64f), new Vector3(0.52f, 0.34f, 0.68f), p.slateStone);
            AddCustomMesh(root.transform, "CartMythrilSpire", m.roofSpire4, new Vector3(0.08f, 0.56f, -0.62f), Quaternion.Euler(12f, 30f, -15f), new Vector3(0.24f, 0.36f, 0.24f), p.aetherCyanGlow);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "CartGoldOre", new Vector3(-0.10f, 0.64f, -0.66f), new Vector3(0.24f, 0.20f, 0.24f), p.royalGold);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "MinerLantern", new Vector3(0.58f, 1.38f, -0.46f), new Vector3(0.18f, 0.24f, 0.18f), p.windowWarmGlow);

            ConfigurePlaceable(placeable, MiningAndSmithingManager.MineShaftBuildingId, "Pos Terowongan Tambang", new Vector2Int(2, 2), true, p);
            ConfigureEnhancer(enhancer, 2.65f);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 18. Ore Smelter (3x2): Dua Tungku Tinggi Segi-Delapan Berbata & Tembaga, Saluran Logam Cair Membara & Piramida Ingot!
        /// </summary>
        public static PlaceableObject BuildOreSmelterPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("OreSmelter_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddColliderBox(root, new Vector3(0f, 1.50f, 0f), new Vector3(2.90f, 3.00f, 1.90f));

            AddCustomMesh(root.transform, "SmelterPlinth", m.plinth3x2, Vector3.zero, Quaternion.identity, Vector3.one, p.cobbleStone);

            for (int f = -1; f <= 1; f += 2)
            {
                float fx = f * 0.76f;
                AddCustomMesh(root.transform, $"OctagonBlastFurnace_{f}", m.octagonalTower, new Vector3(fx, 0.18f, 0.20f), Quaternion.identity, new Vector3(0.84f, 1.12f, 0.84f), f < 0 ? p.herringboneBrick : p.slateStone);
                AddCustomMesh(root.transform, $"CopperCrown_{f}", m.octagonalTower, new Vector3(fx, 2.18f, 0.20f), Quaternion.identity, new Vector3(0.56f, 0.26f, 0.56f), p.copperPatinaRoof);
                AddCustomMesh(root.transform, $"FurnaceArch_{f}", m.stoneArchSmall, new Vector3(fx, 0.18f, -0.34f), Quaternion.identity, new Vector3(0.54f, 0.54f, 0.36f), p.cobbleStone);
                AddBox(root.transform, $"MoltenMouth_{f}", new Vector3(fx, 0.52f, -0.32f), new Vector3(0.38f, 0.44f, 0.08f), p.emberGlow);
                AddStoneChimneyWithPot(root.transform, new Vector3(fx, 2.76f, 0.20f), 0.52f, p, out _);
            }

            AddBox(root.transform, "MoltenChannel", new Vector3(0f, 0.38f, -0.38f), new Vector3(1.48f, 0.14f, 0.24f), p.emberGlow);
            AddCustomMesh(root.transform, "CrucibleOctagon", m.octagonalTower, new Vector3(0f, 0.18f, -0.66f), Quaternion.identity, new Vector3(0.46f, 0.26f, 0.46f), p.slateStone);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "MoltenGoldBath", new Vector3(0f, 0.67f, -0.66f), new Vector3(0.52f, 0.03f, 0.52f), p.emberGlow, false);

            for (int ig = 0; ig < 3; ig++)
            {
                AddBox(root.transform, $"GoldIngot_{ig}", new Vector3(1.02f, 0.24f + ig * 0.09f, -0.64f), new Vector3(0.32f, 0.08f, 0.16f), p.royalGold);
                AddBox(root.transform, $"MythrilIngot_{ig}", new Vector3(-1.02f, 0.24f + ig * 0.09f, -0.64f), new Vector3(0.32f, 0.08f, 0.16f), p.aetherCyanGlow);
            }

            ConfigurePlaceable(placeable, MiningAndSmithingManager.OreSmelterBuildingId, "Tungku Peleburan Bijih", new Vector2Int(3, 2), true, p);
            ConfigureEnhancer(enhancer, 3.15f);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 19. Royal Armor Smithy (3x3): Aula Pandai Besi Kerajaan Beratap Tembaga & Slate-Biru + Rotunda Tempa Segi-Delapan Terbuka!
        /// </summary>
        public static PlaceableObject BuildArmorSmithyPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("RoyalArmorSmithy_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddColliderBox(root, new Vector3(0f, 1.65f, 0f), new Vector3(2.90f, 3.30f, 2.90f));

            AddCustomMesh(root.transform, "ArmoryPlinth", m.plinth3x3, Vector3.zero, Quaternion.identity, Vector3.one, p.cobbleStone);

            // Aula Gudang Zirah 2 Lantai Beratap Bellcast Slate-Biru + Jendela Mawar Emas
            AddJettiedMedievalBody(root.transform, new Vector3(-0.38f, 0f, 0.34f), new Vector3(1.88f, 0.94f, 1.96f), new Vector3(2.04f, 0.90f, 2.12f), p, out _);
            AddCustomMesh(root.transform, "ArmoryBellcastRoof", m.roofBellcast3x2, new Vector3(-0.38f, 1.98f, 0.34f), Quaternion.identity, new Vector3(1.04f, 1.06f, 0.82f), p.slateBlueRoof);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "GuildCrestShield", new Vector3(-0.38f, 1.56f, -0.74f), new Vector3(0.54f, 0.05f, 0.54f), p.royalGold).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            AddStoneChimneyWithPot(root.transform, new Vector3(0.78f, 1.85f, 0.68f), 2.75f, p, out _);

            // Paviliun Rotunda Tempa Terbuka Beratap Witch-Spire Tembaga di Kanan Depan!
            for (int cl = 0; cl < 4; cl++)
            {
                float ca = (cl / 4f) * Mathf.PI * 2f + 0.78f;
                AddBox(root.transform, $"RotundaCol_{cl}", new Vector3(0.84f + Mathf.Cos(ca) * 0.48f, 0.84f, -0.54f + Mathf.Sin(ca) * 0.48f), new Vector3(0.10f, 1.32f, 0.10f), p.darkTimber);
            }
            AddCustomMesh(root.transform, "ForgeRotundaHood", m.roofWitchSpire12, new Vector3(0.84f, 1.48f, -0.54f), Quaternion.identity, new Vector3(0.68f, 0.74f, 0.68f), p.copperPatinaRoof);

            AddBox(root.transform, "AnvilStump", new Vector3(0.84f, 0.32f, -0.54f), new Vector3(0.28f, 0.28f, 0.28f), p.darkTimber);
            AddBox(root.transform, "MasterAnvil", new Vector3(0.84f, 0.52f, -0.54f), new Vector3(0.46f, 0.16f, 0.22f), p.slateStone);
            AddBox(root.transform, "WeaponDisplayRack", new Vector3(-0.48f, 0.54f, -1.06f), new Vector3(1.24f, 0.66f, 0.14f), p.darkTimber);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "GoldAegisShield", new Vector3(-0.82f, 0.58f, -1.14f), new Vector3(0.36f, 0.03f, 0.36f), p.royalGold).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "CrimsonShield", new Vector3(-0.14f, 0.58f, -1.14f), new Vector3(0.36f, 0.03f, 0.36f), p.bannerCrimson).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            AddBox(root.transform, "MythrilWarblade", new Vector3(-0.48f, 0.66f, -1.14f), new Vector3(0.09f, 0.72f, 0.04f), p.aetherCyanGlow);

            ConfigurePlaceable(placeable, MiningAndSmithingManager.ArmorSmithyBuildingId, "Bengkel Senjata & Armor", new Vector2Int(3, 3), true, p);
            ConfigureEnhancer(enhancer, 3.45f);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 20. Grand Windmill (3x3): Kincir Angin Smock-Mill Segi-Delapan 3 Tingkat Berbalkon Panggung & Kubah Tembaga Verdigris!
        /// </summary>
        public static PlaceableObject BuildGrandWindmillPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("GrandWindmill_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddColliderBox(root, new Vector3(0f, 2.2f, 0f), new Vector3(2.85f, 4.4f, 2.85f));

            AddCustomMesh(root.transform, "WindmillPlinth", m.plinth3x3, Vector3.zero, Quaternion.identity, Vector3.one, p.cobbleStone);

            // Menara Segi-Delapan 3 Tingkat Meruncing + Balkon Kayu Melingkar
            AddCustomMesh(root.transform, "OctagonStoneBastion", m.octagonalTower, new Vector3(0f, 0.20f, 0.12f), Quaternion.identity, new Vector3(1.56f, 0.68f, 1.56f), p.warmStone);
            AddCustomMesh(root.transform, "StageBalconyDeck", m.octagonalTower, new Vector3(0f, 1.44f, 0.12f), Quaternion.Euler(0f, 22.5f, 0f), new Vector3(1.86f, 0.06f, 1.86f), p.darkTimber);
            AddCustomMesh(root.transform, "OctagonBrickMid", m.octagonalTower, new Vector3(0f, 1.54f, 0.12f), Quaternion.identity, new Vector3(1.28f, 0.64f, 1.28f), p.herringboneBrick);
            AddCustomMesh(root.transform, "OctagonPlasterTop", m.octagonalTower, new Vector3(0f, 2.68f, 0.12f), Quaternion.identity, new Vector3(1.04f, 0.56f, 1.04f), p.creamPlaster);
            AddCustomMesh(root.transform, "CopperWitchDomeCap", m.roofWitchSpire12, new Vector3(0f, 3.68f, 0.12f), Quaternion.identity, new Vector3(0.96f, 0.88f, 0.96f), p.copperPatinaRoof);

            AddCustomMesh(root.transform, "MillArchDoor", m.stoneArchSmall, new Vector3(0f, 0.20f, -0.96f), Quaternion.identity, new Vector3(0.72f, 0.68f, 0.42f), p.citadelMarble);
            AddWoodenHandcart(root.transform, new Vector3(0.94f, 0.18f, -0.84f), p);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "GrainSackA", new Vector3(-0.88f, 0.34f, -0.82f), new Vector3(0.32f, 0.30f, 0.28f), p.sailCanvas);

            GameObject rotor = new GameObject("WindmillRotor");
            rotor.transform.SetParent(root.transform, false);
            rotor.transform.localPosition = new Vector3(0f, 3.36f, -0.78f);
            AddPrimitive(rotor.transform, PrimitiveType.Sphere, "RotorHub", Vector3.zero, Vector3.one * 0.30f, p.royalGold);
            for (int b = 0; b < 4; b++)
            {
                GameObject arm = new GameObject($"GrandBlade_{b}");
                arm.transform.SetParent(rotor.transform, false);
                arm.transform.localRotation = Quaternion.Euler(0f, 0f, b * 90f + 18f);
                AddBox(arm.transform, "MainSpar", new Vector3(0f, 1.02f, 0f), new Vector3(0.08f, 2.02f, 0.08f), p.darkTimber);
                AddBox(arm.transform, "CanvasSail", new Vector3(0.22f, 1.14f, -0.03f), new Vector3(0.38f, 1.54f, 0.03f), p.sailCanvas);
            }

            ConfigurePlaceable(placeable, "bld_grand_windmill", "Kincir Angin Raya", new Vector2Int(3, 3), true, p);
            ConfigureEnhancer(enhancer, 4.75f);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 21. Deep Quarry (4x3): Tambang Terbuka Berundak Kristal Mythril, Roda Treadwheel Medieval & Menara Derek Jib Raksasa!
        /// </summary>
        public static PlaceableObject BuildDeepQuarryPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("DeepQuarry_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddColliderBox(root, new Vector3(0f, 1.85f, 0f), new Vector3(3.90f, 3.70f, 2.90f));

            AddCustomMesh(root.transform, "QuarryPlinth", m.plinth4x3, Vector3.zero, Quaternion.identity, Vector3.one, p.cobbleStone);

            // Dinding Tambang Terbuka Berundak + Urat Kristal Menyala di Dasar Galian
            AddBox(root.transform, "QuarryRimNorth", new Vector3(0f, 0.48f, 1.14f), new Vector3(3.72f, 0.54f, 0.56f), p.slateStone);
            AddBox(root.transform, "QuarryRimSouth", new Vector3(0f, 0.36f, -1.14f), new Vector3(3.72f, 0.34f, 0.48f), p.slateStone);
            AddBox(root.transform, "QuarryRimWest", new Vector3(-1.58f, 0.48f, 0f), new Vector3(0.56f, 0.54f, 2.68f), p.slateStone);
            AddBox(root.transform, "QuarryRimEast", new Vector3(1.58f, 0.48f, 0f), new Vector3(0.56f, 0.54f, 2.68f), p.slateStone);
            AddCustomMesh(root.transform, "DeepCrystalSpireA", m.roofSpire4, new Vector3(-0.78f, 0.18f, 0.24f), Quaternion.Euler(15f, 20f, -12f), new Vector3(0.38f, 0.58f, 0.38f), p.aetherCyanGlow);
            AddCustomMesh(root.transform, "DeepGoldSpireB", m.roofSpire4, new Vector3(-0.32f, 0.18f, -0.36f), Quaternion.Euler(-12f, 55f, 14f), new Vector3(0.34f, 0.48f, 0.34f), p.royalGold);

            // Rumah Mesin Katrol Beratap Bellcast + Roda Treadwheel Kayu Raksasa + Menara Derek
            AddBox(root.transform, "HoistHouse", new Vector3(1.04f, 0.96f, 0.42f), new Vector3(1.18f, 1.12f, 1.22f), p.herringboneBrick);
            AddHalfTimberBeams(root.transform, new Vector3(1.04f, 0.96f, 0.42f), new Vector3(1.20f, 1.12f, 1.24f), p.darkTimber, true);
            AddCustomMesh(root.transform, "HoistBellcastRoof", m.roofBellcast2x2, new Vector3(1.04f, 1.52f, 0.42f), Quaternion.identity, new Vector3(0.72f, 0.68f, 0.74f), p.slateBlueRoof);
            AddPrimitive(root.transform, PrimitiveType.Cylinder, "TreadwheelDrum", new Vector3(0.34f, 1.12f, 0.78f), new Vector3(1.18f, 0.14f, 1.18f), p.darkTimber);

            AddBox(root.transform, "CraneMast", new Vector3(0.32f, 1.88f, 0.32f), new Vector3(0.24f, 3.16f, 0.24f), p.darkTimber);
            GameObject boom = AddBox(root.transform, "CraneBoomArm", new Vector3(-0.38f, 2.88f, 0.08f), new Vector3(0.16f, 2.15f, 0.16f), p.darkTimber);
            boom.transform.localRotation = Quaternion.Euler(14f, 0f, 52f);
            AddBox(root.transform, "HoistCable", new Vector3(-1.02f, 2.08f, -0.10f), new Vector3(0.04f, 1.56f, 0.04f), p.sailCanvas);
            AddBox(root.transform, "SuspendedOreCrate", new Vector3(-1.02f, 1.22f, -0.10f), new Vector3(0.58f, 0.42f, 0.58f), p.darkTimber);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "CrateMythril", new Vector3(-1.02f, 1.48f, -0.10f), new Vector3(0.38f, 0.28f, 0.38f), p.aetherCyanGlow);

            ConfigurePlaceable(placeable, MiningAndSmithingManager.DeepQuarryBuildingId, "Penggali Tambang Dalam", new Vector2Int(4, 3), true, p);
            ConfigureEnhancer(enhancer, 3.85f);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 22. Grand Noble Manor (4x4): Puri Bertingkat Tebing Bergaya Gambar 8 — Paviliun Majemuk Beratap Oker Emas & Terakota, Balkon Kayu Gantung, Tangga Kayu Melengkung & Taman Pelataran!
        /// </summary>
        public static PlaceableObject BuildGrandManorPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("GrandNobleManor_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddColliderBox(root, new Vector3(0f, 2.35f, 0f), new Vector3(3.90f, 4.70f, 3.90f));

            Material courtyardMat = p.courtyardFlagstone != null ? p.courtyardFlagstone : p.cobbleStone;
            Material warmOak = p.planedOak != null ? p.planedOak : p.darkTimber;
            Material ochreRoof = p.ochreAmberRoof != null ? p.ochreAmberRoof : p.terracottaRoof;

            AddCustomMesh(root.transform, "ManorFlagstoneTerrace", m.plinth4x4, Vector3.zero, Quaternion.identity, Vector3.one, courtyardMat);

            // Puri Utama Tinggi di Belakang (Lantai 1 Batu Lengkung + Lantai 2/3 Plester Krem & Balkon Kayu - Gambar 8!)
            AddJettiedMedievalBody(root.transform, new Vector3(-0.22f, 0f, 0.68f), new Vector3(2.26f, 1.18f, 1.68f), new Vector3(2.42f, 1.18f, 1.82f), p, out _);
            AddCustomMesh(root.transform, "UpperManorBellcastRoof", m.roofBellcast4x4, new Vector3(-0.22f, 2.52f, 0.68f), Quaternion.identity, new Vector3(0.76f, 1.06f, 0.82f), p.terracottaRoof);
            AddBox(root.transform, "SummitCupola", new Vector3(-0.22f, 3.92f, 0.68f), new Vector3(0.56f, 0.46f, 0.56f), warmOak);
            AddCustomMesh(root.transform, "SummitFinialCap", m.roofWitchSpire12, new Vector3(-0.22f, 4.15f, 0.68f), Quaternion.identity, new Vector3(0.42f, 0.46f, 0.42f), p.terracottaDeep);
            AddPrimitive(root.transform, PrimitiveType.Sphere, "SummitOrb", new Vector3(-0.22f, 5.16f, 0.68f), Vector3.one * 0.18f, p.royalGold);

            // Dua Paviliun Bertingkat di Sisi Kiri & Kanan Depan Beratap Oker Kuning Hangat (Persis Komposisi Gambar 8!)
            AddJettiedMedievalBody(root.transform, new Vector3(0.92f, 0f, -0.34f), new Vector3(1.36f, 0.92f, 1.42f), new Vector3(1.48f, 0.88f, 1.54f), p, out _);
            AddCustomMesh(root.transform, "EastPavilionOchreRoof", m.roofGable2x2, new Vector3(0.92f, 1.96f, -0.34f), Quaternion.identity, new Vector3(0.86f, 0.92f, 0.86f), ochreRoof);

            // Paviliun Panggung Kayu Kiri Depan + Balkon Menjorok + Tangga Kayu Melengkung Turun ke Pelataran!
            for (int px = -1; px <= 1; px += 2)
            {
                for (int pz = -1; pz <= 1; pz += 2)
                {
                    AddBox(root.transform, $"StiltPillar_{px}_{pz}", new Vector3(-1.08f + px * 0.46f, 0.62f, -0.46f + pz * 0.46f), new Vector3(0.12f, 0.92f, 0.12f), warmOak);
                }
            }
            AddBox(root.transform, "WestStiltChamber", new Vector3(-1.08f, 1.48f, -0.46f), new Vector3(1.18f, 0.84f, 1.18f), p.creamPlaster);
            AddHalfTimberBeams(root.transform, new Vector3(-1.08f, 1.48f, -0.46f), new Vector3(1.20f, 0.84f, 1.20f), warmOak, true);
            AddCustomMesh(root.transform, "WestPavilionOchreRoof", m.roofGableSmall, new Vector3(-1.08f, 1.90f, -0.46f), Quaternion.identity, new Vector3(1.12f, 1.12f, 1.06f), ochreRoof);
            AddWoodenBalustradeBalcony(root.transform, new Vector3(-1.68f, 1.12f, -0.46f), 0.86f, 0.36f, -90f, p);
            AddWoodenBalustradeBalcony(root.transform, new Vector3(1.68f, 1.08f, -0.34f), 0.86f, 0.36f, 90f, p);

            // Tangga Kayu Melengkung Menghubungkan Lantai 2 ke Pelataran Depan (Persis Gambar 8!)
            for (int st = 0; st < 7; st++)
            {
                float t = st / 6f;
                float ang = Mathf.Lerp(-0.15f, 0.65f, t);
                Vector3 stepPos = new Vector3(
                    Mathf.Lerp(-0.46f, -0.12f, t) + Mathf.Sin(ang) * 0.18f,
                    Mathf.Lerp(1.06f, 0.24f, t),
                    Mathf.Lerp(-0.36f, -1.28f, t));
                GameObject tread = AddBox(root.transform, $"CurvedStair_{st}", stepPos, new Vector3(0.46f, 0.08f, 0.22f), warmOak);
                tread.transform.localRotation = Quaternion.Euler(0f, t * 26f, 0f);
                AddBox(tread.transform, "BalusterL", new Vector3(-0.20f, 0.16f, 0f), new Vector3(0.08f, 2.8f, 0.18f), warmOak);
                AddBox(tread.transform, "BalusterR", new Vector3(0.20f, 0.16f, 0f), new Vector3(0.08f, 2.8f, 0.18f), warmOak);
            }

            AddCustomMesh(root.transform, "LoggiaCenterArch", m.stoneArchSmall, new Vector3(-0.12f, 0.22f, -0.18f), Quaternion.identity, new Vector3(0.92f, 0.86f, 0.56f), p.warmStone);
            AddPottedTopiary(root.transform, new Vector3(-1.32f, 0.22f, -1.42f), 0.28f, p);
            AddPottedTopiary(root.transform, new Vector3(0.88f, 0.22f, -1.42f), 0.26f, p);

            ConfigurePlaceable(placeable, "bld_grand_manor", "Kastil Bangsawan Raya", new Vector2Int(4, 4), true, p);
            ConfigureEnhancer(enhancer, 4.85f);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 24. Canal Watermill & Bakery (3x2): Toko Roti Kanal Berteras + Kincir Air Samping + Cerobong Bata (Auto-GLB PBR jika tersedia!).
        /// </summary>
        public static PlaceableObject BuildCanalWatermillBakeryPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("CanalWatermillBakery_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            ProductionBuilding prod = root.AddComponent<ProductionBuilding>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddColliderBox(root, new Vector3(0f, 1.45f, 0f), new Vector3(2.86f, 2.90f, 1.88f));

            Material courtyardMat = p.courtyardFlagstone != null ? p.courtyardFlagstone : p.cobbleStone;
            Material wood = p.planedOak != null ? p.planedOak : p.darkTimber;
            AddCustomMesh(root.transform, "CanalCourtyardBase", m.plinth3x2, Vector3.zero, Quaternion.identity, Vector3.one, courtyardMat);

            MeshRenderer tintBody = null;
            if (AttachScaledGlbModel(CanalWatermillBakeryGlb, root.transform, "CanalWatermillBakery_PBR", 2.75f, 0.14f, 0f) == null)
            {
                AddBox(root.transform, "StoneBaseHall", new Vector3(-0.22f, 0.58f, 0.08f), new Vector3(2.05f, 0.80f, 1.44f), p.warmStone);
                GameObject loft = AddBox(root.transform, "PlasterBakeryLoft", new Vector3(-0.22f, 1.32f, 0.08f), new Vector3(2.16f, 0.72f, 1.52f), p.creamPlaster);
                tintBody = loft.GetComponent<MeshRenderer>();
                AddHalfTimberBeams(root.transform, new Vector3(-0.22f, 1.32f, 0.08f), new Vector3(2.18f, 0.72f, 1.54f), p.darkTimber, true);
                AddCustomMesh(root.transform, "ShingleGableRoof", m.roofGable3x2, new Vector3(-0.22f, 1.68f, 0.08f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.90f, 1.05f, 0.88f), p.terracottaRoof);
                AddStoneChimneyWithPot(root.transform, new Vector3(-0.98f, 1.98f, 0.42f), 1.55f, p, out _);

                AddCustomMesh(root.transform, "BreadAwning", m.storefrontAwningWide, new Vector3(-0.22f, 1.04f, -0.68f), Quaternion.identity, Vector3.one, p.terracottaStripedAwning != null ? p.terracottaStripedAwning : p.bannerCrimson);
                AddBox(root.transform, "BakeryCounter", new Vector3(-0.22f, 0.36f, -0.76f), new Vector3(1.10f, 0.34f, 0.32f), wood);
                AddPrimitive(root.transform, PrimitiveType.Sphere, "RoyalLoaf1", new Vector3(-0.42f, 0.56f, -0.76f), new Vector3(0.24f, 0.14f, 0.16f), p.royalGold);
                AddPrimitive(root.transform, PrimitiveType.Sphere, "RoyalLoaf2", new Vector3(-0.08f, 0.56f, -0.76f), new Vector3(0.24f, 0.14f, 0.16f), p.royalGold);
                AddPrimitive(root.transform, PrimitiveType.Sphere, "WheatSack", new Vector3(0.52f, 0.34f, -0.68f), new Vector3(0.30f, 0.30f, 0.26f), p.sailCanvas);

                GameObject wheelHolder = new GameObject("WaterwheelSidePivot");
                wheelHolder.transform.SetParent(root.transform, false);
                wheelHolder.transform.localPosition = new Vector3(1.04f, 0.86f, 0.08f);
                wheelHolder.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                wheelHolder.AddComponent<Aethervale.Visuals.WindmillRotorSpinner>();

                AddPrimitive(wheelHolder.transform, PrimitiveType.Cylinder, "Axle", Vector3.zero, new Vector3(0.18f, 0.24f, 0.18f), p.darkTimber).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                for (int s = 0; s < 6; s++)
                {
                    GameObject spoke = new GameObject($"Spoke_{s}");
                    spoke.transform.SetParent(wheelHolder.transform, false);
                    spoke.transform.localRotation = Quaternion.Euler(0f, 0f, s * 60f);
                    AddBox(spoke.transform, "Arm", new Vector3(0f, 0.36f, 0f), new Vector3(0.08f, 0.72f, 0.20f), wood);
                    AddBox(spoke.transform, "Paddle", new Vector3(0f, 0.68f, 0f), new Vector3(0.24f, 0.08f, 0.34f), wood);
                }
            }

            ConfigurePlaceable(placeable, "bld_canal_watermill_bakery", "Canal Watermill & Bakery", new Vector2Int(3, 2), true, p);
            ConfigureProduction(prod, "bld_canal_watermill_bakery", tintBody);
            ConfigureEnhancer(enhancer, 3.05f);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 25. Apothecary Conservatory (2x2): Pondok Batu Konservatori Kaca Patri + Rak Ramuan + Sulur Berpendar (Auto-GLB PBR jika tersedia!).
        /// </summary>
        public static PlaceableObject BuildApothecaryConservatoryPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("ApothecaryConservatory_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            ProductionBuilding prod = root.AddComponent<ProductionBuilding>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddColliderBox(root, new Vector3(0f, 1.50f, 0f), new Vector3(1.90f, 3.00f, 1.90f));

            Material courtyardMat = p.courtyardFlagstone != null ? p.courtyardFlagstone : p.cobbleStone;
            Material wood = p.planedOak != null ? p.planedOak : p.darkTimber;
            AddCustomMesh(root.transform, "ConservatoryBase", m.plinth2x2, Vector3.zero, Quaternion.identity, Vector3.one, courtyardMat);

            MeshRenderer tintBody = null;
            if (AttachScaledGlbModel(ApothecaryConservatoryGlb, root.transform, "ApothecaryConservatory_PBR", 2.75f, 0.14f, 0f) == null)
            {
                GameObject body = AddBox(root.transform, "CottageMasonry", new Vector3(-0.08f, 0.70f, 0.12f), new Vector3(1.36f, 1.04f, 1.28f), p.warmStone);
                tintBody = body.GetComponent<MeshRenderer>();
                AddHalfTimberBeams(root.transform, new Vector3(-0.08f, 0.72f, 0.12f), new Vector3(1.40f, 1.02f, 1.32f), p.darkTimber, true);
                AddCustomMesh(root.transform, "MossySteepRoof", m.roofGable2x2, new Vector3(-0.08f, 1.24f, 0.12f), Quaternion.identity, new Vector3(0.84f, 0.96f, 0.80f), p.mossTealRoof);

                AddCustomMesh(root.transform, "StainedGlassDrum", m.octagonalTower, new Vector3(0.42f, 0.96f, -0.04f), Quaternion.identity, new Vector3(0.56f, 0.42f, 0.56f), p.mossTealRoof);
                AddPrimitive(root.transform, PrimitiveType.Sphere, "ConservatoryGlassDome", new Vector3(0.42f, 1.72f, -0.04f), new Vector3(0.76f, 0.62f, 0.76f), p.aetherCyanGlow);

                AddBox(root.transform, "PorchPotionShelf", new Vector3(-0.18f, 0.46f, -0.68f), new Vector3(0.86f, 0.44f, 0.24f), wood);
                AddPrimitive(root.transform, PrimitiveType.Cylinder, "PotionFlaskCyan", new Vector3(-0.42f, 0.74f, -0.68f), new Vector3(0.11f, 0.12f, 0.11f), p.aetherCyanGlow);
                AddPrimitive(root.transform, PrimitiveType.Cylinder, "PotionFlaskAmber", new Vector3(-0.18f, 0.74f, -0.68f), new Vector3(0.11f, 0.14f, 0.11f), p.emberGlow);
                AddPrimitive(root.transform, PrimitiveType.Cylinder, "PotionFlaskEmerald", new Vector3(0.06f, 0.74f, -0.68f), new Vector3(0.11f, 0.12f, 0.11f), p.potionEmeraldGlow);
                AddBox(root.transform, "GlowingVineLeft", new Vector3(-0.76f, 0.72f, -0.26f), new Vector3(0.08f, 0.78f, 0.18f), p.potionEmeraldGlow);
            }

            ConfigurePlaceable(placeable, "bld_apothecary_conservatory", "Apothecary Conservatory", new Vector2Int(2, 2), true, p);
            ConfigureProduction(prod, "bld_apothecary_conservatory", tintBody);
            ConfigureEnhancer(enhancer, 3.00f);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 26. Aether Beast Sanctuary (3x3): Pelataran Batu Berukir Rune + Menara Sarang Gryphon + Kolam Lumut Tortoise (Auto-GLB PBR jika tersedia!).
        /// </summary>
        public static PlaceableObject BuildAetherBeastSanctuaryPrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("AetherBeastSanctuary_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            ProductionBuilding prod = root.AddComponent<ProductionBuilding>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddColliderBox(root, new Vector3(0f, 1.35f, 0f), new Vector3(2.88f, 2.70f, 2.88f));

            Material courtyardMat = p.courtyardFlagstone != null ? p.courtyardFlagstone : p.cobbleStone;
            Material wood = p.planedOak != null ? p.planedOak : p.darkTimber;
            AddCustomMesh(root.transform, "SanctuaryCourtyard", m.plinth3x3, Vector3.zero, Quaternion.identity, Vector3.one, courtyardMat);

            MeshRenderer tintBody = null;
            if (AttachScaledGlbModel(AetherBeastSanctuaryGlb, root.transform, "AetherBeastSanctuary_PBR", 2.80f, 0.16f, 0f) == null)
            {
                AddCustomMesh(root.transform, "TimberEntranceGate", m.stoneArchSmall, new Vector3(0f, 0.18f, -1.16f), Quaternion.identity, new Vector3(0.95f, 0.92f, 0.55f), wood);
                AddBox(root.transform, "RuneWallLeft", new Vector3(-1.26f, 0.44f, 0f), new Vector3(0.24f, 0.56f, 2.46f), p.warmStone);
                AddBox(root.transform, "RuneWallRight", new Vector3(1.26f, 0.44f, 0f), new Vector3(0.24f, 0.56f, 2.46f), p.warmStone);
                AddBox(root.transform, "RuneStripGlow", new Vector3(-1.13f, 0.52f, 0f), new Vector3(0.04f, 0.10f, 2.10f), p.aetherCyanGlow);

                GameObject tower = AddBox(root.transform, "RoostingPillar", new Vector3(-0.68f, 1.06f, 0.44f), new Vector3(0.72f, 1.72f, 0.72f), wood);
                tintBody = tower.GetComponent<MeshRenderer>();
                AddPrimitive(root.transform, PrimitiveType.Cylinder, "WovenNestDeck", new Vector3(-0.68f, 2.02f, 0.44f), new Vector3(1.06f, 0.16f, 1.06f), p.sailCanvas);
                BuildMiniGryphon(root.transform, new Vector3(-0.68f, 2.24f, 0.44f), 25f, p);

                AddPrimitive(root.transform, PrimitiveType.Cylinder, "MossPoolRim", new Vector3(0.62f, 0.24f, 0.26f), new Vector3(1.22f, 0.14f, 1.22f), p.grassHillDeep);
                AddPrimitive(root.transform, PrimitiveType.Cylinder, "TurquoisePoolWater", new Vector3(0.62f, 0.30f, 0.26f), new Vector3(0.98f, 0.08f, 0.98f), p.riverWater != null ? p.riverWater : p.aetherCyanGlow);
            }

            ConfigurePlaceable(placeable, "bld_aether_beast_sanctuary", "Aether Beast Sanctuary", new Vector2Int(3, 3), true, p);
            ConfigureProduction(prod, "bld_aether_beast_sanctuary", tintBody);
            ConfigureEnhancer(enhancer, 2.95f);
            return SavePrefab(root, path);
        }

        /// <summary>
        /// 27. Scholar's Relic Archive (2x2): Menara Batu Oktagonal Atap Biru Gelap + Teleskop Kuningan + 2 Patung Penjaga (Auto-GLB PBR jika tersedia!).
        /// </summary>
        public static PlaceableObject BuildScholarsRelicArchivePrefab(string path, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject root = new GameObject("ScholarsRelicArchive_Test");
            PlaceableObject placeable = root.AddComponent<PlaceableObject>();
            ProductionBuilding prod = root.AddComponent<ProductionBuilding>();
            BuildingVisualEnhancer enhancer = root.AddComponent<BuildingVisualEnhancer>();
            AddColliderBox(root, new Vector3(0f, 1.95f, 0f), new Vector3(1.90f, 3.90f, 1.90f));

            Material courtyardMat = p.courtyardFlagstone != null ? p.courtyardFlagstone : p.cobbleStone;
            AddCustomMesh(root.transform, "ArchivePlinth", m.plinth2x2, Vector3.zero, Quaternion.identity, Vector3.one, courtyardMat);

            MeshRenderer tintBody = null;
            if (AttachScaledGlbModel(ScholarsRelicArchiveGlb, root.transform, "ScholarsRelicArchive_PBR", 3.60f, 0.16f, 0f) == null)
            {
                GameObject tower = AddCustomMesh(root.transform, "OctagonalStoneTower", m.octagonalTower, new Vector3(0f, 0.18f, 0.06f), Quaternion.identity, new Vector3(1.12f, 1.38f, 1.12f), p.warmStone);
                tintBody = tower.GetComponent<MeshRenderer>();
                AddCustomMesh(root.transform, "SlateBlueConicalSpire", m.roofWitchSpire12, new Vector3(0f, 2.74f, 0.06f), Quaternion.identity, new Vector3(0.96f, 1.04f, 0.96f), p.slateBlueRoof);

                AddBox(root.transform, "UpperTelescopeBalcony", new Vector3(0.46f, 2.28f, -0.36f), new Vector3(0.58f, 0.12f, 0.56f), p.cobbleStone);
                GameObject scope = AddPrimitive(root.transform, PrimitiveType.Cylinder, "BrassTelescope", new Vector3(0.52f, 2.54f, -0.46f), new Vector3(0.11f, 0.34f, 0.11f), p.royalGold);
                scope.transform.localRotation = Quaternion.Euler(52f, -20f, 0f);

                AddCustomMesh(root.transform, "LibraryDoorArch", m.stoneArchSmall, new Vector3(0f, 0.18f, -0.58f), Quaternion.identity, new Vector3(0.56f, 0.64f, 0.40f), p.darkTimber);
                AddPrimitive(root.transform, PrimitiveType.Capsule, "GuardianStatueLeft", new Vector3(-0.60f, 0.48f, -0.70f), new Vector3(0.22f, 0.30f, 0.22f), p.cobbleStone);
                AddPrimitive(root.transform, PrimitiveType.Capsule, "GuardianStatueRight", new Vector3(0.60f, 0.48f, -0.70f), new Vector3(0.22f, 0.30f, 0.22f), p.cobbleStone);
            }

            ConfigurePlaceable(placeable, "bld_scholars_relic_archive", "Scholar's Relic Archive", new Vector2Int(2, 2), true, p);
            ConfigureProduction(prod, "bld_scholars_relic_archive", tintBody);
            ConfigureEnhancer(enhancer, 3.95f);
            return SavePrefab(root, path);
        }

        #endregion

        #region Authentic Medieval Architectural Detail Helpers

        /// <summary>
        /// Membangun struktur inti rumah medieval Eropa 2 lantai:
        /// - Lantai 1: Dinding batu pahat kokoh.
        /// - Lantai 2: Dinding plester kapur menjorok keluar (Jettied Overhang) dengan siku penyangga kayu (Corbels) & rangka silang X-brace!
        /// </summary>
        private static void AddJettiedMedievalBody(
            Transform parent,
            Vector3 offset,
            Vector3 groundSize,
            Vector3 upperSize,
            PaletteMaterials p,
            out MeshRenderer primaryRenderer)
        {
            float baseY = 0.17f;
            float groundCenterY = baseY + groundSize.y * 0.5f;
            float upperCenterY = baseY + groundSize.y + upperSize.y * 0.5f;
            Material woodMat = p.planedOak != null ? p.planedOak : p.darkTimber;

            // Sabuk Lis Pondasi Batu Menjorok (Water-Table Plinth Molding) agar ketebalan dinding bertingkat realistis!
            AddBox(parent, "PlinthWaterTableLedge", offset + new Vector3(0f, baseY + 0.08f, 0f),
                new Vector3(groundSize.x + 0.09f, 0.16f, groundSize.z + 0.09f), p.cobbleStone);

            GameObject groundGo = AddBox(parent, "GroundStoneFloor", offset + new Vector3(0f, groundCenterY, 0f), groundSize, p.warmStone);

            // 4 Batu Sudut Timbul (Corner Stone Quoins) untuk kedalaman 3D sudut bangunan
            float qx = groundSize.x * 0.5f + 0.015f;
            float qz = groundSize.z * 0.5f + 0.015f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    AddBox(parent, $"CornerQuoin_{sx}_{sz}", offset + new Vector3(sx * qx, groundCenterY, sz * qz),
                        new Vector3(0.11f, groundSize.y * 0.96f, 0.11f), p.citadelMarble);
                }
            }

            AddHalfTimberBeams(parent, offset + new Vector3(0f, groundCenterY, 0f), groundSize + new Vector3(0.03f, 0f, 0.03f), p.darkTimber, false);

            // Sabuk Pembatas Antar Lantai (Molded Floor Stringcourse Belt)
            AddBox(parent, "InterfloorBeltMolding", offset + new Vector3(0f, baseY + groundSize.y + 0.02f, 0f),
                new Vector3(upperSize.x + 0.06f, 0.09f, upperSize.z + 0.06f), woodMat);

            GameObject upperGo = AddBox(parent, "JettiedUpperFloor", offset + new Vector3(0f, upperCenterY, 0f), upperSize, p.creamPlaster);
            primaryRenderer = upperGo.GetComponent<MeshRenderer>();
            AddHalfTimberBeams(parent, offset + new Vector3(0f, upperCenterY, 0f), upperSize + new Vector3(0.035f, 0f, 0.035f), p.darkTimber, true);

            // Siku kayu penyangga lantai menjorok (Jetty Corbel Brackets) di keempat sisi
            float jettyY = baseY + groundSize.y - 0.06f;
            float gz = groundSize.z * 0.5f + 0.04f;
            for (int c = -1; c <= 1; c++)
            {
                float cx = offset.x + c * (groundSize.x * 0.36f);
                GameObject corbelF = AddBox(parent, $"CorbelF_{c}", new Vector3(cx, jettyY, offset.z - gz), new Vector3(0.08f, 0.20f, 0.16f), p.darkTimber);
                corbelF.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
                GameObject corbelB = AddBox(parent, $"CorbelB_{c}", new Vector3(cx, jettyY, offset.z + gz), new Vector3(0.08f, 0.20f, 0.16f), p.darkTimber);
                corbelB.transform.localRotation = Quaternion.Euler(25f, 0f, 0f);
            }
        }

        private static void AddHalfTimberBeams(Transform parent, Vector3 center, Vector3 wallSize, Material timberMat, bool includeDiagonalBraces)
        {
            float hx = wallSize.x * 0.5f;
            float hy = wallSize.y * 0.5f;
            float hz = wallSize.z * 0.5f;
            const float b = 0.065f;

            // Corner vertical posts
            AddBox(parent, "PostFL", center + new Vector3(-hx, 0f, -hz), new Vector3(b, wallSize.y, b), timberMat);
            AddBox(parent, "PostFR", center + new Vector3(hx, 0f, -hz), new Vector3(b, wallSize.y, b), timberMat);
            AddBox(parent, "PostBL", center + new Vector3(-hx, 0f, hz), new Vector3(b, wallSize.y, b), timberMat);
            AddBox(parent, "PostBR", center + new Vector3(hx, 0f, hz), new Vector3(b, wallSize.y, b), timberMat);

            // Bottom sill & top wall-plate beams
            AddBox(parent, "SillF", center + new Vector3(0f, -hy + 0.03f, -hz), new Vector3(wallSize.x + 0.03f, b, b), timberMat);
            AddBox(parent, "PlateF", center + new Vector3(0f, hy - 0.03f, -hz), new Vector3(wallSize.x + 0.03f, b, b), timberMat);
            AddBox(parent, "SillB", center + new Vector3(0f, -hy + 0.03f, hz), new Vector3(wallSize.x + 0.03f, b, b), timberMat);
            AddBox(parent, "PlateB", center + new Vector3(0f, hy - 0.03f, hz), new Vector3(wallSize.x + 0.03f, b, b), timberMat);
            AddBox(parent, "PlateL", center + new Vector3(-hx, hy - 0.03f, 0f), new Vector3(b, b, wallSize.z + 0.03f), timberMat);
            AddBox(parent, "PlateR", center + new Vector3(hx, hy - 0.03f, 0f), new Vector3(b, b, wallSize.z + 0.03f), timberMat);

            if (includeDiagonalBraces)
            {
                // Diagonal medieval Fachwerk braces on front & sides!
                float braceLen = wallSize.y * 0.88f;
                float offX = hx * 0.62f;
                GameObject dL = AddBox(parent, "DiagBraceFL", center + new Vector3(-offX, 0f, -hz), new Vector3(0.05f, braceLen, 0.05f), timberMat);
                dL.transform.localRotation = Quaternion.Euler(0f, 0f, -26f);
                GameObject dR = AddBox(parent, "DiagBraceFR", center + new Vector3(offX, 0f, -hz), new Vector3(0.05f, braceLen, 0.05f), timberMat);
                dR.transform.localRotation = Quaternion.Euler(0f, 0f, 26f);

                float offZ = hz * 0.58f;
                GameObject dSide = AddBox(parent, "DiagBraceSide", center + new Vector3(hx, 0f, offZ), new Vector3(0.05f, braceLen, 0.05f), timberMat);
                dSide.transform.localRotation = Quaternion.Euler(26f, 0f, 0f);
            }
        }

        private static void AddRoofGableBargeboards(Transform parent, Vector3 roofOrigin, float widthX, float heightY, float lengthZ, Material timberMat)
        {
            float hx = widthX * 0.5f;
            float hz = lengthZ * 0.5f;
            float rafterLen = Mathf.Sqrt(hx * hx + heightY * heightY) + 0.12f;
            float angleDeg = Mathf.Atan2(heightY, hx) * Mathf.Rad2Deg;

            // Ridge beam + eave purlins + exposed rafter tails (overhang kasau atap 3D!)
            AddBox(parent, "RidgeBeam", roofOrigin + new Vector3(0f, heightY - 0.01f, 0f), new Vector3(0.10f, 0.10f, lengthZ + 0.14f), timberMat);
            AddBox(parent, "EavePurlinL", roofOrigin + new Vector3(-hx - 0.03f, -0.02f, 0f), new Vector3(0.07f, 0.07f, lengthZ + 0.12f), timberMat);
            AddBox(parent, "EavePurlinR", roofOrigin + new Vector3(hx + 0.03f, -0.02f, 0f), new Vector3(0.07f, 0.07f, lengthZ + 0.12f), timberMat);

            for (int r = -2; r <= 2; r++)
            {
                float rz = r * (lengthZ * 0.21f);
                AddBox(parent, $"RafterTailL_{r}", roofOrigin + new Vector3(-hx - 0.05f, -0.05f, rz), new Vector3(0.12f, 0.05f, 0.05f), timberMat);
                AddBox(parent, $"RafterTailR_{r}", roofOrigin + new Vector3(hx + 0.05f, -0.05f, rz), new Vector3(0.12f, 0.05f, 0.05f), timberMat);
            }

            // Front & back gable bargeboards + kingpost + finial
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * (hz + 0.02f);
                GameObject bL = AddBox(parent, $"BargeL_{side}", roofOrigin + new Vector3(-hx * 0.5f, heightY * 0.5f, z), new Vector3(rafterLen, 0.085f, 0.085f), timberMat);
                bL.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
                GameObject bR = AddBox(parent, $"BargeR_{side}", roofOrigin + new Vector3(hx * 0.5f, heightY * 0.5f, z), new Vector3(rafterLen, 0.085f, 0.085f), timberMat);
                bR.transform.localRotation = Quaternion.Euler(0f, 0f, -angleDeg);
                AddBox(parent, $"Kingpost_{side}", roofOrigin + new Vector3(0f, heightY * 0.54f, z), new Vector3(0.075f, heightY * 0.96f, 0.07f), timberMat);
            }
        }

        private static void AddRoofDormer(Transform parent, Vector3 localPos, float rotY, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject dormer = new GameObject("RoofDormer");
            dormer.transform.SetParent(parent, false);
            dormer.transform.localPosition = localPos;
            dormer.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);

            AddBox(dormer.transform, "DormerCheeks", new Vector3(0f, 0f, 0f), new Vector3(0.46f, 0.36f, 0.52f), p.creamPlaster);
            AddBox(dormer.transform, "DormerCasing", new Vector3(0f, 0.01f, -0.26f), new Vector3(0.32f, 0.30f, 0.06f), p.darkTimber);
            AddCustomMesh(dormer.transform, "DormerRoof", m.roofGableDormer, new Vector3(0f, 0.16f, -0.02f), Quaternion.identity, new Vector3(1.08f, 1.05f, 1.08f), p.terracottaRoof);
            AddBox(dormer.transform, "DormerPane", new Vector3(0f, 0.02f, -0.28f), new Vector3(0.24f, 0.24f, 0.04f), p.windowWarmGlow);
        }

        private static void AddMedievalPorchDoor(Transform parent, Vector3 basePos, PaletteMaterials p, SharedProceduralMeshes m)
        {
            GameObject porch = new GameObject("MedievalPorch");
            porch.transform.SetParent(parent, false);
            porch.transform.localPosition = basePos;

            AddBox(porch.transform, "StoneStepLower", new Vector3(0f, 0.035f, -0.16f), new Vector3(0.62f, 0.07f, 0.34f), p.cobbleStone);
            AddBox(porch.transform, "StoneStepUpper", new Vector3(0f, 0.09f, -0.08f), new Vector3(0.52f, 0.10f, 0.24f), p.warmStone);
            AddBox(porch.transform, "DoorFrameCasing", new Vector3(0f, 0.36f, -0.01f), new Vector3(0.46f, 0.64f, 0.09f), p.darkTimber);
            AddBox(porch.transform, "StoneLintel", new Vector3(0f, 0.68f, -0.03f), new Vector3(0.54f, 0.09f, 0.12f), p.warmStone);
            AddBox(porch.transform, "OakDoor", new Vector3(0f, 0.35f, 0.02f), new Vector3(0.36f, 0.58f, 0.06f), p.planedOak != null ? p.planedOak : p.darkTimber);
            AddCustomMesh(porch.transform, "PorchHood", m.roofGableDormer, new Vector3(0f, 0.72f, -0.10f), Quaternion.identity, new Vector3(1.12f, 0.68f, 0.64f), p.terracottaRoof);
        }

        private static void AddShutteredWindow(Transform parent, Vector3 localPos, float rotY, PaletteMaterials p)
        {
            Material warmOak = p.planedOak != null ? p.planedOak : p.darkTimber;
            GameObject win = new GameObject("LeadedWindow");
            win.transform.SetParent(parent, false);
            win.transform.localPosition = localPos;
            win.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);

            // Bingkai kusen 3D dalam + ambang batu atas (lintel) + daun jendela sedikit terbuka miring untuk efek kedalaman 3D!
            AddBox(win.transform, "OuterCasingBox", new Vector3(0f, 0f, -0.01f), new Vector3(0.36f, 0.38f, 0.07f), p.darkTimber);
            AddBox(win.transform, "StoneHeaderLintel", new Vector3(0f, 0.21f, -0.03f), new Vector3(0.44f, 0.06f, 0.09f), p.warmStone);
            AddBox(win.transform, "Pane", new Vector3(0f, 0f, -0.02f), new Vector3(0.28f, 0.30f, 0.04f), p.windowWarmGlow);
            AddBox(win.transform, "MoldedSill", new Vector3(0f, -0.19f, -0.045f), new Vector3(0.44f, 0.06f, 0.11f), p.warmStone);

            GameObject shL = AddBox(win.transform, "ShutterL", new Vector3(-0.21f, 0f, -0.04f), new Vector3(0.10f, 0.32f, 0.04f), warmOak);
            shL.transform.localRotation = Quaternion.Euler(0f, 22f, 0f);
            GameObject shR = AddBox(win.transform, "ShutterR", new Vector3(0.21f, 0f, -0.04f), new Vector3(0.10f, 0.32f, 0.04f), warmOak);
            shR.transform.localRotation = Quaternion.Euler(0f, -22f, 0f);
        }

        private static void AddStoneChimneyWithPot(Transform parent, Vector3 centerPos, float height, PaletteMaterials p, out GameObject tipObj)
        {
            AddBox(parent, "StoneChimneyShaft", centerPos, new Vector3(0.28f, height, 0.28f), p.cobbleStone);
            AddBox(parent, "ChimneyCrown", centerPos + new Vector3(0f, height * 0.5f + 0.04f, 0f), new Vector3(0.34f, 0.08f, 0.34f), p.slateStone);
            AddPrimitive(parent, PrimitiveType.Cylinder, "ClayPot", centerPos + new Vector3(0f, height * 0.5f + 0.16f, 0f), new Vector3(0.14f, 0.12f, 0.14f), p.terracottaDeep);

            tipObj = new GameObject("ChimneySmokeOrigin");
            tipObj.transform.SetParent(parent, false);
            tipObj.transform.localPosition = centerPos + new Vector3(0f, height * 0.5f + 0.30f, 0f);
        }

        private static void AddFirewoodPile(Transform parent, Vector3 localPos, Material woodMat)
        {
            GameObject pile = new GameObject("FirewoodStack");
            pile.transform.SetParent(parent, false);
            pile.transform.localPosition = localPos;
            for (int r = 0; r < 2; r++)
            {
                for (int c = -1; c <= 1; c++)
                {
                    GameObject log = AddPrimitive(pile.transform, PrimitiveType.Cylinder, $"Log_{r}_{c}", new Vector3(0f, r * 0.09f, c * 0.10f), new Vector3(0.09f, 0.22f, 0.09f), woodMat);
                    log.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
            }
        }

        private static void AddWoodenHandcart(Transform parent, Vector3 localPos, PaletteMaterials p)
        {
            GameObject cart = new GameObject("MedievalHandcart");
            cart.transform.SetParent(parent, false);
            cart.transform.localPosition = localPos;
            cart.transform.localRotation = Quaternion.Euler(0f, 25f, 0f);

            AddBox(cart.transform, "CartBed", new Vector3(0f, 0.16f, 0f), new Vector3(0.42f, 0.16f, 0.58f), p.darkTimber);
            AddPrimitive(cart.transform, PrimitiveType.Cylinder, "WheelL", new Vector3(-0.24f, 0.12f, 0f), new Vector3(0.24f, 0.03f, 0.24f), p.darkTimber).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            AddPrimitive(cart.transform, PrimitiveType.Cylinder, "WheelR", new Vector3(0.24f, 0.12f, 0f), new Vector3(0.24f, 0.03f, 0.24f), p.darkTimber).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        private static void BuildMiniGryphon(Transform parent, Vector3 localPos, float rotY, PaletteMaterials p)
        {
            GameObject g = new GameObject("FeatherGryphon");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);

            AddPrimitive(g.transform, PrimitiveType.Sphere, "Body", Vector3.zero, new Vector3(0.26f, 0.22f, 0.34f), p.sailCanvas);
            AddPrimitive(g.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.14f, 0.16f), new Vector3(0.18f, 0.18f, 0.18f), p.sailCanvas);
            AddBox(g.transform, "GoldBeak", new Vector3(0f, 0.13f, 0.27f), new Vector3(0.06f, 0.05f, 0.10f), p.royalGold);
            AddBox(g.transform, "Wings", new Vector3(0f, 0.04f, -0.02f), new Vector3(0.36f, 0.08f, 0.20f), p.royalGold);
        }

        private static Mesh _cachedGardenBushMesh;

        private static Mesh GetOrCreateGardenBushMesh()
        {
            if (_cachedGardenBushMesh != null) return _cachedGardenBushMesh;

            System.Collections.Generic.List<Vector3> verts = new System.Collections.Generic.List<Vector3>(30);
            System.Collections.Generic.List<Vector3> norms = new System.Collections.Generic.List<Vector3>(30);
            System.Collections.Generic.List<Vector2> uvs = new System.Collections.Generic.List<Vector2>(30);
            System.Collections.Generic.List<Vector2> uv1 = new System.Collections.Generic.List<Vector2>(30);
            System.Collections.Generic.List<int> tris = new System.Collections.Generic.List<int>(72);

            for (int c = 0; c < 6; c++)
            {
                float az = c * 2.39996f;
                float el = Mathf.Lerp(0.15f, 0.85f, c / 5f);
                Vector3 outDir = new Vector3(Mathf.Cos(az) * Mathf.Cos(el * 0.7f), Mathf.Sin(el) + 0.35f, Mathf.Sin(az) * Mathf.Cos(el * 0.7f)).normalized;
                Quaternion rot = Quaternion.LookRotation(outDir, Vector3.up) * Quaternion.Euler(0f, 0f, c * 53f);
                Vector3 right = rot * Vector3.right * 0.65f;
                Vector3 up = rot * Vector3.up * 0.65f;
                Vector3 center = outDir * 0.22f;

                int idx = verts.Count;
                Vector3[] pts = { center + outDir * 0.12f, center - right - up, center + right - up, center + right + up, center - right + up };
                for (int k = 0; k < 5; k++)
                {
                    verts.Add(pts[k]);
                    norms.Add((pts[k] + Vector3.up * 0.45f).normalized);
                    uv1.Add(new Vector2(0.85f, 0.75f));
                }

                uvs.Add(new Vector2(0.5f, 0.5f));
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));

                tris.Add(idx + 0); tris.Add(idx + 1); tris.Add(idx + 2);
                tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 3);
                tris.Add(idx + 0); tris.Add(idx + 3); tris.Add(idx + 4);
                tris.Add(idx + 0); tris.Add(idx + 4); tris.Add(idx + 1);
            }

            Mesh m = new Mesh { name = "Garden_CrispLeafBush" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetUVs(1, uv1);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            _cachedGardenBushMesh = SaveMeshAsset("Garden_CrispLeafBush", m);
            return _cachedGardenBushMesh;
        }

        private static void AddBushCluster(Transform parent, Vector3 localPos, float radius, Material leafMat, Material flowerMat)
        {
            AddCustomMesh(parent, "CrispGardenBush", GetOrCreateGardenBushMesh(), localPos, Quaternion.identity, Vector3.one * (radius * 1.65f), leafMat);
            AddPrimitive(parent, PrimitiveType.Sphere, "Blossom1", localPos + new Vector3(0.06f, radius * 0.45f, -0.05f), Vector3.one * 0.10f, flowerMat);
            AddPrimitive(parent, PrimitiveType.Sphere, "Blossom2", localPos + new Vector3(-0.08f, radius * 0.38f, 0.06f), Vector3.one * 0.09f, flowerMat);
        }

        private static void BuildFenceSpan(Transform parent, Vector3 start, Vector3 end, Material woodMat)
        {
            float dist = Vector3.Distance(start, end);
            int posts = Mathf.Max(2, Mathf.RoundToInt(dist / 0.8f) + 1);
            for (int i = 0; i < posts; i++)
            {
                float t = i / (float)(posts - 1);
                Vector3 pos = Vector3.Lerp(start, end, t);
                AddBox(parent, $"FencePost_{i}", pos + Vector3.up * 0.18f, new Vector3(0.07f, 0.38f, 0.07f), woodMat);
            }

            Vector3 mid = (start + end) * 0.5f;
            Vector3 dir = (end - start).normalized;
            Quaternion rot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir) : Quaternion.identity;
            GameObject r1 = AddBox(parent, "FenceRailTop", mid + Vector3.up * 0.28f, new Vector3(0.04f, 0.05f, dist), woodMat);
            r1.transform.localRotation = rot;
            GameObject r2 = AddBox(parent, "FenceRailBot", mid + Vector3.up * 0.14f, new Vector3(0.04f, 0.05f, dist), woodMat);
            r2.transform.localRotation = rot;
        }

        private static void AddWoodenBalustradeBalcony(Transform parent, Vector3 localPos, float width, float depth, float rotY, PaletteMaterials p)
        {
            Material wood = p.planedOak != null ? p.planedOak : p.darkTimber;
            GameObject bal = new GameObject("WoodenBalustradeBalcony");
            bal.transform.SetParent(parent, false);
            bal.transform.localPosition = localPos;
            bal.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);

            AddBox(bal.transform, "DeckSlab", Vector3.zero, new Vector3(width, 0.07f, depth), wood);
            AddBox(bal.transform, "HandrailFront", new Vector3(0f, 0.24f, -depth * 0.44f), new Vector3(width, 0.05f, 0.05f), wood);
            AddBox(bal.transform, "HandrailLeft", new Vector3(-width * 0.46f, 0.24f, 0f), new Vector3(0.05f, 0.05f, depth), wood);
            AddBox(bal.transform, "HandrailRight", new Vector3(width * 0.46f, 0.24f, 0f), new Vector3(0.05f, 0.05f, depth), wood);

            int balusters = Mathf.Max(3, Mathf.RoundToInt(width / 0.16f));
            for (int i = 0; i < balusters; i++)
            {
                float bx = Mathf.Lerp(-width * 0.44f, width * 0.44f, i / (float)(balusters - 1));
                AddBox(bal.transform, $"Baluster_{i}", new Vector3(bx, 0.13f, -depth * 0.44f), new Vector3(0.035f, 0.20f, 0.035f), wood);
            }
        }

        private static void AddOrielBayWindow(Transform parent, Vector3 localPos, float rotY, PaletteMaterials p, SharedProceduralMeshes m)
        {
            Material wood = p.planedOak != null ? p.planedOak : p.darkTimber;
            GameObject oriel = new GameObject("OrielBayWindow");
            oriel.transform.SetParent(parent, false);
            oriel.transform.localPosition = localPos;
            oriel.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);

            AddBox(oriel.transform, "OrielBody", new Vector3(0f, 0f, -0.14f), new Vector3(0.46f, 0.44f, 0.28f), wood);
            AddBox(oriel.transform, "OrielGlass", new Vector3(0f, 0.02f, -0.29f), new Vector3(0.32f, 0.28f, 0.04f), p.windowWarmGlow);
            GameObject corbel = AddBox(oriel.transform, "OrielCorbel", new Vector3(0f, -0.28f, -0.10f), new Vector3(0.14f, 0.24f, 0.20f), wood);
            corbel.transform.localRotation = Quaternion.Euler(-28f, 0f, 0f);
            AddCustomMesh(oriel.transform, "OrielHood", m.roofBellcast2x2, new Vector3(0f, 0.22f, -0.14f), Quaternion.identity, new Vector3(0.28f, 0.22f, 0.20f), wood);
        }

        private static void AddHangingShopSign(Transform parent, Vector3 localPos, PaletteMaterials p)
        {
            Material wood = p.planedOak != null ? p.planedOak : p.darkTimber;
            GameObject sign = new GameObject("HangingShopSignboard");
            sign.transform.SetParent(parent, false);
            sign.transform.localPosition = localPos;

            AddBox(sign.transform, "BracketArm", new Vector3(0f, 0.16f, -0.14f), new Vector3(0.06f, 0.06f, 0.42f), p.darkTimber);
            AddBox(sign.transform, "SignPlaque", new Vector3(0f, -0.06f, -0.24f), new Vector3(0.05f, 0.34f, 0.28f), p.creamPlaster);
            AddPrimitive(sign.transform, PrimitiveType.Cylinder, "BottleEmblem", new Vector3(0.03f, -0.06f, -0.24f), new Vector3(0.08f, 0.02f, 0.14f), p.mossTealRoof).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        private static void AddTimberPergolaTrellis(Transform parent, Vector3 localPos, float widthX, float depthZ, PaletteMaterials p)
        {
            Material wood = p.planedOak != null ? p.planedOak : p.darkTimber;
            GameObject perg = new GameObject("TimberPergolaCourtyard");
            perg.transform.SetParent(parent, false);
            perg.transform.localPosition = localPos;

            float hx = widthX * 0.46f;
            float hz = depthZ * 0.46f;
            AddBox(perg.transform, "PostFR", new Vector3(hx, 0.56f, -hz), new Vector3(0.08f, 1.12f, 0.08f), wood);
            AddBox(perg.transform, "PostBR", new Vector3(hx, 0.56f, hz), new Vector3(0.08f, 1.12f, 0.08f), wood);
            AddBox(perg.transform, "BeamRight", new Vector3(hx, 1.10f, 0f), new Vector3(0.08f, 0.08f, depthZ), wood);

            for (int r = -2; r <= 2; r++)
            {
                AddBox(perg.transform, $"TrellisRafter_{r}", new Vector3(0f, 1.16f, r * (depthZ * 0.20f)), new Vector3(widthX + 0.08f, 0.05f, 0.06f), wood);
            }

            // Meja pengrajin kayu + keranjang bunga merah muda menggantung (Gambar 7!)
            AddBox(perg.transform, "ArtisanWorktable", new Vector3(0.04f, 0.24f, -0.18f), new Vector3(0.46f, 0.24f, 0.34f), wood);
            AddPrimitive(perg.transform, PrimitiveType.Sphere, "HangingFloralBasket", new Vector3(hx, 0.88f, -hz - 0.06f), new Vector3(0.24f, 0.18f, 0.24f), p.foliageSakuraPink);
        }

        private static void AddPottedTopiary(Transform parent, Vector3 localPos, float crownRadius, PaletteMaterials p)
        {
            GameObject pot = new GameObject("PottedTopiaryTree");
            pot.transform.SetParent(parent, false);
            pot.transform.localPosition = localPos;

            AddPrimitive(pot.transform, PrimitiveType.Cylinder, "StonePlanter", new Vector3(0f, 0.12f, 0f), new Vector3(crownRadius * 1.15f, 0.12f, crownRadius * 1.15f), p.warmStone);
            AddPrimitive(pot.transform, PrimitiveType.Cylinder, "Stem", new Vector3(0f, 0.28f, 0f), new Vector3(0.05f, 0.16f, 0.05f), p.darkTimber);
            AddCustomMesh(pot.transform, "CrispTopiaryCrown", GetOrCreateGardenBushMesh(), new Vector3(0f, 0.44f, 0f), Quaternion.identity, Vector3.one * (crownRadius * 1.55f), p.foliageBright);
        }

        private static GameObject AddBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            if (_cachedSmoothBoxMesh == null)
            {
                _cachedSmoothBoxMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshesFolder}/SmoothChamferBox_Unit.asset");
                if (_cachedSmoothBoxMesh == null)
                {
                    _cachedSmoothBoxMesh = SaveMeshAsset("SmoothChamferBox_Unit", ProceduralMeshBuilder.CreateSmoothChamferedBoxMesh(Vector3.one, 0.048f));
                }
            }

            return AddCustomMesh(parent, name, _cachedSmoothBoxMesh, localPos, Quaternion.identity, localScale, mat);
        }

        private static GameObject AddPrimitive(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat, bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
                if (!castShadows)
                {
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            return go;
        }

        private static GameObject AddCustomMesh(Transform parent, string name, Mesh mesh, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
        {
            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void AddColliderBox(GameObject root, Vector3 center, Vector3 size)
        {
            BoxCollider bc = root.GetComponent<BoxCollider>();
            if (bc == null)
            {
                bc = root.AddComponent<BoxCollider>();
            }

            bc.center = center;
            bc.size = size;
        }

        private static void ConfigurePlaceable(PlaceableObject placeable, string id, string displayName, Vector2Int size, bool canRotate, PaletteMaterials paletteOverride = null)
        {
            SerializedObject so = new SerializedObject(placeable);
            so.FindProperty("objectId").stringValue = id;
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("size").vector2IntValue = size;
            so.FindProperty("canRotate").boolValue = canRotate;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Pasang Pondasi Batu Penahan Lereng Otomatis pada semua bangunan struktur!
            if (id != "crop_plot")
            {
                SlopeAdaptiveFoundation foundation = placeable.gameObject.GetComponent<SlopeAdaptiveFoundation>();
                if (foundation == null)
                {
                    foundation = placeable.gameObject.AddComponent<SlopeAdaptiveFoundation>();
                }

                Material cobble = paletteOverride != null
                    ? paletteOverride.cobbleStone
                    : AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/Village_Cobble.mat");
                foundation.SetStoneMaterial(cobble);
            }
        }

        private static void ConfigureProduction(ProductionBuilding prod, string buildingId, MeshRenderer tintRenderer)
        {
            SerializedObject so = new SerializedObject(prod);
            so.FindProperty("buildingId").stringValue = buildingId;
            so.FindProperty("statusTintRenderer").objectReferenceValue = tintRenderer;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureEnhancer(BuildingVisualEnhancer enhancer, float bubbleHeight)
        {
            SerializedObject so = new SerializedObject(enhancer);
            so.FindProperty("statusBubbleHeight").floatValue = bubbleHeight;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static PlaceableObject SavePrefab(GameObject root, string path)
        {
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved.GetComponent<PlaceableObject>();
        }

        private struct PbrTexSet
        {
            public Texture2D albedo;
            public Texture2D normal;
            public Texture2D metallicSmoothness;
        }

        private static PbrTexSet LoadArchPbr(string prefix) => new PbrTexSet
        {
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Bg3ArchTexDir}/{prefix}_Albedo.png"),
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Bg3ArchTexDir}/{prefix}_Normal.png"),
            metallicSmoothness = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Bg3ArchTexDir}/{prefix}_MetallicSmoothness.png")
        };

        private static PbrTexSet LoadFoliagePbr(string prefix) => new PbrTexSet
        {
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Bg3FoliageTexDir}/{prefix}_Albedo.png"),
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Bg3FoliageTexDir}/{prefix}_Normal.png"),
            metallicSmoothness = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Bg3FoliageTexDir}/{prefix}_MetallicSmoothness.png")
        };

        private static PbrTexSet LoadTerrainPbr(string prefix) => new PbrTexSet
        {
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Bg3TerrainTexDir}/{prefix}_AlbedoHeight.png"),
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Bg3TerrainTexDir}/{prefix}_Normal.png"),
            metallicSmoothness = null
        };

        private static void EnsureBg3PbrTextureImporters()
        {
            string[] dirs = { Bg3ArchTexDir, Bg3FoliageTexDir };
            bool anyChanged = false;
            foreach (string dir in dirs)
            {
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    TextureImporter ti = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (ti == null) continue;
                    bool dirty = false;
                    if (p.EndsWith("_Normal.png", System.StringComparison.OrdinalIgnoreCase))
                    {
                        if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.sRGBTexture = false; dirty = true; }
                    }
                    else if (p.EndsWith("_MetallicSmoothness.png", System.StringComparison.OrdinalIgnoreCase))
                    {
                        if (ti.sRGBTexture) { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false; dirty = true; }
                    }
                    if (ti.anisoLevel < 8) { ti.anisoLevel = 8; dirty = true; }
                    if (dirty) { ti.SaveAndReimport(); anyChanged = true; }
                }
            }
            if (anyChanged) AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static GameObject AttachScaledGlbModel(
            string glbPath, Transform parent, string name,
            float targetHeight, float baseY, float yawDeg, Vector3 localOffset = default)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (prefab == null) return null;

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (go == null) go = Object.Instantiate(prefab);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localOffset;
            go.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.localScale = Vector3.one;

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                if (b.size.y > 0.001f)
                {
                    float s = targetHeight / b.size.y;
                    go.transform.localScale = Vector3.one * s;
                    Bounds sb = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) sb.Encapsulate(renderers[i].bounds);
                    go.transform.position += new Vector3(
                        (parent.position.x + localOffset.x) - sb.center.x,
                        (parent.position.y + baseY) - sb.min.y,
                        (parent.position.z + localOffset.z) - sb.center.z);
                }
                foreach (Renderer r in renderers)
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    r.receiveShadows = true;
                    foreach (Material mat in r.sharedMaterials)
                    {
                        if (mat != null && !mat.enableInstancing) { mat.enableInstancing = true; EditorUtility.SetDirty(mat); }
                    }
                }
            }
            return go;
        }

        private static Material SavePbrMat(
            string matName,
            Shader shader,
            Color baseColor,
            PbrTexSet pbr,
            Vector2 texScale,
            float smoothness = 0.28f,
            float metallic = 0f,
            float bumpStrength = 1.25f,
            float groundMoss = 0f,
            Texture2D overrideAlbedo = null)
        {
            Texture2D alb = overrideAlbedo != null ? overrideAlbedo : pbr.albedo;
            Material mat = SaveMat(matName, shader, baseColor, new Color(0.42f, 0.46f, 0.54f), alb, texScale, default, 0f, 2f, metallic, smoothness);
            if (pbr.normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", pbr.normal);
                if (mat.HasProperty("_BumpStrength")) mat.SetFloat("_BumpStrength", bumpStrength);
                if (mat.HasProperty("_UsePbrMaps")) mat.SetFloat("_UsePbrMaps", pbr.metallicSmoothness != null ? 1f : 0.6f);
            }
            if (pbr.metallicSmoothness != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", pbr.metallicSmoothness);
                if (mat.HasProperty("_UsePbrMaps")) mat.SetFloat("_UsePbrMaps", 1f);
            }
            if (mat.HasProperty("_GroundMossStrength")) mat.SetFloat("_GroundMossStrength", groundMoss);
            if (mat.HasProperty("_OcclusionStrength")) mat.SetFloat("_OcclusionStrength", 0.88f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material SaveMat(
            string matName,
            Shader shader,
            Color baseColor,
            Color shadowTint,
            Texture2D baseTex = null,
            Vector2 texScale = default,
            Color emission = default,
            float windAmp = 0f,
            float windSpeed = 2f,
            float metallic = 0f,
            float smoothness = 0.30f)
        {
            string path = $"{MaterialsFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.color = baseColor;

            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", baseTex);
                if (texScale.sqrMagnitude > 0.001f)
                {
                    mat.SetTextureScale("_BaseMap", texScale);
                }
            }
            if (mat.HasProperty("_UsePbrMaps")) mat.SetFloat("_UsePbrMaps", 0f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_ShadowTint")) mat.SetColor("_ShadowTint", shadowTint);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            if (mat.HasProperty("_WindAmplitude"))
            {
                mat.SetFloat("_WindAmplitude", windAmp);
                mat.SetFloat("_WindSpeed", windSpeed);
            }
            if (mat.HasProperty("_BumpStrength"))
            {
                bool isSmoothPlaster = matName.Contains("Wall") && !matName.Contains("Brick");
                mat.SetFloat("_BumpStrength", isSmoothPlaster ? 0.42f : 0.90f);
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_RampSmoothness")) mat.SetFloat("_RampSmoothness", 0.36f);
            if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0f);
            if (mat.HasProperty("_GroundMossStrength"))
            {
                bool isNaturalRock = matName == "Village_Cobble" || matName == "RunicForge_Slate" || matName.StartsWith("Rock_");
                mat.SetFloat("_GroundMossStrength", isNaturalRock ? 0.55f : 0f);
            }

            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material SaveCrispFoliageMat(
            string matName,
            Shader shader,
            Color sunlitColor,
            Color deepInnerColor,
            Color subsurfaceColor,
            Texture2D leafCutoutTex,
            float windAmp)
        {
            string path = $"{MaterialsFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", sunlitColor);
            mat.color = sunlitColor;
            if (mat.HasProperty("_DeepLeafColor")) mat.SetColor("_DeepLeafColor", deepInnerColor);
            if (mat.HasProperty("_SubsurfaceColor")) mat.SetColor("_SubsurfaceColor", subsurfaceColor);
            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", leafCutoutTex);
                mat.SetTextureScale("_BaseMap", Vector2.one);
            }
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.36f);
            if (mat.HasProperty("_WindAmplitude")) mat.SetFloat("_WindAmplitude", windAmp);
            if (mat.HasProperty("_WindSpeed")) mat.SetFloat("_WindSpeed", 2.1f);
            if (mat.HasProperty("_FlutterStrength")) mat.SetFloat("_FlutterStrength", 0.028f);

            if (mat.HasProperty("_GroundMossStrength"))
            {
                bool isNaturalRock = matName == "Village_Cobble" || matName == "RunicForge_Slate" || matName.StartsWith("Rock_");
                mat.SetFloat("_GroundMossStrength", isNaturalRock ? 0.68f : 0f);
            }

            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh SaveMeshAsset(string meshName, Mesh generated)
        {
            generated.name = meshName;
            string path = $"{MeshesFolder}/{meshName}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(generated, path);
                return generated;
            }

            existing.Clear();
            existing.vertices = generated.vertices;
            existing.normals = generated.normals;
            existing.uv = generated.uv;
            var uv1 = new System.Collections.Generic.List<Vector2>();
            generated.GetUVs(1, uv1);
            if (uv1.Count > 0) existing.SetUVs(1, uv1);
            existing.triangles = generated.triangles;
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(generated);
            return existing;
        }

        private static void EnsureFolder(string parent, string folderName)
        {
            string fullPath = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(fullPath))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }

        #endregion
    }
}
