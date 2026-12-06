using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace BG3VerticalSlice.Editor
{
    /// <summary>
    /// Builds a photorealistic 80m x 80m Baldur's Gate 3 (Act 1 Wilderness + Ruined Medieval Outpost)
    /// vertical slice scene in Unity 6.6 URP PC, strictly tuned for GTX 1650 (4GB VRAM) + 8GB RAM.
    ///
    /// Menu: Aethervale -> Build BG3 Photorealistic Vertical Slice (GTX 1650)
    /// </summary>
    public static class BG3VerticalSliceBuilder
    {
        private const string RootDir = "Assets/BG3_VerticalSlice";
        private const string TexTerrainDir = RootDir + "/Textures/Terrain";
        private const string TexArchDir = RootDir + "/Textures/PropsAndArch";
        private const string TexFoliageDir = RootDir + "/Textures/Foliage";
        private const string HdriDir = RootDir + "/HDRI";
        private const string ModelsDir = RootDir + "/Models";
        private const string MatsDir = RootDir + "/Materials";
        private const string MeshesDir = RootDir + "/Meshes";
        private const string ScenePath = "Assets/Scenes/BG3_WildernessVerticalSlice.unity";
        private const string VolumeProfilePath = RootDir + "/BG3_PostProcessProfile.asset";

        private const float WorldSize = 80f;
        private const float HalfSize = WorldSize * 0.5f;
        private const int GridRes = 160; // 0.5m resolution = 51,200 triangles (super crisp stream banks & cliffs)
        private const float WaterLevel = 0.0f;

        [MenuItem("Aethervale/Build BG3 Photorealistic Vertical Slice (GTX 1650)", false, 20)]
        public static void BuildFromMenu()
        {
            BuildScene(captureScreenshots: false);
            EditorUtility.DisplayDialog(
                "BG3 Vertical Slice Selesai",
                "Scene realistis PBR ala Baldur's Gate 3 berhasil dibuat di:\n" + ScenePath +
                "\n\nTekan Play lalu gunakan:\n- WASD / Klik Kanan Drag: Geser kamera\n- Q / E / Klik Tengah Drag: Putar 360°\n- Scroll Mouse: Zoom taktis ke close-up\n- Tombol 1 / 2 / 3: Preset sudut kamera",
                "OK");
        }

        /// <summary>
        /// Entry point for CLI/batchmode automated verification & preview rendering.
        /// </summary>
        public static void BuildFromCommandLine()
        {
            BuildScene(captureScreenshots: true);
        }

        public static void BuildScene(bool captureScreenshots)
        {
            EnsureFolder("Assets/Scenes");
            EnsureFolder(MatsDir);
            EnsureFolder(MeshesDir);

            Debug.Log("[BG3Slice] Configuring PBR texture & HDRI import settings...");
            ConfigureAllImportedTextures();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // Switch to PC Quality level (uses PC_RPAsset with HDR, Forward+, SSAO, Soft Shadows)
            int pcIdx = Array.IndexOf(QualitySettings.names, "PC");
            if (pcIdx >= 0 && QualitySettings.GetQualityLevel() != pcIdx)
            {
                QualitySettings.SetQualityLevel(pcIdx, true);
            }
            TunePcRpAssetForBg3Gtx1650();

            // Create clean new scene without touching existing SampleScene.unity!
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Materials (Real 2K Photogrammetry PBR)
            Material skyMat = CreateSkyboxMaterial();
            Material terrainMat = CreateTerrainMaterial();
            Material waterMat = CreateWaterMaterial();
            Material castleStoneMat = CreateUrpLitPbrMaterial("Mat_BG3_CastleStone", "Arch_CastleStone", new Color(0.86f, 0.84f, 0.80f), 1.35f, 0.85f);
            Material darkOakMat = CreateUrpLitPbrMaterial("Mat_BG3_DarkOak", "Arch_DarkOak", new Color(0.76f, 0.70f, 0.64f), 1.25f, 0.85f);
            Material roofMat = CreateUrpLitPbrMaterial("Mat_BG3_SlateClayRoof", "Arch_SlateClayRoof", new Color(0.72f, 0.68f, 0.66f), 1.35f, 0.85f);
            Material riverPebblesMat = CreateUrpLitPbrMaterial("Mat_BG3_RiverPebbles", "River_Pebbles", new Color(0.58f, 0.56f, 0.52f), 1.25f, 0.85f, smoothnessScale: 1.35f);
            Material firBarkMat = CreateFirBarkMaterial();
            Material firTwigMat = CreateFirTwigMaterial();
            Material ironMat = CreateSimplePbrMaterial("Mat_BG3_WroughtIron", new Color(0.14f, 0.14f, 0.15f), 0.82f, 0.38f);
            Material emberMat = CreateEmissiveMaterial("Mat_BG3_GlowingEmbers", new Color(0.18f, 0.04f, 0.01f), new Color(3.6f, 1.15f, 0.22f));

            // 2. Lighting, Skybox, Atmospheric Fog & Global Volume (ACES Filmic)
            SetupLightingAndAtmosphere(skyMat);

            // 3. Sculpted 80m x 80m Eroded Terrain + Refractive Forest Stream + Riverbed Pebbles
            GameObject worldRoot = new GameObject("BG3_WildernessWorld");
            BuildErodedTerrain(worldRoot.transform, terrainMat);
            BuildForestStream(worldRoot.transform, waterMat, riverPebblesMat);

            // 4. Hero Medieval Architecture (Ruined Watchtower, Smooth Arched Stone Bridge, Hunyuan3D-2.1 Full PBR Archway, Cottage & Waystone!)
            GameObject archRoot = new GameObject("BG3_MedievalOutpost");
            BuildHeroWatchtower(archRoot.transform, new Vector3(8.5f, SampleTerrainHeight(8.5f, 8.5f), 8.5f), castleStoneMat, darkOakMat, roofMat, ironMat);
            BuildArchedStoneBridge(archRoot.transform, new Vector3(-3.2f, WaterLevel, -3.5f), 28f, castleStoneMat, darkOakMat, ironMat);
            BuildRuinedArchwayAndWall(archRoot.transform, new Vector3(4.4f, SampleTerrainHeight(4.4f, 5.6f), 5.6f), castleStoneMat, darkOakMat);
            BuildHunyuanHeroLandmarks(archRoot.transform);
            BuildCampfireAndOutpostProps(archRoot.transform, emberMat, castleStoneMat, darkOakMat, ironMat);

            // 5. Real Photogrammetry 3D Nature (Poly Haven GLTFs: Boulders, Fallen Trunks, Ferns, Grass) + Scanned-Texture Pines
            GameObject natureRoot = new GameObject("BG3_PhotogrammetryNature");
            ScatterPhotogrammetryRocksAndLogs(natureRoot.transform);
            BuildPhotorealisticPineForest(natureRoot.transform, firBarkMat, firTwigMat);
            ScatterPhotogrammetryFernsAndGrass(natureRoot.transform);

            // 6. Atmospheric Floating Golden Dust Motes & Campfire Sparks
            BuildAmbientForestParticles(worldRoot.transform);

            // 7. Reflection Probe (Captures real HDRI + Trees + Watchtower for realistic water & wet cobble reflections!)
            ReflectionProbe probe = CreateSceneReflectionProbe(worldRoot.transform);

            // 8. Showcase Camera with URP Post-Processing + SMAA + Depth/Opaque Textures
            Camera cam = CreateShowcaseCamera();

            // 9. Save Scene & Bake Reflection Probe
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[BG3Slice] Saved scene: " + ScenePath);

            // Render real reflection cubemap so water & wet surfaces reflect the scene immediately
            try
            {
                string probeTexPath = RootDir + "/BG3_ReflectionProbe.exr";
                Lightmapping.BakeReflectionProbe(probe, probeTexPath);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[BG3Slice] ReflectionProbe bake skipped (will use realtime/skybox fallback): " + ex.Message);
            }

            // Focus Scene View langsung ke clearing hutan & reruntuhan BG3 agar langsung terlihat indah di Editor!
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.LookAt(new Vector3(1.5f, 2.2f, 2.0f), Quaternion.Euler(26f, -42f, 0f), 28f);
                SceneView.lastActiveSceneView.Repaint();
            }

            if (captureScreenshots && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                CaptureShowcaseScreenshots(cam);
            }
        }

        // =========================================================================
        // 1. TERRAIN HEIGHT & SPLAT SAMPLER (Eroded Stream, Wagon Road, Courtyard, Ridge)
        // =========================================================================

        private static float GetStreamCenterX(float z)
        {
            return -5.5f + Mathf.Sin(z * 0.095f) * 5.2f + Mathf.Cos(z * 0.045f) * 2.4f;
        }

        private static float GetRoadCenterZ(float x)
        {
            // S-curve wagon road crossing stream at bridge (-3.2, -3.5) and climbing to courtyard (8.5, 8.5)
            float t = Mathf.InverseLerp(-32f, 10f, x);
            return Mathf.Lerp(-16f, 7.5f, Mathf.SmoothStep(0f, 1f, t)) + Mathf.Sin(x * 0.14f) * 2.2f;
        }

        private static float Fbm(float x, float z, int octaves = 4)
        {
            float sum = 0f, amp = 0.5f, freq = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += (Mathf.PerlinNoise(x * freq + 113.7f, z * freq + 271.3f) * 2f - 1f) * amp;
                norm += amp;
                freq *= 2.08f;
                amp *= 0.48f;
            }
            return sum / norm;
        }

        private static float RidgedNoise(float x, float z)
        {
            float n = Mathf.PerlinNoise(x + 41.2f, z + 97.6f);
            float r = 1f - Mathf.Abs(n * 2f - 1f);
            return r * r;
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        public static float SampleTerrainHeight(float x, float z)
        {
            // Base undulating Act 1 forest meadow
            float h = 1.65f + Fbm(x * 0.032f, z * 0.032f, 4) * 1.95f;
            // Subtle micro-erosion gullies
            h += RidgedNoise(x * 0.075f, z * 0.075f) * 0.65f;

            // Northern & Eastern craggy rocky cliffs framing the isometric view
            float northCliff = SmoothStep01(14f, 34f, z + Fbm(x * 0.06f, z * 0.06f, 2) * 5f);
            float eastCliff = SmoothStep01(18f, 36f, x + Fbm(x * 0.05f, z * 0.05f, 2) * 5f);
            float ridge = Mathf.Max(northCliff, eastCliff * 0.85f);
            if (ridge > 0.001f)
            {
                float terrace = Mathf.Floor(ridge * 5f) / 5f;
                float sculptedRidge = Mathf.Lerp(ridge, terrace + (ridge - terrace) * 0.45f, 0.35f);
                h += sculptedRidge * (7.8f + RidgedNoise(x * 0.11f, z * 0.11f) * 3.2f);
            }

            // Elevated medieval outpost courtyard terrace around (8.0, 8.0)
            float distCourtyard = Vector2.Distance(new Vector2(x, z), new Vector2(8.0f, 8.0f));
            float courtyardMask = 1f - SmoothStep01(6.8f, 13.0f, distCourtyard);
            h = Mathf.Lerp(h, 2.55f, courtyardMask);

            // Campfire clearing around (4.2, 1.5) on east side of stream
            float distCamp = Vector2.Distance(new Vector2(x, z), new Vector2(4.2f, 1.5f));
            float campMask = 1f - SmoothStep01(3.2f, 7.0f, distCamp);
            h = Mathf.Lerp(h, 1.85f, campMask * 0.85f);

            // Sunken winding wagon road grading
            float roadZ = GetRoadCenterZ(x);
            float distRoad = Mathf.Abs(z - roadZ);
            if (x > -34f && x < 11f)
            {
                float roadMask = 1f - SmoothStep01(1.6f, 3.8f, distRoad);
                // Smooth road profile slightly sunken into soil
                float targetRoadH = Mathf.Lerp(1.35f, 2.52f, SmoothStep01(-14f, 7f, x));
                h = Mathf.Lerp(h, targetRoadH - 0.12f, roadMask * 0.72f);
            }

            // Deep meandering forest stream channel carved cleanly below WaterLevel (0.0)
            float streamX = GetStreamCenterX(z);
            float distStream = Mathf.Abs(x - streamX);
            float streamWidth = 4.2f + Mathf.Sin(z * 0.18f) * 0.75f;
            float bankMask = 1f - SmoothStep01(streamWidth * 0.55f, streamWidth * 1.55f, distStream);
            float bedDepth = -1.35f + Fbm(x * 0.22f, z * 0.22f, 2) * 0.22f;
            h = Mathf.Lerp(h, bedDepth, bankMask);

            return h;
        }

        private static Color SampleSplatWeights(float x, float z, float y, Vector3 normal)
        {
            // R = Forest Floor, G = Mud/Leaves Road, B = Cliff Rock, A = Medieval Cobblestone
            float wForest = 1.0f;
            float wMud = 0.0f;
            float wCliff = 0.0f;
            float wCobble = 0.0f;

            float noise = Mathf.PerlinNoise(x * 0.18f + 19f, z * 0.18f + 73f);

            // Muddy leaves wagon road
            float roadZ = GetRoadCenterZ(x);
            float distRoad = Mathf.Abs(z - roadZ) + (noise - 0.5f) * 1.15f;
            if (x > -35f && x < 10.5f)
            {
                float road = 1f - SmoothStep01(1.3f, 2.9f, distRoad);
                wMud = Mathf.Max(wMud, road);
            }

            // Wet muddy stream banks & riverbed
            float distStream = Mathf.Abs(x - GetStreamCenterX(z));
            float bankMud = 1f - SmoothStep01(2.8f, 6.2f, distStream + (noise - 0.5f) * 1.4f);
            wMud = Mathf.Max(wMud, bankMud * 0.85f);

            // Ruined medieval cobblestone courtyard (worn/patchy edges so moss & mud invade naturally!)
            float distCourt = Vector2.Distance(new Vector2(x, z), new Vector2(8.0f, 8.0f));
            float cobble = 1f - SmoothStep01(5.2f, 9.2f, distCourt + (noise - 0.5f) * 2.4f);
            // Secondary ruined stone paving around the archway entrance (1.5, 4.0)
            float distArch = Vector2.Distance(new Vector2(x, z), new Vector2(1.5f, 4.0f));
            float archCobble = 1f - SmoothStep01(2.0f, 4.8f, distArch + (noise - 0.5f) * 1.6f);
            wCobble = Mathf.Max(cobble, archCobble * 0.82f);

            // Rocky cliff shoulders & steep slopes
            float slope = 1f - Mathf.Clamp01(normal.y);
            wCliff = SmoothStep01(0.18f, 0.42f, slope);
            if (y > 4.2f)
            {
                wCliff = Mathf.Max(wCliff, SmoothStep01(4.2f, 7.2f, y + (noise - 0.5f) * 1.5f) * 0.85f);
            }

            // Forest floor fills remaining weight
            wForest = Mathf.Clamp01(1.0f - Mathf.Max(wMud, Mathf.Max(wCliff, wCobble)) * 0.88f);
            // Inject mossy forest floor patches into ruined cobblestones for BG3 age
            if (wCobble > 0.1f && noise > 0.68f)
            {
                wForest += (noise - 0.68f) * 1.6f;
            }

            float sum = Mathf.Max(wForest + wMud + wCliff + wCobble, 0.0001f);
            return new Color(wForest / sum, wMud / sum, wCliff / sum, wCobble / sum);
        }

        private static void BuildErodedTerrain(Transform parent, Material terrainMat)
        {
            int vertsPerRow = GridRes + 1;
            int vertCount = vertsPerRow * vertsPerRow;
            Vector3[] verts = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            Color[] colors = new Color[vertCount];

            for (int iz = 0; iz <= GridRes; iz++)
            {
                float vz = (float)iz / GridRes;
                float z = -HalfSize + vz * WorldSize;
                for (int ix = 0; ix <= GridRes; ix++)
                {
                    float vx = (float)ix / GridRes;
                    float x = -HalfSize + vx * WorldSize;
                    int idx = iz * vertsPerRow + ix;
                    verts[idx] = new Vector3(x, SampleTerrainHeight(x, z), z);
                    uvs[idx] = new Vector2(vx, vz);
                }
            }

            int[] tris = new int[GridRes * GridRes * 6];
            int t = 0;
            for (int iz = 0; iz < GridRes; iz++)
            {
                for (int ix = 0; ix < GridRes; ix++)
                {
                    int a = iz * vertsPerRow + ix;
                    int b = a + 1;
                    int c = a + vertsPerRow;
                    int d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            }

            Mesh mesh = new Mesh { name = "BG3_ErodedTerrain_80m", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();

            Vector3[] norms = mesh.normals;
            for (int i = 0; i < vertCount; i++)
            {
                colors[i] = SampleSplatWeights(verts[i].x, verts[i].z, verts[i].y, norms[i]);
            }
            mesh.colors = colors;
            mesh.RecalculateBounds();

            SaveMeshAsset(mesh, "BG3_ErodedTerrain_80m");

            GameObject go = new GameObject("Terrain_BG3_Wilderness", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = terrainMat;
            go.GetComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static void BuildForestStream(Transform parent, Material waterMat, Material riverPebblesMat)
        {
            // 1. Water surface ribbon following stream channel
            int zSteps = 96;
            int xSteps = 12;
            Vector3[] wVerts = new Vector3[(zSteps + 1) * (xSteps + 1)];
            Vector2[] wUvs = new Vector2[wVerts.Length];
            int[] wTris = new int[zSteps * xSteps * 6];

            // Also generate a pebbled streambed mesh slightly above riverbed terrain for crisp underwater pebbles
            Vector3[] bVerts = new Vector3[wVerts.Length];
            Vector2[] bUvs = new Vector2[wVerts.Length];

            for (int iz = 0; iz <= zSteps; iz++)
            {
                float vz = (float)iz / zSteps;
                float z = -HalfSize + vz * WorldSize;
                float cx = GetStreamCenterX(z);
                float halfW = 6.2f;
                for (int ix = 0; ix <= xSteps; ix++)
                {
                    float vx = (float)ix / xSteps;
                    float x = cx + (vx - 0.5f) * 2f * halfW;
                    int idx = iz * (xSteps + 1) + ix;
                    wVerts[idx] = new Vector3(x, WaterLevel, z);
                    wUvs[idx] = new Vector2(vx * 2f, vz * 16f);

                    float bedY = SampleTerrainHeight(x, z);
                    // Only show pebble overlay underwater, tuck smoothly under bank edges
                    float underBank = Mathf.Clamp01((WaterLevel + 0.15f - bedY) / 0.5f);
                    bVerts[idx] = new Vector3(x, bedY + Mathf.Lerp(-0.08f, 0.03f, underBank), z);
                    bUvs[idx] = new Vector2(vx * 5f, vz * 34f);
                }
            }

            int ti = 0;
            for (int iz = 0; iz < zSteps; iz++)
            {
                for (int ix = 0; ix < xSteps; ix++)
                {
                    int a = iz * (xSteps + 1) + ix;
                    int b = a + 1;
                    int c = a + (xSteps + 1);
                    int d = c + 1;
                    wTris[ti++] = a; wTris[ti++] = c; wTris[ti++] = b;
                    wTris[ti++] = b; wTris[ti++] = c; wTris[ti++] = d;
                }
            }

            Mesh waterMesh = new Mesh { name = "BG3_ForestStream_Surface" };
            waterMesh.vertices = wVerts;
            waterMesh.uv = wUvs;
            waterMesh.triangles = wTris;
            waterMesh.RecalculateNormals();
            waterMesh.RecalculateBounds();
            SaveMeshAsset(waterMesh, "BG3_ForestStream_Surface");

            GameObject waterGo = new GameObject("Water_ForestStream", typeof(MeshFilter), typeof(MeshRenderer));
            waterGo.transform.SetParent(parent, false);
            waterGo.GetComponent<MeshFilter>().sharedMesh = waterMesh;
            MeshRenderer wr = waterGo.GetComponent<MeshRenderer>();
            wr.sharedMaterial = waterMat;
            wr.shadowCastingMode = ShadowCastingMode.Off;

            Mesh bedMesh = new Mesh { name = "BG3_Riverbed_Pebbles" };
            bedMesh.vertices = bVerts;
            bedMesh.uv = bUvs;
            bedMesh.triangles = wTris;
            bedMesh.RecalculateNormals();
            bedMesh.RecalculateTangents();
            bedMesh.RecalculateBounds();
            SaveMeshAsset(bedMesh, "BG3_Riverbed_Pebbles");

            GameObject bedGo = new GameObject("Riverbed_WetPebbles", typeof(MeshFilter), typeof(MeshRenderer));
            bedGo.transform.SetParent(parent, false);
            bedGo.isStatic = true;
            bedGo.GetComponent<MeshFilter>().sharedMesh = bedMesh;
            bedGo.GetComponent<MeshRenderer>().sharedMaterial = riverPebblesMat;
        }

        // =========================================================================
        // 2. HERO MEDIEVAL ARCHITECTURE (Watchtower, Arched Stone Bridge, Ruin Arch)
        // =========================================================================

        private static void BuildHeroWatchtower(
            Transform parent, Vector3 pos, Material stoneMat, Material oakMat, Material roofMat, Material ironMat)
        {
            GameObject tower = new GameObject("Hero_MedievalStoneWatchtower");
            tower.transform.SetParent(parent, false);
            tower.transform.position = pos;
            tower.transform.rotation = Quaternion.Euler(0f, -35f, 0f);

            // Tapered stone batter plinth (embedded 0.8m into hill so zero gaps)
            CreateWorldUvCylinder(tower.transform, "StonePlinth", new Vector3(0f, 0.35f, 0f), 3.35f, 2.95f, 2.1f, 12, stoneMat, 0.25f);
            // Main weathered ashlar stone tower shaft
            CreateWorldUvCylinder(tower.transform, "TowerDrum", new Vector3(0f, 4.1f, 0f), 2.85f, 2.62f, 5.6f, 12, stoneMat, 0.24f);
            // Upper stone corbel collar
            CreateWorldUvCylinder(tower.transform, "StoneCorbelRing", new Vector3(0f, 7.05f, 0f), 2.65f, 3.05f, 0.55f, 12, stoneMat, 0.28f);

            // Cantilevered dark-oak medieval timber hoarding / gallery
            CreateWorldUvCylinder(tower.transform, "TimberHoarding", new Vector3(0f, 8.15f, 0f), 3.08f, 3.16f, 1.75f, 12, oakMat, 0.42f);

            // 12 structural oak timber braces + vertical framing posts around gallery
            for (int i = 0; i < 12; i++)
            {
                float ang = i * (360f / 12f);
                Quaternion r = Quaternion.Euler(0f, ang, 0f);
                Vector3 dir = r * Vector3.forward;

                // Diagonal timber corbel strut under hoarding
                CreateTexturedBox(tower.transform, "TimberStrut_" + i, dir * 2.75f + Vector3.up * 6.85f,
                    new Vector3(0.22f, 1.15f, 0.24f), Quaternion.Euler(-34f, ang, 0f), oakMat, 0.5f);

                // Vertical corner timber beam on hoarding
                CreateTexturedBox(tower.transform, "TimberPost_" + i, dir * 3.16f + Vector3.up * 8.15f,
                    new Vector3(0.20f, 1.85f, 0.22f), r, oakMat, 0.5f);

                // Stone buttresses around lower shaft (every 3rd face, skip doorway face i=0)
                if (i % 3 == 0 && i != 0)
                {
                    CreateTexturedBox(tower.transform, "StoneButtress_" + i, dir * 3.0f + Vector3.up * 2.0f,
                        new Vector3(0.75f, 4.2f, 0.85f), Quaternion.Euler(4f, ang, 0f), stoneMat, 0.28f);
                }
            }

            // Conical weathered clay/slate medieval roof with flared eaves
            CreateWorldUvCone(tower.transform, "RoofEaves", new Vector3(0f, 9.45f, 0f), 3.85f, 2.35f, 1.15f, 12, roofMat, 0.35f);
            CreateWorldUvCone(tower.transform, "RoofSpire", new Vector3(0f, 11.45f, 0f), 2.38f, 0.14f, 3.1f, 12, roofMat, 0.35f);
            // Wrought-iron weather finial at roof apex
            CreateTexturedBox(tower.transform, "IronFinial", new Vector3(0f, 13.35f, 0f),
                new Vector3(0.08f, 1.1f, 0.08f), Quaternion.identity, ironMat, 1f);

            // Recessed arched stone entrance porch facing courtyard (+Z local)
            CreateTexturedBox(tower.transform, "PorchLeftPillar", new Vector3(-0.92f, 1.75f, 2.95f), new Vector3(0.55f, 2.9f, 0.95f), Quaternion.identity, stoneMat, 0.3f);
            CreateTexturedBox(tower.transform, "PorchRightPillar", new Vector3(0.92f, 1.75f, 2.95f), new Vector3(0.55f, 2.9f, 0.95f), Quaternion.identity, stoneMat, 0.3f);
            CreateTexturedBox(tower.transform, "PorchLintel", new Vector3(0f, 3.32f, 3.0f), new Vector3(2.55f, 0.62f, 1.1f), Quaternion.identity, stoneMat, 0.3f);
            CreateTexturedBox(tower.transform, "PorchTimberRoof", new Vector3(0f, 3.72f, 3.12f), new Vector3(2.75f, 0.25f, 1.45f), Quaternion.Euler(14f, 0f, 0f), roofMat, 0.4f);

            // Heavy oak door + iron strap hinges + stone threshold steps
            CreateTexturedBox(tower.transform, "OakDoor", new Vector3(0f, 1.72f, 2.82f), new Vector3(1.38f, 2.45f, 0.16f), Quaternion.identity, oakMat, 0.5f);
            CreateTexturedBox(tower.transform, "IronBandTop", new Vector3(0f, 2.35f, 2.91f), new Vector3(1.32f, 0.10f, 0.05f), Quaternion.identity, ironMat, 1f);
            CreateTexturedBox(tower.transform, "IronBandBot", new Vector3(0f, 1.15f, 2.91f), new Vector3(1.32f, 0.10f, 0.05f), Quaternion.identity, ironMat, 1f);
            CreateTexturedBox(tower.transform, "StoneStep1", new Vector3(0f, 0.35f, 3.45f), new Vector3(2.25f, 0.35f, 0.72f), Quaternion.identity, stoneMat, 0.35f);
            CreateTexturedBox(tower.transform, "StoneStep2", new Vector3(0f, 0.08f, 3.92f), new Vector3(2.55f, 0.32f, 0.65f), Quaternion.identity, stoneMat, 0.35f);

            // Warm iron-bracketed lantern beside watchtower door
            PlaceLanternWithLight(tower.transform, new Vector3(1.35f, 2.85f, 3.55f), 7.5f, 10.5f, new Color(1.0f, 0.62f, 0.26f), false);
        }

        private static void BuildArchedStoneBridge(
            Transform parent, Vector3 centerPos, float yawDeg, Material stoneMat, Material oakMat, Material ironMat)
        {
            GameObject bridge = new GameObject("Hero_MedievalArchedBridge");
            bridge.transform.SetParent(parent, false);
            bridge.transform.position = centerPos;
            bridge.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            float span = 13.4f;
            float width = 4.2f;
            int segs = 24;

            // Single continuous extruded smooth curved stone bridge (deck + arch underside + continuous curved parapets & coping!)
            Mesh bridgeMesh = BuildSmoothArchedStoneBridgeMesh(span, width, segs);
            SaveMeshAsset(bridgeMesh, "BG3_SmoothArchedBridge");

            GameObject bodyGo = new GameObject("Bridge_ContinuousMasonry", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            bodyGo.transform.SetParent(bridge.transform, false);
            bodyGo.isStatic = true;
            bodyGo.GetComponent<MeshFilter>().sharedMesh = bridgeMesh;
            bodyGo.GetComponent<MeshRenderer>().sharedMaterial = stoneMat;
            bodyGo.GetComponent<MeshCollider>().sharedMesh = bridgeMesh;

            // Heavy stone bridge abutment piers sunk deep into riverbed at both banks
            CreateTexturedBox(bridge.transform, "PierWest", new Vector3(-span * 0.44f, -0.35f, 0f), new Vector3(2.4f, 2.5f, width + 0.55f), Quaternion.identity, stoneMat, 0.28f);
            CreateTexturedBox(bridge.transform, "PierEast", new Vector3(span * 0.44f, -0.35f, 0f), new Vector3(2.4f, 2.5f, width + 0.55f), Quaternion.identity, stoneMat, 0.28f);

            // 4 carved stone end bollards flush with continuous parapet ends
            float endX = span * 0.495f;
            float endDeckY = 0.62f;
            float halfW = width * 0.5f;
            CreateTexturedBox(bridge.transform, "Bollard_NW", new Vector3(-endX, endDeckY + 0.52f, halfW), new Vector3(0.72f, 1.35f, 0.64f), Quaternion.identity, stoneMat, 0.4f);
            CreateTexturedBox(bridge.transform, "Bollard_SW", new Vector3(-endX, endDeckY + 0.52f, -halfW), new Vector3(0.72f, 1.35f, 0.64f), Quaternion.identity, stoneMat, 0.4f);
            CreateTexturedBox(bridge.transform, "Bollard_NE", new Vector3(endX, endDeckY + 0.52f, halfW), new Vector3(0.72f, 1.35f, 0.64f), Quaternion.identity, stoneMat, 0.4f);
            CreateTexturedBox(bridge.transform, "Bollard_SE", new Vector3(endX, endDeckY + 0.52f, -halfW), new Vector3(0.72f, 1.35f, 0.64f), Quaternion.identity, stoneMat, 0.4f);

            // Wooden lantern posts standing cleanly outside the bridge edges (never blocking camera view!)
            CreateLanternPost(bridge.transform, new Vector3(-endX, endDeckY + 0.35f, -halfW - 0.52f), 2.5f, 0f, oakMat, ironMat);
            CreateLanternPost(bridge.transform, new Vector3(endX, endDeckY + 0.35f, halfW + 0.52f), 2.5f, 180f, oakMat, ironMat);
        }

        private static Mesh BuildSmoothArchedStoneBridgeMesh(float span, float width, int segs)
        {
            List<Vector3> verts = new List<Vector3>();
            List<Vector3> norms = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            float halfW = width * 0.5f;
            float parapetThick = 0.44f;
            float innerHalfW = halfW - parapetThick * 0.5f;
            float outerHalfW = halfW + parapetThick * 0.5f;
            float uvScale = 0.34f;

            void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3)
            {
                Vector3 n = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                int b = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
                norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
                uvs.Add(u0); uvs.Add(u1); uvs.Add(u2); uvs.Add(u3);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }

            float DeckY(float t) => Mathf.Sin(t * Mathf.PI) * 1.38f + 0.62f;
            float ArchUnderY(float t)
            {
                float s = Mathf.Sin(t * Mathf.PI);
                return Mathf.Lerp(-1.10f, 1.48f, Mathf.Pow(Mathf.Max(0f, s), 0.72f));
            }

            for (int i = 0; i < segs; i++)
            {
                float t0 = (float)i / segs;
                float t1 = (float)(i + 1) / segs;
                float x0 = Mathf.Lerp(-span * 0.5f, span * 0.5f, t0);
                float x1 = Mathf.Lerp(-span * 0.5f, span * 0.5f, t1);
                float d0 = DeckY(t0), d1 = DeckY(t1);
                float u0Y = ArchUnderY(t0), u1Y = ArchUnderY(t1);
                float p0Y = d0 + 0.92f, p1Y = d1 + 0.92f;
                float ux0 = x0 * uvScale, ux1 = x1 * uvScale;

                // 1. Smooth continuous cobblestone road deck (top)
                AddQuad(
                    new Vector3(x0, d0, -innerHalfW), new Vector3(x0, d0, innerHalfW),
                    new Vector3(x1, d1, innerHalfW), new Vector3(x1, d1, -innerHalfW),
                    new Vector2(ux0, -innerHalfW * uvScale), new Vector2(ux0, innerHalfW * uvScale),
                    new Vector2(ux1, innerHalfW * uvScale), new Vector2(ux1, -innerHalfW * uvScale));

                // 2. Smooth curved stone arch vault underside
                AddQuad(
                    new Vector3(x0, u0Y, innerHalfW), new Vector3(x0, u0Y, -innerHalfW),
                    new Vector3(x1, u1Y, -innerHalfW), new Vector3(x1, u1Y, innerHalfW),
                    new Vector2(ux0, innerHalfW * uvScale), new Vector2(ux0, -innerHalfW * uvScale),
                    new Vector2(ux1, -innerHalfW * uvScale), new Vector2(ux1, innerHalfW * uvScale));

                // 3. Left (+Z) & Right (-Z) continuous curved spandrel & parapet walls + coping top
                for (int side = -1; side <= 1; side += 2)
                {
                    float zIn = side * innerHalfW;
                    float zOut = side * outerHalfW;
                    if (side > 0)
                    {
                        // Outer face (+Z) from arch soffit up to parapet crest
                        AddQuad(
                            new Vector3(x0, u0Y, zOut), new Vector3(x1, u1Y, zOut),
                            new Vector3(x1, p1Y, zOut), new Vector3(x0, p0Y, zOut),
                            new Vector2(ux0, u0Y * uvScale), new Vector2(ux1, u1Y * uvScale),
                            new Vector2(ux1, p1Y * uvScale), new Vector2(ux0, p0Y * uvScale));
                        // Inner face (-Z facing road) from deck up to parapet crest
                        AddQuad(
                            new Vector3(x1, d1, zIn), new Vector3(x0, d0, zIn),
                            new Vector3(x0, p0Y, zIn), new Vector3(x1, p1Y, zIn),
                            new Vector2(ux1, d1 * uvScale), new Vector2(ux0, d0 * uvScale),
                            new Vector2(ux0, p0Y * uvScale), new Vector2(ux1, p1Y * uvScale));
                        // Top coping stone ledge
                        AddQuad(
                            new Vector3(x0, p0Y, zIn), new Vector3(x0, p0Y, zOut),
                            new Vector3(x1, p1Y, zOut), new Vector3(x1, p1Y, zIn),
                            new Vector2(ux0, 0f), new Vector2(ux0, parapetThick * uvScale),
                            new Vector2(ux1, parapetThick * uvScale), new Vector2(ux1, 0f));
                    }
                    else
                    {
                        // Outer face (-Z)
                        AddQuad(
                            new Vector3(x1, u1Y, zOut), new Vector3(x0, u0Y, zOut),
                            new Vector3(x0, p0Y, zOut), new Vector3(x1, p1Y, zOut),
                            new Vector2(ux1, u1Y * uvScale), new Vector2(ux0, u0Y * uvScale),
                            new Vector2(ux0, p0Y * uvScale), new Vector2(ux1, p1Y * uvScale));
                        // Inner face (+Z facing road)
                        AddQuad(
                            new Vector3(x0, d0, zIn), new Vector3(x1, d1, zIn),
                            new Vector3(x1, p1Y, zIn), new Vector3(x0, p0Y, zIn),
                            new Vector2(ux0, d0 * uvScale), new Vector2(ux1, d1 * uvScale),
                            new Vector2(ux1, p1Y * uvScale), new Vector2(ux0, p0Y * uvScale));
                        // Top coping stone ledge
                        AddQuad(
                            new Vector3(x0, p0Y, zOut), new Vector3(x0, p0Y, zIn),
                            new Vector3(x1, p1Y, zIn), new Vector3(x1, p1Y, zOut),
                            new Vector2(ux0, 0f), new Vector2(ux0, parapetThick * uvScale),
                            new Vector2(ux1, parapetThick * uvScale), new Vector2(ux1, 0f));
                    }
                }
            }

            Mesh m = new Mesh { name = "BG3_SmoothArchedBridge" };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        private static void BuildRuinedArchwayAndWall(Transform parent, Vector3 pos, Material stoneMat, Material oakMat)
        {
            GameObject ruin = new GameObject("Hero_RuinedOutpostArchway");
            ruin.transform.SetParent(parent, false);
            ruin.transform.position = pos;
            ruin.transform.rotation = Quaternion.Euler(0f, -48f, 0f);

            // Utamakan sculpted Gothic Ruined Archway Full PBR hasil Hunyuan3D-2.1 (di tanah kering courtyard!)
            GameObject pbrArch = InstantiateGroundedGlb(
                "Assets/Art/BG3_HeroAssets/bg3_ruined_archway.glb",
                ruin.transform, "Hero_BG3_GothicRuinedArchway", pos, -48f, 6.2f, 0.24f);

            if (pbrArch == null)
            {
                CreateTexturedBox(ruin.transform, "GatePierL", new Vector3(-2.3f, 2.0f, 0f), new Vector3(1.25f, 4.6f, 1.25f), Quaternion.identity, stoneMat, 0.28f);
                CreateTexturedBox(ruin.transform, "GatePierR", new Vector3(2.3f, 1.8f, 0f), new Vector3(1.25f, 4.2f, 1.25f), Quaternion.identity, stoneMat, 0.28f);
                CreateTexturedBox(ruin.transform, "GateArchLintel", new Vector3(0f, 4.15f, 0f), new Vector3(5.8f, 0.85f, 1.15f), Quaternion.Euler(0f, 0f, -1.8f), stoneMat, 0.28f);
                CreateTexturedBox(ruin.transform, "RuinedMerlon1", new Vector3(-2.1f, 4.85f, 0f), new Vector3(0.95f, 0.72f, 0.92f), Quaternion.Euler(0f, 3f, 2f), stoneMat, 0.35f);
                CreateTexturedBox(ruin.transform, "RuinedMerlon2", new Vector3(-0.35f, 4.78f, 0f), new Vector3(1.1f, 0.62f, 0.92f), Quaternion.Euler(0f, -2f, -4f), stoneMat, 0.35f);
                CreateTexturedBox(ruin.transform, "GateTimberBeam", new Vector3(0f, 3.62f, 0f), new Vector3(4.2f, 0.28f, 0.32f), Quaternion.identity, oakMat, 0.45f);
            }

            // Broken flanking low masonry walls grounded strictly on dry courtyard side (never jutting into river!)
            CreateTexturedBox(ruin.transform, "WallRight1", new Vector3(4.6f, 1.05f, 0.45f), new Vector3(4.2f, 2.4f, 0.92f), Quaternion.Euler(0f, -14f, 0f), stoneMat, 0.28f);
            CreateTexturedBox(ruin.transform, "WallLeftShort", new Vector3(-4.2f, 0.85f, 0.35f), new Vector3(3.0f, 1.95f, 0.90f), Quaternion.Euler(0f, 16f, 0f), stoneMat, 0.28f);

            // Fallen stone masonry blocks around base
            CreateTexturedBox(ruin.transform, "FallenStone1", new Vector3(1.8f, 0.20f, 1.35f), new Vector3(0.85f, 0.45f, 0.65f), Quaternion.Euler(8f, 34f, -6f), stoneMat, 0.4f);
            CreateTexturedBox(ruin.transform, "FallenStone2", new Vector3(-1.6f, 0.18f, -1.35f), new Vector3(0.72f, 0.38f, 0.58f), Quaternion.Euler(-5f, -48f, 11f), stoneMat, 0.4f);
        }

        private static void BuildHunyuanHeroLandmarks(Transform parent)
        {
            // 1. Dark Medieval Timber-Stone Cottage di bukit barat clearing (menghadap jembatan & api unggun)
            Vector3 cottagePos = new Vector3(-14.5f, SampleTerrainHeight(-14.5f, 9.5f), 9.5f);
            GameObject cottage = InstantiateGroundedGlb(
                "Assets/Art/BG3_HeroAssets/bg3_timber_cottage.glb",
                parent, "Hero_BG3_MedievalTimberCottage", cottagePos, 128f, 6.2f, 0.24f);
            if (cottage != null)
            {
                GameObject doorGlow = new GameObject("Light_CottageDoorLantern");
                doorGlow.transform.SetParent(cottage.transform, false);
                doorGlow.transform.position = cottagePos + new Vector3(2.4f, 2.6f, -1.8f);
                Light cl = doorGlow.AddComponent<Light>();
                cl.type = LightType.Point;
                cl.color = new Color(1.0f, 0.68f, 0.30f, 1f);
                cl.intensity = 10.5f;
                cl.range = 12f;
                cl.shadows = LightShadows.None;
            }

            // 2. Ancient Carved Runic Waystone Shrine di pinggir jalan batu sebelum jembatan
            Vector3 waystonePos = new Vector3(-10.8f, SampleTerrainHeight(-10.8f, -7.2f), -7.2f);
            GameObject waystone = InstantiateGroundedGlb(
                "Assets/Art/BG3_HeroAssets/bg3_mossy_waystone.glb",
                parent, "Hero_BG3_RunicWaystone", waystonePos, 42f, 4.3f, 0.16f);
            if (waystone != null)
            {
                GameObject shrineLight = new GameObject("Light_WaystoneLantern");
                shrineLight.transform.SetParent(waystone.transform, false);
                shrineLight.transform.position = waystonePos + new Vector3(0.7f, 2.5f, 0.4f);
                Light wl = shrineLight.AddComponent<Light>();
                wl.type = LightType.Point;
                wl.color = new Color(1.0f, 0.72f, 0.34f, 1f);
                wl.intensity = 9.0f;
                wl.range = 10f;
                wl.shadows = LightShadows.None;
            }
        }

        private static GameObject InstantiateGroundedGlb(
            string assetPath, Transform parent, string name,
            Vector3 groundPos, float yawDeg, float targetHeightMeters, float sinkMeters = 0.15f)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return null;

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (go == null) go = UnityEngine.Object.Instantiate(prefab);
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.position = groundPos;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.localScale = Vector3.one;
            EnableInstancingOnPrefab(prefab);

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                if (b.size.y > 0.001f)
                {
                    float s = targetHeightMeters / b.size.y;
                    go.transform.localScale = Vector3.one * s;
                    Bounds sb = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) sb.Encapsulate(renderers[i].bounds);
                    go.transform.position += new Vector3(
                        groundPos.x - sb.center.x,
                        (groundPos.y - sinkMeters) - sb.min.y,
                        groundPos.z - sb.center.z);
                }
                foreach (Renderer r in renderers)
                {
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                }
            }
            return go;
        }

        private static void BuildCampfireAndOutpostProps(
            Transform parent, Material emberMat, Material stoneMat, Material oakMat, Material ironMat)
        {
            Vector3 campPos = new Vector3(4.4f, SampleTerrainHeight(4.4f, 2.0f), 2.0f);
            GameObject camp = new GameObject("Hero_AdventurerCamp");
            camp.transform.SetParent(parent, false);
            camp.transform.position = campPos;

            // Stone firepit ring
            for (int i = 0; i < 10; i++)
            {
                float ang = i * 36f * Mathf.Deg2Rad;
                Vector3 rp = new Vector3(Mathf.Cos(ang) * 0.72f, 0.10f, Mathf.Sin(ang) * 0.72f);
                CreateTexturedBox(camp.transform, "FireStone_" + i, rp, new Vector3(0.32f, 0.24f, 0.26f),
                    Quaternion.Euler(UnityEngine.Random.Range(-10f, 10f), i * 36f, UnityEngine.Random.Range(-10f, 10f)), stoneMat, 0.5f);
            }

            // Crossed firewood logs + glowing ember bed
            CreateTexturedBox(camp.transform, "Log1", new Vector3(0f, 0.16f, 0f), new Vector3(0.95f, 0.16f, 0.16f), Quaternion.Euler(12f, 25f, 8f), oakMat, 0.6f);
            CreateTexturedBox(camp.transform, "Log2", new Vector3(0.04f, 0.18f, -0.02f), new Vector3(0.92f, 0.15f, 0.15f), Quaternion.Euler(-14f, -42f, -6f), oakMat, 0.6f);
            CreateTexturedBox(camp.transform, "Log3", new Vector3(-0.05f, 0.22f, 0.04f), new Vector3(0.84f, 0.14f, 0.14f), Quaternion.Euler(18f, 85f, 12f), oakMat, 0.6f);

            GameObject embers = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            embers.name = "GlowingEmbers";
            embers.transform.SetParent(camp.transform, false);
            embers.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            embers.transform.localScale = new Vector3(0.95f, 0.24f, 0.95f);
            embers.GetComponent<MeshRenderer>().sharedMaterial = emberMat;
            UnityEngine.Object.DestroyImmediate(embers.GetComponent<Collider>());

            // Hero Campfire Point Light (casts soft warm shadows across courtyard & barrels!)
            GameObject fireLightGo = new GameObject("Light_CampfireHero");
            fireLightGo.transform.SetParent(camp.transform, false);
            fireLightGo.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            Light fireLight = fireLightGo.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1.0f, 0.52f, 0.18f);
            fireLight.intensity = 15.5f;
            fireLight.range = 14.5f;
            fireLight.shadows = LightShadows.Soft;
            fireLight.shadowStrength = 0.72f;
            fireLight.shadowResolution = LightShadowResolution.Medium;
            UniversalAdditionalLightData fireUrp = fireLightGo.AddComponent<UniversalAdditionalLightData>();
            fireUrp.additionalLightsShadowResolutionTier = 0; // 512px per cube face -> fits 2048 atlas with ZERO warnings!
            fireLightGo.AddComponent<BG3TorchFlicker>().Configure(15.5f, 3.2f, 7.5f, 11.4f);

            // Real Poly Haven Photogrammetry Camp Props: WoodenTable_01, barrel_03, Lantern_01!
            GameObject tablePrefab = LoadGltfPrefab("WoodenTable_01");
            GameObject barrelPrefab = LoadGltfPrefab("barrel_03");
            GameObject lanternPrefab = LoadGltfPrefab("Lantern_01");

            if (tablePrefab != null)
            {
                Vector3 tp = new Vector3(6.8f, SampleTerrainHeight(6.8f, 3.8f), 3.8f);
                GameObject tbl = InstantiateGltf(tablePrefab, parent, "Prop_CampTable", tp, Quaternion.Euler(0f, -28f, 0f), Vector3.one * 1.15f);
                if (lanternPrefab != null && tbl != null)
                {
                    InstantiateGltf(lanternPrefab, parent, "Prop_TableLantern", tp + new Vector3(0.25f, 0.92f, 0.1f), Quaternion.Euler(0f, 40f, 0f), Vector3.one * 1.25f);
                    PlacePointLightOnly(parent, "Light_TableLantern", tp + new Vector3(0.25f, 1.15f, 0.1f), 4.5f, 6.5f, new Color(1.0f, 0.68f, 0.32f), false);
                }
            }

            if (barrelPrefab != null)
            {
                Vector3[] barrelSpots =
                {
                    new Vector3(5.8f, 0f, 6.2f),
                    new Vector3(6.5f, 0f, 5.7f),
                    new Vector3(10.8f, 0f, 6.2f),
                    new Vector3(11.4f, 0f, 6.6f),
                    new Vector3(2.8f, 0f, 4.9f),
                };
                for (int i = 0; i < barrelSpots.Length; i++)
                {
                    Vector3 bp = barrelSpots[i];
                    bp.y = SampleTerrainHeight(bp.x, bp.z);
                    InstantiateGltf(barrelPrefab, parent, "Prop_OakBarrel_" + i, bp, Quaternion.Euler(0f, i * 67f, 0f), Vector3.one * (0.95f + (i % 2) * 0.12f));
                }
            }

            // Campfire sparks & embers particle system
            BuildCampfireParticles(camp.transform);
        }

        private static void CreateLanternPost(Transform parent, Vector3 localPos, float height, float armYaw, Material oakMat, Material ironMat)
        {
            GameObject post = new GameObject("LanternPost");
            post.transform.SetParent(parent, false);
            post.transform.localPosition = localPos;
            post.transform.localRotation = Quaternion.Euler(0f, armYaw, 0f);

            CreateTexturedBox(post.transform, "Post", new Vector3(0f, height * 0.5f, 0f), new Vector3(0.16f, height, 0.16f), Quaternion.identity, oakMat, 0.5f);
            CreateTexturedBox(post.transform, "CrossArm", new Vector3(0f, height - 0.15f, 0.42f), new Vector3(0.12f, 0.12f, 0.95f), Quaternion.identity, oakMat, 0.5f);
            CreateTexturedBox(post.transform, "IronHook", new Vector3(0f, height - 0.30f, 0.80f), new Vector3(0.04f, 0.25f, 0.04f), Quaternion.identity, ironMat, 1f);

            PlaceLanternWithLight(post.transform, new Vector3(0f, height - 0.65f, 0.80f), 7.0f, 10.0f, new Color(1.0f, 0.62f, 0.25f), false);
        }

        private static void PlaceLanternWithLight(Transform parent, Vector3 localPos, float intensity, float range, Color col, bool shadows)
        {
            GameObject lanternPrefab = LoadGltfPrefab("Lantern_01");
            if (lanternPrefab != null)
            {
                GameObject l = (GameObject)PrefabUtility.InstantiatePrefab(lanternPrefab);
                l.name = "Prop_BrassLantern";
                l.transform.SetParent(parent, false);
                l.transform.localPosition = localPos;
                l.transform.localScale = Vector3.one * 1.35f;
            }
            PlacePointLightOnly(parent, "Light_Lantern", localPos + Vector3.up * 0.15f, intensity, range, col, shadows);
        }

        private static void PlacePointLightOnly(Transform parent, string name, Vector3 localPos, float intensity, float range, Color col, bool shadows)
        {
            GameObject lg = new GameObject(name);
            lg.transform.SetParent(parent, false);
            lg.transform.localPosition = localPos;
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            lg.AddComponent<BG3TorchFlicker>().Configure(intensity, intensity * 0.14f, 5.2f, localPos.x * 4.3f + localPos.z * 2.1f);
        }

        // =========================================================================
        // 3. REAL PHOTOGRAMMETRY ROCKS, LOGS, FERNS, GRASS & SCANNED-TEXTURE PINES
        // =========================================================================

        private static void ScatterPhotogrammetryRocksAndLogs(Transform parent)
        {
            GameObject boulderPrefab = LoadGltfPrefab("boulder_01");
            GameObject trunk1Prefab = LoadGltfPrefab("dead_tree_trunk");
            GameObject trunk2Prefab = LoadGltfPrefab("dead_tree_trunk_02");

            System.Random rng = new System.Random(1337);

            // 1. Hand-placed hero boulders hugging stream banks, bridge piers & cliff base
            if (boulderPrefab != null)
            {
                Vector3[] heroBoulders =
                {
                    new Vector3(-9.5f, 0f, -6.5f), new Vector3(-1.2f, 0f, -10.5f), new Vector3(-7.8f, 0f, 3.2f),
                    new Vector3(-1.8f, 0f, 8.8f),  new Vector3(-11.2f, 0f, 12.5f), new Vector3(2.4f, 0f, 15.2f),
                    new Vector3(13.5f, 0f, 13.8f), new Vector3(15.2f, 0f, 4.5f),  new Vector3(14.8f, 0f, -5.2f),
                    new Vector3(-14.5f, 0f, -14.2f), new Vector3(-15.0f, 0f, 4.5f), new Vector3(7.2f, 0f, -12.5f),
                    new Vector3(-5.2f, 0f, 16.5f), new Vector3(18.5f, 0f, 11.2f), new Vector3(-2.5f, 0f, -18.5f),
                    new Vector3(-10.5f, 0f, -21.0f), new Vector3(11.5f, 0f, -19.5f), new Vector3(19.5f, 0f, -1.5f),
                    new Vector3(-18.5f, 0f, 16.2f), new Vector3(6.5f, 0f, 21.5f), new Vector3(-6.2f, 0f, 0.2f),
                    new Vector3(-3.8f, 0f, -14.2f)
                };

                for (int i = 0; i < heroBoulders.Length; i++)
                {
                    Vector3 p = heroBoulders[i];
                    p.y = SampleTerrainHeight(p.x, p.z) - 0.35f; // Sunk slightly into soil so zero floating!
                    float sc = (float)(1.35 + rng.NextDouble() * 2.15);
                    Quaternion rot = Quaternion.Euler((float)(rng.NextDouble() * 18 - 9), (float)(rng.NextDouble() * 360), (float)(rng.NextDouble() * 18 - 9));
                    InstantiateGltf(boulderPrefab, parent, "Rock_Boulder_" + i, p, rot, new Vector3(sc, sc * (0.75f + (float)rng.NextDouble() * 0.45f), sc));
                }
            }

            // 2. Mossy fallen logs & tree stumps framing trails & stream banks
            Vector3[] logSpots =
            {
                new Vector3(-10.5f, 0f, -1.8f), new Vector3(0.5f, 0f, -8.5f), new Vector3(-13.8f, 0f, 8.2f),
                new Vector3(12.2f, 0f, -2.5f), new Vector3(-7.5f, 0f, -15.5f), new Vector3(5.2f, 0f, -7.2f),
                new Vector3(-16.2f, 0f, -8.5f), new Vector3(14.5f, 0f, 10.5f)
            };
            for (int i = 0; i < logSpots.Length; i++)
            {
                GameObject pf = (i % 2 == 0) ? trunk1Prefab : trunk2Prefab;
                if (pf == null) continue;
                Vector3 p = logSpots[i];
                p.y = SampleTerrainHeight(p.x, p.z) - 0.12f;
                float sc = (float)(1.1 + rng.NextDouble() * 0.75);
                InstantiateGltf(pf, parent, "Log_FallenTrunk_" + i, p, Quaternion.Euler(0f, (float)(rng.NextDouble() * 360), 0f), Vector3.one * sc);
            }
        }

        private static void ScatterPhotogrammetryFernsAndGrass(Transform parent)
        {
            GameObject fernPrefab = LoadGltfPrefab("fern_02");
            GameObject grass1Prefab = LoadGltfPrefab("grass_medium_01");
            GameObject grass2Prefab = LoadGltfPrefab("grass_medium_02");

            System.Random rng = new System.Random(4242);

            // Enable GPU Instancing on all GLTF foliage materials for buttery 60fps on GTX 1650!
            EnableInstancingOnPrefab(fernPrefab);
            EnableInstancingOnPrefab(grass1Prefab);
            EnableInstancingOnPrefab(grass2Prefab);

            // 1. 95 Photogrammetry forest ferns clustered near damp stream banks, boulders & ruin bases
            if (fernPrefab != null)
            {
                int placed = 0;
                int guard = 0;
                while (placed < 95 && guard < 1200)
                {
                    guard++;
                    float x = (float)(rng.NextDouble() * 58.0 - 29.0);
                    float z = (float)(rng.NextDouble() * 58.0 - 29.0);
                    float y = SampleTerrainHeight(x, z);
                    if (y < WaterLevel + 0.18f || y > 7.5f) continue;

                    // Keep center of cobblestone courtyard & muddy road clear
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(8.0f, 8.0f)) < 5.6f) continue;
                    if (Mathf.Abs(z - GetRoadCenterZ(x)) < 1.85f && x < 9f) continue;

                    float sc = (float)(0.85 + rng.NextDouble() * 0.85);
                    InstantiateGltf(fernPrefab, parent, "Flora_Fern_" + placed,
                        new Vector3(x, y - 0.04f, z),
                        Quaternion.Euler((float)(rng.NextDouble() * 10 - 5), (float)(rng.NextDouble() * 360), (float)(rng.NextDouble() * 10 - 5)),
                        Vector3.one * sc);
                    placed++;
                }
            }

            // 2. 220 Photogrammetry 3D grass tufts along road edges, stream banks & meadow clearings
            if (grass1Prefab != null || grass2Prefab != null)
            {
                int placed = 0;
                int guard = 0;
                while (placed < 220 && guard < 2500)
                {
                    guard++;
                    float x = (float)(rng.NextDouble() * 62.0 - 31.0);
                    float z = (float)(rng.NextDouble() * 62.0 - 31.0);
                    float y = SampleTerrainHeight(x, z);
                    if (y < WaterLevel + 0.15f || y > 6.5f) continue;
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(8.0f, 8.0f)) < 5.2f) continue;
                    if (Mathf.Abs(z - GetRoadCenterZ(x)) < 1.55f && x < 9f) continue;
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(4.4f, 2.0f)) < 2.4f) continue; // Keep campfire clear

                    GameObject pf = (placed % 2 == 0 && grass2Prefab != null) ? grass2Prefab : (grass1Prefab ?? grass2Prefab);
                    float sc = (float)(0.80 + rng.NextDouble() * 0.90);
                    InstantiateGltf(pf, parent, "Flora_Grass_" + placed,
                        new Vector3(x, y - 0.03f, z),
                        Quaternion.Euler(0f, (float)(rng.NextDouble() * 360), 0f),
                        Vector3.one * sc);
                    placed++;
                }
            }
        }

        private static void BuildPhotorealisticPineForest(Transform parent, Material barkMat, Material twigMat)
        {
            // Build 3 distinct high-craft shared pine tree mesh pairs (Trunk + Backlit Scanned-Twig Canopy)
            Mesh[] trunkMeshes = new Mesh[3];
            Mesh[] canopyMeshes = new Mesh[3];
            for (int v = 0; v < 3; v++)
            {
                GeneratePhotorealisticPineMeshes(v + 701, out trunkMeshes[v], out canopyMeshes[v]);
                SaveMeshAsset(trunkMeshes[v], "BG3_PineTrunk_Var" + v);
                SaveMeshAsset(canopyMeshes[v], "BG3_PineCanopy_Var" + v);
            }

            System.Random rng = new System.Random(8080);
            List<Vector2> placedTrees = new List<Vector2>();

            // Frame perimeter & hillsides heavily like BG3 Act 1 forest clearing while leaving hero sightlines open!
            int targetTrees = 36;
            int guard = 0;
            while (placedTrees.Count < targetTrees && guard < 1500)
            {
                guard++;
                float x = (float)(rng.NextDouble() * 68.0 - 34.0);
                float z = (float)(rng.NextDouble() * 68.0 - 34.0);

                // Keep central showcase clearing (bridge -> archway -> campfire -> watchtower) open for camera sightline!
                if (Vector2.Distance(new Vector2(x, z), new Vector2(6.5f, 6.5f)) < 11.5f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(-3.2f, -3.5f)) < 8.5f) continue;
                if (Mathf.Abs(x - GetStreamCenterX(z)) < 5.5f) continue;
                if (Mathf.Abs(z - GetRoadCenterZ(x)) < 4.5f && x < 10f) continue;
                // Keep foreground camera sightline from South-West unobstructed
                if (x > -16f && x < 2f && z > -24f && z < -8f) continue;

                bool tooClose = false;
                foreach (Vector2 existing in placedTrees)
                {
                    if (Vector2.Distance(existing, new Vector2(x, z)) < 5.2f) { tooClose = true; break; }
                }
                if (tooClose) continue;

                float y = SampleTerrainHeight(x, z);
                if (y < WaterLevel + 0.4f) continue;

                int variant = placedTrees.Count % 3;
                float scale = (float)(0.85 + rng.NextDouble() * 0.55);
                GameObject tree = new GameObject("Tree_WildernessPine_" + placedTrees.Count);
                tree.transform.SetParent(parent, false);
                tree.transform.position = new Vector3(x, y - 0.35f, z);
                tree.transform.rotation = Quaternion.Euler((float)(rng.NextDouble() * 5 - 2.5), (float)(rng.NextDouble() * 360), (float)(rng.NextDouble() * 5 - 2.5));
                tree.transform.localScale = Vector3.one * scale;

                GameObject trunkGo = new GameObject("Trunk", typeof(MeshFilter), typeof(MeshRenderer));
                trunkGo.transform.SetParent(tree.transform, false);
                trunkGo.isStatic = true;
                trunkGo.GetComponent<MeshFilter>().sharedMesh = trunkMeshes[variant];
                trunkGo.GetComponent<MeshRenderer>().sharedMaterial = barkMat;

                GameObject canopyGo = new GameObject("CanopyBoughs", typeof(MeshFilter), typeof(MeshRenderer));
                canopyGo.transform.SetParent(tree.transform, false);
                canopyGo.GetComponent<MeshFilter>().sharedMesh = canopyMeshes[variant];
                canopyGo.GetComponent<MeshRenderer>().sharedMaterial = twigMat;

                placedTrees.Add(new Vector2(x, z));
            }
        }

        private static void GeneratePhotorealisticPineMeshes(int seed, out Mesh trunkMesh, out Mesh canopyMesh)
        {
            System.Random rng = new System.Random(seed);
            float height = 10.5f + (float)rng.NextDouble() * 3.0f;
            float baseRadius = 0.42f + (float)rng.NextDouble() * 0.12f;

            // --- Tapered organically slightly-bent trunk + flared roots ---
            List<Vector3> tVerts = new List<Vector3>();
            List<Vector2> tUvs = new List<Vector2>();
            List<int> tTris = new List<int>();

            int rings = 14;
            int sides = 10;
            float bendX = (float)(rng.NextDouble() * 0.45 - 0.22);
            float bendZ = (float)(rng.NextDouble() * 0.45 - 0.22);

            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings;
                float y = v * height;
                float flare = (r == 0) ? 1.65f : (r == 1 ? 1.22f : 1.0f);
                float rad = Mathf.Lerp(baseRadius, 0.055f, Mathf.Pow(v, 0.82f)) * flare;
                Vector3 center = new Vector3(bendX * v * v, y, bendZ * v * v);

                for (int s = 0; s <= sides; s++)
                {
                    float u = (float)s / sides;
                    float ang = u * Mathf.PI * 2f;
                    float rootRib = (r <= 1) ? (1f + 0.18f * Mathf.Sin(ang * 5f)) : 1f;
                    Vector3 offset = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (rad * rootRib);
                    tVerts.Add(center + offset);
                    tUvs.Add(new Vector2(u * 2f, v * 5.5f));
                }
            }
            int stride = sides + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = r * stride + s;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tTris.Add(a); tTris.Add(c); tTris.Add(b);
                    tTris.Add(b); tTris.Add(c); tTris.Add(d);
                }
            }

            trunkMesh = new Mesh { name = "PineTrunk" };
            trunkMesh.SetVertices(tVerts);
            trunkMesh.SetUVs(0, tUvs);
            trunkMesh.SetTriangles(tTris, 0);
            trunkMesh.RecalculateNormals();
            trunkMesh.RecalculateTangents();
            trunkMesh.RecalculateBounds();

            // --- Layered drooping scanned pine-twig bough cards (real BG3/Witcher forest foliage look!) ---
            List<Vector3> cVerts = new List<Vector3>();
            List<Vector3> cNorms = new List<Vector3>();
            List<Vector2> cUvs = new List<Vector2>();
            List<Color> cCols = new List<Color>(); // R = Canopy AO, G = Wind Sway Weight
            List<int> cTris = new List<int>();

            int tiers = 14;
            for (int tier = 0; tier < tiers; tier++)
            {
                float tv = (float)tier / (tiers - 1); // 0 = lower boughs, 1 = spire top
                float y = Mathf.Lerp(height * 0.20f, height * 0.99f, tv);
                Vector3 trunkCenter = new Vector3(bendX * (y / height) * (y / height), y, bendZ * (y / height) * (y / height));
                float boughLength = Mathf.Lerp(3.55f, 0.85f, Mathf.Pow(tv, 0.85f)) * (0.90f + (float)rng.NextDouble() * 0.24f);
                float boughWidth = boughLength * 1.05f;
                int branchesInTier = Mathf.RoundToInt(Mathf.Lerp(11f, 5f, tv));
                float baseYaw = tier * 39.5f + (float)rng.NextDouble() * 25f;

                for (int b = 0; b < branchesInTier; b++)
                {
                    float ang = (baseYaw + b * (360f / branchesInTier) + (float)(rng.NextDouble() * 18 - 9)) * Mathf.Deg2Rad;
                    Vector3 outDir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 sideDir = new Vector3(-outDir.z, 0f, outDir.x);

                    // Natural pine droop on lower branches, perkier upward tilt near crown
                    float droop = Mathf.Lerp(-0.34f, 0.22f, tv) + (float)(rng.NextDouble() * 0.16 - 0.08);
                    Vector3 tipDir = (outDir + Vector3.up * droop).normalized;
                    Vector3 upNorm = Vector3.Cross(tipDir, sideDir).normalized;
                    if (upNorm.y < 0f) upNorm = -upNorm;

                    // Add a curved 2-segment bent bough card + a subtle vertical cross-frond for 3D volume from isometric angle!
                    float aoInner = Mathf.Lerp(0.32f, 0.75f, tv);
                    float aoOuter = Mathf.Lerp(0.72f, 1.00f, tv);
                    float windTip = Mathf.Lerp(0.45f, 1.00f, tv);

                    // Primary horizontal drooping bough card
                    AddBentBoughQuad(cVerts, cNorms, cUvs, cCols, cTris,
                        trunkCenter + outDir * 0.14f, tipDir, sideDir, upNorm,
                        boughLength, boughWidth, aoInner, aoOuter, windTip);

                    // Secondary angled cross-frond (rotated ±32 deg around bough axis) so canopy never looks flat!
                    Vector3 tiltedSide = (sideDir * 0.78f + Vector3.up * 0.62f * ((b % 2 == 0) ? 1f : -1f)).normalized;
                    Vector3 tiltedNorm = Vector3.Cross(tipDir, tiltedSide).normalized;
                    if (tiltedNorm.y < 0f) tiltedNorm = -tiltedNorm;
                    AddBentBoughQuad(cVerts, cNorms, cUvs, cCols, cTris,
                        trunkCenter + outDir * 0.22f + Vector3.up * 0.08f, tipDir, tiltedSide, tiltedNorm,
                        boughLength * 0.86f, boughWidth * 0.68f, aoInner, aoOuter, windTip);
                }
            }

            canopyMesh = new Mesh { name = "PineCanopy" };
            canopyMesh.SetVertices(cVerts);
            canopyMesh.SetNormals(cNorms);
            canopyMesh.SetUVs(0, cUvs);
            canopyMesh.SetColors(cCols);
            canopyMesh.SetTriangles(cTris, 0);
            canopyMesh.RecalculateTangents();
            canopyMesh.RecalculateBounds();
        }

        private static void AddBentBoughQuad(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color> cols, List<int> tris,
            Vector3 root, Vector3 dir, Vector3 side, Vector3 normal,
            float length, float width, float aoInner, float aoOuter, float windTip)
        {
            int idx = verts.Count;
            Vector3 mid = root + dir * (length * 0.52f) + Vector3.up * (length * 0.06f);
            Vector3 tip = root + dir * length - Vector3.up * (length * 0.14f);
            float hw = width * 0.5f;

            // 6 vertices (2 segments along bough for graceful natural curve!)
            verts.Add(root - side * (hw * 0.45f));
            verts.Add(root + side * (hw * 0.45f));
            verts.Add(mid - side * hw);
            verts.Add(mid + side * hw);
            verts.Add(tip - side * (hw * 0.35f));
            verts.Add(tip + side * (hw * 0.35f));

            // Sphericalized upward-biased canopy normals (removes harsh card seams!)
            Vector3 nBase = Vector3.Slerp(normal, Vector3.up, 0.35f).normalized;
            Vector3 nTip = Vector3.Slerp(normal, (dir + Vector3.up * 0.6f).normalized, 0.45f).normalized;
            norms.Add(nBase); norms.Add(nBase);
            norms.Add(nBase); norms.Add(nBase);
            norms.Add(nTip);  norms.Add(nTip);

            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(0f, 0.5f)); uvs.Add(new Vector2(1f, 0.5f));
            uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f));

            Color cRoot = new Color(aoInner, 0.05f, 0f, 1f);
            Color cMid = new Color((aoInner + aoOuter) * 0.5f, windTip * 0.5f, 0f, 1f);
            Color cTip = new Color(aoOuter, windTip, 0f, 1f);
            cols.Add(cRoot); cols.Add(cRoot);
            cols.Add(cMid);  cols.Add(cMid);
            cols.Add(cTip);  cols.Add(cTip);

            tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 1);
            tris.Add(idx + 1); tris.Add(idx + 2); tris.Add(idx + 3);
            tris.Add(idx + 2); tris.Add(idx + 4); tris.Add(idx + 3);
            tris.Add(idx + 3); tris.Add(idx + 4); tris.Add(idx + 5);
        }

        // =========================================================================
        // 4. LIGHTING, HDRI SKYBOX, REFLECTION PROBE, PARTICLES & ACES VOLUME
        // =========================================================================

        private static void SetupLightingAndAtmosphere(Material skyMat)
        {
            RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 0.72f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.90f;

            // Grounded BG3 twilight/late-afternoon atmospheric valley haze
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.45f, 0.49f, 0.51f);
            RenderSettings.fogDensity = 0.0055f;

            // Golden Hour Key Sun Light (low elevation 29° raking across terrain & stonework!)
            GameObject sunGo = new GameObject("Sun_GoldenHourKeyLight");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.88f, 0.72f);
            sun.intensity = 1.55f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.shadowBias = 0.035f;
            sun.shadowNormalBias = 0.35f;
            sunGo.transform.rotation = Quaternion.Euler(29f, 134f, 0f);
            RenderSettings.sun = sun;

            // Global Post-Processing Volume (ACES Filmic + Clamped Bloom HDR + BG3 Color Grading)
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null)
            {
                AssetDatabase.DeleteAsset(VolumeProfilePath);
            }
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            Tonemapping tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.45f);
            bloom.intensity.Override(0.16f);
            bloom.scatter.Override(0.55f);
            bloom.clamp.Override(6.0f);
            bloom.highQualityFiltering.Override(true);

            ColorAdjustments ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(-0.05f);
            ca.contrast.Override(12f);
            ca.saturation.Override(-2f);
            ca.colorFilter.Override(new Color(1.0f, 0.99f, 0.97f));

            SplitToning st = profile.Add<SplitToning>(true);
            st.shadows.value = new Color(0.24f, 0.31f, 0.42f);
            st.highlights.value = new Color(1.0f, 0.91f, 0.78f);
            st.balance.value = 8f;

            WhiteBalance wb = profile.Add<WhiteBalance>(true);
            wb.temperature.value = 6f;
            wb.tint.value = 2f;

            Vignette vig = profile.Add<Vignette>(true);
            vig.intensity.value = 0.24f;
            vig.smoothness.value = 0.42f;
            vig.color.value = new Color(0.05f, 0.06f, 0.08f);

            // Persist VolumeComponent sub-assets properly so ZERO {fileID: 0} null refs occur!
            foreach (VolumeComponent comp in profile.components)
            {
                if (comp != null && !AssetDatabase.IsSubAsset(comp))
                {
                    AssetDatabase.AddObjectToAsset(comp, profile);
                }
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            GameObject volGo = new GameObject("GlobalVolume_BG3_ACES");
            volGo.layer = 0; // Default layer (included in camera volumeLayerMask)
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.sharedProfile = profile;
        }

        private static ReflectionProbe CreateSceneReflectionProbe(Transform parent)
        {
            GameObject rpGo = new GameObject("ReflectionProbe_Wilderness");
            rpGo.transform.SetParent(parent, false);
            rpGo.transform.position = new Vector3(1.5f, 5.5f, 1.5f);
            ReflectionProbe rp = rpGo.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Baked;
            rp.boxProjection = true;
            rp.size = new Vector3(78f, 28f, 78f);
            rp.resolution = 256; // GTX 1650 friendly crisp cubemap
            rp.hdr = true;
            rp.intensity = 1.0f;
            rp.nearClipPlane = 0.5f;
            rp.farClipPlane = 95f;
            return rp;
        }

        private static Camera CreateShowcaseCamera()
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 38f; // Classic BG3 tactical/cinematic FOV (reduces perspective distortion)
            cam.nearClipPlane = 0.25f;
            cam.farClipPlane = 260f;
            cam.allowHDR = true;
            camGo.AddComponent<AudioListener>();

            UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.Medium;
            camData.requiresColorOption = CameraOverrideOption.On;
            camData.requiresDepthOption = CameraOverrideOption.On;
            camData.volumeLayerMask = ~0;

            camGo.AddComponent<BG3ShowcaseCamera>();
            // Set initial golden-hour framing right in Edit Mode too
            Quaternion initRot = Quaternion.Euler(36f, -36f, 0f);
            Vector3 focus = new Vector3(0.5f, 2.0f, 2.0f);
            camGo.transform.position = focus - (initRot * Vector3.forward) * 23f;
            camGo.transform.rotation = initRot;
            return cam;
        }

        private static void BuildAmbientForestParticles(Transform parent)
        {
            GameObject go = new GameObject("VFX_GoldenDustMotes");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 3.5f, 0f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.28f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.88f, 0.56f, 0.55f), new Color(1.0f, 0.72f, 0.35f, 0.35f));
            main.maxParticles = 140;

            var emission = ps.emission;
            emission.rateOverTime = 16f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(44f, 6.5f, 44f);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            Material pm = new Material(pShader) { name = "Mat_BG3_DustMote" };
            pm.SetColor("_BaseColor", new Color(1.0f, 0.86f, 0.52f, 0.6f));
            SaveMaterialAsset(pm, "Mat_BG3_DustMote");
            psr.sharedMaterial = pm;
        }

        private static void BuildCampfireParticles(Transform campParent)
        {
            GameObject go = new GameObject("VFX_CampfireSparks");
            go.transform.SetParent(campParent, false);
            go.transform.localPosition = new Vector3(0f, 0.28f, 0f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, 1.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.55f, 0.14f, 0.95f), new Color(1.0f, 0.85f, 0.32f, 0.9f));
            main.maxParticles = 45;

            var emission = ps.emission;
            emission.rateOverTime = 20f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.28f;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            Material sm = new Material(pShader) { name = "Mat_BG3_FireSpark" };
            sm.SetColor("_BaseColor", new Color(2.4f, 1.05f, 0.25f, 0.95f));
            SaveMaterialAsset(sm, "Mat_BG3_FireSpark");
            psr.sharedMaterial = sm;
        }

        // =========================================================================
        // 5. PBR MATERIAL & TEXTURE IMPORT PIPELINE (GTX 1650 OPTIMIZED)
        // =========================================================================

        private static void ConfigureAllImportedTextures()
        {
            // HDRI Skybox
            string hdriAsset = HdriDir + "/autumn_field_puresky_2k.hdr";
            if (AssetImporter.GetAtPath(hdriAsset) is TextureImporter hi)
            {
                hi.textureType = TextureImporterType.Default;
                hi.textureShape = TextureImporterShape.Texture2D;
                hi.npotScale = TextureImporterNPOTScale.None;
                hi.maxTextureSize = 2048;
                hi.mipmapEnabled = true;
                hi.wrapMode = TextureWrapMode.Clamp;
                hi.textureCompression = TextureImporterCompression.Uncompressed;
                hi.SaveAndReimport();
            }

            // Configure all PNG textures in Textures/
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { RootDir + "/Textures" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;

                bool changed = false;
                bool isNormal = path.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase);
                bool isLinearMask = path.EndsWith("_ARM.png", StringComparison.OrdinalIgnoreCase)
                                 || path.EndsWith("_MetallicSmoothness.png", StringComparison.OrdinalIgnoreCase);
                bool isFoliage = path.Contains("/Foliage/");
                int targetSize = isFoliage || path.Contains("River_Pebbles") ? 1024 : 2048;

                if (isNormal && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.sRGBTexture = false;
                    changed = true;
                }
                else if (isLinearMask && ti.sRGBTexture)
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.sRGBTexture = false;
                    changed = true;
                }

                if (ti.maxTextureSize != targetSize) { ti.maxTextureSize = targetSize; changed = true; }
                if (ti.anisoLevel != 8) { ti.anisoLevel = 8; changed = true; }
                if (!isFoliage && ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; changed = true; }
                if (isFoliage && path.Contains("Twig") && ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
                if (ti.textureCompression != TextureImporterCompression.Compressed) { ti.textureCompression = TextureImporterCompression.Compressed; changed = true; }

                if (changed) ti.SaveAndReimport();
            }
        }

        private static Material CreateSkyboxMaterial()
        {
            Shader s = Shader.Find("Skybox/Panoramic");
            Material m = new Material(s) { name = "Mat_BG3_HDRISky" };
            Texture2D hdri = AssetDatabase.LoadAssetAtPath<Texture2D>(HdriDir + "/autumn_field_puresky_2k.hdr");
            if (hdri != null) m.SetTexture("_MainTex", hdri);
            m.SetFloat("_Exposure", 0.78f);
            m.SetFloat("_Rotation", 160f);
            m.SetColor("_Tint", new Color(0.55f, 0.54f, 0.52f, 1f));
            return SaveMaterialAsset(m, "Mat_BG3_HDRISky");
        }

        private static Material CreateTerrainMaterial()
        {
            Shader s = Shader.Find("BG3/PBRHeightBlendTerrain");
            if (s == null) throw new Exception("Shader BG3/PBRHeightBlendTerrain not found!");

            Material m = new Material(s) { name = "Mat_BG3_PBRTerrain" };
            BindTerrainLayer(m, 0, "T0_ForestFloor");
            BindTerrainLayer(m, 1, "T1_MudLeavesRoad");
            BindTerrainLayer(m, 2, "T2_CliffRock");
            BindTerrainLayer(m, 3, "T3_MedievalCobble");
            m.SetFloat("_WaterLevel", WaterLevel);
            m.SetFloat("_WetBandHeight", 0.78f);
            m.SetFloat("_HeightBlendDepth", 0.14f);
            return SaveMaterialAsset(m, "Mat_BG3_PBRTerrain");
        }

        private static void BindTerrainLayer(Material m, int idx, string prefix)
        {
            Texture2D albH = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexTerrainDir}/{prefix}_AlbedoHeight.png");
            Texture2D norm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexTerrainDir}/{prefix}_Normal.png");
            Texture2D arm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexTerrainDir}/{prefix}_ARM.png");
            if (albH != null) m.SetTexture($"_Layer{idx}AlbedoH", albH);
            if (norm != null) m.SetTexture($"_Layer{idx}Normal", norm);
            if (arm != null) m.SetTexture($"_Layer{idx}ARM", arm);
        }

        private static Material CreateWaterMaterial()
        {
            Shader s = Shader.Find("BG3/PBRForestStream");
            if (s == null) throw new Exception("Shader BG3/PBRForestStream not found!");
            Material m = new Material(s) { name = "Mat_BG3_ForestStream" };
            return SaveMaterialAsset(m, "Mat_BG3_ForestStream");
        }

        private static Material CreateUrpLitPbrMaterial(
            string matName, string texPrefix, Color tint, float bumpScale, float occlusionStrength, float smoothnessScale = 1.0f)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            Material m = new Material(s) { name = matName };
            m.enableInstancing = true;

            Texture2D alb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexArchDir}/{texPrefix}_Albedo.png");
            Texture2D norm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexArchDir}/{texPrefix}_Normal.png");
            Texture2D ms = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexArchDir}/{texPrefix}_MetallicSmoothness.png");

            m.SetColor("_BaseColor", tint);
            if (alb != null) m.SetTexture("_BaseMap", alb);
            if (norm != null)
            {
                m.SetTexture("_BumpMap", norm);
                m.SetFloat("_BumpScale", bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }
            if (ms != null)
            {
                m.SetTexture("_MetallicGlossMap", ms);
                m.SetTexture("_OcclusionMap", ms); // Green channel carries baked AO!
                m.SetFloat("_Metallic", 1.0f);
                m.SetFloat("_Smoothness", Mathf.Clamp01(0.92f * smoothnessScale));
                m.SetFloat("_OcclusionStrength", occlusionStrength);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            return SaveMaterialAsset(m, matName);
        }

        private static Material CreateFirBarkMaterial()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            Material m = new Material(s) { name = "Mat_BG3_FirBark" };
            m.enableInstancing = true;
            m.SetColor("_BaseColor", new Color(0.78f, 0.74f, 0.68f));

            Texture2D alb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexFoliageDir}/FirBark_Albedo.png");
            Texture2D norm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexFoliageDir}/FirBark_Normal.png");
            Texture2D ms = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexFoliageDir}/FirBark_MetallicSmoothness.png");
            if (alb != null) m.SetTexture("_BaseMap", alb);
            if (norm != null) { m.SetTexture("_BumpMap", norm); m.SetFloat("_BumpScale", 1.35f); m.EnableKeyword("_NORMALMAP"); }
            if (ms != null)
            {
                m.SetTexture("_MetallicGlossMap", ms);
                m.SetTexture("_OcclusionMap", ms);
                m.SetFloat("_Metallic", 1.0f);
                m.SetFloat("_Smoothness", 0.78f);
                m.SetFloat("_OcclusionStrength", 0.9f);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            return SaveMaterialAsset(m, "Mat_BG3_FirBark");
        }

        private static Material CreateFirTwigMaterial()
        {
            Shader s = Shader.Find("BG3/PBRFoliageSSS");
            Material m = new Material(s) { name = "Mat_BG3_FirTwigSSS" };
            m.enableInstancing = true;
            Texture2D alb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexFoliageDir}/FirTwig_AlbedoAlpha.png");
            Texture2D norm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexFoliageDir}/FirTwig_Normal.png");
            if (alb != null) m.SetTexture("_BaseMap", alb);
            if (norm != null) m.SetTexture("_BumpMap", norm);
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.26f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.76f, 0.86f, 0.68f, 1f));
            return SaveMaterialAsset(m, "Mat_BG3_FirTwigSSS");
        }

        private static Material CreateSimplePbrMaterial(string matName, Color col, float metallic, float smoothness)
        {
            Material m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = matName };
            m.enableInstancing = true;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            return SaveMaterialAsset(m, matName);
        }

        private static Material CreateEmissiveMaterial(string matName, Color baseCol, Color emissionCol)
        {
            Material m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = matName };
            m.SetColor("_BaseColor", baseCol);
            m.SetColor("_EmissionColor", emissionCol);
            m.EnableKeyword("_EMISSION");
            return SaveMaterialAsset(m, matName);
        }

        private static void TunePcRpAssetForBg3Gtx1650()
        {
            UniversalRenderPipelineAsset pcRp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (pcRp == null) return;
            pcRp.supportsHDR = true;
            pcRp.supportsCameraDepthTexture = true;
            pcRp.supportsCameraOpaqueTexture = true;
            pcRp.shadowDistance = 75f; // Tighter shadow frustum for 80m vertical slice -> MUCH sharper crisp shadows on GTX 1650!
            EditorUtility.SetDirty(pcRp);
        }

        // =========================================================================
        // 6. HELPERS (World-Scaled UV Boxes/Cylinders/Cones, GLTF Loading, Preview Capture)
        // =========================================================================

        private static GameObject LoadGltfPrefab(string modelId)
        {
            string path = $"{ModelsDir}/{modelId}/{modelId}_1k.gltf";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning("[BG3Slice] GLTF model not found yet: " + path);
            }
            return prefab;
        }

        private static GameObject InstantiateGltf(GameObject prefab, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (go == null) go = UnityEngine.Object.Instantiate(prefab);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = scale;
            return go;
        }

        private static void EnableInstancingOnPrefab(GameObject prefab)
        {
            if (prefab == null) return;
            foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material m in r.sharedMaterials)
                {
                    if (m != null && !m.enableInstancing)
                    {
                        m.enableInstancing = true;
                        EditorUtility.SetDirty(m);
                    }
                }
            }
        }

        private static GameObject CreateTexturedBox(Transform parent, string name, Vector3 localPos, Vector3 size, Quaternion localRot, Material mat, float uvScale)
        {
            Mesh m = BuildWorldUvBoxMesh(size, uvScale);
            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.isStatic = true;
            go.GetComponent<MeshFilter>().sharedMesh = m;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static Mesh BuildWorldUvBoxMesh(Vector3 s, float uvScale)
        {
            float hx = s.x * 0.5f, hy = s.y * 0.5f, hz = s.z * 0.5f;
            Vector3[] verts =
            {
                // +Z
                new Vector3(-hx,-hy, hz), new Vector3( hx,-hy, hz), new Vector3( hx, hy, hz), new Vector3(-hx, hy, hz),
                // -Z
                new Vector3( hx,-hy,-hz), new Vector3(-hx,-hy,-hz), new Vector3(-hx, hy,-hz), new Vector3( hx, hy,-hz),
                // +X
                new Vector3( hx,-hy, hz), new Vector3( hx,-hy,-hz), new Vector3( hx, hy,-hz), new Vector3( hx, hy, hz),
                // -X
                new Vector3(-hx,-hy,-hz), new Vector3(-hx,-hy, hz), new Vector3(-hx, hy, hz), new Vector3(-hx, hy,-hz),
                // +Y
                new Vector3(-hx, hy, hz), new Vector3( hx, hy, hz), new Vector3( hx, hy,-hz), new Vector3(-hx, hy,-hz),
                // -Y
                new Vector3(-hx,-hy,-hz), new Vector3( hx,-hy,-hz), new Vector3( hx,-hy, hz), new Vector3(-hx,-hy, hz),
            };
            Vector2[] uvs =
            {
                new Vector2(0,0), new Vector2(s.x*uvScale,0), new Vector2(s.x*uvScale,s.y*uvScale), new Vector2(0,s.y*uvScale),
                new Vector2(0,0), new Vector2(s.x*uvScale,0), new Vector2(s.x*uvScale,s.y*uvScale), new Vector2(0,s.y*uvScale),
                new Vector2(0,0), new Vector2(s.z*uvScale,0), new Vector2(s.z*uvScale,s.y*uvScale), new Vector2(0,s.y*uvScale),
                new Vector2(0,0), new Vector2(s.z*uvScale,0), new Vector2(s.z*uvScale,s.y*uvScale), new Vector2(0,s.y*uvScale),
                new Vector2(0,0), new Vector2(s.x*uvScale,0), new Vector2(s.x*uvScale,s.z*uvScale), new Vector2(0,s.z*uvScale),
                new Vector2(0,0), new Vector2(s.x*uvScale,0), new Vector2(s.x*uvScale,s.z*uvScale), new Vector2(0,s.z*uvScale),
            };
            int[] tris = new int[36];
            for (int f = 0; f < 6; f++)
            {
                int v = f * 4, ti = f * 6;
                tris[ti + 0] = v + 0; tris[ti + 1] = v + 2; tris[ti + 2] = v + 1;
                tris[ti + 3] = v + 0; tris[ti + 4] = v + 3; tris[ti + 5] = v + 2;
            }
            Mesh mesh = new Mesh { name = "BoxUV" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void CreateWorldUvCylinder(Transform parent, string name, Vector3 localPos, float rBot, float rTop, float h, int segs, Material mat, float uvScale)
        {
            Mesh mesh = BuildFrustumMesh(rBot, rTop, h, segs, uvScale, capTop: true);
            SaveMeshAsset(mesh, "BG3_Arch_" + name);
            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.isStatic = true;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void CreateWorldUvCone(Transform parent, string name, Vector3 localPos, float rBot, float rTop, float h, int segs, Material mat, float uvScale)
        {
            Mesh mesh = BuildFrustumMesh(rBot, rTop, h, segs, uvScale, capTop: true);
            SaveMeshAsset(mesh, "BG3_Arch_" + name);
            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.isStatic = true;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static Mesh BuildFrustumMesh(float rBot, float rTop, float h, int segs, float uvScale, bool capTop)
        {
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();
            float hh = h * 0.5f;
            float circ = Mathf.PI * (rBot + rTop);

            for (int i = 0; i <= segs; i++)
            {
                float u = (float)i / segs;
                float a = u * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                verts.Add(new Vector3(ca * rBot, -hh, sa * rBot));
                uvs.Add(new Vector2(u * circ * uvScale, 0f));
                verts.Add(new Vector3(ca * rTop, hh, sa * rTop));
                uvs.Add(new Vector2(u * circ * uvScale, h * uvScale));
            }
            for (int i = 0; i < segs; i++)
            {
                int b0 = i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                tris.Add(b0); tris.Add(t0); tris.Add(b1);
                tris.Add(b1); tris.Add(t0); tris.Add(t1);
            }
            if (capTop)
            {
                int cIdx = verts.Count;
                verts.Add(new Vector3(0f, hh, 0f));
                uvs.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= segs; i++)
                {
                    float a = (float)i / segs * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * rTop, hh, Mathf.Sin(a) * rTop));
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
                for (int i = 0; i < segs; i++)
                {
                    tris.Add(cIdx); tris.Add(cIdx + 1 + i + 1); tris.Add(cIdx + 1 + i);
                }
            }
            Mesh m = new Mesh { name = "Frustum" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        private static void CaptureShowcaseScreenshots(Camera cam)
        {
            string outDir = Path.Combine(Directory.GetCurrentDirectory(), "Temp_BG3_Captures");
            Directory.CreateDirectory(outDir);

            (string name, Vector3 focus, float dist, float yaw, float pitch)[] shots =
            {
                ("01_overview_outpost.png", new Vector3(1.0f, 2.0f, 2.5f), 25f, -38f, 35f),
                ("02_stream_bridge_closeup.png", new Vector3(-3.2f, 0.8f, -3.5f), 13.5f, 25f, 27f),
                ("03_courtyard_watchtower_camp.png", new Vector3(6.2f, 3.0f, 5.5f), 14.5f, -54f, 24f),
            };

            RenderTexture rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            Texture2D tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            RenderTexture prevActive = RenderTexture.active;
            cam.targetTexture = rt;

            foreach (var s in shots)
            {
                Quaternion rot = Quaternion.Euler(s.pitch, s.yaw, 0f);
                cam.transform.position = s.focus - (rot * Vector3.forward) * s.dist;
                cam.transform.rotation = rot;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, s.name), tex.EncodeToPNG());
                Debug.Log("[BG3Slice] Captured preview: " + s.name);
            }

            cam.targetTexture = null;
            RenderTexture.active = prevActive;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static Material SaveMaterialAsset(Material mat, string fileName)
        {
            string path = $"{MatsDir}/{fileName}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mat, existing);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void SaveMeshAsset(Mesh mesh, string fileName)
        {
            string path = $"{MeshesDir}/{fileName}.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
            {
                AssetDatabase.DeleteAsset(path);
            }
            AssetDatabase.CreateAsset(mesh, path);
        }

        private static void EnsureFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(cur, parts[i]);
                }
                cur = next;
            }
        }
    }
}
