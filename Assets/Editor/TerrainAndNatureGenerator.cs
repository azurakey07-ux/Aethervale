using System.Collections.Generic;
using Aethervale.Core;
using Aethervale.Production;
using Aethervale.Visuals;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aethervale.EditorTools
{
    /// <summary>
    /// Generator Dunia 528m x 528m (16 Seamless Terrain Chunks + MeshColliders) bergaya EV Ganin / Quiet Towns:
    /// - 4x4 = 16 keping terrain mulus ber-MeshCollider untuk raycast penempatan bebas di bukit, lereng & atas plateau!
    /// - Tebing Plateau Bertingkat dilengkapi Tangga Batu Tebing (Steep Slopes Stairways - Gambar 6).
    /// - 2 Kolam Teratai + Pohon Tua Berakar Menjalar di atas Batu (Swamp Banyan & Lily Ponds - Gambar 2).
    /// - Rumpun Batu Berlumut + Pakis Meruncing & Bunga Liar Kuning (Grass with Wildflowers - Gambar 1).
    /// - Pilar Monolit Kapur & Aksen Pohon Biru-Toska (Wind-Blessed Meadows - Gambar 5).
    /// - >1.050 Pohon 3D Botanikal, Batu Pahat & Dusun Luar Kota.
    /// </summary>
    public static class TerrainAndNatureGenerator
    {
        private const string MeshesFolder = "Assets/Data/Meshes";
        private const string MaterialsFolder = "Assets/Data/Materials";

        private const int ChunksPerAxis = 6;      // 6x6 = 36 Seamless Terrain Chunks mencakup benua 1056m x 1056m!
        private const int VertsPerChunkAxis = 96; // 576 x 576 grid (16-bit index aman mobile URP, detail punggungan gunung tajam!)

        public static void BuildSculptedWorld(
            Transform envRoot,
            AethervalePrefabArchitect.PaletteMaterials palette,
            AethervalePrefabArchitect.SharedProceduralMeshes sharedMeshes)
        {
            EnsureFolder("Assets", "Data");
            EnsureFolder("Assets/Data", "Meshes");
            EnsureFolder("Assets/Data", "Materials");

            WorldTerrainSampler.EnsureRiverBuilt();

            Material terrainMat = CreateOrUpdateTerrainMaterial();
            Material waterMat = CreateOrUpdateWaterMaterial();

            // 1. Bangun 16 Chunk Terrain Mulus (528m x 528m) Lengkap dengan MeshCollider untuk Penempatan Bebas!
            BuildChunkedTerrainWithColliders(envRoot, terrainMat);

            // 2. Permukaan Sungai Berkelok Utuh + Teluk Laut + 2 Kolam Teratai + Air Terjun Ngarai
            Mesh waterMesh = BuildMeanderingWaterAndPondsMesh();
            Mesh savedWaterMesh = SaveMeshAsset("River_MeanderingSurface_528", waterMesh);

            GameObject waterGo = new GameObject("MeanderingRiverPondsAndSea", typeof(MeshFilter), typeof(MeshRenderer));
            waterGo.transform.SetParent(envRoot, false);
            waterGo.transform.position = Vector3.zero;
            waterGo.GetComponent<MeshFilter>().sharedMesh = savedWaterMesh;
            MeshRenderer waterRenderer = waterGo.GetComponent<MeshRenderer>();
            waterRenderer.sharedMaterial = waterMat;
            waterRenderer.shadowCastingMode = ShadowCastingMode.Off;

            BuildAlpineWaterfallGorge(envRoot, waterMat, palette);
            BuildLilyPadPondsAndBanyanTrees(envRoot, palette);

            // 3. Jembatan Batu Medieval, Tangga Batu Tebing Plateau (Gambar 6), Pelabuhan & Mercusuar
            BuildGrandMedievalViaductBridge(envRoot, palette);
            BuildCliffsidePlateauStairways(envRoot, palette);
            BuildHarborDocksAndLighthouse(envRoot, palette, sharedMeshes);
            BuildExpandedMedievalRoadNetwork(envRoot, palette);
            BuildSmoothTerracedSettlementDistrict(envRoot, waterMat, palette, sharedMeshes);
            BuildOutlyingHillsideVillages(envRoot, palette, sharedMeshes);

            // 4. Variasi Mesh Pohon 3D Botanikal, Pohon Akar Menjalar, & Batu Monolit Tebing
            Mesh[] spruceMeshes =
            {
                SaveMeshAsset("Tree3D_AlpinePine_A", CreateDetailedSprucePineMesh(101, 4.4f, 1.42f)),
                SaveMeshAsset("Tree3D_AlpinePine_B", CreateDetailedSprucePineMesh(202, 5.2f, 1.60f)),
                SaveMeshAsset("Tree3D_AlpinePine_C", CreateDetailedSprucePineMesh(303, 3.6f, 1.22f))
            };

            Mesh[] oakMeshes =
            {
                SaveMeshAsset("Tree3D_BranchingOak_A", CreateDetailedMedievalOakMesh(404, 4.0f, 1.95f)),
                SaveMeshAsset("Tree3D_BranchingOak_B", CreateDetailedMedievalOakMesh(505, 4.7f, 2.25f)),
                SaveMeshAsset("Tree3D_BranchingOak_C", CreateDetailedMedievalOakMesh(606, 3.5f, 1.65f))
            };

            Mesh[] stuntedOakMeshes =
            {
                SaveMeshAsset("Tree3D_StuntedOak_A", CreateStuntedOakMesh(651, 3.35f, 2.25f)),
                SaveMeshAsset("Tree3D_StuntedOak_B", CreateStuntedOakMesh(652, 3.85f, 2.55f)),
                SaveMeshAsset("Tree3D_StuntedOak_C", CreateStuntedOakMesh(653, 2.95f, 1.95f))
            };

            Mesh[] cypressMeshes =
            {
                SaveMeshAsset("Tree3D_Cypress_A", CreateDetailedCypressMesh(707, 4.4f, 0.74f)),
                SaveMeshAsset("Tree3D_Cypress_B", CreateDetailedCypressMesh(808, 3.6f, 0.64f))
            };

            Mesh[] boulderMeshes =
            {
                SaveMeshAsset("Rock3D_Boulder_A", CreateCraggyBoulderMesh(901, new Vector3(1.65f, 1.15f, 1.35f))),
                SaveMeshAsset("Rock3D_Boulder_B", CreateCraggyBoulderMesh(902, new Vector3(1.25f, 2.15f, 1.18f))),
                SaveMeshAsset("Rock3D_Boulder_C", CreateCraggyBoulderMesh(903, new Vector3(2.10f, 0.95f, 1.72f)))
            };

            // Batu Tebing Kolumnar Berlapis + Topi Rumput Tebing (Referensi EV Ganin Sheets 1, 7, 10, 11!)
            Mesh[] columnarCliffMeshes =
            {
                SaveMeshAsset("Rock3D_ColumnarCliff_A", CreateColumnarCliffClusterMesh(911, 2.2f, 2.8f, true)),
                SaveMeshAsset("Rock3D_ColumnarCliff_B", CreateColumnarCliffClusterMesh(922, 1.8f, 3.6f, true)),
                SaveMeshAsset("Rock3D_ColumnarCliff_C", CreateColumnarCliffClusterMesh(933, 2.6f, 1.9f, true)),
                SaveMeshAsset("Rock3D_ColumnarCliff_D", CreateColumnarCliffClusterMesh(944, 2.1f, 2.4f, false))
            };

            Mesh pancakeSlabMesh = SaveMeshAsset("Rock3D_SandstonePancakeSlabs", CreateSteppedPancakeSlabMesh(955));
            Mesh wildGrassFanMesh = SaveMeshAsset("Flora3D_WildGrassButtercupFan", CreateArchingGrassFanMesh(966, 1.15f, 0.88f, 7));
            Mesh steppeReedFanMesh = SaveMeshAsset("Flora3D_SteppeReedsFan", CreateArchingGrassFanMesh(977, 1.05f, 1.18f, 7));
            Mesh runicSteleMesh = SaveMeshAsset("Landmark3D_CarvedRunicStele", CreateCarvedRunicSteleMesh(988));

            // 4b. Gua Alami Tebing Berlapis ("Goblins Caves" Ref 4), Reruntuhan Gapura Batu Berlumut (Ref 3), & Landmark Ekosistem!
            BuildCrystalMiningCavern(envRoot, palette, boulderMeshes, columnarCliffMeshes, pancakeSlabMesh, stuntedOakMeshes, wildGrassFanMesh);
            BuildAncientOvergrownRuinArchways(envRoot, palette, sharedMeshes, columnarCliffMeshes, boulderMeshes, wildGrassFanMesh);
            BuildCarvedRunicMonoliths(envRoot, palette, runicSteleMesh, columnarCliffMeshes, stuntedOakMeshes, wildGrassFanMesh);
            BuildEmeraldCoveLagoon(envRoot, waterMat, palette, columnarCliffMeshes, boulderMeshes, oakMeshes, wildGrassFanMesh);
            BuildSkyPillarWaterfallIsland(envRoot, waterMat, palette, columnarCliffMeshes, spruceMeshes, stuntedOakMeshes, wildGrassFanMesh);

            // 5. Sebar Ekosistem 1056m: Pohon Botanikal + Stunted Oak Berakar Kekar, Tebing Kolumnar Berlumut, Kayu Apung, & 1.150 Rumpun Rumput Liar!
            ScatterMassive528mEcosystem(
                envRoot, palette,
                spruceMeshes, oakMeshes, stuntedOakMeshes, cypressMeshes,
                boulderMeshes, columnarCliffMeshes, pancakeSlabMesh,
                wildGrassFanMesh, steppeReedFanMesh);

            // 6. Tabur Detail Photogrammetry 3D Poly Haven (Boulders, Dead Trunks, Ferns & Grass) di Zona Hero BG3!
            ScatterBg3PhotogrammetryHeroDetails(envRoot);
        }

        #region 16 Seamless 528m Terrain Chunks with MeshColliders

        private static void BuildChunkedTerrainWithColliders(Transform envRoot, Material terrainMat)
        {
            Transform chunksHolder = new GameObject("SculptedTerrainChunks_528m").transform;
            chunksHolder.SetParent(envRoot, false);

            float spanX = (WorldTerrainSampler.WorldMaxX - WorldTerrainSampler.WorldMinX) / ChunksPerAxis;
            float spanZ = (WorldTerrainSampler.WorldMaxZ - WorldTerrainSampler.WorldMinZ) / ChunksPerAxis;

            for (int cz = 0; cz < ChunksPerAxis; cz++)
            {
                for (int cx = 0; cx < ChunksPerAxis; cx++)
                {
                    float minX = WorldTerrainSampler.WorldMinX + cx * spanX;
                    float maxX = minX + spanX;
                    float minZ = WorldTerrainSampler.WorldMinZ + cz * spanZ;
                    float maxZ = minZ + spanZ;

                    Mesh rawChunk = BuildSingleChunkMesh($"Chunk_{cx}_{cz}", minX, maxX, minZ, maxZ);
                    Mesh savedChunk = SaveMeshAsset($"Terrain1056_Chunk_{cx}_{cz}", rawChunk);

                    GameObject chunkGo = new GameObject($"TerrainChunk_{cx}_{cz}", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                    chunkGo.transform.SetParent(chunksHolder, false);
                    chunkGo.transform.position = Vector3.zero;
                    chunkGo.GetComponent<MeshFilter>().sharedMesh = savedChunk;

                    MeshRenderer mr = chunkGo.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = terrainMat;
                    mr.receiveShadows = true;

                    // MeshCollider memungkinkan raycast penempatan bangunan/sawah di bukit & plateau mana saja!
                    MeshCollider mc = chunkGo.GetComponent<MeshCollider>();
                    mc.sharedMesh = savedChunk;
                }
            }
        }

        private static Mesh BuildSingleChunkMesh(string name, float minX, float maxX, float minZ, float maxZ)
        {
            Mesh mesh = new Mesh { name = name };
            int stride = VertsPerChunkAxis + 1;
            int vertCount = stride * stride;

            Vector3[] verts = new Vector3[vertCount];
            Vector3[] norms = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] tris = new int[VertsPerChunkAxis * VertsPerChunkAxis * 6];

            int v = 0;
            for (int z = 0; z <= VertsPerChunkAxis; z++)
            {
                float wz = Mathf.Lerp(minZ, maxZ, z / (float)VertsPerChunkAxis);
                for (int x = 0; x <= VertsPerChunkAxis; x++)
                {
                    float wx = Mathf.Lerp(minX, maxX, x / (float)VertsPerChunkAxis);
                    verts[v] = new Vector3(wx, WorldTerrainSampler.SampleHeight(wx, wz), wz);
                    // Analytical normal dari WorldTerrainSampler menjamin 0% garis sambungan antar chunk!
                    norms[v] = WorldTerrainSampler.SampleNormal(wx, wz);
                    uvs[v] = new Vector2(wx * 0.125f, wz * 0.125f);
                    v++;
                }
            }

            int t = 0;
            for (int z = 0; z < VertsPerChunkAxis; z++)
            {
                for (int x = 0; x < VertsPerChunkAxis; x++)
                {
                    int i0 = z * stride + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;

                    tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                    tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
                }
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildMeanderingWaterAndPondsMesh()
        {
            Mesh mesh = new Mesh
            {
                name = "MeanderingWaterAndPonds_528",
                indexFormat = IndexFormat.UInt32
            };

            IReadOnlyList<Vector2> spline = WorldTerrainSampler.GetRiverSpline();
            IReadOnlyList<float> halfWidths = WorldTerrainSampler.GetRiverHalfWidths();

            List<Vector3> verts = new List<Vector3>(16000);
            List<Vector3> norms = new List<Vector3>(16000);
            List<Vector4> uvs = new List<Vector4>(16000);
            List<int> tris = new List<int>(48000);

            // 1. Kolam Terjun Hulu Air Terjun (Plunge Pool Source di -78, 150) menyatu langsung dengan awal sungai
            AddTerrainAwareWaterDisc(
                verts, norms, uvs, tris,
                WorldTerrainSampler.HeadwaterPlungePool,
                WorldTerrainSampler.HeadwaterPlungeRadius + 1.8f,
                WorldTerrainSampler.WaterLevelY + 0.005f,
                32,
                0.85f);

            // 2. Aliran Sungai Berkelok dengan Depth-Driven Foam & Transisi Muara Mulus ke Laut
            const int acrossSteps = 12;
            int count = spline.Count;
            float accumDist = 0f;

            for (int i = 0; i < count; i++)
            {
                Vector2 c = spline[i];
                if (i > 0) accumDist += Vector2.Distance(spline[i - 1], c);

                Vector2 dir = (i < count - 1) ? (spline[i + 1] - c).normalized : (c - spline[i - 1]).normalized;
                Vector2 rightPerp = new Vector2(dir.y, -dir.x);
                float hw = halfWidths[i] + 3.4f;

                for (int a = 0; a <= acrossSteps; a++)
                {
                    float u = a / (float)acrossSteps;
                    Vector2 wp = c + rightPerp * ((u * 2f - 1f) * hw);
                    wp.x = Mathf.Clamp(wp.x, WorldTerrainSampler.WorldMinX, WorldTerrainSampler.WorldMaxX);
                    wp.y = Mathf.Clamp(wp.y, WorldTerrainSampler.WorldMinZ, WorldTerrainSampler.WorldMaxZ);

                    // Saat memasuki teluk laut tenggara, permukaan pita sungai menyelam tipis (-3.5cm) di bawah grid laut
                    // dengan rumus kedalaman yang 100% identik sehingga menyatu mulus tanpa garis batas atau Z-fighting!
                    float estuaryBlend = Smooth01(80f, 118f, wp.x) * Smooth01(-8f, -38f, wp.y);
                    float waterY = WorldTerrainSampler.WaterLevelY - estuaryBlend * 0.035f;

                    float terrainH = WorldTerrainSampler.SampleHeight(wp.x, wp.y);
                    float depth01 = Mathf.Clamp01((WorldTerrainSampler.WaterLevelY - terrainH) / 2.15f);
                    float flowWeight = Mathf.Lerp(1.0f, 0.16f, estuaryBlend);

                    verts.Add(new Vector3(wp.x, waterY, wp.y));
                    norms.Add(Vector3.up);
                    uvs.Add(new Vector4(u, accumDist * 0.08f, depth01, flowWeight));
                }
            }

            int riverBaseVert = 33; // Setelah 1 center + 32 ring vertices dari HeadwaterPlungePool disc
            int rowStride = acrossSteps + 1;
            for (int i = 0; i < count - 1; i++)
            {
                for (int a = 0; a < acrossSteps; a++)
                {
                    int v0 = riverBaseVert + i * rowStride + a;
                    int v1 = v0 + 1;
                    int v2 = v0 + rowStride;
                    int v3 = v2 + 1;

                    tris.Add(v0); tris.Add(v2); tris.Add(v1);
                    tris.Add(v1); tris.Add(v2); tris.Add(v3);
                }
            }

            // 3. Grid Laut Tenggara & Gugusan Pulau Samudra 1056m (diperluas ke X>=42, Z<=64 & resolusi 192x192 agar tidak ada teluk/danau terpotong setengah!)
            AddSubdividedCoastalOceanMesh(
                verts, norms, uvs, tris,
                new Vector2(42f, WorldTerrainSampler.WorldMinZ),
                new Vector2(WorldTerrainSampler.WorldMaxX, 64f),
                WorldTerrainSampler.WaterLevelY,
                192);

            // 4. 2 Kolam Teratai Alami + 2 Danau Dataran Baru Dunia 1056m (radius diperlebar agar menyatu utuh dengan sabuk bukit!)
            AddTerrainAwareWaterDisc(verts, norms, uvs, tris, WorldTerrainSampler.LilyPondWest, WorldTerrainSampler.LilyPondWestRadius + 3.4f, WorldTerrainSampler.WaterLevelY + 0.02f, 36, 0.15f);
            AddTerrainAwareWaterDisc(verts, norms, uvs, tris, WorldTerrainSampler.LilyPondEast, WorldTerrainSampler.LilyPondEastRadius + 3.4f, WorldTerrainSampler.WaterLevelY + 0.02f, 36, 0.15f);
            AddTerrainAwareWaterDisc(verts, norms, uvs, tris, WorldTerrainSampler.EmeraldHighlandLake, WorldTerrainSampler.EmeraldHighlandLakeRadius + 4.0f, WorldTerrainSampler.WaterLevelY + 0.02f, 44, 0.22f);
            AddTerrainAwareWaterDisc(verts, norms, uvs, tris, WorldTerrainSampler.AutumnMaplePond, WorldTerrainSampler.AutumnMaplePondRadius + 3.6f, WorldTerrainSampler.WaterLevelY + 0.02f, 40, 0.18f);

            // 4b. Kolam Mata Air Atas di Bukit Belakang Air Terjun Teluk Zamrud (Y = 10.35m)
            AddTerrainAwareWaterDisc(
                verts, norms, uvs, tris,
                new Vector2(WorldTerrainSampler.EmeraldCoveGorgeCenter.x + 2.0f, WorldTerrainSampler.EmeraldCoveGorgeCenter.y + 21.5f),
                5.8f,
                10.35f,
                32,
                0.45f);

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddSubdividedCoastalOceanMesh(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector4> uvs,
            List<int> tris,
            Vector2 minXZ,
            Vector2 maxXZ,
            float waterY,
            int subdivisions)
        {
            int stride = subdivisions + 1;
            int baseVert = verts.Count;
            float[] rawDepths = new float[stride * stride];

            int idx = 0;
            for (int z = 0; z <= subdivisions; z++)
            {
                float wz = Mathf.Lerp(minXZ.y, maxXZ.y, z / (float)subdivisions);
                for (int x = 0; x <= subdivisions; x++)
                {
                    float wx = Mathf.Lerp(minXZ.x, maxXZ.x, x / (float)subdivisions);
                    float rawDepth = waterY - WorldTerrainSampler.SampleHeight(wx, wz);
                    rawDepths[idx++] = rawDepth;

                    float depth01 = Mathf.Clamp01(rawDepth / 2.15f);
                    verts.Add(new Vector3(wx, waterY, wz));
                    norms.Add(Vector3.up);
                    uvs.Add(new Vector4(wx * 0.04f, wz * 0.04f, depth01, 0.15f));
                }
            }

            for (int z = 0; z < subdivisions; z++)
            {
                for (int x = 0; x < subdivisions; x++)
                {
                    int i0 = z * stride + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;

                    // Buang kepingan yang sepenuhnya berada jauh di daratan kering agar hemat segitiga
                    float maxD = Mathf.Max(Mathf.Max(rawDepths[i0], rawDepths[i1]), Mathf.Max(rawDepths[i2], rawDepths[i3]));
                    if (maxD < -0.45f)
                    {
                        continue;
                    }

                    int v0 = baseVert + i0;
                    int v1 = baseVert + i1;
                    int v2 = baseVert + i2;
                    int v3 = baseVert + i3;

                    tris.Add(v0); tris.Add(v2); tris.Add(v1);
                    tris.Add(v1); tris.Add(v2); tris.Add(v3);
                }
            }
        }

        private static void AddTerrainAwareWaterDisc(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector4> uvs,
            List<int> tris,
            Vector2 center,
            float radius,
            float y,
            int segs,
            float flowWeight)
        {
            int centerIdx = verts.Count;
            float centerDepth = Mathf.Clamp01((y - WorldTerrainSampler.SampleHeight(center.x, center.y)) / 2.0f);
            verts.Add(new Vector3(center.x, y, center.y));
            norms.Add(Vector3.up);
            uvs.Add(new Vector4(0.5f, 0.5f, centerDepth, flowWeight));

            int ringStart = verts.Count;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float wx = center.x + Mathf.Cos(a) * radius;
                float wz = center.y + Mathf.Sin(a) * radius;
                float d01 = Mathf.Clamp01((y - WorldTerrainSampler.SampleHeight(wx, wz)) / 2.0f);
                verts.Add(new Vector3(wx, y, wz));
                norms.Add(Vector3.up);
                uvs.Add(new Vector4(0.05f, i * 0.25f, d01, flowWeight));
            }

            for (int i = 0; i < segs; i++)
            {
                int r0 = ringStart + i;
                int r1 = ringStart + ((i + 1) % segs);
                tris.Add(centerIdx); tris.Add(r1); tris.Add(r0);
            }
        }

        private static float Smooth01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        #endregion

        #region Reference-Sheet Landmarks: Lily-Pad Banyan Ponds (Img 2), Cliff Stairs (Img 6), Fern Rocks (Img 1)

        private static void BuildLilyPadPondsAndBanyanTrees(Transform envRoot, AethervalePrefabArchitect.PaletteMaterials p)
        {
            Transform ponds = new GameObject("AncientBanyanAndLilyPonds").transform;
            ponds.SetParent(envRoot, false);

            BuildSingleSwampSanctuary(ponds, WorldTerrainSampler.LilyPondWest, WorldTerrainSampler.LilyPondWestRadius, 111, p);
            BuildSingleSwampSanctuary(ponds, WorldTerrainSampler.LilyPondEast, WorldTerrainSampler.LilyPondEastRadius, 222, p);
            BuildSingleSwampSanctuary(ponds, WorldTerrainSampler.EmeraldHighlandLake, WorldTerrainSampler.EmeraldHighlandLakeRadius, 333, p);
            BuildSingleSwampSanctuary(ponds, WorldTerrainSampler.AutumnMaplePond, WorldTerrainSampler.AutumnMaplePondRadius, 444, p);
        }

        private static void BuildSingleSwampSanctuary(Transform parent, Vector2 pondCenter, float radius, int seed, AethervalePrefabArchitect.PaletteMaterials p)
        {
            Random.State prev = Random.state;
            Random.InitState(seed);

            GameObject grove = new GameObject($"LilyPondSanctuary_{seed}");
            grove.transform.SetParent(parent, false);

            // 1. Pohon Beringin/Oak Kuno Raksasa dengan 9 Akar Menjalar di atas Batu Kapur (Referensi Gambar 2!)
            Vector2 treeXZ = pondCenter + new Vector2(-radius - 1.8f, 1.5f);
            float treeY = WorldTerrainSampler.SampleHeight(treeXZ.x, treeXZ.y);
            GameObject ancientTree = new GameObject("AncientSprawlingBanyanOak");
            ancientTree.transform.SetParent(grove.transform, false);
            ancientTree.transform.position = new Vector3(treeXZ.x, treeY, treeXZ.y);

            // Lempeng batu pipih di bawah akar
            for (int s = 0; s < 5; s++)
            {
                float sa = s * 1.25f;
                Vector3 slabPos = new Vector3(Mathf.Cos(sa) * 1.8f, 0.08f, Mathf.Sin(sa) * 1.8f);
                AddNoColPart(ancientTree.transform, PrimitiveType.Cylinder, $"RootStoneSlab_{s}", slabPos, new Vector3(2.2f, 0.14f, 1.8f), p.cobbleStone);
            }

            // Batang raksasa berpilin + 9 Akar Menjalar Panjang + Sulur Gantung
            AddNoColPart(ancientTree.transform, PrimitiveType.Cylinder, "AncientTrunk", new Vector3(0f, 1.65f, 0f), new Vector3(1.15f, 1.65f, 1.15f), p.darkTimber);
            for (int r = 0; r < 9; r++)
            {
                float ra = (r / 9f) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                Vector3 rMid = new Vector3(Mathf.Cos(ra) * 1.65f, 0.42f, Mathf.Sin(ra) * 1.65f);
                GameObject rootLimb = AddNoColPart(ancientTree.transform, PrimitiveType.Capsule, $"SprawlingRoot_{r}", rMid, new Vector3(0.28f, 1.55f, 0.28f), p.darkTimber);
                rootLimb.transform.localRotation = Quaternion.Euler(68f, -ra * Mathf.Rad2Deg + 90f, 0f);
            }

            // Tajuk Beringin Raksasa Berhelai Daun Tajam (Alpha-Cutout Botanical Leaf Cards, BUKAN Bola Mulus!)
            Mesh banyanCanopyMesh = SaveMeshAsset($"AncientBanyanCanopy_{seed}", CreateAncientBanyanCanopyMesh(seed));
            GameObject canopyGo = new GameObject("AncientCrispLeafCanopy", typeof(MeshFilter), typeof(MeshRenderer));
            canopyGo.transform.SetParent(ancientTree.transform, false);
            canopyGo.transform.localPosition = new Vector3(0f, 3.85f, 0f);
            canopyGo.GetComponent<MeshFilter>().sharedMesh = banyanCanopyMesh;
            canopyGo.GetComponent<MeshRenderer>().sharedMaterial = (seed == 444 && p.foliageAutumnGold != null) ? p.foliageAutumnGold : p.foliageBright;

            for (int c = 0; c < 8; c++)
            {
                float ca = (c / 8f) * Mathf.PI * 2f;
                Vector3 bPos = new Vector3(Mathf.Cos(ca) * 2.3f, 3.35f, Mathf.Sin(ca) * 2.3f);
                AddNoColPart(ancientTree.transform, PrimitiveType.Cylinder, $"HangingVine_{c}", bPos + new Vector3(0.2f, -0.95f, 0f), new Vector3(0.045f, 0.85f, 0.045f), p.darkTimber);
            }

            // 2. Hamparan Daun Teratai Mengapung & Bunga Lotus (Lily Pads - Gambar 2!)
            float waterY = WorldTerrainSampler.WaterLevelY + 0.05f;
            for (int lp = 0; lp < 28; lp++)
            {
                Vector2 offset = Random.insideUnitCircle * (radius * 0.84f);
                // Biarkan tengah kolam sedikit terbuka seperti ilustrasi Gambar 2!
                if (offset.magnitude < radius * 0.28f)
                {
                    offset = offset.normalized * Random.Range(radius * 0.35f, radius * 0.85f);
                }

                float padScale = Random.Range(0.42f, 0.88f);
                Vector3 padPos = new Vector3(pondCenter.x + offset.x, waterY, pondCenter.y + offset.y);
                AddNoColPart(grove.transform, PrimitiveType.Cylinder, $"LilyPad_{lp}", padPos, new Vector3(padScale, 0.02f, padScale), (lp % 3 == 0) ? p.foliageBright : p.cropSprout, false);

                if (lp % 6 == 0)
                {
                    AddNoColPart(grove.transform, PrimitiveType.Sphere, $"LotusFlower_{lp}", padPos + Vector3.up * 0.08f, new Vector3(0.22f, 0.16f, 0.22f), p.flowerCoral, false);
                }
            }

            Random.state = prev;
        }

        private static void BuildCliffsidePlateauStairways(Transform envRoot, AethervalePrefabArchitect.PaletteMaterials p)
        {
            // Tangga Batu Pahat Menghubungkan Lembah ke Plateau Atas (Steep Slopes - Gambar 6!)
            Transform stairsRoot = new GameObject("CliffsideStoneStairways").transform;
            stairsRoot.SetParent(envRoot, false);

            // Tangga menuju Puncak Bukit Kincir Angin (dari (46, 54) naik ke (59, 68))
            BuildTerrainFollowingStaircase(stairsRoot, new Vector2(46f, 54f), new Vector2(60f, 68f), 26, 2.2f, p);
            // Tangga menuju Tanjung Mercusuar (dari (54, -18) ke (65, -26))
            BuildTerrainFollowingStaircase(stairsRoot, new Vector2(54f, -18f), new Vector2(65f, -26f), 16, 1.9f, p);
        }

        private static void BuildTerrainFollowingStaircase(
            Transform parent,
            Vector2 startXZ,
            Vector2 endXZ,
            int stepCount,
            float stepWidth,
            AethervalePrefabArchitect.PaletteMaterials p)
        {
            GameObject stairGo = new GameObject("CarvedStoneStaircase");
            stairGo.transform.SetParent(parent, false);

            Vector2 dir2D = (endXZ - startXZ).normalized;
            Quaternion rot = Quaternion.LookRotation(new Vector3(dir2D.x, 0f, dir2D.y), Vector3.up);
            float stepLen = Vector2.Distance(startXZ, endXZ) / stepCount;

            for (int i = 0; i <= stepCount; i++)
            {
                float t = i / (float)stepCount;
                Vector2 pt = Vector2.Lerp(startXZ, endXZ, t);
                float groundY = WorldTerrainSampler.SampleHeight(pt.x, pt.y);

                GameObject step = AddNoColPart(stairGo.transform, PrimitiveType.Cube, $"StoneStep_{i}", new Vector3(pt.x, groundY - 0.15f, pt.y), new Vector3(stepWidth, 0.65f, stepLen * 1.18f), p.cobbleStone);
                step.transform.rotation = rot;

                if (i % 4 == 0)
                {
                    Vector2 right = new Vector2(dir2D.y, -dir2D.x) * (stepWidth * 0.56f);
                    AddNoColPart(stairGo.transform, PrimitiveType.Cube, $"CurbL_{i}", new Vector3(pt.x - right.x, groundY + 0.26f, pt.y - right.y), new Vector3(0.28f, 0.45f, 0.42f), p.citadelMarble).transform.rotation = rot;
                    AddNoColPart(stairGo.transform, PrimitiveType.Cube, $"CurbR_{i}", new Vector3(pt.x + right.x, groundY + 0.26f, pt.y + right.y), new Vector3(0.28f, 0.45f, 0.42f), p.citadelMarble).transform.rotation = rot;
                }
            }
        }

        #endregion

        #region 528m Ecosystem Scatter (1,080+ Trees, Cyan Wind-Blessed Trees, Monolith Rocks & Fern-Flower Rocks)

        private static void ScatterMassive528mEcosystem(
            Transform envRoot,
            AethervalePrefabArchitect.PaletteMaterials p,
            Mesh[] spruces,
            Mesh[] oaks,
            Mesh[] stuntedOaks,
            Mesh[] cypresses,
            Mesh[] boulders,
            Mesh[] columnarCliffs,
            Mesh pancakeSlabMesh,
            Mesh wildGrassFanMesh,
            Mesh steppeReedFanMesh)
        {
            Random.State prev = Random.state;
            Random.InitState(20261127);

            Transform forestRoot = new GameObject("MassiveOrganicForestAndBoulders_1056m").transform;
            forestRoot.SetParent(envRoot, false);

            Material[] leafPaletteOak = { p.foliageMid, p.foliageBright, p.foliageDeep };
            Material[] leafPalettePine =
            {
                p.pineNeedleDeep != null ? p.pineNeedleDeep : p.foliageDeep,
                p.pineNeedleFrost != null ? p.pineNeedleFrost : p.foliageMid
            };

            Mesh wildTuftMesh = SaveMeshAsset("WildflowerFernTuft_3D", CreateCrossedFoliageShrubMesh(777, 0.95f, 0.72f));
            Material wildGrassMat = p.wildGrassCutout != null ? p.wildGrassCutout : p.foliageBright;
            Material steppeReedMat = p.steppeReedsCutout != null ? p.steppeReedsCutout : p.foliageAutumnGold;

            List<Vector2> placedTrees = new List<Vector2>(2800);

            // 1. Sebar ~2.650 Pohon 3D Berhelai Daun Tajam (Termasuk Stunted Oak Berakar Kekar & Cyan Aether Oak - Sheet 8!)
            for (int attempt = 0; attempt < 19500 && placedTrees.Count < 2650; attempt++)
            {
                float wx = Random.Range(WorldTerrainSampler.WorldMinX + 16f, WorldTerrainSampler.WorldMaxX - 16f);
                float wz = Random.Range(WorldTerrainSampler.WorldMinZ + 16f, WorldTerrainSampler.WorldMaxZ - 18f);

                if (wx > 2.0f && wx < 46.0f && wz > 0.0f && wz < 42.0f) continue;
                if (Mathf.Abs(wx - 24f) < 4.5f && wz > -36f && wz < 4f) continue;

                Vector2 pt2D = new Vector2(wx, wz);
                if (Vector2.Distance(pt2D, WorldTerrainSampler.LilyPondWest) < WorldTerrainSampler.LilyPondWestRadius + 2.8f ||
                    Vector2.Distance(pt2D, WorldTerrainSampler.LilyPondEast) < WorldTerrainSampler.LilyPondEastRadius + 2.8f ||
                    Vector2.Distance(pt2D, WorldTerrainSampler.EmeraldHighlandLake) < WorldTerrainSampler.EmeraldHighlandLakeRadius + 3.2f ||
                    Vector2.Distance(pt2D, WorldTerrainSampler.AutumnMaplePond) < WorldTerrainSampler.AutumnMaplePondRadius + 3.0f ||
                    Vector2.Distance(pt2D, WorldTerrainSampler.CrystalCaveCourtyard) < 15.0f ||
                    Vector2.Distance(pt2D, WorldTerrainSampler.CrystalCaveMountainDome) < 16.0f ||
                    Vector2.Distance(pt2D, WorldTerrainSampler.EasternGoldenMesa) < 13.0f ||
                    Vector2.Distance(pt2D, WorldTerrainSampler.HighlandSanctuaryPlateau) < 13.0f ||
                    Vector2.Distance(pt2D, WorldTerrainSampler.SkyPillarWaterfallIsland) < 28.0f ||
                    Vector2.Distance(pt2D, WorldTerrainSampler.EmeraldCoveGorgeCenter) < 18.0f ||
                    Vector2.Distance(pt2D, new Vector2(64f, 72f)) < 8.0f ||
                    Vector2.Distance(pt2D, new Vector2(68f, -28f)) < 7.0f)
                {
                    continue;
                }

                WorldTerrainSampler.GetClosestRiverInfo(pt2D, out float rDist, out float rHalf);
                if (rDist < rHalf + 2.8f) continue;

                float wy = WorldTerrainSampler.SampleHeight(wx, wz);
                if (wy < 0.18f || wy > 31.5f) continue;

                Vector3 normal = WorldTerrainSampler.SampleNormal(wx, wz);
                if (normal.y < 0.74f) continue;

                float groveNoise = Mathf.PerlinNoise(wx * 0.024f + 19.3f, wz * 0.024f + 41.7f);
                if (groveNoise < 0.34f && Random.value > 0.18f) continue;

                bool tooClose = false;
                for (int i = placedTrees.Count - 1; i >= Mathf.Max(0, placedTrees.Count - 180); i--)
                {
                    if (Vector2.SqrMagnitude(placedTrees[i] - pt2D) < 10.5f)
                    {
                        tooClose = true;
                        break;
                    }
                }

                if (tooClose) continue;
                placedTrees.Add(pt2D);

                Mesh chosenMesh;
                Material chosenBark = p.darkTimber;
                Material chosenLeaf;

                float autumnBiome = Mathf.PerlinNoise(wx * 0.009f + 71.2f, wz * 0.009f + 13.8f);
                bool nearMapleZone = Vector2.Distance(pt2D, WorldTerrainSampler.AutumnMaplePond) < 85f ||
                                     Vector2.Distance(pt2D, WorldTerrainSampler.EasternGoldenMesa) < 95f ||
                                     autumnBiome > 0.66f;
                bool nearSakuraZone = Vector2.Distance(pt2D, WorldTerrainSampler.LilyPondEast) < 42f ||
                                      Vector2.Distance(pt2D, WorldTerrainSampler.EmeraldHighlandLake) < 58f;
                bool isWindBlessedCyan = (placedTrees.Count % 22 == 0) && p.windBlessedCyanFoliage != null;
                bool preferStuntedOak = (normal.y < 0.90f || wy < 2.4f || Random.value < 0.34f) && stuntedOaks != null && stuntedOaks.Length > 0;

                if (wy > 10.5f || (wz > 135f && Random.value < 0.68f) || (wx < -180f && wy > 6.5f))
                {
                    chosenMesh = spruces[Random.Range(0, spruces.Length)];
                    chosenLeaf = leafPalettePine[Random.Range(0, leafPalettePine.Length)];
                }
                else if (isWindBlessedCyan)
                {
                    // Pohon Stunted Oak Cyan Bercahaya (Persis pojok kiri atas Sheet 8 "Stunted Oak"!)
                    chosenMesh = preferStuntedOak ? stuntedOaks[Random.Range(0, stuntedOaks.Length)] : oaks[Random.Range(0, oaks.Length)];
                    chosenBark = p.birchBark != null ? p.birchBark : p.darkTimber;
                    chosenLeaf = p.windBlessedCyanFoliage;
                }
                else if (nearSakuraZone && p.foliageSakuraPink != null && Random.value < 0.38f)
                {
                    chosenMesh = oaks[Random.Range(0, oaks.Length)];
                    chosenLeaf = p.foliageSakuraPink;
                }
                else if (nearMapleZone && p.foliageAutumnGold != null && Random.value < 0.56f)
                {
                    chosenMesh = preferStuntedOak ? stuntedOaks[Random.Range(0, stuntedOaks.Length)] : oaks[Random.Range(0, oaks.Length)];
                    chosenBark = p.birchBark != null ? p.birchBark : p.darkTimber;
                    chosenLeaf = p.foliageAutumnGold;
                }
                else if (Random.value < 0.14f)
                {
                    chosenMesh = cypresses[Random.Range(0, cypresses.Length)];
                    chosenLeaf = p.foliageDeep;
                }
                else if (preferStuntedOak)
                {
                    chosenMesh = stuntedOaks[Random.Range(0, stuntedOaks.Length)];
                    chosenLeaf = leafPaletteOak[Random.Range(0, leafPaletteOak.Length)];
                }
                else
                {
                    chosenMesh = oaks[Random.Range(0, oaks.Length)];
                    chosenLeaf = leafPaletteOak[Random.Range(0, leafPaletteOak.Length)];
                }

                GameObject treeGo = new GameObject($"Tree3D_{placedTrees.Count}", typeof(MeshFilter), typeof(MeshRenderer));
                treeGo.transform.SetParent(forestRoot, false);
                treeGo.transform.position = new Vector3(wx, wy - 0.10f, wz);
                treeGo.transform.rotation = Quaternion.Euler(Random.Range(-3.2f, 3.2f), Random.Range(0f, 360f), Random.Range(-3.2f, 3.2f));
                float sc = Random.Range(0.84f, 1.56f);
                treeGo.transform.localScale = new Vector3(sc, sc * Random.Range(0.92f, 1.15f), sc);

                treeGo.GetComponent<MeshFilter>().sharedMesh = chosenMesh;
                treeGo.GetComponent<MeshRenderer>().sharedMaterials = new[] { chosenBark, chosenLeaf };
            }

            // 2. Sebar 880 Formasi Batu Kolumnar Berlapis, Cliff Edge Transition Berlumut, Lempeng Pancake, & Karang Lumut Oranye (Sheets 1, 7, 9b, 10, 11, 13, 14!)
            int rockCount = 0;
            for (int r = 0; r < 4600 && rockCount < 880; r++)
            {
                float wx = Random.Range(WorldTerrainSampler.WorldMinX + 16f, WorldTerrainSampler.WorldMaxX - 18f);
                float wz = Random.Range(WorldTerrainSampler.WorldMinZ + 16f, WorldTerrainSampler.WorldMaxZ - 18f);
                if (wx > 2.0f && wx < 46.0f && wz > 0.0f && wz < 42.0f) continue;
                if (Mathf.Abs(wx - 24f) < 4.2f && wz > -28f && wz < 4f) continue;

                Vector2 pt = new Vector2(wx, wz);
                if (Vector2.Distance(pt, WorldTerrainSampler.CrystalCaveCourtyard) < 12.5f ||
                    Vector2.Distance(pt, WorldTerrainSampler.SkyPillarWaterfallIsland) < 26.0f) continue;

                float wy = WorldTerrainSampler.SampleHeight(wx, wz);
                if (wy < -0.35f || wy > 33f) continue;

                Vector3 n = WorldTerrainSampler.SampleNormal(wx, wz);
                WorldTerrainSampler.GetClosestRiverInfo(pt, out float rDist, out float rHalf);
                bool shoreBoulder = Mathf.Abs(rDist - (rHalf + 1.4f)) < 2.6f || (wy > -0.25f && wy < 1.35f && wx > 68f && wz < 0f);
                bool cliffEdge = n.y < 0.88f && wy > 1.2f;
                bool nearMesa = Vector2.Distance(pt, WorldTerrainSampler.EasternGoldenMesa) < 92f;

                if (!shoreBoulder && !cliffEdge && Random.value > 0.11f) continue;

                rockCount++;
                GameObject rockCluster = new GameObject($"ColumnarRockOutcrop_{rockCount}", typeof(MeshFilter), typeof(MeshRenderer));
                rockCluster.transform.SetParent(forestRoot, false);

                Material stoneMat = (rockCount % 2 == 0) ? p.cobbleStone : p.slateStone;
                if (nearMesa && p.terracottaMesaRock != null && rockCount % 3 != 0)
                    stoneMat = p.terracottaMesaRock;
                else if (shoreBoulder && wy < 1.8f && p.orangeLichenRock != null && rockCount % 3 == 0)
                    stoneMat = p.orangeLichenRock;
                else if (wy < 2.2f && rockCount % 4 == 0)
                    stoneMat = p.warmStone;

                bool usePancakeSlabs = !cliffEdge && wy < 5.5f && pancakeSlabMesh != null && (rockCount % 7 == 0);
                bool useColumnar = !usePancakeSlabs && columnarCliffs != null && columnarCliffs.Length > 0 && (cliffEdge || rockCount % 3 != 0);

                if (usePancakeSlabs)
                {
                    rockCluster.transform.position = new Vector3(wx, wy - 0.06f, wz);
                    rockCluster.transform.rotation = Quaternion.Euler(Random.Range(-4f, 4f), Random.Range(0f, 360f), Random.Range(-4f, 4f));
                    float pScale = Random.Range(1.05f, 2.15f);
                    rockCluster.transform.localScale = new Vector3(pScale, pScale * Random.Range(0.85f, 1.20f), pScale);
                    rockCluster.GetComponent<MeshFilter>().sharedMesh = pancakeSlabMesh;
                    rockCluster.GetComponent<MeshRenderer>().sharedMaterial = p.warmStone;
                }
                else if (useColumnar)
                {
                    Mesh colMesh = columnarCliffs[rockCount % columnarCliffs.Length];
                    rockCluster.transform.position = new Vector3(wx, wy - 0.22f, wz);
                    rockCluster.transform.rotation = Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(0f, 360f), Random.Range(-6f, 6f));
                    float cScale = cliffEdge ? Random.Range(1.15f, 2.65f) : Random.Range(0.82f, 1.85f);
                    rockCluster.transform.localScale = new Vector3(cScale, cScale * (cliffEdge ? Random.Range(1.05f, 1.45f) : 0.95f), cScale);
                    rockCluster.GetComponent<MeshFilter>().sharedMesh = colMesh;

                    Material topCapMat = nearMesa ? p.dirtPath : (wy > 16f ? stoneMat : p.grassHillLight);
                    if (colMesh.subMeshCount >= 2)
                        rockCluster.GetComponent<MeshRenderer>().sharedMaterials = new[] { stoneMat, topCapMat };
                    else
                        rockCluster.GetComponent<MeshRenderer>().sharedMaterial = stoneMat;

                    // Hamparan Pasir Halus di Kaki Tumpukan Batu (Sheets 1 & 10: "Grainy Sand" & "Golden Sand" Base Apron!)
                    if (!cliffEdge && n.y > 0.91f && wy > 0.05f && wy < 9.5f)
                    {
                        AddNoColPart(rockCluster.transform, PrimitiveType.Cylinder, "GrainySandApron",
                            new Vector3(0f, 0.12f, 0f), new Vector3(2.35f, 0.04f, 2.15f), p.dirtPath, false);
                    }
                }
                else
                {
                    rockCluster.transform.position = new Vector3(wx, wy - 0.18f, wz);
                    rockCluster.transform.rotation = Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(0f, 360f), Random.Range(-12f, 12f));
                    float rScale = Random.Range(0.80f, 1.95f);
                    rockCluster.transform.localScale = new Vector3(rScale, rScale * 0.90f, rScale);
                    rockCluster.GetComponent<MeshFilter>().sharedMesh = boulders[Random.Range(0, boulders.Length)];
                    rockCluster.GetComponent<MeshRenderer>().sharedMaterial = stoneMat;
                }

                // Rumpun Rumput Liar & Buttercup di Celah Batu (Sheets 3, 4, 5!)
                if (rockCount % 2 == 0 && wy > 0.05f && wy < 21f && wildGrassFanMesh != null)
                {
                    Material tuftMat = (nearMesa || wy < 1.6f) ? steppeReedMat : wildGrassMat;
                    Mesh tuftM = (nearMesa || wy < 1.6f) ? steppeReedFanMesh : wildGrassFanMesh;
                    AddCustomMeshPart(rockCluster.transform, "RockCreviceGrass", tuftM,
                        new Vector3(0.45f, 0.22f, 0.35f), Quaternion.Euler(0f, rockCount * 43f, 0f), Vector3.one * 0.72f, tuftMat);
                }
            }

            // 3. Sebar 1.150 Rumpun Rumput Pedang Liar, Bunga Buttercup, & Ilalang Cattail Stepa Berbingkai Kerikil (Sheets 3, 4, 5!)
            Transform floraRoot = new GameObject("WildGrassButtercupAndSteppeMeadows").transform;
            floraRoot.SetParent(forestRoot, false);

            int grassCount = 0;
            for (int g = 0; g < 5200 && grassCount < 1150; g++)
            {
                float wx = Random.Range(WorldTerrainSampler.WorldMinX + 14f, WorldTerrainSampler.WorldMaxX - 14f);
                float wz = Random.Range(WorldTerrainSampler.WorldMinZ + 14f, WorldTerrainSampler.WorldMaxZ - 14f);
                if (wx > 3.0f && wx < 45.0f && wz > 1.0f && wz < 41.0f) continue;

                float wy = WorldTerrainSampler.SampleHeight(wx, wz);
                if (wy < 0.08f || wy > 20.5f) continue;

                Vector3 n = WorldTerrainSampler.SampleNormal(wx, wz);
                if (n.y < 0.80f) continue;

                Vector2 pt = new Vector2(wx, wz);
                WorldTerrainSampler.GetClosestRiverInfo(pt, out float rDist, out float rHalf);
                if (rDist < rHalf + 1.1f) continue;

                float meadowPatch = Mathf.PerlinNoise(wx * 0.038f + 11.4f, wz * 0.038f + 83.2f);
                bool nearWater = rDist < rHalf + 6.5f || wy < 1.85f;
                if (!nearWater && meadowPatch < 0.42f) continue;

                grassCount++;
                bool useSteppeReeds = nearWater ||
                                      Vector2.Distance(pt, WorldTerrainSampler.EasternGoldenMesa) < 105f ||
                                      Vector2.Distance(pt, WorldTerrainSampler.AutumnMaplePond) < 75f ||
                                      (meadowPatch > 0.68f && grassCount % 3 == 0);

                Mesh chosenFan = useSteppeReeds ? steppeReedFanMesh : wildGrassFanMesh;
                Material chosenMat = useSteppeReeds ? steppeReedMat : wildGrassMat;

                GameObject tuft = new GameObject($"WildGrassMound_{grassCount}", typeof(MeshFilter), typeof(MeshRenderer));
                tuft.transform.SetParent(floraRoot, false);
                tuft.transform.position = new Vector3(wx, wy - 0.04f, wz);
                tuft.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                float gScale = Random.Range(0.78f, 1.48f);
                tuft.transform.localScale = new Vector3(gScale, gScale * Random.Range(0.85f, 1.22f), gScale);
                tuft.GetComponent<MeshFilter>().sharedMesh = chosenFan != null ? chosenFan : wildTuftMesh;
                tuft.GetComponent<MeshRenderer>().sharedMaterial = chosenMat;

                // Kerikil pembatas gundukan rumput & lempeng pasir tipis seperti di EV Ganin Sheets 3, 4, & 5!
                if (grassCount % 4 == 0)
                {
                    AddNoColPart(tuft.transform, PrimitiveType.Sphere, "RimPebbleA", new Vector3(0.48f, 0.06f, 0.22f), new Vector3(0.28f, 0.16f, 0.22f), p.cobbleStone, false);
                    AddNoColPart(tuft.transform, PrimitiveType.Sphere, "RimPebbleB", new Vector3(-0.38f, 0.05f, -0.32f), new Vector3(0.22f, 0.13f, 0.19f), p.warmStone, false);
                }
            }

            // 4. Sebar 220 Kayu Apung Terbelah (Driftwood), Batang Berongga, & Tunggul Pohon Runcing (Sheet 9b!)
            int logCount = 0;
            Material driftMat = p.bleachedDriftwood != null ? p.bleachedDriftwood : p.darkTimber;
            for (int l = 0; l < 1500 && logCount < 220; l++)
            {
                float wx = Random.Range(WorldTerrainSampler.WorldMinX + 20f, WorldTerrainSampler.WorldMaxX - 20f);
                float wz = Random.Range(WorldTerrainSampler.WorldMinZ + 20f, WorldTerrainSampler.WorldMaxZ - 20f);
                if (wx > -4f && wx < 52f && wz > -8f && wz < 46f) continue;

                float wy = WorldTerrainSampler.SampleHeight(wx, wz);
                if (wy < 0.05f || wy > 18f) continue;
                if (WorldTerrainSampler.SampleNormal(wx, wz).y < 0.86f) continue;

                logCount++;
                bool isCoastalOrSand = wy < 2.2f || Vector2.Distance(new Vector2(wx, wz), WorldTerrainSampler.EasternGoldenMesa) < 95f;
                Material woodM = isCoastalOrSand ? driftMat : p.darkTimber;

                if (logCount % 3 == 0)
                {
                    // Tunggul Pohon Tua Berakar & Patahan Runcing (Jagged Tree Stump - Sheet 9b kanan atas!)
                    GameObject stumpGo = new GameObject($"JaggedTreeStump_{logCount}");
                    stumpGo.transform.SetParent(forestRoot, false);
                    stumpGo.transform.position = new Vector3(wx, wy - 0.04f, wz);
                    stumpGo.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

                    AddNoColPart(stumpGo.transform, PrimitiveType.Cylinder, "StumpBody", new Vector3(0f, 0.34f, 0f), new Vector3(0.68f, 0.38f, 0.64f), woodM);
                    for (int sr = 0; sr < 4; sr++)
                    {
                        float ra = sr * Mathf.PI * 0.5f + 0.3f;
                        GameObject rootClaw = AddNoColPart(stumpGo.transform, PrimitiveType.Cube, $"RootClaw_{sr}",
                            new Vector3(Mathf.Cos(ra) * 0.38f, 0.12f, Mathf.Sin(ra) * 0.38f),
                            new Vector3(0.18f, 0.20f, 0.52f), woodM);
                        rootClaw.transform.localRotation = Quaternion.Euler(22f, -ra * Mathf.Rad2Deg + 90f, 0f);
                    }
                    AddNoColPart(stumpGo.transform, PrimitiveType.Cube, "SplinterSpikeA", new Vector3(0.14f, 0.78f, 0.06f), new Vector3(0.12f, 0.36f, 0.10f), woodM);
                    AddNoColPart(stumpGo.transform, PrimitiveType.Cube, "SplinterSpikeB", new Vector3(-0.16f, 0.70f, -0.08f), new Vector3(0.10f, 0.26f, 0.12f), woodM);
                    if (wildGrassFanMesh != null)
                        AddCustomMeshPart(stumpGo.transform, "StumpGrass", wildGrassFanMesh, new Vector3(0.35f, 0.02f, 0.25f), Quaternion.identity, Vector3.one * 0.65f, wildGrassMat);
                }
                else
                {
                    // Batang Kayu Apung Terbelah & Berongga (Splintered Hollow Driftwood - Sheet 9b kiri!)
                    GameObject logGo = new GameObject($"SplinteredDriftwoodLog_{logCount}");
                    logGo.transform.SetParent(forestRoot, false);
                    logGo.transform.position = new Vector3(wx, wy + 0.16f, wz);
                    logGo.transform.rotation = Quaternion.Euler(Random.Range(-4f, 4f), Random.Range(0f, 360f), Random.Range(-3f, 3f));

                    GameObject trunk = AddNoColPart(logGo.transform, PrimitiveType.Cylinder, "HollowDriftwood", Vector3.zero, new Vector3(0.44f, 1.55f, 0.40f), woodM);
                    trunk.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    GameObject snag = AddNoColPart(logGo.transform, PrimitiveType.Cylinder, "DeadSnagBranch", new Vector3(0.18f, 0.32f, 0.35f), new Vector3(0.14f, 0.55f, 0.14f), woodM);
                    snag.transform.localRotation = Quaternion.Euler(-38f, 24f, -28f);
                    AddNoColPart(logGo.transform, PrimitiveType.Cube, "EndSplinter", new Vector3(0.08f, 0.06f, 1.62f), new Vector3(0.10f, 0.12f, 0.48f), woodM);

                    if (!isCoastalOrSand)
                    {
                        AddCustomMeshPart(logGo.transform, "LogFerns", wildTuftMesh, new Vector3(0f, 0.18f, -0.15f), Quaternion.identity, Vector3.one * 0.72f, p.foliageMid);
                        AddNoColPart(logGo.transform, PrimitiveType.Sphere, "MushroomCapA", new Vector3(0.24f, 0.22f, -0.45f), new Vector3(0.24f, 0.12f, 0.24f), p.flowerCoral, false);
                    }
                    else
                    {
                        AddNoColPart(logGo.transform, PrimitiveType.Cylinder, "SandBed", new Vector3(0f, -0.14f, 0f), new Vector3(1.35f, 0.03f, 3.2f), p.dirtPath, false);
                    }
                }
            }

            Random.state = prev;
        }

        #endregion

        #region Waterfall, Viaduct Bridge, Harbor, Roads & Outlying Villages

        private static void BuildAlpineWaterfallGorge(Transform envRoot, Material waterMat, AethervalePrefabArchitect.PaletteMaterials p)
        {
            Transform wf = new GameObject("AlpineWaterfallGorge").transform;
            wf.SetParent(envRoot, false);

            // 1. Mesh Tirai Air Terjun Melengkung 2 Tingkat + Mata Air Atas & Kolam Ledge Tengah
            Mesh waterfallMesh = BuildCascadingWaterfallMesh();
            Mesh savedWaterfallMesh = SaveMeshAsset("Waterfall_CascadingCurtain_528", waterfallMesh);

            GameObject curtainGo = new GameObject("CascadingWaterfallStream", typeof(MeshFilter), typeof(MeshRenderer));
            curtainGo.transform.SetParent(wf, false);
            curtainGo.GetComponent<MeshFilter>().sharedMesh = savedWaterfallMesh;
            MeshRenderer mr = curtainGo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = waterMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            // 2. Dinding Batu Tebing Pengapit Air Terjun (Kiri, Kanan, dan Bibir Tebing Atas/Tengah)
            Vector2 upper = WorldTerrainSampler.WaterfallUpperSpring;
            Vector2 mid = WorldTerrainSampler.WaterfallMiddleLedge;
            Vector2 plunge = WorldTerrainSampler.HeadwaterPlungePool;
            Vector2 flowDir = (plunge - upper).normalized;
            Vector2 right = new Vector2(flowDir.y, -flowDir.x);

            for (int side = -1; side <= 1; side += 2)
            {
                for (int step = 0; step < 5; step++)
                {
                    float t = step / 4f;
                    Vector2 baseXZ = Vector2.Lerp(upper, plunge, t) + right * (side * Mathf.Lerp(4.4f, 6.4f, t));
                    float baseY = Mathf.Lerp(15.2f, 0.8f, t);
                    GameObject cliffRock = AddNoColPart(
                        wf,
                        PrimitiveType.Cube,
                        $"GorgeCliffWall_{side}_{step}",
                        new Vector3(baseXZ.x, baseY, baseXZ.y),
                        new Vector3(3.8f, Mathf.Lerp(7.5f, 4.6f, t), 3.6f),
                        p.cobbleStone);
                    cliffRock.transform.rotation = Quaternion.Euler(8f * side, step * 27f, 6f);
                }
            }

            // Batu Bibir Jeram Atas & Tengah
            for (int b = -2; b <= 2; b++)
            {
                if (b == 0) continue;
                Vector2 rimUpper = upper + flowDir * 3.8f + right * (b * 1.6f);
                AddNoColPart(wf, PrimitiveType.Sphere, $"UpperCrestRock_{b}", new Vector3(rimUpper.x, 15.1f, rimUpper.y), new Vector3(1.8f, 1.2f, 1.6f), p.cobbleStone);

                Vector2 rimMid = mid + flowDir * 3.2f + right * (b * 1.8f);
                AddNoColPart(wf, PrimitiveType.Sphere, $"MidCrestRock_{b}", new Vector3(rimMid.x, 7.0f, rimMid.y), new Vector3(2.1f, 1.3f, 1.8f), p.cobbleStone);
            }

            // 3. Buih Kabut Air Terjun & Riak Putih di Kolam Terjun (Plunge Pool Source!)
            Vector2 impactXZ = Vector2.Lerp(mid, plunge, 0.78f);
            for (int i = 0; i < 12; i++)
            {
                float ang = (i / 12f) * Mathf.PI * 2f;
                float rad = (i % 2 == 0) ? 2.4f : 4.2f;
                Vector3 mistPos = new Vector3(
                    impactXZ.x + Mathf.Cos(ang) * rad,
                    WorldTerrainSampler.WaterLevelY + 0.16f + (i % 3) * 0.18f,
                    impactXZ.y + Mathf.Sin(ang) * rad);
                float sx = (i % 2 == 0) ? 2.2f : 1.5f;
                AddNoColPart(wf, PrimitiveType.Sphere, $"PlungeMistFoam_{i}", mistPos, new Vector3(sx, 0.75f, sx), p.sailCanvas, false);
            }
        }

        private static Mesh BuildCascadingWaterfallMesh()
        {
            Mesh mesh = new Mesh { name = "Waterfall_CascadingCurtain_528" };
            List<Vector3> verts = new List<Vector3>(512);
            List<Vector3> norms = new List<Vector3>(512);
            List<Vector4> uvs = new List<Vector4>(512);
            List<int> tris = new List<int>(1200);

            Vector2 upper = WorldTerrainSampler.WaterfallUpperSpring;
            Vector2 mid = WorldTerrainSampler.WaterfallMiddleLedge;
            Vector2 plunge = WorldTerrainSampler.HeadwaterPlungePool;
            Vector2 flowDir = (plunge - upper).normalized;

            // Kolam Mata Air Atas (Y = 15.15m) & Kolam Teras Tengah (Y = 7.10m)
            AddFlatPoolDisc(verts, norms, uvs, tris, upper, 5.2f, 15.15f, 20);
            AddFlatPoolDisc(verts, norms, uvs, tris, mid, 4.8f, 7.10f, 20);

            // Tirai Air Terjun Tingkat 1: Mata Air Atas (15.15m) -> Kolam Tengah (7.05m)
            AddCurvedCascadeRibbon(
                verts, norms, uvs, tris,
                new Vector3(upper.x + flowDir.x * 3.4f, 15.15f, upper.y + flowDir.y * 3.4f),
                new Vector3(mid.x - flowDir.x * 1.4f, 7.05f, mid.y - flowDir.y * 1.4f),
                topHalfWidth: 2.8f,
                bottomHalfWidth: 3.5f,
                outwardBow: 1.35f);

            // Tirai Air Terjun Utama Tingkat 2: Kolam Tengah (7.10m) -> Kolam Terjun Sungai (-0.42m)
            AddCurvedCascadeRibbon(
                verts, norms, uvs, tris,
                new Vector3(mid.x + flowDir.x * 3.1f, 7.10f, mid.y + flowDir.y * 3.1f),
                new Vector3(plunge.x - flowDir.x * 2.2f, WorldTerrainSampler.WaterLevelY - 0.12f, plunge.y - flowDir.y * 2.2f),
                topHalfWidth: 3.4f,
                bottomHalfWidth: 4.6f,
                outwardBow: 1.65f);

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddFlatPoolDisc(List<Vector3> verts, List<Vector3> norms, List<Vector4> uvs, List<int> tris, Vector2 center, float radius, float y, int segs)
        {
            int cIdx = verts.Count;
            verts.Add(new Vector3(center.x, y, center.y));
            norms.Add(Vector3.up);
            uvs.Add(new Vector4(0.5f, 0.5f, 0.55f, 0.85f));

            int ring = verts.Count;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                verts.Add(new Vector3(center.x + Mathf.Cos(a) * radius, y, center.y + Mathf.Sin(a) * radius));
                norms.Add(Vector3.up);
                uvs.Add(new Vector4(0.05f, i * 0.25f, 0.06f, 0.85f));
            }

            for (int i = 0; i < segs; i++)
            {
                tris.Add(cIdx);
                tris.Add(ring + ((i + 1) % segs));
                tris.Add(ring + i);
            }
        }

        private static void AddCurvedCascadeRibbon(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector4> uvs,
            List<int> tris,
            Vector3 startTop,
            Vector3 endBottom,
            float topHalfWidth,
            float bottomHalfWidth,
            float outwardBow)
        {
            const int lengthSteps = 14;
            const int widthSteps = 8;
            int baseIdx = verts.Count;

            Vector2 dirXZ = new Vector2(endBottom.x - startTop.x, endBottom.z - startTop.z).normalized;
            Vector3 right = new Vector3(dirXZ.y, 0f, -dirXZ.x);
            Vector3 forward = new Vector3(dirXZ.x, 0f, dirXZ.y);

            for (int l = 0; l <= lengthSteps; l++)
            {
                float t = l / (float)lengthSteps;
                // Kurva parabola jatuh alami seperti air terjun nyata!
                Vector3 horiz = Vector3.Lerp(new Vector3(startTop.x, 0f, startTop.z), new Vector3(endBottom.x, 0f, endBottom.z), t)
                              + forward * (Mathf.Sin(t * Mathf.PI) * outwardBow);
                float y = Mathf.Lerp(startTop.y, endBottom.y, t * t * 0.65f + t * 0.35f);
                float hw = Mathf.Lerp(topHalfWidth, bottomHalfWidth, t);
                Vector3 normal = Vector3.Lerp(Vector3.up, forward, Mathf.Clamp01(t * 1.4f)).normalized;

                for (int w = 0; w <= widthSteps; w++)
                {
                    float u = w / (float)widthSteps;
                    float edge = 1f - Mathf.Abs(u * 2f - 1f);
                    // Tebalkan tirai air sedikit ke depan di tengah arus
                    Vector3 p = new Vector3(horiz.x, y, horiz.z)
                              + right * ((u * 2f - 1f) * hw)
                              + forward * (edge * 0.45f);

                    // uv.z kecil di puncak & dasar jeram agar berbusa putih deras, uv.w = 1.5 menandakan mode air terjun!
                    float foamDepth = Mathf.Lerp(0.04f, 0.24f, Mathf.Sin(t * Mathf.PI) * edge);
                    verts.Add(p);
                    norms.Add(normal);
                    uvs.Add(new Vector4(u, t * 4.2f, foamDepth, 1.5f));
                }
            }

            int stride = widthSteps + 1;
            for (int l = 0; l < lengthSteps; l++)
            {
                for (int w = 0; w < widthSteps; w++)
                {
                    int v0 = baseIdx + l * stride + w;
                    int v1 = v0 + 1;
                    int v2 = v0 + stride;
                    int v3 = v2 + 1;

                    tris.Add(v0); tris.Add(v2); tris.Add(v1);
                    tris.Add(v1); tris.Add(v2); tris.Add(v3);
                }
            }
        }

        private static void BuildGrandMedievalViaductBridge(Transform envRoot, AethervalePrefabArchitect.PaletteMaterials p)
        {
            Transform bridge = new GameObject("GrandMedievalViaductBridge").transform;
            bridge.SetParent(envRoot, false);
            bridge.position = new Vector3(24.0f, 0f, -8.2f);
            bridge.rotation = Quaternion.Euler(0f, -10f, 0f);

            float[] pierZ = { -5.8f, -1.9f, 1.9f, 5.8f };
            for (int i = 0; i < pierZ.Length; i++)
            {
                AddNoColPart(bridge, PrimitiveType.Cube, $"StonePier_{i}", new Vector3(0f, -0.95f, pierZ[i]), new Vector3(3.6f, 3.1f, 0.92f), p.cobbleStone);
                GameObject prow = AddNoColPart(bridge, PrimitiveType.Cube, $"Cutwater_{i}", new Vector3(-1.85f, -1.05f, pierZ[i]), new Vector3(0.72f, 2.6f, 0.72f), p.cobbleStone);
                prow.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            }

            AddNoColPart(bridge, PrimitiveType.Cube, "ViaductRoadDeck", new Vector3(0f, 0.66f, 0f), new Vector3(3.4f, 0.36f, 13.8f), p.cobbleStone);
            GameObject rampN = AddNoColPart(bridge, PrimitiveType.Cube, "ApproachNorth", new Vector3(0f, 0.30f, 8.4f), new Vector3(3.3f, 0.30f, 3.6f), p.cobbleStone);
            rampN.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
            GameObject rampS = AddNoColPart(bridge, PrimitiveType.Cube, "ApproachSouth", new Vector3(0f, 0.30f, -8.4f), new Vector3(3.3f, 0.30f, 3.6f), p.cobbleStone);
            rampS.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);

            AddNoColPart(bridge, PrimitiveType.Cube, "WallWest", new Vector3(-1.55f, 1.02f, 0f), new Vector3(0.28f, 0.50f, 13.8f), p.citadelMarble);
            AddNoColPart(bridge, PrimitiveType.Cube, "WallEast", new Vector3(1.55f, 1.02f, 0f), new Vector3(0.28f, 0.50f, 13.8f), p.citadelMarble);

            for (int i = 0; i < pierZ.Length; i++)
            {
                AddNoColPart(bridge, PrimitiveType.Cube, $"PillarW_{i}", new Vector3(-1.56f, 1.24f, pierZ[i]), new Vector3(0.42f, 0.60f, 0.42f), p.citadelMarble);
                AddNoColPart(bridge, PrimitiveType.Cube, $"PillarE_{i}", new Vector3(1.56f, 1.24f, pierZ[i]), new Vector3(0.42f, 0.60f, 0.42f), p.citadelMarble);
                AddNoColPart(bridge, PrimitiveType.Sphere, $"BridgeTorchW_{i}", new Vector3(-1.56f, 1.62f, pierZ[i]), Vector3.one * 0.22f, p.windowWarmGlow);
                AddNoColPart(bridge, PrimitiveType.Sphere, $"BridgeTorchE_{i}", new Vector3(1.56f, 1.62f, pierZ[i]), Vector3.one * 0.22f, p.windowWarmGlow);
            }
        }

        private static void BuildHarborDocksAndLighthouse(
            Transform envRoot,
            AethervalePrefabArchitect.PaletteMaterials p,
            AethervalePrefabArchitect.SharedProceduralMeshes m)
        {
            Transform harbor = new GameObject("MaritimeHarborAndLighthouse").transform;
            harbor.SetParent(envRoot, false);

            Transform pier = new GameObject("MerchantHarborPier").transform;
            pier.SetParent(harbor, false);
            pier.position = new Vector3(58f, WorldTerrainSampler.WaterLevelY, -11.5f);
            pier.rotation = Quaternion.Euler(0f, 24f, 0f);

            AddNoColPart(pier, PrimitiveType.Cube, "MainWharf", new Vector3(0f, 0.54f, 1.8f), new Vector3(2.4f, 0.18f, 7.6f), p.darkTimber);
            for (int z = -1; z <= 5; z++)
            {
                AddNoColPart(pier, PrimitiveType.Cylinder, $"PostL_{z}", new Vector3(-1.02f, 0.15f, z * 1.1f), new Vector3(0.18f, 0.68f, 0.18f), p.darkTimber);
                AddNoColPart(pier, PrimitiveType.Cylinder, $"PostR_{z}", new Vector3(1.02f, 0.15f, z * 1.1f), new Vector3(0.18f, 0.68f, 0.18f), p.darkTimber);
            }

            Transform ship = new GameObject("MedievalCogShip").transform;
            ship.SetParent(pier, false);
            ship.localPosition = new Vector3(2.75f, 0.20f, -0.4f);
            ship.localRotation = Quaternion.Euler(0f, 10f, 0f);
            AddNoColPart(ship, PrimitiveType.Sphere, "Hull", Vector3.zero, new Vector3(1.75f, 0.82f, 4.8f), p.darkTimber);
            AddNoColPart(ship, PrimitiveType.Cube, "SternCastle", new Vector3(0f, 0.62f, -1.55f), new Vector3(1.42f, 0.66f, 1.35f), p.darkTimber);
            AddNoColPart(ship, PrimitiveType.Cylinder, "MainMast", new Vector3(0f, 1.85f, 0.15f), new Vector3(0.12f, 1.85f, 0.12f), p.darkTimber);
            AddNoColPart(ship, PrimitiveType.Cube, "SquareSail", new Vector3(0.10f, 2.15f, 0.15f), new Vector3(0.12f, 2.05f, 2.25f), p.sailCanvas);
            AddNoColPart(ship, PrimitiveType.Cube, "SailStripe", new Vector3(0.12f, 2.15f, 0.15f), new Vector3(0.13f, 0.44f, 2.26f), p.bannerCrimson);

            float capeY = WorldTerrainSampler.SampleHeight(68f, -28f);
            Transform lh = new GameObject("CoastalStoneLighthouse").transform;
            lh.SetParent(harbor, false);
            lh.position = new Vector3(68f, capeY - 0.18f, -28f);

            AddNoColPart(lh, PrimitiveType.Cylinder, "RockFoundation", new Vector3(0f, 0.60f, 0f), new Vector3(3.0f, 0.70f, 3.0f), p.cobbleStone);
            AddNoColPart(lh, PrimitiveType.Cylinder, "TowerLower", new Vector3(0f, 2.65f, 0f), new Vector3(1.85f, 1.85f, 1.85f), p.citadelMarble);
            AddNoColPart(lh, PrimitiveType.Cylinder, "TowerStripe", new Vector3(0f, 4.20f, 0f), new Vector3(1.58f, 0.72f, 1.58f), p.slateBlueRoof != null ? p.slateBlueRoof : p.terracottaRoof);
            AddNoColPart(lh, PrimitiveType.Cylinder, "LanternBeacon", new Vector3(0f, 5.35f, 0f), new Vector3(1.32f, 0.58f, 1.32f), p.windowWarmGlow);
            AddCustomMeshPart(lh, "LighthouseCap", m.roofSpire8, new Vector3(0f, 5.92f, 0f), Quaternion.identity, new Vector3(1.02f, 0.92f, 1.02f), p.terracottaDeep);
        }

        private static void BuildExpandedMedievalRoadNetwork(Transform envRoot, AethervalePrefabArchitect.PaletteMaterials p)
        {
            _roadRibbonCounter = 0;
            Transform roads = new GameObject("ExpandedMedievalRoadNetwork").transform;
            roads.SetParent(envRoot, false);

            Vector2[] kingRoad =
            {
                new Vector2(24f, -48f), new Vector2(24f, -26f), new Vector2(24f, -1f),
                new Vector2(24f, 8f), new Vector2(24f, 16f), new Vector2(24f, 24f),
                new Vector2(28f, 29f), new Vector2(32.5f, 33.5f), new Vector2(46f, 54f)
            };
            StampSteppingRoad(roads, kingRoad, 2.25f, p.cobbleStone, p.dirtPath);

            Vector2[] westPondRoad =
            {
                new Vector2(24f, 16f), new Vector2(16f, 15f), new Vector2(9f, 12f),
                new Vector2(-4f, 16f), new Vector2(-18f, 22f)
            };
            StampSteppingRoad(roads, westPondRoad, 1.75f, p.dirtPath, p.cobbleStone);

            Vector2[] eastHarborRoad =
            {
                new Vector2(24f, 8.5f), new Vector2(32f, 7.5f), new Vector2(42f, 4.5f),
                new Vector2(54f, -6f), new Vector2(54f, -18f)
            };
            StampSteppingRoad(roads, eastHarborRoad, 1.80f, p.dirtPath, p.cobbleStone);

            // Jalur Batu Pertambangan dari Lorong Pengrajin Barat Laut menuju Pelataran Gua Kristal (-36, 72)
            Vector2[] caveMinerRoad =
            {
                new Vector2(16.5f, 29f), new Vector2(9f, 36f), new Vector2(-4f, 47f),
                new Vector2(-18f, 59f), new Vector2(-29f, 67f), new Vector2(-35.5f, 71.5f)
            };
            StampSteppingRoad(roads, caveMinerRoad, 1.90f, p.cobbleStone, p.dirtPath);

            float caveYardY = WorldTerrainSampler.SampleHeight(WorldTerrainSampler.CrystalCaveCourtyard.x, WorldTerrainSampler.CrystalCaveCourtyard.y);
            AddNoColPart(roads, PrimitiveType.Cylinder, "CrystalCaveCourtyardPlaza",
                new Vector3(WorldTerrainSampler.CrystalCaveCourtyard.x, caveYardY + 0.016f, WorldTerrainSampler.CrystalCaveCourtyard.y),
                new Vector3(10.5f, 0.016f, 9.5f), p.cobbleStone, false);

            // Jalur Raya Benua 1056m: Menuju Danau Zamrud Utara (148, 236), Mesa Emas Timur (236, 136), & Kolam Maple Barat (-168, -64)
            Vector2[] northLakeRoad =
            {
                new Vector2(46f, 54f), new Vector2(78f, 92f), new Vector2(106f, 148f),
                new Vector2(126f, 196f), new Vector2(138f, 218f)
            };
            StampSteppingRoad(roads, northLakeRoad, 1.95f, p.cobbleStone, p.dirtPath);

            Vector2[] eastGoldenMesaRoad =
            {
                new Vector2(78f, 92f), new Vector2(134f, 108f), new Vector2(188f, 124f), new Vector2(226f, 134f)
            };
            StampSteppingRoad(roads, eastGoldenMesaRoad, 1.85f, p.dirtPath, p.cobbleStone);

            Vector2[] westAutumnRoad =
            {
                new Vector2(-18f, 22f), new Vector2(-58f, 4f), new Vector2(-104f, -24f), new Vector2(-150f, -52f)
            };
            StampSteppingRoad(roads, westAutumnRoad, 1.80f, p.dirtPath, p.cobbleStone, p.darkTimber, true);

            // Jalur Kerikil Berkelok S-Curve Tebing Bukit Kincir Angin & Pesisir Teluk Zamrud (Referensi Sheet 15: "Gravel Roads"!)
            Vector2[] windmillSwitchbackRoad =
            {
                new Vector2(41f, 46f), new Vector2(54f, 51f), new Vector2(47f, 59f),
                new Vector2(59f, 64f), new Vector2(53f, 69f), new Vector2(62f, 71.5f)
            };
            StampSteppingRoad(roads, windmillSwitchbackRoad, 1.95f, p.dirtPath, p.cobbleStone, p.darkTimber, true);

            Vector2[] emeraldCoveCoastalTrail =
            {
                new Vector2(54f, -18f), new Vector2(68f, -21f), new Vector2(82f, -19f),
                new Vector2(96f, -25f), new Vector2(107f, -28f)
            };
            StampSteppingRoad(roads, emeraldCoveCoastalTrail, 1.80f, p.dirtPath, p.warmStone, p.darkTimber, true);
        }

        /// <summary>
        /// Membangun Area Gua Alami Tebing Batu Berlapis Asimetris (Mengacu pada Referensi "Goblins Caves" & Gua Dunia Nyata):
        /// - Tebing batu sedimen 5-lapis asimetris dengan mahkota kristal biru bercahaya & semak pohon di atas punggung gua!
        /// - Mulut gua melengkung tidak simetris dengan batu bibir menggantung & gugusan stalaktit tajam.
        /// - Terowongan kubah gua melengkung 4-cincin dengan gradasi cahaya terang -> senja -> gelap pekat (interior depth & shadow).
        /// - Detail lempeng batu pijakan basah, tanah lembap, kerikil, dan lumut di sekitar ambang pintu gua.
        /// - Seluruh 12 node bijih tambang interaktif (ClickableOreVein) tetap utuh 100%!
        /// </summary>
        private static void BuildCrystalMiningCavern(
            Transform envRoot,
            AethervalePrefabArchitect.PaletteMaterials p,
            Mesh[] boulders,
            Mesh[] columnarCliffs = null,
            Mesh pancakeSlabMesh = null,
            Mesh[] stuntedOaks = null,
            Mesh wildGrassFanMesh = null)
        {
            Transform caveRoot = new GameObject("CrystalMiningCavern_Grotto").transform;
            caveRoot.SetParent(envRoot, false);

            Vector2 yard = WorldTerrainSampler.CrystalCaveCourtyard; // (-36, 72)
            float baseY = WorldTerrainSampler.SampleHeight(yard.x, yard.y);
            Vector3 entrancePos = new Vector3(yard.x - 2.6f, baseY, yard.y + 4.8f);

            GameObject caveAnchor = new GameObject("CavernEntranceComplex");
            caveAnchor.transform.SetParent(caveRoot, false);
            caveAnchor.transform.position = entrancePos;
            caveAnchor.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
            Transform ca = caveAnchor.transform;

            Shader toon = Shader.Find("Aethervale/StylizedPastoralToon") ?? Shader.Find("Universal Render Pipeline/Lit");
            // 4 Tingkat Gradasi Kedalaman Cahaya Interior Gua (Terang Mulut Gua -> Senja Lembap -> Gelap Dalam -> Inti Biru Kristal!)
            Material twilightRockMat = SaveCaveOreMaterial("Cave_TwilightMouthRock", toon, new Color(0.38f, 0.39f, 0.44f, 1f), new Color(0.20f, 0.23f, 0.32f, 1f), default);
            Material midShadowRockMat = SaveCaveOreMaterial("Cave_MidShadowRock", toon, new Color(0.19f, 0.21f, 0.28f, 1f), new Color(0.09f, 0.11f, 0.18f, 1f), new Color(0.01f, 0.03f, 0.07f, 1f));
            Material darkChamberMat = SaveCaveOreMaterial("Cave_InteriorAbyss", toon, new Color(0.06f, 0.08f, 0.14f, 1f), new Color(0.03f, 0.04f, 0.09f, 1f), new Color(0.03f, 0.09f, 0.20f, 1f));
            Material wetCaveSoilMat = SaveCaveOreMaterial("Cave_WetThresholdMud", toon, new Color(0.30f, 0.24f, 0.18f, 1f), new Color(0.16f, 0.14f, 0.14f, 1f), default);

            Material copperMat = SaveCaveOreMaterial("Ore_CopperBronze", toon, new Color(0.88f, 0.47f, 0.20f, 1f), new Color(0.46f, 0.22f, 0.12f, 1f), new Color(0.16f, 0.07f, 0.02f, 1f));
            Material ironMat = SaveCaveOreMaterial("Ore_IronSteel", toon, new Color(0.44f, 0.49f, 0.56f, 1f), new Color(0.24f, 0.28f, 0.36f, 1f), new Color(0.05f, 0.07f, 0.10f, 1f));
            Material silverMat = SaveCaveOreMaterial("Ore_SilverGleam", toon, new Color(0.88f, 0.92f, 0.98f, 1f), new Color(0.52f, 0.58f, 0.72f, 1f), new Color(0.16f, 0.19f, 0.25f, 1f));

            Mesh stalactiteMesh = SaveMeshAsset("Cave_StalactiteSpire", ProceduralMeshBuilder.CreateSpireRoofMesh(0.58f, 0.58f, 2.35f, 6));
            Mesh rockA = boulders[0];
            Mesh rockTall = boulders[1];
            Mesh rockWide = boulders[2];

            // 1. Terowongan Gua Alami Melengkung Berlapis dengan Transisi Terang-ke-Gelap (Interior Depth & Shadow!)
            AddNoColPart(ca, PrimitiveType.Cylinder, "WetMudApronOuter", new Vector3(0f, -0.02f, 1.8f), new Vector3(11.6f, 0.03f, 8.8f), wetCaveSoilMat, false);
            AddNoColPart(ca, PrimitiveType.Cylinder, "TwilightCaveFloor", new Vector3(0f, -0.03f, -2.6f), new Vector3(11.8f, 0.04f, 7.6f), twilightRockMat, false);
            AddNoColPart(ca, PrimitiveType.Cylinder, "DeepShadowFloor", new Vector3(0f, -0.04f, -7.8f), new Vector3(12.2f, 0.04f, 7.8f), darkChamberMat, false);

            // Cincin-cincin kubah batu melengkung masuk ke perut gunung (bukan kotak persegi!)
            float[] ringDepthZ = { -1.2f, -4.0f, -6.8f, -9.6f };
            Material[] ringMats = { twilightRockMat, midShadowRockMat, darkChamberMat, darkChamberMat };
            for (int r = 0; r < ringDepthZ.Length; r++)
            {
                float rz = ringDepthZ[r];
                float archRadiusX = Mathf.Lerp(5.8f, 4.6f, r / 3f);
                float archHeightY = Mathf.Lerp(6.4f, 5.2f, r / 3f);
                for (int seg = 0; seg <= 8; seg++)
                {
                    float a = Mathf.Lerp(-0.12f, Mathf.PI + 0.12f, seg / 8f);
                    // Asimetri organik pada lengkungan dinding & langit-langit gua
                    float asymX = Mathf.Cos(a) * archRadiusX + Mathf.Sin(seg * 2.1f + r) * 0.45f;
                    float asymY = Mathf.Max(0.8f, Mathf.Sin(a) * archHeightY + Mathf.Cos(seg * 1.7f + r) * 0.32f);
                    GameObject vaultStone = AddCustomMeshPart(ca, $"NaturalVaultRing_{r}_{seg}",
                        (seg % 2 == 0) ? rockWide : rockA,
                        new Vector3(asymX, asymY, rz),
                        Quaternion.Euler(seg * 19f, r * 37f + seg * 23f, a * Mathf.Rad2Deg - 90f),
                        new Vector3(2.45f, 1.95f, 2.55f),
                        ringMats[r]);
                }
            }

            // Dinding penutup belakang gua pekat dengan pendaran urat kristal biru dalam (seperti Gambar 4 "Goblins Caves"!)
            AddCustomMeshPart(ca, "AbyssBackWallCenter", rockWide, new Vector3(0f, 3.2f, -11.2f), Quaternion.Euler(85f, 0f, 0f), new Vector3(6.2f, 2.4f, 4.8f), darkChamberMat);
            AddCustomMeshPart(ca, "AbyssDeepBlueCrystalGlowA", stalactiteMesh, new Vector3(-1.8f, 1.2f, -9.8f), Quaternion.Euler(18f, 25f, -14f), new Vector3(0.95f, 1.35f, 0.95f), p.aetherCyanGlow);
            AddCustomMeshPart(ca, "AbyssDeepBlueCrystalGlowB", stalactiteMesh, new Vector3(2.1f, 1.5f, -10.1f), Quaternion.Euler(14f, -35f, 18f), new Vector3(0.85f, 1.20f, 0.85f), p.aetherCyanGlow);

            // 2. Fasad Mulut Gua Asimetris Bertingkat 4-Lapis Tebing Batu Sedimen (Persis Referensi "Goblins Caves"!)
            Mesh cliffA = (columnarCliffs != null && columnarCliffs.Length > 0) ? columnarCliffs[0] : rockTall;
            Mesh cliffB = (columnarCliffs != null && columnarCliffs.Length > 1) ? columnarCliffs[1] : rockWide;
            Mesh cliffC = (columnarCliffs != null && columnarCliffs.Length > 2) ? columnarCliffs[2] : rockA;

            // Sisi Kiri Lebih Lebar & Bertingkat, Sisi Kanan Lebih Curam Menjulang (Asimetris Alami!)
            Vector3[] leftMassif =
            {
                new Vector3(-6.4f, -0.2f,  1.4f), new Vector3(-8.8f, -0.2f, -1.6f),
                new Vector3(-5.6f,  2.8f,  0.4f), new Vector3(-7.6f,  3.2f, -3.2f),
                new Vector3(-4.2f,  5.4f, -0.2f)
            };
            Vector3[] rightMassif =
            {
                new Vector3( 5.8f, -0.2f,  0.8f), new Vector3( 8.2f, -0.2f, -2.4f),
                new Vector3( 5.1f,  3.1f, -0.1f), new Vector3( 6.8f,  3.6f, -3.6f),
                new Vector3( 3.6f,  5.8f, -0.4f)
            };

            for (int i = 0; i < leftMassif.Length; i++)
            {
                Mesh mL = (i % 2 == 0) ? cliffA : cliffC;
                GameObject clL = new GameObject($"LayeredCaveCliffL_{i}", typeof(MeshFilter), typeof(MeshRenderer));
                clL.transform.SetParent(ca, false);
                clL.transform.localPosition = leftMassif[i];
                clL.transform.localRotation = Quaternion.Euler(0f, i * 41f - 18f, (i == 4) ? -14f : 0f);
                clL.transform.localScale = new Vector3(2.15f - i * 0.14f, 1.55f, 2.05f - i * 0.12f);
                clL.GetComponent<MeshFilter>().sharedMesh = mL;
                clL.GetComponent<MeshRenderer>().sharedMaterials = mL.subMeshCount >= 2 ? new[] { p.warmStone, p.grassHillDeep } : new[] { p.warmStone };

                Mesh mR = (i % 2 == 0) ? cliffB : cliffA;
                GameObject clR = new GameObject($"LayeredCaveCliffR_{i}", typeof(MeshFilter), typeof(MeshRenderer));
                clR.transform.SetParent(ca, false);
                clR.transform.localPosition = rightMassif[i];
                clR.transform.localRotation = Quaternion.Euler(0f, i * 53f + 24f, (i == 4) ? 16f : 0f);
                clR.transform.localScale = new Vector3(1.95f - i * 0.12f, 1.72f, 1.95f - i * 0.12f);
                clR.GetComponent<MeshFilter>().sharedMesh = mR;
                clR.GetComponent<MeshRenderer>().sharedMaterials = mR.subMeshCount >= 2 ? new[] { p.cobbleStone, p.grassHillDeep } : new[] { p.cobbleStone };
            }

            // Alis Batu Bibir Gua Asimetris (Overhanging Jagged Cave Brow) + Mahkota Puncak Kristal Biru & Pohon Kerdil (Gambar 4!)
            AddCustomMeshPart(ca, "AsymCaveBrowLeft", rockWide, new Vector3(-1.8f, 6.8f, 0.3f), Quaternion.Euler(14f, 18f, -12f), new Vector3(2.85f, 1.55f, 2.25f), p.warmStone);
            AddCustomMeshPart(ca, "AsymCaveBrowRight", rockWide, new Vector3(1.5f, 7.1f, 0.1f), Quaternion.Euler(10f, -22f, 15f), new Vector3(2.65f, 1.65f, 2.15f), p.cobbleStone);
            AddCustomMeshPart(ca, "CaveRoofUpperTerrace", cliffC, new Vector3(-0.4f, 7.6f, -3.4f), Quaternion.Euler(0f, 32f, 0f), new Vector3(3.2f, 1.85f, 3.0f), p.slateStone);

            // Gugusan Kristal Biru Raksasa & Semak Pohon di Atas Atap Tebing Gua (Persis Puncak "Goblins Caves" Gambar 4!)
            Vector3[] roofCrystals =
            {
                new Vector3(-3.6f, 7.8f, -1.2f), new Vector3(-2.4f, 8.2f, -1.8f),
                new Vector3( 2.8f, 8.1f, -1.4f), new Vector3( 3.9f, 7.6f, -2.2f),
                new Vector3(-0.8f, 9.4f, -3.2f)
            };
            for (int rc = 0; rc < roofCrystals.Length; rc++)
            {
                float cSc = (rc == 1 || rc == 4) ? 1.35f : 0.92f;
                AddCustomMeshPart(ca, $"RoofCrownCrystal_{rc}", stalactiteMesh, roofCrystals[rc],
                    Quaternion.Euler((rc % 2 == 0 ? 14f : -16f), rc * 47f, (rc - 2) * 11f),
                    new Vector3(cSc * 0.85f, cSc * 1.15f, cSc * 0.85f), p.aetherCyanGlow);
            }

            if (stuntedOaks != null && stuntedOaks.Length > 0)
            {
                GameObject crownOak = new GameObject("CaveSummitStuntedOak", typeof(MeshFilter), typeof(MeshRenderer));
                crownOak.transform.SetParent(ca, false);
                crownOak.transform.localPosition = new Vector3(-0.2f, 10.6f, -3.8f);
                crownOak.transform.localScale = Vector3.one * 1.05f;
                crownOak.GetComponent<MeshFilter>().sharedMesh = stuntedOaks[0];
                crownOak.GetComponent<MeshRenderer>().sharedMaterials = new[] { p.darkTimber, p.foliageMid };
            }

            // 3. Stalaktit Menggantung Tajam di Bibir Mulut Gua & Langit-Langit Dalam + Stalagmit Dasar
            Vector3[] lipAndCeilingStalactites =
            {
                new Vector3(-2.9f, 6.2f,  0.45f), new Vector3(-1.3f, 6.5f,  0.55f),
                new Vector3( 0.4f, 6.6f,  0.42f), new Vector3( 2.1f, 6.3f,  0.35f),
                new Vector3(-2.4f, 6.1f, -2.2f),  new Vector3( 1.8f, 6.2f, -2.8f),
                new Vector3(-0.5f, 6.3f, -4.8f),  new Vector3( 2.6f, 5.8f, -5.8f),
                new Vector3(-2.8f, 5.7f, -6.4f),  new Vector3( 0.7f, 5.5f, -8.2f)
            };
            for (int i = 0; i < lipAndCeilingStalactites.Length; i++)
            {
                float sc = (i < 4) ? (0.52f + (i % 2) * 0.22f) : (0.68f + (i % 3) * 0.22f);
                Material stMat = (i < 4) ? p.warmStone : ((i < 7) ? twilightRockMat : midShadowRockMat);
                AddCustomMeshPart(ca, $"HangingStalactite_{i}", stalactiteMesh, lipAndCeilingStalactites[i],
                    Quaternion.Euler(180f + (i % 3 - 1) * 5f, i * 47f, 0f), new Vector3(sc * 0.75f, sc * 1.18f, sc * 0.75f), stMat);
            }

            // 4. Detail Ambang Pintu Masuk Gua: Lempeng Batu Pijakan Pipih, Kerikil Basah, Lumut & Lentera Penambang!
            if (pancakeSlabMesh != null)
            {
                AddCustomMeshPart(ca, "ThresholdStepSlabsA", pancakeSlabMesh, new Vector3(-0.4f, -0.03f, 1.9f), Quaternion.Euler(0f, 18f, 0f), new Vector3(1.55f, 0.55f, 1.35f), p.warmStone);
                AddCustomMeshPart(ca, "ThresholdStepSlabsB", pancakeSlabMesh, new Vector3(1.1f, -0.04f, 3.6f), Quaternion.Euler(0f, -34f, 0f), new Vector3(1.35f, 0.48f, 1.25f), p.cobbleStone);
            }

            Material grassMat = p.wildGrassCutout != null ? p.wildGrassCutout : p.foliageBright;
            for (int pIdx = 0; pIdx < 10; pIdx++)
            {
                float sideSign = (pIdx % 2 == 0) ? -1f : 1f;
                float px = sideSign * (3.4f + (pIdx % 5) * 0.85f);
                float pz = 1.6f + (pIdx * 0.58f);
                AddCustomMeshPart(ca, $"MouthGravelStone_{pIdx}", rockA, new Vector3(px, 0.04f, pz),
                    Quaternion.Euler(0f, pIdx * 51f, 0f), new Vector3(0.38f + (pIdx % 3) * 0.16f, 0.26f, 0.36f), p.cobbleStone);

                if (wildGrassFanMesh != null && pIdx % 2 == 0)
                {
                    AddCustomMeshPart(ca, $"MouthWetMossTuft_{pIdx}", wildGrassFanMesh, new Vector3(px * 0.92f, 0.02f, pz + 0.35f),
                        Quaternion.Euler(0f, pIdx * 37f, 0f), Vector3.one * 0.78f, grassMat);
                }
            }

            // Obor Penambang Hangat di Sisi Kiri-Kanan Mulut Gua (kontras hangat terhadap inti gua biru-gelap)
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 postPos = new Vector3(s * 3.85f, 0.95f, 0.85f);
                AddNoColPart(ca, PrimitiveType.Cylinder, $"EntranceLanternPost_{s}", postPos, new Vector3(0.11f, 0.98f, 0.11f), p.darkTimber);
                AddNoColPart(ca, PrimitiveType.Sphere, $"EntranceLanternGlow_{s}", postPos + new Vector3(-s * 0.18f, 0.78f, 0f), new Vector3(0.24f, 0.30f, 0.24f), p.emberGlow, false);
            }

            // 5. Rel Kereta Tambang Besi & 2 Lori Bijih Berkilau
            for (int tie = 0; tie < 13; tie++)
            {
                float tz = -8.2f + tie * 1.15f;
                AddNoColPart(ca, PrimitiveType.Cube, $"RailTie_{tie}", new Vector3(0f, 0.04f, tz), new Vector3(1.32f, 0.05f, 0.16f), p.darkTimber, false);
            }
            AddNoColPart(ca, PrimitiveType.Cube, "IronRailL", new Vector3(-0.46f, 0.09f, -1.2f), new Vector3(0.07f, 0.07f, 15.0f), ironMat, false);
            AddNoColPart(ca, PrimitiveType.Cube, "IronRailR", new Vector3(0.46f, 0.09f, -1.2f), new Vector3(0.07f, 0.07f, 15.0f), ironMat, false);

            BuildCaveMinecartProp(ca, new Vector3(0f, 0.13f, 3.8f), 0f, p, ironMat, p.royalGold);
            BuildCaveMinecartProp(ca, new Vector3(2.4f, 0.04f, 5.2f), -28f, p, ironMat, p.aetherCyanGlow);

            // 6. 12 Node Urat Bijih & Kristal 3D Interaktif (Klik Langsung untuk Menambang 5 Jenis Material!)
            SpawnClickableOreCluster(ca, "CopperVein_West", new Vector3(-5.0f, 0.05f, 4.4f), "item_copper_ore", "Copper Ore", 2, 3, 14f, copperMat, p.slateStone, stalactiteMesh, rockA, new Color(0.95f, 0.56f, 0.24f));
            SpawnClickableOreCluster(ca, "CopperVein_East", new Vector3(5.2f, 0.05f, 4.0f), "item_copper_ore", "Copper Ore", 2, 3, 14f, copperMat, p.slateStone, stalactiteMesh, rockA, new Color(0.95f, 0.56f, 0.24f));
            SpawnClickableOreCluster(ca, "CopperVein_Arch", new Vector3(-3.3f, 0.05f, 1.4f), "item_copper_ore", "Copper Ore", 2, 3, 14f, copperMat, p.slateStone, stalactiteMesh, rockA, new Color(0.95f, 0.56f, 0.24f));

            SpawnClickableOreCluster(ca, "IronVein_MouthR", new Vector3(3.3f, 0.05f, 1.2f), "item_iron_ore", "Iron Ore", 2, 3, 18f, ironMat, p.cobbleStone, stalactiteMesh, rockA, new Color(0.75f, 0.82f, 0.92f));
            SpawnClickableOreCluster(ca, "IronVein_TunnelL", new Vector3(-3.1f, 0.05f, -1.8f), "item_iron_ore", "Iron Ore", 2, 3, 18f, ironMat, p.cobbleStone, stalactiteMesh, rockA, new Color(0.75f, 0.82f, 0.92f));
            SpawnClickableOreCluster(ca, "IronVein_Courtyard", new Vector3(6.8f, 0.05f, 6.2f), "item_iron_ore", "Iron Ore", 2, 3, 18f, ironMat, p.cobbleStone, stalactiteMesh, rockA, new Color(0.75f, 0.82f, 0.92f));

            SpawnClickableOreCluster(ca, "SilverVein_GrottoR", new Vector3(3.0f, 0.05f, -2.4f), "item_silver_ore", "Silver Ore", 1, 3, 22f, silverMat, p.slateStone, stalactiteMesh, rockA, new Color(0.88f, 0.94f, 1.0f));
            SpawnClickableOreCluster(ca, "SilverVein_OuterW", new Vector3(-6.8f, 0.05f, 6.4f), "item_silver_ore", "Silver Ore", 1, 2, 22f, silverMat, p.slateStone, stalactiteMesh, rockA, new Color(0.88f, 0.94f, 1.0f));

            SpawnClickableOreCluster(ca, "GoldVein_DeepL", new Vector3(-2.7f, 0.05f, -5.0f), "item_gold_ore", "Gold Ore", 1, 2, 26f, p.royalGold, p.slateStone, stalactiteMesh, rockA, new Color(1.0f, 0.84f, 0.24f));
            SpawnClickableOreCluster(ca, "GoldVein_DeepR", new Vector3(2.8f, 0.05f, -5.2f), "item_gold_ore", "Gold Ore", 1, 2, 26f, p.royalGold, p.slateStone, stalactiteMesh, rockA, new Color(1.0f, 0.84f, 0.24f));

            SpawnClickableOreCluster(ca, "MythrilCrystal_CoreL", new Vector3(-1.5f, 0.05f, -7.8f), "item_mythril_ore", "Mythril Crystal", 1, 2, 32f, p.aetherCyanGlow, p.slateStone, stalactiteMesh, rockA, new Color(0.32f, 0.92f, 1.0f), 1.32f);
            SpawnClickableOreCluster(ca, "MythrilCrystal_CoreR", new Vector3(1.6f, 0.05f, -7.6f), "item_mythril_ore", "Mythril Crystal", 1, 2, 32f, p.aetherCyanGlow, p.slateStone, stalactiteMesh, rockA, new Color(0.32f, 0.92f, 1.0f), 1.32f);
        }

        /// <summary>
        /// Gapura Reruntuhan Batu Kuno Berlumut & Tanaman Merambat (Mengacu pada Referensi Gambar 3!)
        /// </summary>
        private static void BuildAncientOvergrownRuinArchways(
            Transform envRoot,
            AethervalePrefabArchitect.PaletteMaterials p,
            AethervalePrefabArchitect.SharedProceduralMeshes m,
            Mesh[] columnarCliffs,
            Mesh[] boulders,
            Mesh wildGrassFanMesh)
        {
            Transform ruinsRoot = new GameObject("AncientOvergrownStoneRuinArches").transform;
            ruinsRoot.SetParent(envRoot, false);

            Vector2[] ruinCoords =
            {
                new Vector2(24.0f, -22.5f),   // Gerbang Selatan Seberang Jembatan Viaduk (langsung terlihat epik!)
                new Vector2(-12.5f, 44.0f),   // Persimpangan Jalan Menuju Gua Alami
                new Vector2(68.0f, 54.0f),    // Punggung Bukit Kincir Angin
                new Vector2(118.0f, 168.0f),  // Gerbang Lembah Danau Utara
                new Vector2(-84.0f, -14.0f)   // Persimpangan Lembah Barat
            };

            float[] ruinYaws = { 0f, -38f, 28f, 18f, -55f };
            Mesh archGrand = m.stoneArchGrand != null ? m.stoneArchGrand : ProceduralMeshBuilder.CreateStoneArchwayMesh(2.4f, 3.0f, 0.65f, 0.45f, 16);
            Material grassMat = p.wildGrassCutout != null ? p.wildGrassCutout : p.foliageBright;

            for (int i = 0; i < ruinCoords.Length; i++)
            {
                Vector2 xz = ruinCoords[i];
                float y = WorldTerrainSampler.SampleHeight(xz.x, xz.y);
                if (y < WorldTerrainSampler.WaterLevelY + 0.3f) continue;

                GameObject ruin = new GameObject($"OvergrownRuinArch_{i + 1}");
                ruin.transform.SetParent(ruinsRoot, false);
                ruin.transform.position = new Vector3(xz.x, y - 0.08f, xz.y);
                ruin.transform.rotation = Quaternion.Euler(0f, ruinYaws[i], 0f);

                // Undakan batu pijakan retak & bongkahan batu dasar berlumut (Persis Gambar 3!)
                for (int st = -2; st <= 2; st++)
                {
                    AddNoColPart(ruin.transform, PrimitiveType.Cube, $"WeatheredStep_{st}",
                        new Vector3(st * 0.12f, 0.07f + (2 - Mathf.Abs(st)) * 0.04f, st * 0.55f),
                        new Vector3(2.15f - Mathf.Abs(st) * 0.18f, 0.12f, 0.48f), p.warmStone, false);
                }

                AddCustomMeshPart(ruin.transform, "BaseBoulderLeft", boulders[0], new Vector3(-2.15f, 0.42f, 0.15f), Quaternion.Euler(0f, 25f, 0f), new Vector3(1.15f, 0.85f, 1.05f), p.cobbleStone);
                AddCustomMeshPart(ruin.transform, "BaseBoulderRight", boulders[2], new Vector3(2.15f, 0.38f, -0.10f), Quaternion.Euler(0f, -40f, 0f), new Vector3(1.10f, 0.82f, 1.05f), p.cobbleStone);

                // Gapura Reruntuhan Gothic Full PBR Hunyuan3D-2.1 (fallback ke procedural jika GLB belum ada)
                GameObject pbrArch = InstantiateGroundedGlb(
                    Bg3RuinedArchwayGlbPath, ruin.transform, "Hero_BG3_GothicRuinedArchway",
                    ruin.transform.position, ruinYaws[i], 6.4f, 0.22f, addCollider: false);
                if (pbrArch == null)
                {
                    AddCustomMeshPart(ruin.transform, "MainRuinArch", archGrand, new Vector3(0f, 0.12f, 0f), Quaternion.identity, new Vector3(1.85f, 1.65f, 1.45f), p.citadelMarble);
                    AddNoColPart(ruin.transform, PrimitiveType.Cube, "UpperEntablatureL", new Vector3(-1.35f, 4.55f, 0f), new Vector3(1.65f, 0.62f, 0.92f), p.citadelMarble);
                    AddNoColPart(ruin.transform, PrimitiveType.Cube, "UpperEntablatureR", new Vector3(1.42f, 4.42f, 0f), new Vector3(1.55f, 0.56f, 0.92f), p.warmStone);
                    AddCustomMeshPart(ruin.transform, "UpperCrownMiniArch", archGrand, new Vector3(0f, 4.35f, 0f), Quaternion.identity, new Vector3(0.75f, 0.48f, 0.95f), p.warmStone);
                    AddNoColPart(ruin.transform, PrimitiveType.Cube, "CrownCapstone", new Vector3(-0.18f, 5.55f, 0f), new Vector3(1.95f, 0.52f, 0.86f), p.citadelMarble);
                    AddNoColPart(ruin.transform, PrimitiveType.Cube, "MossCapLeft", new Vector3(-1.38f, 4.89f, 0f), new Vector3(1.48f, 0.10f, 0.84f), p.grassHillLight);
                    AddNoColPart(ruin.transform, PrimitiveType.Cube, "MossCapTop", new Vector3(-0.22f, 5.84f, 0f), new Vector3(1.72f, 0.10f, 0.78f), p.grassHillLight);

                    float[] vineX = { -1.65f, -0.82f, 0.68f, 1.58f };
                    float[] vineLen = { 1.45f, 0.95f, 1.15f, 1.55f };
                    for (int v = 0; v < vineX.Length; v++)
                    {
                        AddNoColPart(ruin.transform, PrimitiveType.Cylinder, $"HangingVine_{v}",
                            new Vector3(vineX[v], 3.45f - vineLen[v] * 0.5f, 0.36f),
                            new Vector3(0.045f, vineLen[v] * 0.5f, 0.045f), p.foliageMid, false);
                    }
                }

                if (wildGrassFanMesh != null)
                {
                    AddCustomMeshPart(ruin.transform, "RuinCrestShrub", wildGrassFanMesh, new Vector3(-0.65f, 5.82f, 0f), Quaternion.identity, Vector3.one * 0.85f, grassMat);
                    AddCustomMeshPart(ruin.transform, "RuinBaseFernL", wildGrassFanMesh, new Vector3(-2.10f, 0.85f, 0.15f), Quaternion.Euler(0f, 35f, 0f), Vector3.one * 0.92f, grassMat);
                    AddCustomMeshPart(ruin.transform, "RuinBaseFernR", wildGrassFanMesh, new Vector3(2.10f, 0.82f, -0.10f), Quaternion.Euler(0f, 140f, 0f), Vector3.one * 0.88f, grassMat);
                }
            }
        }

        private static void BuildCaveMinecartProp(Transform parent, Vector3 localPos, float rotY, AethervalePrefabArchitect.PaletteMaterials p, Material ironMat, Material oreGlowMat)
        {
            GameObject cart = new GameObject("OreMinecart");
            cart.transform.SetParent(parent, false);
            cart.transform.localPosition = localPos;
            cart.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);

            AddNoColPart(cart.transform, PrimitiveType.Cube, "Tub", new Vector3(0f, 0.42f, 0f), new Vector3(0.92f, 0.56f, 1.28f), ironMat);
            AddNoColPart(cart.transform, PrimitiveType.Cube, "Rim", new Vector3(0f, 0.72f, 0f), new Vector3(0.98f, 0.08f, 1.34f), p.darkTimber);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    GameObject w = AddNoColPart(cart.transform, PrimitiveType.Cylinder, $"Wheel_{sx}_{sz}", new Vector3(sx * 0.46f, 0.16f, sz * 0.42f), new Vector3(0.32f, 0.05f, 0.32f), p.darkTimber);
                    w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
            }

            AddNoColPart(cart.transform, PrimitiveType.Sphere, "OreHeapA", new Vector3(-0.14f, 0.78f, -0.16f), new Vector3(0.42f, 0.32f, 0.42f), oreGlowMat, false);
            AddNoColPart(cart.transform, PrimitiveType.Sphere, "OreHeapB", new Vector3(0.18f, 0.80f, 0.18f), new Vector3(0.38f, 0.34f, 0.38f), oreGlowMat, false);
        }

        private static void SpawnClickableOreCluster(
            Transform parent,
            string name,
            Vector3 localPos,
            string itemId,
            string displayName,
            int minAmt,
            int maxAmt,
            float respawnSec,
            Material crystalMat,
            Material hostRockMat,
            Mesh spireMesh,
            Mesh boulderMesh,
            Color sparkColor,
            float scaleMul = 1.0f)
        {
            GameObject node = new GameObject(name);
            node.transform.SetParent(parent, false);
            node.transform.localPosition = localPos;
            node.transform.localScale = Vector3.one * scaleMul;

            BoxCollider col = node.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.85f, 0f);
            col.size = new Vector3(1.85f, 1.95f, 1.85f);

            ClickableOreVein vein = node.AddComponent<ClickableOreVein>();
            vein.ConfigureVein(itemId, displayName, minAmt, maxAmt, respawnSec, sparkColor);

            AddCustomMeshPart(node.transform, "HostRockBed", boulderMesh, new Vector3(0f, 0.32f, 0f), Quaternion.Euler(0f, 35f, 0f), new Vector3(0.95f, 0.65f, 0.92f), hostRockMat);
            AddCustomMeshPart(node.transform, "CrystalMain", spireMesh, new Vector3(0f, 0.35f, 0f), Quaternion.Euler(8f, 15f, -6f), new Vector3(0.72f, 0.78f, 0.72f), crystalMat);
            AddCustomMeshPart(node.transform, "CrystalSideA", spireMesh, new Vector3(-0.34f, 0.28f, 0.16f), Quaternion.Euler(-16f, 65f, 22f), new Vector3(0.52f, 0.58f, 0.52f), crystalMat);
            AddCustomMeshPart(node.transform, "CrystalSideB", spireMesh, new Vector3(0.36f, 0.26f, -0.14f), Quaternion.Euler(18f, -40f, -24f), new Vector3(0.48f, 0.54f, 0.48f), crystalMat);
        }

        private static Material SaveCaveOreMaterial(string matName, Shader shader, Color baseCol, Color shadowTint, Color emission)
        {
            string path = $"{MaterialsFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = shader;

            mat.SetColor("_BaseColor", baseCol);
            mat.color = baseCol;
            if (mat.HasProperty("_ShadowTint")) mat.SetColor("_ShadowTint", shadowTint);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0.010f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static int _roadRibbonCounter;

        /// <summary>
        /// Membangun pita jalan Catmull-Rom Spline kontinu yang mulus (tanpa patah/jagged)
        /// dengan shader Aethervale/StylizedBlendedRoad sehingga bahu jalan menyatu alami dengan tanah/rumput!
        /// </summary>
        private static void StampSteppingRoad(
            Transform parent,
            Vector2[] pts,
            float width,
            Material matA,
            Material matB,
            Material fenceTimber = null,
            bool forceSwitchbackKerbs = false)
        {
            if (pts == null || pts.Length < 2) return;
            _roadRibbonCounter++;

            Material blendedRoadMat = CreateOrUpdateBlendedRoadMaterial(
                matA != null && matA.name.Contains("Cobble"),
                matA != null ? matA.mainTexture as Texture2D : null);

            // 1. Subdivisi halus kurva Catmull-Rom di sepanjang titik kontrol jalan
            List<Vector2> smoothSpine = new List<Vector2>(pts.Length * 16);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 p0 = pts[Mathf.Max(0, i - 1)];
                Vector2 p1 = pts[i];
                Vector2 p2 = pts[i + 1];
                Vector2 p3 = pts[Mathf.Min(pts.Length - 1, i + 2)];

                float segDist = Vector2.Distance(p1, p2);
                int sub = Mathf.Max(4, Mathf.CeilToInt(segDist / 0.65f));
                int count = (i == pts.Length - 2) ? sub + 1 : sub;
                for (int s = 0; s < count; s++)
                {
                    float t = s / (float)sub;
                    float t2 = t * t;
                    float t3 = t2 * t;
                    Vector2 c = 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
                    smoothSpine.Add(c);
                }
            }

            // 2. Bangun 1 Mesh Pita Kontinu Ber-Bahu Feathered (Hemat ~95% Draw Call untuk Mobile URP!)
            const int acrossCols = 6;
            List<Vector3> verts = new List<Vector3>(smoothSpine.Count * (acrossCols + 1));
            List<Vector3> norms = new List<Vector3>(smoothSpine.Count * (acrossCols + 1));
            List<Vector2> uvs = new List<Vector2>(smoothSpine.Count * (acrossCols + 1));
            List<int> tris = new List<int>(smoothSpine.Count * acrossCols * 6);

            float ribbonHalfW = width * 0.76f; // Ekstra lebar untuk zona transisi alpha bahu jalan ke rumput
            float distAlong = 0f;
            bool[] validRow = new bool[smoothSpine.Count];

            for (int i = 0; i < smoothSpine.Count; i++)
            {
                Vector2 c = smoothSpine[i];
                if (i > 0) distAlong += Vector2.Distance(smoothSpine[i - 1], c);

                Vector2 tangent = (i < smoothSpine.Count - 1)
                    ? (smoothSpine[i + 1] - c).normalized
                    : (c - smoothSpine[i - 1]).normalized;
                if (tangent.sqrMagnitude < 1e-4f) tangent = Vector2.up;
                Vector2 right = new Vector2(tangent.y, -tangent.x);

                float centerH = WorldTerrainSampler.SampleHeight(c.x, c.y);
                validRow[i] = !WorldTerrainSampler.IsNearBridgeDeck(c.x, c.y) && centerH >= WorldTerrainSampler.WaterLevelY + 0.10f;

                for (int col = 0; col <= acrossCols; col++)
                {
                    float u = col / (float)acrossCols;
                    float offset = (u * 2f - 1f) * ribbonHalfW;
                    Vector2 wp = c + right * offset;
                    float wy = WorldTerrainSampler.SampleHeight(wp.x, wp.y) + 0.026f;

                    verts.Add(new Vector3(wp.x, wy, wp.y));
                    norms.Add(WorldTerrainSampler.SampleNormal(wp.x, wp.y));
                    uvs.Add(new Vector2(u, distAlong * 0.28f));
                }
            }

            int stride = acrossCols + 1;
            for (int i = 0; i < smoothSpine.Count - 1; i++)
            {
                if (!validRow[i] || !validRow[i + 1]) continue;
                for (int col = 0; col < acrossCols; col++)
                {
                    int i0 = i * stride + col;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            if (tris.Count > 0)
            {
                Mesh ribbonMesh = new Mesh { name = $"SmoothSplineRoad_{_roadRibbonCounter}" };
                ribbonMesh.SetVertices(verts);
                ribbonMesh.SetNormals(norms);
                ribbonMesh.SetUVs(0, uvs);
                ribbonMesh.SetTriangles(tris, 0);
                ribbonMesh.RecalculateBounds();
                Mesh savedRibbon = SaveMeshAsset($"RoadRibbon_Smooth_{_roadRibbonCounter}", ribbonMesh);

                GameObject roadGo = new GameObject($"SmoothBlendedRoad_{_roadRibbonCounter}", typeof(MeshFilter), typeof(MeshRenderer));
                roadGo.transform.SetParent(parent, false);
                roadGo.GetComponent<MeshFilter>().sharedMesh = savedRibbon;
                MeshRenderer mr = roadGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = blendedRoadMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // 3. Detail Tepi Jalan Alami (Kerikil Organik, Batu Tepi Tikungan & Pagar Kayu Lereng - Referensi Gambar 5 "Gravel roads"!)
            for (int i = 2; i < smoothSpine.Count - 2; i += 5)
            {
                if (!validRow[i]) continue;
                Vector2 pos = smoothSpine[i];
                bool outsideTownCore = pos.x < 4f || pos.x > 44f || pos.y < 2f || pos.y > 40f;
                if (!outsideTownCore && !forceSwitchbackKerbs) continue;

                Vector2 segDir = (smoothSpine[i + 1] - smoothSpine[i - 1]).normalized;
                Vector2 rightPerp = new Vector2(segDir.y, -segDir.x);
                float segYaw = Mathf.Atan2(segDir.x, segDir.y) * Mathf.Rad2Deg;
                float y = WorldTerrainSampler.SampleHeight(pos.x, pos.y);

                for (int side = -1; side <= 1; side += 2)
                {
                    float jitterOut = width * (0.52f + ((i * 7 + side) % 3) * 0.07f);
                    Vector2 kerbXZ = pos + rightPerp * (side * jitterOut);
                    float ky = WorldTerrainSampler.SampleHeight(kerbXZ.x, kerbXZ.y);
                    float sx = 0.24f + (i % 3) * 0.11f;
                    float sz = 0.30f + ((i + 1) % 3) * 0.14f;
                    GameObject pebble = AddNoColPart(parent, PrimitiveType.Sphere, $"ShoulderStone_{_roadRibbonCounter}_{i}_{side}",
                        new Vector3(kerbXZ.x, ky + 0.05f, kerbXZ.y),
                        new Vector3(sx, 0.16f, sz), matB, false);
                    pebble.transform.rotation = Quaternion.Euler(0f, segYaw + side * 22f, 0f);
                }

                Vector3 roadNormal = WorldTerrainSampler.SampleNormal(pos.x, pos.y);
                if (fenceTimber != null && (y > 2.4f || roadNormal.y < 0.93f) && (i % 10 == 2))
                {
                    float lowSide = WorldTerrainSampler.SampleHeight(pos.x + rightPerp.x * 1.6f, pos.y + rightPerp.y * 1.6f) <
                                    WorldTerrainSampler.SampleHeight(pos.x - rightPerp.x * 1.6f, pos.y - rightPerp.y * 1.6f) ? 1f : -1f;
                    Vector2 postXZ = pos + rightPerp * (lowSide * (width * 0.64f));
                    float py = WorldTerrainSampler.SampleHeight(postXZ.x, postXZ.y);

                    GameObject post = AddNoColPart(parent, PrimitiveType.Cylinder, $"CliffGuardPost_{_roadRibbonCounter}_{i}",
                        new Vector3(postXZ.x, py + 0.34f, postXZ.y), new Vector3(0.10f, 0.36f, 0.10f), fenceTimber);
                    GameObject rail = AddNoColPart(post.transform, PrimitiveType.Cube, "GuardRail",
                        new Vector3(0f, 0.42f, 1.45f), new Vector3(0.72f, 0.15f, 3.0f), fenceTimber);
                    post.transform.rotation = Quaternion.Euler(0f, segYaw, 0f);
                    rail.transform.localRotation = Quaternion.identity;
                }
            }
        }

        public static Material CreateOrUpdateBlendedRoadMaterial(bool isCobbleRoad, Texture2D roadTex)
        {
            string matName = isCobbleRoad ? "Road_SmoothCobbleBlend" : "Road_SmoothGravelBlend";
            string path = $"{MaterialsFolder}/{matName}.mat";
            Shader s = Shader.Find("Aethervale/StylizedBlendedRoad") ?? Shader.Find("Aethervale/StylizedPastoralToon");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(s); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = s;

            string prefix = isCobbleRoad ? "T3_MedievalCobble" : "T1_MudLeavesRoad";
            Texture2D pbrAlbH = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Bg3TerrainTexDir}/{prefix}_AlbedoHeight.png");
            Texture2D pbrNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Bg3TerrainTexDir}/{prefix}_Normal.png");
            Texture2D pbrArm  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Bg3TerrainTexDir}/{prefix}_ARM.png");
            Texture2D mudAlbH = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Bg3TerrainTexDir}/T1_MudLeavesRoad_AlbedoHeight.png");

            if (pbrAlbH != null) roadTex = pbrAlbH;
            else if (roadTex == null) roadTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Data/Textures/Tex4K_CourtyardFlagstone.png");

            Color baseTint = isCobbleRoad ? new Color(0.86f, 0.83f, 0.78f, 1f) : new Color(0.84f, 0.78f, 0.68f, 1f);
            Color centerTint = isCobbleRoad ? new Color(0.95f, 0.92f, 0.86f, 1f) : new Color(0.92f, 0.86f, 0.76f, 1f);
            mat.SetColor("_BaseColor", baseTint);
            mat.color = baseTint;
            if (mat.HasProperty("_CenterCobbleColor")) mat.SetColor("_CenterCobbleColor", centerTint);
            if (mat.HasProperty("_ShoulderDirtColor")) mat.SetColor("_ShoulderDirtColor", new Color(0.66f, 0.60f, 0.50f, 1f));
            if (mat.HasProperty("_BaseMap") && roadTex != null)
            {
                mat.SetTexture("_BaseMap", roadTex);
                mat.SetTextureScale("_BaseMap", new Vector2(1.4f, 1.0f));
            }
            if (mat.HasProperty("_BumpMap") && pbrNorm != null) mat.SetTexture("_BumpMap", pbrNorm);
            if (mat.HasProperty("_ARMMap") && pbrArm != null) mat.SetTexture("_ARMMap", pbrArm);
            if (mat.HasProperty("_ShoulderMap") && mudAlbH != null) mat.SetTexture("_ShoulderMap", mudAlbH);
            if (mat.HasProperty("_BumpStrength")) mat.SetFloat("_BumpStrength", isCobbleRoad ? 1.45f : 1.25f);
            if (mat.HasProperty("_EdgeFeather")) mat.SetFloat("_EdgeFeather", isCobbleRoad ? 0.24f : 0.30f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildOutlyingHillsideVillages(
            Transform envRoot,
            AethervalePrefabArchitect.PaletteMaterials p,
            AethervalePrefabArchitect.SharedProceduralMeshes m)
        {
            Transform hamlets = new GameObject("OutlyingHillsideVillages").transform;
            hamlets.SetParent(envRoot, false);

            // Kincir Angin Raksasa Puncak Plateau (64, 8.6, 72)
            float hillY = WorldTerrainSampler.SampleHeight(64f, 72f);
            GameObject mill = new GameObject("HilltopGrandWindmill");
            mill.transform.SetParent(hamlets, false);
            mill.transform.position = new Vector3(64f, hillY - 0.14f, 72f);
            mill.transform.rotation = Quaternion.Euler(0f, -38f, 0f);
            mill.AddComponent<Aethervale.Visuals.BuildingVisualEnhancer>();

            AddNoColPart(mill.transform, PrimitiveType.Cylinder, "StoneBastion", new Vector3(0f, 0.72f, 0f), new Vector3(3.4f, 0.82f, 3.4f), p.cobbleStone);
            AddNoColPart(mill.transform, PrimitiveType.Cylinder, "PlasterTower", new Vector3(0f, 2.75f, 0f), new Vector3(2.3f, 1.95f, 2.3f), p.creamPlaster);
            AddCustomMeshPart(mill.transform, "ConicalRoof", m.roofSpire8, new Vector3(0f, 4.65f, 0f), Quaternion.identity, new Vector3(1.52f, 1.32f, 1.52f), p.slateBlueRoof != null ? p.slateBlueRoof : p.terracottaRoof);

            GameObject rotor = new GameObject("WindmillRotor");
            rotor.transform.SetParent(mill.transform, false);
            rotor.transform.localPosition = new Vector3(0f, 3.85f, -1.32f);
            AddNoColPart(rotor.transform, PrimitiveType.Sphere, "Hub", Vector3.zero, Vector3.one * 0.38f, p.darkTimber);
            for (int b = 0; b < 4; b++)
            {
                GameObject blade = new GameObject($"GreatBlade_{b}");
                blade.transform.SetParent(rotor.transform, false);
                blade.transform.localRotation = Quaternion.Euler(0f, 0f, b * 90f);
                AddNoColPart(blade.transform, PrimitiveType.Cube, "Spar", new Vector3(0f, 1.35f, 0f), new Vector3(0.10f, 2.65f, 0.10f), p.darkTimber);
                AddNoColPart(blade.transform, PrimitiveType.Cube, "Sail", new Vector3(0.25f, 1.48f, -0.02f), new Vector3(0.46f, 1.95f, 0.04f), p.sailCanvas);
            }

            // Dusun Luar Kota & Monumen Kuno tersebar di dunia luas 1056m x 1056m!
            Vector2[] hamletCoords =
            {
                new Vector2(18.5f, -26.5f), new Vector2(29.5f, -28.0f), new Vector2(21.0f, -38.0f),
                new Vector2(14f, 64f), new Vector2(32f, 66f), new Vector2(-16f, 42f),
                new Vector2(-28f, 44f), new Vector2(72f, 42f), new Vector2(84f, 24f),
                new Vector2(124f, 185f), new Vector2(174f, 224f), new Vector2(224f, 128f),
                new Vector2(-148f, -42f), new Vector2(-190f, -72f), new Vector2(-168f, 192f),
                new Vector2(24f, -135f), new Vector2(96f, 118f), new Vector2(-95f, 32f)
            };

            for (int i = 0; i < hamletCoords.Length; i++)
            {
                Vector2 xz = hamletCoords[i];
                float cy = WorldTerrainSampler.SampleHeight(xz.x, xz.y);
                float yaw = (i * 47f) - 60f;
                GameObject pbrCottage = InstantiateGroundedGlb(
                    Bg3TimberCottageGlbPath, hamlets, $"Hero_BG3_TimberCottage_{i + 1}",
                    new Vector3(xz.x, cy, xz.y), yaw, 5.6f + (i % 3) * 0.45f, 0.18f, addCollider: false);
                if (pbrCottage == null)
                {
                    PlaceDetailedCountryHouse(hamlets, xz, yaw, i % 2 == 0, p, m);
                }
            }

            // Menara Pengawas Batu Full PBR Hunyuan3D-2.1 di Puncak Bukit Teluk Zamrud & Jalur Ngarai
            Vector2[] watchtowerSpots = { new Vector2(88f, -12f), new Vector2(-18f, 58f) };
            float[] watchtowerYaws = { -135f, 35f };
            for (int w = 0; w < watchtowerSpots.Length; w++)
            {
                float wy = WorldTerrainSampler.SampleHeight(watchtowerSpots[w].x, watchtowerSpots[w].y);
                if (wy > WorldTerrainSampler.WaterLevelY + 0.5f)
                {
                    InstantiateGroundedGlb(
                        Bg3WatchtowerGlbPath, hamlets, $"Hero_BG3_StoneWatchtower_{w + 1}",
                        new Vector3(watchtowerSpots[w].x, wy, watchtowerSpots[w].y),
                        watchtowerYaws[w], 9.2f, 0.48f, addCollider: false);
                }
            }

            // Kuil Lingkaran Monolit Kuno di Dataran Tinggi (Eastern Golden Mesa & Highland Sanctuary)
            BuildAncientStonehengeSanctuary(hamlets, WorldTerrainSampler.EasternGoldenMesa, 9.5f, p, m);
            BuildAncientStonehengeSanctuary(hamlets, WorldTerrainSampler.HighlandSanctuaryPlateau, 10.5f, p, m);
        }

        private static void BuildAncientStonehengeSanctuary(
            Transform parent,
            Vector2 centerXZ,
            float ringRadius,
            AethervalePrefabArchitect.PaletteMaterials p,
            AethervalePrefabArchitect.SharedProceduralMeshes m)
        {
            float baseY = WorldTerrainSampler.SampleHeight(centerXZ.x, centerXZ.y);
            GameObject sanct = new GameObject($"AncientMonolithSanctuary_{Mathf.RoundToInt(centerXZ.x)}");
            sanct.transform.SetParent(parent, false);
            sanct.transform.position = new Vector3(centerXZ.x, baseY, centerXZ.y);

            AddNoColPart(sanct.transform, PrimitiveType.Cylinder, "PavedAltarPlaza", new Vector3(0f, 0.04f, 0f), new Vector3(ringRadius * 2.2f, 0.08f, ringRadius * 2.2f), p.citadelMarble);
            AddNoColPart(sanct.transform, PrimitiveType.Cylinder, "RuneCoreRing", new Vector3(0f, 0.14f, 0f), new Vector3(3.4f, 0.08f, 3.4f), p.aetherCyanGlow, false);

            Mesh archMesh = m.stoneArchGrand != null ? m.stoneArchGrand : ProceduralMeshBuilder.CreateStoneArchwayMesh(2.2f, 2.8f, 0.55f, 0.42f, 8);
            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f) * Mathf.PI * 2f;
                Vector3 pos = new Vector3(Mathf.Cos(a) * ringRadius, 0.08f, Mathf.Sin(a) * ringRadius);
                Quaternion rot = Quaternion.LookRotation(-pos.normalized, Vector3.up);
                AddCustomMeshPart(sanct.transform, $"SanctuaryArch_{i}", archMesh, pos, rot, new Vector3(1.35f, 1.45f, 1.25f), p.citadelMarble);
            }
        }

        /// <summary>
        /// Membangun Daerah Pemukiman 4K Halus (Smooth Terraced Settlement District - Referensi Gambar 1–9):
        /// - Pelataran ubin batu krem-sandstone ber-bevel halus di Alun-Alun, Distrik Kastil, Lorong Pengrajin, & Promenada Gerbang Selatan.
        /// - Kanal air jernih pemukiman lengkap dengan air terjun mini terasering, jembatan lengkung batu terakota & jembatan lengkung kayu!
        /// - Pilar batu tepi jalan (stone bollards), panji gantung, lentera jalan, pohon topiary pot batu, bangku kayu, & tali umbul-umbul kota.
        /// </summary>
        private static void BuildSmoothTerracedSettlementDistrict(
            Transform envRoot,
            Material waterMat,
            AethervalePrefabArchitect.PaletteMaterials p,
            AethervalePrefabArchitect.SharedProceduralMeshes m)
        {
            Transform townRoot = new GameObject("Smooth4KTerracedSettlementDistrict").transform;
            townRoot.SetParent(envRoot, false);

            Material flagstone = p.courtyardFlagstone != null ? p.courtyardFlagstone : p.cobbleStone;
            Material warmOak = p.planedOak != null ? p.planedOak : p.darkTimber;
            Material archTerracotta = p.terracottaRoof;

            // 1. Pelataran Ubin Batu Krem-Sandstone Ber-Bevel Halus Menghubungkan Seluruh Distrik Kota (Tanpa Collider agar Penempatan 100% Bebas!)
            Mesh squareSlabMesh = SaveMeshAsset("Settlement_FlagstonePlaza_15x13",
                ProceduralMeshBuilder.CreateFlagstoneCourtyardBaseMesh(15.2f, 13.2f, 0.05f, 401));
            Mesh royalSlabMesh = SaveMeshAsset("Settlement_RoyalTerrace_14x12",
                ProceduralMeshBuilder.CreateFlagstoneCourtyardBaseMesh(14.4f, 12.0f, 0.055f, 402));
            Mesh artisanSlabMesh = SaveMeshAsset("Settlement_ArtisanPlaza_10x9",
                ProceduralMeshBuilder.CreateFlagstoneCourtyardBaseMesh(10.2f, 8.8f, 0.05f, 403));
            Mesh gatePromenadeMesh = SaveMeshAsset("Settlement_GatePromenade_22x6",
                ProceduralMeshBuilder.CreateFlagstoneCourtyardBaseMesh(21.6f, 6.2f, 0.05f, 404));

            AddCustomMeshPart(townRoot, "TownSquareFlagstoneTerrace", squareSlabMesh,
                new Vector3(25.2f, WorldTerrainSampler.SampleHeight(25.2f, 25.2f) - 0.018f, 25.2f), Quaternion.identity, Vector3.one, flagstone);
            AddCustomMeshPart(townRoot, "RoyalCitadelFlagstoneTerrace", royalSlabMesh,
                new Vector3(34.8f, WorldTerrainSampler.SampleHeight(34.8f, 35.0f) - 0.018f, 35.0f), Quaternion.identity, Vector3.one, flagstone);
            AddCustomMeshPart(townRoot, "ArtisanSmithyFlagstoneTerrace", artisanSlabMesh,
                new Vector3(13.2f, WorldTerrainSampler.SampleHeight(13.2f, 31.2f) - 0.018f, 31.2f), Quaternion.identity, Vector3.one, flagstone);
            AddCustomMeshPart(townRoot, "SouthGateFlagstonePromenade", gatePromenadeMesh,
                new Vector3(28.8f, WorldTerrainSampler.SampleHeight(28.8f, 5.2f) - 0.018f, 5.2f), Quaternion.identity, Vector3.one, flagstone);

            // Taman Rumput Hijau Berbingkai Batu Pahat & Batu Pijakan di Sudut Alun-Alun (Persis Gambar 1, 2, & 4!)
            Vector2[] pocketGardens =
            {
                new Vector2(18.2f, 19.2f), new Vector2(32.8f, 19.2f),
                new Vector2(18.2f, 31.4f), new Vector2(27.2f, 18.8f)
            };
            for (int g = 0; g < pocketGardens.Length; g++)
            {
                Vector2 gp = pocketGardens[g];
                float gy = WorldTerrainSampler.SampleHeight(gp.x, gp.y);
                GameObject bed = new GameObject($"TownPocketGarden_{g}");
                bed.transform.SetParent(townRoot, false);
                bed.transform.position = new Vector3(gp.x, gy, gp.y);

                AddNoColPart(bed.transform, PrimitiveType.Cube, "AshlarCurb", new Vector3(0f, 0.06f, 0f), new Vector3(1.65f, 0.12f, 1.65f), p.warmStone, false);
                AddNoColPart(bed.transform, PrimitiveType.Cube, "LushTurfPad", new Vector3(0f, 0.11f, 0f), new Vector3(1.42f, 0.06f, 1.42f), p.grassHillLight, false);
                AddNoColPart(bed.transform, PrimitiveType.Cube, "InlaidStep1", new Vector3(-0.28f, 0.135f, -0.22f), new Vector3(0.28f, 0.03f, 0.28f), flagstone, false);
                AddNoColPart(bed.transform, PrimitiveType.Cube, "InlaidStep2", new Vector3(0.22f, 0.135f, 0.24f), new Vector3(0.26f, 0.03f, 0.26f), flagstone, false);
            }

            // 2. Kanal Air Jernih Pemukiman + Air Terjun Terasering + 2 Jembatan Lengkung (Persis Gambar 1, 2, 3, 4, & 6!)
            // Rute kanal melewati koridor kosong X = 17.2 (Z: 27.2 -> 17.6) lalu berbelok ke X = 12.0 (Z: 17.2 -> -3.2 menuju sungai utama!)
            Vector2[] canalSpine =
            {
                new Vector2(17.2f, 27.2f), new Vector2(17.2f, 22.5f), new Vector2(17.2f, 17.6f),
                new Vector2(14.6f, 17.2f), new Vector2(12.0f, 16.6f), new Vector2(12.0f, 11.5f),
                new Vector2(12.0f, 5.0f),  new Vector2(12.0f, -0.8f), new Vector2(12.0f, -3.6f)
            };

            Mesh canalWaterMesh = SaveMeshAsset("Settlement_CrystalCanalStream", BuildTownCanalWaterMesh(canalSpine, 1.24f));
            GameObject canalWaterGo = new GameObject("VillageCrystalCanalWater", typeof(MeshFilter), typeof(MeshRenderer));
            canalWaterGo.transform.SetParent(townRoot, false);
            canalWaterGo.GetComponent<MeshFilter>().sharedMesh = canalWaterMesh;
            MeshRenderer cwMr = canalWaterGo.GetComponent<MeshRenderer>();
            cwMr.sharedMaterial = waterMat;
            cwMr.shadowCastingMode = ShadowCastingMode.Off;

            // Dinding Batu Ashlar Halus di Sepanjang Tepi Kanal Pemukiman
            for (int i = 0; i < canalSpine.Length - 1; i++)
            {
                Vector2 a = canalSpine[i];
                Vector2 b = canalSpine[i + 1];
                float segLen = Vector2.Distance(a, b);
                Vector2 dir = (b - a).normalized;
                Vector2 right = new Vector2(dir.y, -dir.x);
                float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;

                int wallPieces = Mathf.Max(2, Mathf.CeilToInt(segLen / 1.6f));
                for (int w = 0; w < wallPieces; w++)
                {
                    Vector2 mid = Vector2.Lerp(a, b, (w + 0.5f) / wallPieces);
                    float my = WorldTerrainSampler.SampleHeight(mid.x, mid.y);
                    if (my < WorldTerrainSampler.WaterLevelY + 0.1f) continue;

                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector2 wallXZ = mid + right * (side * 0.72f);
                        GameObject curb = AddNoColPart(townRoot, PrimitiveType.Cube, $"CanalAshlarCurb_{i}_{w}_{side}",
                            new Vector3(wallXZ.x, my + 0.06f, wallXZ.y),
                            new Vector3(0.24f, 0.22f, (segLen / wallPieces) + 0.08f), p.warmStone, false);
                        curb.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    }
                }
            }

            // Air Terjun Mini Teras Batu di Hulu Kanal Pemukiman (17.2, 27.5) - Persis Gambar 4 & 6!
            float headY = WorldTerrainSampler.SampleHeight(17.2f, 27.5f);
            AddNoColPart(townRoot, PrimitiveType.Cube, "CanalHeadwaterWeirWall", new Vector3(17.2f, headY + 0.34f, 27.65f), new Vector3(1.86f, 0.72f, 0.48f), p.warmStone);
            Mesh miniWf = SaveMeshAsset("Settlement_CanalHeadWaterfall",
                BuildVerticalRibbonWaterfallMesh(new Vector3(17.2f, headY + 0.66f, 27.45f), new Vector3(17.2f, headY + 0.04f, 27.05f), 1.05f, 1.15f));
            GameObject miniWfGo = new GameObject("CanalMiniWaterfall", typeof(MeshFilter), typeof(MeshRenderer));
            miniWfGo.transform.SetParent(townRoot, false);
            miniWfGo.GetComponent<MeshFilter>().sharedMesh = miniWf;
            miniWfGo.GetComponent<MeshRenderer>().sharedMaterial = waterMat;

            // Jembatan Lengkung 1: Jembatan Batu Terakota & Panji Gantung di Alun-Alun Barat (17.2, 22.5) - Persis Gambar 1 & 2!
            Mesh archBridgeMesh = m.canalBridgeArch != null ? m.canalBridgeArch : ProceduralMeshBuilder.CreateArchedCanalBridgeMesh(4.20f, 1.92f, 0.58f, 0.26f);
            float br1Y = WorldTerrainSampler.SampleHeight(17.2f, 22.5f);
            GameObject stoneCanalBridge = AddCustomMeshPart(townRoot, "TownSquareTerracottaArchBridge", archBridgeMesh,
                new Vector3(17.2f, br1Y - 0.04f, 22.5f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.86f, 0.78f, 0.62f), archTerracotta);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    AddNoColPart(townRoot, PrimitiveType.Cube, $"BridgeBollard_{sx}_{sz}",
                        new Vector3(17.2f + sx * 1.18f, br1Y + 0.36f, 22.5f + sz * 0.78f), new Vector3(0.28f, 0.68f, 0.28f), p.warmStone);
                }
                AddNoColPart(townRoot, PrimitiveType.Cube, $"CanalHangingBanner_{sx}",
                    new Vector3(17.2f + sx * 0.35f, br1Y + 0.22f, 21.70f), new Vector3(0.20f, 0.62f, 0.04f), p.bannerCrimson);
            }

            // Jembatan Lengkung 2: Jembatan Kayu Lengkung di Distrik Pertanian (12.0, 11.5) - Persis Gambar 3!
            float br2Y = WorldTerrainSampler.SampleHeight(12.0f, 11.5f);
            AddCustomMeshPart(townRoot, "FarmTimberArchFootbridge", archBridgeMesh,
                new Vector3(12.0f, br2Y - 0.04f, 11.5f), Quaternion.Euler(0f, 90f, 0f), new Vector3(0.84f, 0.76f, 0.58f), warmOak);

            // 3. Lentera Jalanan Besi/Kayu, Pohon Topiary Bulat Pot Batu, Bangku Taman, & Tali Umbul-Umbul Alun-Alun (Gambar 5, 6, & 9!)
            Vector2[] lanternPosts =
            {
                new Vector2(22.2f, 22.2f), new Vector2(25.8f, 22.2f),
                new Vector2(22.2f, 25.8f), new Vector2(25.8f, 25.8f),
                new Vector2(24.0f, 15.6f), new Vector2(24.0f, 9.2f)
            };
            Mesh gardenBush = ProceduralMeshBuilder.CreateSmoothChamferedBoxMesh(new Vector3(0.48f, 0.44f, 0.48f), 0.18f);
            Mesh savedTopiaryCrown = SaveMeshAsset("Settlement_SmoothTopiarySphere", gardenBush);

            for (int lp = 0; lp < lanternPosts.Length; lp++)
            {
                Vector2 p2 = lanternPosts[lp];
                float ly = WorldTerrainSampler.SampleHeight(p2.x, p2.y);

                GameObject post = new GameObject($"TownLanternAndTopiary_{lp}");
                post.transform.SetParent(townRoot, false);
                post.transform.position = new Vector3(p2.x, ly, p2.y);

                AddNoColPart(post.transform, PrimitiveType.Cube, "StonePedestal", new Vector3(0f, 0.18f, 0f), new Vector3(0.32f, 0.36f, 0.32f), p.warmStone);
                AddNoColPart(post.transform, PrimitiveType.Cylinder, "OakLampPost", new Vector3(0f, 1.18f, 0f), new Vector3(0.09f, 0.92f, 0.09f), warmOak);
                AddNoColPart(post.transform, PrimitiveType.Cube, "LampCrossArm", new Vector3(0.18f, 1.98f, 0f), new Vector3(0.42f, 0.07f, 0.07f), warmOak);
                AddNoColPart(post.transform, PrimitiveType.Sphere, "WarmLanternGlobe", new Vector3(0.34f, 1.84f, 0f), new Vector3(0.20f, 0.24f, 0.20f), p.windowWarmGlow);

                // Pot Topiary Hijau Segar di Samping Tiang Alun-Alun
                AddNoColPart(post.transform, PrimitiveType.Cylinder, "PlanterPot", new Vector3(-0.38f, 0.14f, 0f), new Vector3(0.34f, 0.14f, 0.34f), p.warmStone);
                AddCustomMeshPart(post.transform, "TopiaryFoliage", savedTopiaryCrown, new Vector3(-0.38f, 0.46f, 0f), Quaternion.Euler(0f, lp * 35f, 0f), Vector3.one, p.foliageBright);
            }

            // Tali Umbul-Umbul Kain Melengkung di Atas Alun-Alun Kota (Festooned Bunting - Gambar 9!)
            BuildFestoonBuntingSpan(townRoot, new Vector3(22.2f, WorldTerrainSampler.SampleHeight(22.2f, 22.2f) + 2.02f, 22.2f),
                                              new Vector3(22.2f, WorldTerrainSampler.SampleHeight(22.2f, 25.8f) + 2.02f, 25.8f), p);
            BuildFestoonBuntingSpan(townRoot, new Vector3(25.8f, WorldTerrainSampler.SampleHeight(25.8f, 22.2f) + 2.02f, 22.2f),
                                              new Vector3(25.8f, WorldTerrainSampler.SampleHeight(25.8f, 25.8f) + 2.02f, 25.8f), p);
        }

        private static void BuildFestoonBuntingSpan(Transform parent, Vector3 a, Vector3 b, AethervalePrefabArchitect.PaletteMaterials p)
        {
            const int flags = 7;
            for (int i = 0; i < flags; i++)
            {
                float t = (i + 0.5f) / flags;
                float sag = Mathf.Sin(t * Mathf.PI) * 0.26f;
                Vector3 pos = Vector3.Lerp(a, b, t) + Vector3.down * sag;
                Material flagMat = (i % 3 == 0) ? p.bannerCrimson : ((i % 3 == 1) ? p.royalGold : p.sageStripedAwning);
                AddNoColPart(parent, PrimitiveType.Cube, $"PlazaPennant_{i}", pos, new Vector3(0.04f, 0.18f, 0.14f), flagMat, false);
            }
        }

        private static Mesh BuildTownCanalWaterMesh(Vector2[] spine, float width)
        {
            List<Vector3> verts = new List<Vector3>(120);
            List<Vector3> norms = new List<Vector3>(120);
            List<Vector4> uvs = new List<Vector4>(120);
            List<int> tris = new List<int>(240);

            float halfW = width * 0.5f;
            float distAccum = 0f;

            for (int i = 0; i < spine.Length; i++)
            {
                if (i > 0) distAccum += Vector2.Distance(spine[i - 1], spine[i]);
                Vector2 dir = (i < spine.Length - 1) ? (spine[i + 1] - spine[i]).normalized : (spine[i] - spine[i - 1]).normalized;
                Vector2 right = new Vector2(dir.y, -dir.x);

                float wy = Mathf.Max(WorldTerrainSampler.WaterLevelY + 0.01f, WorldTerrainSampler.SampleHeight(spine[i].x, spine[i].y) + 0.032f);
                verts.Add(new Vector3(spine[i].x - right.x * halfW, wy, spine[i].y - right.y * halfW));
                verts.Add(new Vector3(spine[i].x, wy, spine[i].y));
                verts.Add(new Vector3(spine[i].x + right.x * halfW, wy, spine[i].y + right.y * halfW));

                norms.Add(Vector3.up); norms.Add(Vector3.up); norms.Add(Vector3.up);
                uvs.Add(new Vector4(0f, distAccum * 0.25f, 0.22f, 0.85f));
                uvs.Add(new Vector4(0.5f, distAccum * 0.25f, 0.42f, 0.95f));
                uvs.Add(new Vector4(1f, distAccum * 0.25f, 0.22f, 0.85f));
            }

            for (int i = 0; i < spine.Length - 1; i++)
            {
                for (int c = 0; c < 2; c++)
                {
                    int i0 = i * 3 + c;
                    int i1 = i0 + 1;
                    int i2 = i0 + 3;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            Mesh m = new Mesh { name = "TownCanalWaterRibbon" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static void PlaceDetailedCountryHouse(
            Transform parent,
            Vector2 xz,
            float rotY,
            bool useSlateBlueRoof,
            AethervalePrefabArchitect.PaletteMaterials p,
            AethervalePrefabArchitect.SharedProceduralMeshes m)
        {
            float y = WorldTerrainSampler.SampleHeight(xz.x, xz.y);
            GameObject house = new GameObject($"CountryCompound_{Mathf.RoundToInt(xz.x)}_{Mathf.RoundToInt(xz.y)}");
            house.transform.SetParent(parent, false);
            house.transform.position = new Vector3(xz.x, y, xz.y);
            house.transform.rotation = Quaternion.Euler(0f, rotY, 0f);

            Material courtyardMat = p.courtyardFlagstone != null ? p.courtyardFlagstone : p.cobbleStone;
            Material warmOak = p.planedOak != null ? p.planedOak : p.darkTimber;

            // Pondasi batu penahan lereng ber-chamfer mulus + Pelataran Ubin Batu Flagstone (Gambar 6, 7, 8, & 9!)
            AddNoColPart(house.transform, PrimitiveType.Cube, "DeepStoneRetainingBase", new Vector3(0f, -0.78f, 0f), new Vector3(2.55f, 1.85f, 2.55f), p.warmStone);
            if (m.plinth3x3 != null)
            {
                AddCustomMeshPart(house.transform, "CompoundFlagstoneCourtyard", m.plinth3x3, new Vector3(0f, -0.02f, 0f), Quaternion.identity, new Vector3(0.92f, 0.90f, 0.92f), courtyardMat);
            }

            AddNoColPart(house.transform, PrimitiveType.Cube, "GroundTimberWall", new Vector3(-0.14f, 0.65f, 0.08f), new Vector3(1.88f, 0.96f, 1.86f), p.warmStone);
            AddNoColPart(house.transform, PrimitiveType.Cube, "JettiedUpperFloor", new Vector3(-0.14f, 1.44f, 0.08f), new Vector3(2.06f, 0.82f, 2.02f), p.creamPlaster);

            int roofVariant = Mathf.Abs(Mathf.RoundToInt(xz.x + xz.y)) % 4;
            Material roofMat = useSlateBlueRoof && p.slateBlueRoof != null
                ? p.slateBlueRoof
                : (roofVariant == 1 && p.pastelRoseRoof != null ? p.pastelRoseRoof : (roofVariant == 2 && p.ochreAmberRoof != null ? p.ochreAmberRoof : p.terracottaRoof));
            Material annexRoofMat = (!useSlateBlueRoof && p.slateBlueRoof != null) ? p.slateBlueRoof : p.terracottaDeep;

            AddCustomMeshPart(house.transform, "MainSmoothBellcastRoof", m.roofGable2x2, new Vector3(-0.14f, 1.84f, 0.08f), Quaternion.identity, new Vector3(1.22f, 1.28f, 1.22f), roofMat);
            AddNoColPart(house.transform, PrimitiveType.Cube, "SideLeanToAnnex", new Vector3(1.06f, 0.62f, 0.14f), new Vector3(0.92f, 0.88f, 1.32f), p.creamPlaster);
            AddCustomMeshPart(house.transform, "AnnexRoof", m.roofGableSmall, new Vector3(1.06f, 1.06f, 0.14f), Quaternion.identity, new Vector3(1.02f, 0.84f, 1.12f), annexRoofMat);

            if (m.storefrontAwningCompact != null)
            {
                Material awnMat = (roofVariant % 2 == 0 && p.sageStripedAwning != null) ? p.sageStripedAwning : (p.terracottaStripedAwning != null ? p.terracottaStripedAwning : warmOak);
                AddCustomMeshPart(house.transform, "PorchAwning", m.storefrontAwningCompact, new Vector3(-0.14f, 1.06f, -0.88f), Quaternion.identity, Vector3.one * 1.12f, awnMat);
            }

            AddNoColPart(house.transform, PrimitiveType.Cube, "UpperBalcony", new Vector3(-0.14f, 1.12f, -1.06f), new Vector3(1.12f, 0.08f, 0.34f), warmOak);
            AddNoColPart(house.transform, PrimitiveType.Cube, "ThickStoneChimney", new Vector3(-0.74f, 2.38f, 0.48f), new Vector3(0.36f, 1.45f, 0.36f), p.warmStone);
            AddNoColPart(house.transform, PrimitiveType.Cube, "LeadedWin", new Vector3(-0.14f, 1.48f, -0.95f), new Vector3(0.42f, 0.38f, 0.05f), p.windowWarmGlow);
        }

        #endregion

        #region 15-Reference-Sheet Iconic Landmarks (Runic Stele Shrines, Crystal Emerald Cove & Sky-Pillar Waterfall Island)

        private static void BuildCarvedRunicMonoliths(
            Transform envRoot,
            AethervalePrefabArchitect.PaletteMaterials p,
            Mesh runicSteleMesh,
            Mesh[] columnarCliffs,
            Mesh[] stuntedOaks,
            Mesh wildGrassFanMesh)
        {
            Transform shrinesRoot = new GameObject("CarvedRunicMonolithShrines").transform;
            shrinesRoot.SetParent(envRoot, false);

            Vector2[] monolithSites =
            {
                new Vector2(15.5f, -14.5f),   // Gerbang Selatan Kota (langsung terlihat dari dekat desa!)
                new Vector2(54.0f, 64.0f),    // Tikungan Switchback Bukit Kincir Angin
                new Vector2(-24.0f, 56.0f),   // Jalur Menuju Gua Kristal
                new Vector2(88.0f, -22.0f),   // Tebing Pengawas Teluk Zamrud
                new Vector2(62.0f, 18.0f),    // Padang Rumput Timur Kota
                new Vector2(136.0f, 208.0f),  // Puncak Danau Zamrud Utara
                new Vector2(214.0f, 130.0f),  // Gerbang Mesa Emas Timur
                new Vector2(-158.0f, -54.0f), // Lembah Maple Barat
                new Vector2(-172.0f, 198.0f), // Dataran Tinggi Cyan Barat Laut
                new Vector2(-58.0f, 128.0f)   // Bibir Ngarai Air Terjun
            };

            Material grassMat = p.wildGrassCutout != null ? p.wildGrassCutout : p.foliageBright;

            for (int i = 0; i < monolithSites.Length; i++)
            {
                Vector2 xz = monolithSites[i];
                float y = WorldTerrainSampler.SampleHeight(xz.x, xz.y);
                if (y < WorldTerrainSampler.WaterLevelY + 0.3f) continue;

                GameObject shrine = new GameObject($"RunicMonolithStele_{i + 1}");
                shrine.transform.SetParent(shrinesRoot, false);
                shrine.transform.position = new Vector3(xz.x, y - 0.08f, xz.y);
                shrine.transform.rotation = Quaternion.Euler(0f, i * 37f - 28f, 0f);

                // Monolit Waystone Berukir Rune Full PBR Hunyuan3D-2.1 (fallback ke procedural jika GLB belum ada)
                GameObject pbrWaystone = InstantiateGroundedGlb(
                    Bg3WaystoneGlbPath, shrine.transform, "Hero_BG3_RunicWaystone",
                    shrine.transform.position, i * 37f - 28f, 4.4f, 0.14f, addCollider: false);
                if (pbrWaystone == null)
                {
                    AddNoColPart(shrine.transform, PrimitiveType.Cylinder, "SandStoneApron", new Vector3(0f, 0.08f, 0f), new Vector3(4.2f, 0.05f, 3.8f), p.dirtPath, false);
                    GameObject steleGo = new GameObject("CarvedRunicStele", typeof(MeshFilter), typeof(MeshRenderer));
                    steleGo.transform.SetParent(shrine.transform, false);
                    steleGo.transform.localPosition = new Vector3(0f, 0f, 0f);
                    steleGo.transform.localRotation = Quaternion.Euler(-2.5f, 0f, 1.8f);
                    steleGo.GetComponent<MeshFilter>().sharedMesh = runicSteleMesh;
                    steleGo.GetComponent<MeshRenderer>().sharedMaterials = new[] { p.slateStone, p.aetherCyanGlow };
                }
                else if (i < 4)
                {
                    // Cahaya lentera hangat pada 4 waystone terdekat dari desa & teluk (ringan di Forward+)
                    GameObject lampGo = new GameObject("WaystoneLanternLight");
                    lampGo.transform.SetParent(shrine.transform, false);
                    lampGo.transform.localPosition = new Vector3(0.55f, 2.5f, 0.2f);
                    Light l = lampGo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1.0f, 0.72f, 0.36f, 1f);
                    l.intensity = 6.5f;
                    l.range = 10.5f;
                    l.shadows = LightShadows.None;
                }

                if (columnarCliffs != null && columnarCliffs.Length > 0)
                {
                    GameObject baseRockL = new GameObject("BaseRockLeft", typeof(MeshFilter), typeof(MeshRenderer));
                    baseRockL.transform.SetParent(shrine.transform, false);
                    baseRockL.transform.localPosition = new Vector3(-1.15f, -0.10f, 0.25f);
                    baseRockL.transform.localScale = new Vector3(0.75f, 0.62f, 0.75f);
                    baseRockL.GetComponent<MeshFilter>().sharedMesh = columnarCliffs[i % columnarCliffs.Length];
                    baseRockL.GetComponent<MeshRenderer>().sharedMaterials = new[] { p.slateStone, p.grassHillLight };

                    GameObject baseRockR = new GameObject("BaseRockRight", typeof(MeshFilter), typeof(MeshRenderer));
                    baseRockR.transform.SetParent(shrine.transform, false);
                    baseRockR.transform.localPosition = new Vector3(1.10f, -0.12f, -0.20f);
                    baseRockR.transform.localRotation = Quaternion.Euler(0f, 118f, 0f);
                    baseRockR.transform.localScale = new Vector3(0.68f, 0.52f, 0.68f);
                    baseRockR.GetComponent<MeshFilter>().sharedMesh = columnarCliffs[(i + 1) % columnarCliffs.Length];
                    baseRockR.GetComponent<MeshRenderer>().sharedMaterials = new[] { p.cobbleStone, p.grassHillLight };
                }

                // Pohon Stunted Oak pengapit & rumpun bunga liar kuning di kaki monolit (Persis komposisi Sheet 6!)
                if (stuntedOaks != null && stuntedOaks.Length > 0)
                {
                    GameObject guardTree = new GameObject("FramingStuntedOak", typeof(MeshFilter), typeof(MeshRenderer));
                    guardTree.transform.SetParent(shrine.transform, false);
                    guardTree.transform.localPosition = new Vector3(-1.95f, 0f, -0.65f);
                    guardTree.transform.localRotation = Quaternion.Euler(0f, 42f + i * 25f, 0f);
                    guardTree.transform.localScale = Vector3.one * 0.92f;
                    guardTree.GetComponent<MeshFilter>().sharedMesh = stuntedOaks[i % stuntedOaks.Length];
                    Material leafM = (i % 3 == 0 && p.windBlessedCyanFoliage != null) ? p.windBlessedCyanFoliage : p.foliageBright;
                    Material barkM = (i % 2 == 0 && p.birchBark != null) ? p.birchBark : p.darkTimber;
                    guardTree.GetComponent<MeshRenderer>().sharedMaterials = new[] { barkM, leafM };
                }

                if (wildGrassFanMesh != null)
                {
                    AddCustomMeshPart(shrine.transform, "ShrineGrassFront", wildGrassFanMesh, new Vector3(0.85f, 0.04f, 0.92f), Quaternion.Euler(0f, 25f, 0f), Vector3.one * 0.95f, grassMat);
                    AddCustomMeshPart(shrine.transform, "ShrineGrassBack", wildGrassFanMesh, new Vector3(-0.92f, 0.04f, 0.78f), Quaternion.Euler(0f, 145f, 0f), Vector3.one * 0.85f, grassMat);
                }
            }
        }

        private static void BuildEmeraldCoveLagoon(
            Transform envRoot,
            Material waterMat,
            AethervalePrefabArchitect.PaletteMaterials p,
            Mesh[] columnarCliffs,
            Mesh[] boulders,
            Mesh[] oaks,
            Mesh wildGrassFanMesh)
        {
            Transform coveRoot = new GameObject("CrystalEmeraldCanyonCove_Sheets13_14").transform;
            coveRoot.SetParent(envRoot, false);

            Vector2 center = WorldTerrainSampler.EmeraldCoveGorgeCenter; // (114, -34)
            Material lichenMat = p.orangeLichenRock != null ? p.orangeLichenRock : p.warmStone;
            Material grassMat = p.wildGrassCutout != null ? p.wildGrassCutout : p.foliageBright;
            Material birchBark = p.birchBark != null ? p.birchBark : p.darkTimber;

            // 1. Dinding Tebing Kapur Vertikal Pengapit Ngarai Laut & Pohon Birch Putih Menggantung (Sheets 13 & 14!)
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 7; k++)
                {
                    float t = k / 6f;
                    float wx = Mathf.Lerp(center.x - 18f, center.x + 22f, t);
                    float wz = center.y + side * Mathf.Lerp(10.5f, 15.5f, Mathf.Sin(t * Mathf.PI));
                    float wy = WorldTerrainSampler.SampleHeight(wx, wz);

                    float cliffBaseY = Mathf.Clamp(wy - 0.6f, -0.8f, 0.5f);
                    GameObject gorgeWall = new GameObject($"EmeraldGorgeCliff_{side}_{k}", typeof(MeshFilter), typeof(MeshRenderer));
                    gorgeWall.transform.SetParent(coveRoot, false);
                    gorgeWall.transform.position = new Vector3(wx, cliffBaseY, wz);
                    gorgeWall.transform.rotation = Quaternion.Euler(0f, k * 53f + side * 30f, 0f);
                    float wScale = Mathf.Lerp(2.1f, 3.1f, Mathf.Sin(t * Mathf.PI * 0.85f + 0.15f));
                    float hScale = Mathf.Lerp(2.4f, 4.2f, Mathf.Sin(t * Mathf.PI * 0.8f + 0.2f));
                    gorgeWall.transform.localScale = new Vector3(wScale, hScale, wScale);

                    Mesh cliffM = columnarCliffs[(k + (side > 0 ? 1 : 0)) % columnarCliffs.Length];
                    gorgeWall.GetComponent<MeshFilter>().sharedMesh = cliffM;
                    gorgeWall.GetComponent<MeshRenderer>().sharedMaterials = new[] { (k % 2 == 0) ? p.warmStone : p.cobbleStone, p.grassHillLight };

                    // Pohon Birch Putih condong di atas tebing ngarai zamrud (Persis gambar 13 & 14!)
                    if (k % 2 == 1 && oaks != null && oaks.Length > 0)
                    {
                        GameObject birch = new GameObject($"OverhangingBirch_{side}_{k}", typeof(MeshFilter), typeof(MeshRenderer));
                        birch.transform.SetParent(coveRoot, false);
                        birch.transform.position = new Vector3(wx - side * 1.4f, Mathf.Max(cliffBaseY, 0.2f) + hScale * 1.65f, wz - side * 1.8f);
                        birch.transform.rotation = Quaternion.Euler(side * -14f, k * 67f, side * 10f);
                        birch.transform.localScale = Vector3.one * 1.18f;
                        birch.GetComponent<MeshFilter>().sharedMesh = oaks[k % oaks.Length];
                        birch.GetComponent<MeshRenderer>().sharedMaterials = new[] { birchBark, (k % 3 == 0) ? p.foliageMid : p.foliageBright };
                    }
                }
            }

            // 2. Air Terjun Pita Ngarai Kapur Jatuh dari Kolam Mata Air Bukit (Y=10.35m) ke Teluk Zamrud!
            Vector3 wfTop = new Vector3(center.x + 2.0f, 10.35f, center.y + 13.8f);
            Vector3 wfBot = new Vector3(center.x + 1.5f, WorldTerrainSampler.WaterLevelY - 0.05f, center.y + 7.2f);
            Mesh coveWfMesh = SaveMeshAsset("Waterfall_EmeraldCoveRibbon", BuildVerticalRibbonWaterfallMesh(wfTop, wfBot, 2.3f, 1.4f));
            GameObject coveWfGo = new GameObject("EmeraldCoveWaterfall", typeof(MeshFilter), typeof(MeshRenderer));
            coveWfGo.transform.SetParent(coveRoot, false);
            coveWfGo.GetComponent<MeshFilter>().sharedMesh = coveWfMesh;
            MeshRenderer wfMr = coveWfGo.GetComponent<MeshRenderer>();
            wfMr.sharedMaterial = waterMat;
            wfMr.shadowCastingMode = ShadowCastingMode.Off;

            // 3. Batu Karang Pantai Berlumut Oranye & Batu Dasar Sungai Bawah Air Jernih (Sheets 13 & 14!)
            Random.State prev = Random.state;
            Random.InitState(13142026);
            for (int b = 0; b < 22; b++)
            {
                float ang = (b / 22f) * Mathf.PI * 2f;
                bool submerged = b < 12;
                float rad = submerged ? Random.Range(1.5f, 8.2f) : Random.Range(8.8f, 14.5f);
                float bx = center.x + Mathf.Cos(ang) * rad * 1.25f;
                float bz = center.y + Mathf.Sin(ang) * rad * 0.78f;
                float by = submerged
                    ? WorldTerrainSampler.WaterLevelY - Random.Range(0.28f, 0.72f)
                    : Mathf.Max(WorldTerrainSampler.WaterLevelY - 0.08f, WorldTerrainSampler.SampleHeight(bx, bz) - 0.08f);

                GameObject stone = new GameObject(submerged ? $"SubmergedEmeraldBoulder_{b}" : $"OrangeLichenShoreRock_{b}", typeof(MeshFilter), typeof(MeshRenderer));
                stone.transform.SetParent(coveRoot, false);
                stone.transform.position = new Vector3(bx, by, bz);
                stone.transform.rotation = Quaternion.Euler(Random.Range(-10f, 10f), Random.Range(0f, 360f), Random.Range(-10f, 10f));
                float s = submerged ? Random.Range(0.75f, 1.65f) : Random.Range(0.85f, 1.80f);
                stone.transform.localScale = new Vector3(s * 1.2f, s * (submerged ? 0.55f : 0.85f), s);
                stone.GetComponent<MeshFilter>().sharedMesh = boulders[b % boulders.Length];
                stone.GetComponent<MeshRenderer>().sharedMaterial = submerged
                    ? ((b % 2 == 0) ? p.grassHillDeep : p.slateStone)
                    : ((b % 3 == 0) ? p.warmStone : lichenMat);

                if (!submerged && wildGrassFanMesh != null && b % 2 == 0)
                {
                    AddCustomMeshPart(stone.transform, "ShoreGrass", wildGrassFanMesh, new Vector3(0f, 0.42f, 0f), Quaternion.identity, Vector3.one * 0.65f, grassMat);
                }
            }
            Random.state = prev;
        }

        private static void BuildSkyPillarWaterfallIsland(
            Transform envRoot,
            Material waterMat,
            AethervalePrefabArchitect.PaletteMaterials p,
            Mesh[] columnarCliffs,
            Mesh[] spruces,
            Mesh[] stuntedOaks,
            Mesh wildGrassFanMesh)
        {
            Transform islandRoot = new GameObject("SkyPillarWaterfallIsland_Concept3").transform;
            islandRoot.SetParent(envRoot, false);

            Vector2 c = WorldTerrainSampler.SkyPillarWaterfallIsland; // (198, -118)
            Material grassMat = p.wildGrassCutout != null ? p.wildGrassCutout : p.foliageBright;
            Material lichenMat = p.orangeLichenRock != null ? p.orangeLichenRock : p.warmStone;

            // 1. Menara Monolit Kapur Beralur Vertikal 46m Menjulang dari Pulau Samudra (Referensi Sheet 12 "Concept 3"!)
            Mesh skyPillarMesh = SaveMeshAsset("Landmark3D_FlutedSkyPillarSpire", CreateFlutedSkyPillarMesh(991, 13.8f, 46.5f));
            GameObject mainSpire = new GameObject("FlutedLimestoneSkyPillar", typeof(MeshFilter), typeof(MeshRenderer));
            mainSpire.transform.SetParent(islandRoot, false);
            mainSpire.transform.position = new Vector3(c.x, -0.8f, c.y);
            mainSpire.GetComponent<MeshFilter>().sharedMesh = skyPillarMesh;
            mainSpire.GetComponent<MeshRenderer>().sharedMaterials = new[] { p.warmStone, p.grassHillLight };

            // Pilar-pilar batu bahu pendamping & karang pantai di sekeliling kaki pulau
            for (int i = 0; i < 10; i++)
            {
                float a = (i / 10f) * Mathf.PI * 2f;
                float dist = (i % 2 == 0) ? 13.5f : 19.5f;
                Vector3 pos = new Vector3(c.x + Mathf.Cos(a) * dist, -0.5f, c.y + Mathf.Sin(a) * dist);
                GameObject buttress = new GameObject($"IslandSeaButtress_{i}", typeof(MeshFilter), typeof(MeshRenderer));
                buttress.transform.SetParent(islandRoot, false);
                buttress.transform.position = pos;
                buttress.transform.rotation = Quaternion.Euler(0f, i * 36f, 0f);
                float hMult = (i % 2 == 0) ? 4.8f : 1.85f;
                float wMult = (i % 2 == 0) ? 2.4f : 1.75f;
                buttress.transform.localScale = new Vector3(wMult, hMult, wMult);
                buttress.GetComponent<MeshFilter>().sharedMesh = columnarCliffs[i % columnarCliffs.Length];
                Material rockM = (i % 3 == 0) ? lichenMat : p.warmStone;
                buttress.GetComponent<MeshRenderer>().sharedMaterials = new[] { rockM, p.grassHillLight };
            }

            // 2. Mahkota Hutan Rimbun di Puncak Monolit (Y ~ 45.7m) & Sabuk Hutan Kaki Pulau (Persis Sheet 12!)
            for (int t = 0; t < 14; t++)
            {
                float ang = (t / 14f) * Mathf.PI * 2f + 0.2f;
                float r = (t % 3) * 3.1f + 1.8f;
                Vector3 crownPos = new Vector3(c.x + Mathf.Cos(ang) * r, 45.4f, c.y + Mathf.Sin(ang) * r);

                GameObject summitTree = new GameObject($"SummitCrownTree_{t}", typeof(MeshFilter), typeof(MeshRenderer));
                summitTree.transform.SetParent(islandRoot, false);
                summitTree.transform.position = crownPos;
                summitTree.transform.rotation = Quaternion.Euler(0f, t * 51f, 0f);
                summitTree.transform.localScale = Vector3.one * ((t % 2 == 0) ? 1.25f : 1.05f);
                bool usePine = t % 2 == 0 && spruces != null && spruces.Length > 0;
                summitTree.GetComponent<MeshFilter>().sharedMesh = usePine ? spruces[t % spruces.Length] : stuntedOaks[t % stuntedOaks.Length];
                summitTree.GetComponent<MeshRenderer>().sharedMaterials = new[]
                {
                    p.darkTimber,
                    usePine ? (p.pineNeedleDeep != null ? p.pineNeedleDeep : p.foliageDeep) : p.foliageBright
                };
            }

            for (int b = 0; b < 16; b++)
            {
                float ang = (b / 16f) * Mathf.PI * 2f;
                float rad = 16.5f + (b % 3) * 2.8f;
                float tx = c.x + Mathf.Cos(ang) * rad;
                float tz = c.y + Mathf.Sin(ang) * rad;
                float ty = Mathf.Max(0.25f, WorldTerrainSampler.SampleHeight(tx, tz));

                GameObject baseTree = new GameObject($"IslandBaseTree_{b}", typeof(MeshFilter), typeof(MeshRenderer));
                baseTree.transform.SetParent(islandRoot, false);
                baseTree.transform.position = new Vector3(tx, ty - 0.1f, tz);
                baseTree.transform.rotation = Quaternion.Euler(0f, b * 43f, 0f);
                baseTree.transform.localScale = Vector3.one * 1.18f;
                baseTree.GetComponent<MeshFilter>().sharedMesh = stuntedOaks[b % stuntedOaks.Length];
                baseTree.GetComponent<MeshRenderer>().sharedMaterials = new[] { p.darkTimber, (b % 2 == 0) ? p.foliageMid : p.foliageBright };

                if (wildGrassFanMesh != null && b % 2 == 0)
                {
                    AddCustomMeshPart(islandRoot, $"IslandShoreTuft_{b}", wildGrassFanMesh, new Vector3(tx, ty, tz), Quaternion.Euler(0f, b * 29f, 0f), Vector3.one * 1.15f, grassMat);
                }
            }

            // 3. Pita Air Terjun Perak Menjulang 45 Meter Jatuh dari Puncak Monolit ke Laut!
            Vector3 topSpring = new Vector3(c.x - 9.8f, 45.2f, c.y + 6.8f);
            Vector3 seaPlunge = new Vector3(c.x - 16.5f, WorldTerrainSampler.WaterLevelY - 0.05f, c.y + 11.4f);
            Mesh skyWfMesh = SaveMeshAsset("Waterfall_SkyPillarRibbon45m", BuildVerticalRibbonWaterfallMesh(topSpring, seaPlunge, 2.8f, 4.2f));
            GameObject skyWfGo = new GameObject("SkyPillarCascadingRibbon", typeof(MeshFilter), typeof(MeshRenderer));
            skyWfGo.transform.SetParent(islandRoot, false);
            skyWfGo.GetComponent<MeshFilter>().sharedMesh = skyWfMesh;
            MeshRenderer skyWfMr = skyWfGo.GetComponent<MeshRenderer>();
            skyWfMr.sharedMaterial = waterMat;
            skyWfMr.shadowCastingMode = ShadowCastingMode.Off;

            // Cincin Buih Jatuhan Air Terjun di Laut & Kapal Layar Kecil Penjelajah (Skala Sinematik Sheet 12!)
            AddNoColPart(islandRoot, PrimitiveType.Cylinder, "OceanWaterfallFoamRing",
                new Vector3(seaPlunge.x, WorldTerrainSampler.WaterLevelY + 0.03f, seaPlunge.z),
                new Vector3(7.8f, 0.03f, 7.8f), p.sailCanvas, false);

            Transform boat = new GameObject("ExplorerSkiffBoat").transform;
            boat.SetParent(islandRoot, false);
            boat.position = new Vector3(c.x - 31f, WorldTerrainSampler.WaterLevelY + 0.06f, c.y + 22f);
            boat.rotation = Quaternion.Euler(0f, 128f, 0f);
            AddNoColPart(boat, PrimitiveType.Cube, "Hull", new Vector3(0f, 0.18f, 0f), new Vector3(1.05f, 0.36f, 2.85f), p.darkTimber);
            AddNoColPart(boat, PrimitiveType.Cylinder, "Mast", new Vector3(0f, 1.35f, 0.15f), new Vector3(0.08f, 1.25f, 0.08f), p.darkTimber);
            AddNoColPart(boat, PrimitiveType.Cube, "LateenSail", new Vector3(0.06f, 1.55f, 0.10f), new Vector3(0.06f, 1.55f, 1.35f), p.sailCanvas);
        }

        private static Mesh BuildVerticalRibbonWaterfallMesh(Vector3 topCenter, Vector3 bottomCenter, float topWidth, float bottomWidth)
        {
            const int vSteps = 20;
            const int hSteps = 4;

            List<Vector3> verts = new List<Vector3>((vSteps + 1) * (hSteps + 1));
            List<Vector3> norms = new List<Vector3>((vSteps + 1) * (hSteps + 1));
            List<Vector4> uvs = new List<Vector4>((vSteps + 1) * (hSteps + 1));
            List<int> tris = new List<int>(vSteps * hSteps * 6);

            Vector3 planarDir = new Vector3(bottomCenter.x - topCenter.x, 0f, bottomCenter.z - topCenter.z);
            if (planarDir.sqrMagnitude < 0.001f) planarDir = Vector3.back;
            planarDir.Normalize();
            Vector3 right = new Vector3(-planarDir.z, 0f, planarDir.x);

            for (int v = 0; v <= vSteps; v++)
            {
                float t = v / (float)vSteps;
                // Parabolic gravity drop curve with slight ledge outward arc
                float arcOut = Mathf.Sin(t * Mathf.PI) * 1.35f;
                Vector3 rowCenter = new Vector3(
                    Mathf.Lerp(topCenter.x, bottomCenter.x, t) + planarDir.x * arcOut,
                    Mathf.Lerp(topCenter.y, bottomCenter.y, t * t * 0.35f + t * 0.65f),
                    Mathf.Lerp(topCenter.z, bottomCenter.z, t) + planarDir.z * arcOut);

                float halfW = Mathf.Lerp(topWidth, bottomWidth, t) * 0.5f;
                Vector3 rowNormal = (planarDir * 0.88f + Vector3.up * 0.46f).normalized;

                for (int h = 0; h <= hSteps; h++)
                {
                    float u = h / (float)hSteps;
                    float centered = u * 2f - 1f;
                    Vector3 pos = rowCenter + right * (centered * halfW) + planarDir * ((1f - centered * centered) * 0.28f);
                    verts.Add(pos);
                    norms.Add(rowNormal);
                    // uv.w = 1.65f triggers bright foaming white waterfall stream in AethervaleWater.shader!
                    uvs.Add(new Vector4(u, t * 6.5f, 0.35f, 1.65f));
                }
            }

            int stride = hSteps + 1;
            for (int v = 0; v < vSteps; v++)
            {
                for (int h = 0; h < hSteps; h++)
                {
                    int i0 = v * stride + h;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    // Double-sided so visible from all isometric camera angles!
                    tris.Add(i0); tris.Add(i1); tris.Add(i2);
                    tris.Add(i1); tris.Add(i3); tris.Add(i2);
                }
            }

            Mesh m = new Mesh { name = "VerticalRibbonWaterfall" };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateColumnarCliffClusterMesh(int seed, float radius, float height, bool includeGrassCap)
        {
            Random.State prev = Random.state;
            Random.InitState(seed);

            List<Vector3> verts = new List<Vector3>(1200);
            List<Vector3> norms = new List<Vector3>(1200);
            List<Vector2> uvs = new List<Vector2>(1200);
            List<int> rockTris = new List<int>(1800);
            List<int> capTris = new List<int>(420);

            // Kolom utama tengah + 6 kolom tebing bertingkat di sekelilingnya + batu talus kecil di kaki (Sheets 1, 7, 10, 11!)
            int columns = 7;
            for (int c = 0; c < columns; c++)
            {
                float ang = c == 0 ? 0f : ((c - 1) / (float)(columns - 1)) * Mathf.PI * 2f + Random.Range(-0.28f, 0.28f);
                float dist = c == 0 ? 0f : radius * Random.Range(0.36f, 0.68f);
                float colH = c == 0 ? height : height * Random.Range(0.38f, 0.84f);
                float colR = c == 0 ? radius * 0.48f : radius * Random.Range(0.28f, 0.44f);
                Vector3 baseCenter = new Vector3(Mathf.Cos(ang) * dist, -0.25f, Mathf.Sin(ang) * dist);

                int sides = Random.Range(5, 8);
                AddFlatShadedPolygonalPrism(verts, norms, uvs, rockTris, baseCenter, colR * 1.12f, colR * 0.90f, colH, sides, seed + c * 19);

                if (includeGrassCap && colH > height * 0.48f)
                {
                    Vector3 capBase = baseCenter + Vector3.up * (colH - 0.04f);
                    AddFlatShadedPolygonalPrism(verts, norms, uvs, capTris, capBase, colR * 0.94f, colR * 0.82f, 0.16f, sides, seed + c * 31);
                }
            }

            // Pecahan batu talus kecil di kaki tumpukan batu (Sheet 1 & Sheet 10!)
            for (int t = 0; t < 6; t++)
            {
                float ta = (t / 6f) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                float td = radius * Random.Range(0.72f, 0.98f);
                Vector3 talusPos = new Vector3(Mathf.Cos(ta) * td, -0.18f, Mathf.Sin(ta) * td);
                AddFlatShadedPolygonalPrism(verts, norms, uvs, rockTris, talusPos, radius * 0.20f, radius * 0.14f, height * Random.Range(0.14f, 0.26f), 5, seed + 200 + t);
            }

            Random.state = prev;
            Mesh m = new Mesh { name = $"ColumnarCliffCluster_{seed}" };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetUVs(0, uvs);
            if (includeGrassCap && capTris.Count > 0)
            {
                m.subMeshCount = 2;
                m.SetTriangles(rockTris, 0);
                m.SetTriangles(capTris, 1);
            }
            else
            {
                m.subMeshCount = 1;
                m.SetTriangles(rockTris, 0);
            }
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateSteppedPancakeSlabMesh(int seed)
        {
            Random.State prev = Random.state;
            Random.InitState(seed);

            List<Vector3> verts = new List<Vector3>(520);
            List<Vector3> norms = new List<Vector3>(520);
            List<Vector2> uvs = new List<Vector2>(520);
            List<int> tris = new List<int>(780);

            // Lempeng batu pasir pipih bertumpuk seperti pancake (Sheet 9b kanan bawah!)
            float curY = -0.08f;
            for (int s = 0; s < 4; s++)
            {
                float r = Mathf.Lerp(1.35f, 0.62f, s / 3f);
                float slabH = Random.Range(0.16f, 0.24f);
                Vector2 offset = Random.insideUnitCircle * 0.24f;
                AddFlatShadedPolygonalPrism(verts, norms, uvs, tris, new Vector3(offset.x, curY, offset.y), r, r * 0.92f, slabH, 7, seed + s * 29);
                curY += slabH * 0.85f;
            }

            Random.state = prev;
            Mesh m = new Mesh { name = $"SteppedPancakeSlabs_{seed}" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static void AddFlatShadedPolygonalPrism(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 bottomCenter,
            float bottomRadius,
            float topRadius,
            float height,
            int sides,
            int seed)
        {
            Vector3[] botRing = new Vector3[sides];
            Vector3[] topRing = new Vector3[sides];
            Vector2 topLean = new Vector2(Mathf.Sin(seed * 1.7f), Mathf.Cos(seed * 2.3f)) * (bottomRadius * 0.08f);

            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f + (seed % 7) * 0.21f;
                float jitter = 0.82f + 0.34f * Mathf.PerlinNoise(Mathf.Cos(a) * 1.6f + seed, Mathf.Sin(a) * 1.6f);
                float sx = 1.12f;
                float sz = 0.90f;
                botRing[i] = bottomCenter + new Vector3(Mathf.Cos(a) * bottomRadius * jitter * sx, 0f, Mathf.Sin(a) * bottomRadius * jitter * sz);

                float topJitter = jitter * (0.94f + 0.12f * Mathf.Sin(i * 2.1f + seed));
                float topY = height + (Mathf.PerlinNoise(i * 1.3f + seed, 4.2f) - 0.5f) * (height * 0.08f);
                topRing[i] = bottomCenter + new Vector3(topLean.x + Mathf.Cos(a) * topRadius * topJitter * sx, topY, topLean.y + Mathf.Sin(a) * topRadius * topJitter * sz);
            }

            // Dinding vertikal flat-shaded (tiap sisi memiliki normal tajam tersendiri agar siluet kotak-kotak tebing EV Ganin tegas!)
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                Vector3 b0 = botRing[i];
                Vector3 b1 = botRing[next];
                Vector3 t1 = topRing[next];
                Vector3 t0 = topRing[i];

                Vector3 faceN = Vector3.Cross(t0 - b0, b1 - b0).normalized;
                int vIdx = verts.Count;
                verts.Add(b0); verts.Add(b1); verts.Add(t1); verts.Add(t0);
                norms.Add(faceN); norms.Add(faceN); norms.Add(faceN); norms.Add(faceN);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(1f, height * 0.4f)); uvs.Add(new Vector2(0f, height * 0.4f));

                tris.Add(vIdx + 0); tris.Add(vIdx + 2); tris.Add(vIdx + 1);
                tris.Add(vIdx + 0); tris.Add(vIdx + 3); tris.Add(vIdx + 2);
            }

            // Tutup atas datar (Ledge Top)
            Vector3 topCenter = bottomCenter + new Vector3(topLean.x, height * 1.02f, topLean.y);
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                Vector3 a = topCenter;
                Vector3 b = topRing[next];
                Vector3 c = topRing[i];
                Vector3 fn = Vector3.Cross(b - a, c - a).normalized;
                if (fn.y < 0f) fn = -fn;

                int vIdx = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                norms.Add(fn); norms.Add(fn); norms.Add(fn);
                uvs.Add(new Vector2(a.x, a.z) * 0.35f);
                uvs.Add(new Vector2(b.x, b.z) * 0.35f);
                uvs.Add(new Vector2(c.x, c.z) * 0.35f);
                tris.Add(vIdx + 0); tris.Add(vIdx + 1); tris.Add(vIdx + 2);
            }
        }

        private static Mesh CreateStuntedOakMesh(int seed, float height, float crownSpread)
        {
            Random.State prev = Random.state;
            Random.InitState(seed);

            List<Vector3> verts = new List<Vector3>(2400);
            List<Vector3> norms = new List<Vector3>(2400);
            List<Vector2> uvs = new List<Vector2>(2400);
            List<Vector2> uv1 = new List<Vector2>(2400);
            List<int> barkTris = new List<int>(1100);
            List<int> leafTris = new List<int>(2600);

            // Batang berotot pendek miring + 7 akar besar menjalar mencengkeram tanah/batu (Referensi Sheet 8 "Stunted Oak"!)
            Vector3 leanDir = new Vector3(Random.Range(-0.45f, 0.45f), 0f, Random.Range(-0.45f, 0.45f));
            Vector3 trunkKnee = leanDir * 0.55f + Vector3.up * (height * 0.24f);
            Vector3 trunkTop = leanDir * 0.92f + Vector3.up * (height * 0.48f);
            Vector3 crownCenter = trunkTop + Vector3.up * (height * 0.24f);

            AddTaperedTube(verts, norms, uvs, uv1, barkTris, new Vector3(0f, -0.25f, 0f), trunkKnee, 0.42f, 0.30f, 9, 4, seed * 0.23f);
            AddTaperedTube(verts, norms, uvs, uv1, barkTris, trunkKnee, trunkTop, 0.31f, 0.21f, 8, 4, seed * 0.41f);

            for (int r = 0; r < 7; r++)
            {
                float ra = (r / 7f) * Mathf.PI * 2f + Random.Range(-0.18f, 0.18f);
                float rootReach = Random.Range(0.88f, 1.28f);
                Vector3 rootHigh = new Vector3(Mathf.Cos(ra) * 0.28f, height * 0.16f, Mathf.Sin(ra) * 0.28f);
                Vector3 rootArch = new Vector3(Mathf.Cos(ra) * (rootReach * 0.58f), 0.14f, Mathf.Sin(ra) * (rootReach * 0.58f));
                Vector3 rootTip = new Vector3(Mathf.Cos(ra) * rootReach, -0.26f, Mathf.Sin(ra) * rootReach);
                AddTaperedTube(verts, norms, uvs, uv1, barkTris, rootHigh, rootArch, 0.16f, 0.11f, 6, 3, seed + r * 13f);
                AddTaperedTube(verts, norms, uvs, uv1, barkTris, rootArch, rootTip, 0.11f, 0.045f, 5, 2, seed + r * 29f);
            }

            const int gnarledBoughs = 5;
            for (int b = 0; b < gnarledBoughs; b++)
            {
                float ang = (b / (float)gnarledBoughs) * Mathf.PI * 2f + Random.Range(-0.22f, 0.22f);
                float reach = crownSpread * Random.Range(0.58f, 0.86f);
                Vector3 bMid = trunkTop + new Vector3(Mathf.Cos(ang) * (reach * 0.5f), height * 0.14f, Mathf.Sin(ang) * (reach * 0.5f));
                Vector3 bEnd = trunkTop + new Vector3(Mathf.Cos(ang) * reach, height * Random.Range(0.18f, 0.36f), Mathf.Sin(ang) * reach);

                AddTaperedTube(verts, norms, uvs, uv1, barkTris, trunkTop - Vector3.up * 0.08f, bMid, 0.17f, 0.10f, 6, 3, seed + b * 19f);
                AddTaperedTube(verts, norms, uvs, uv1, barkTris, bMid, bEnd, 0.10f, 0.045f, 5, 3, seed + b * 37f);

                AddBotanicalLeafBouquet(verts, norms, uvs, uv1, leafTris, bEnd, crownSpread * 0.48f, height * 0.26f, crownCenter, 7, seed + b * 53);
                AddBotanicalLeafBouquet(verts, norms, uvs, uv1, leafTris, Vector3.Lerp(bMid, crownCenter + Vector3.up * 0.35f, 0.5f), crownSpread * 0.46f, height * 0.25f, crownCenter, 6, seed + b * 71);
            }

            AddBotanicalLeafBouquet(verts, norms, uvs, uv1, leafTris, crownCenter + Vector3.up * (height * 0.22f), crownSpread * 0.56f, height * 0.28f, crownCenter, 8, seed + 907);

            Random.state = prev;
            return AssembleTwoSubmeshTree($"StuntedOak_{seed}", verts, norms, uvs, uv1, barkTris, leafTris);
        }

        private static Mesh CreateArchingGrassFanMesh(int seed, float spreadRadius, float bladeHeight, int fanCount)
        {
            Random.State prev = Random.state;
            Random.InitState(seed);

            List<Vector3> verts = new List<Vector3>(fanCount * 6);
            List<Vector3> norms = new List<Vector3>(fanCount * 6);
            List<Vector2> uvs = new List<Vector2>(fanCount * 6);
            List<Vector2> uv1 = new List<Vector2>(fanCount * 6);
            List<int> tris = new List<int>(fanCount * 12);

            // Rumpun kartu rumput pedang melengkung 3D ke segala arah (Sheets 3, 4, & 5!)
            for (int f = 0; f < fanCount; f++)
            {
                float ang = (f / (float)fanCount) * Mathf.PI * 2f + Random.Range(-0.22f, 0.22f);
                Vector3 outDir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 right = new Vector3(-outDir.z, 0f, outDir.x);

                float cardW = spreadRadius * Random.Range(0.78f, 1.08f);
                float cardH = bladeHeight * Random.Range(0.84f, 1.14f);
                float archOut = spreadRadius * Random.Range(0.28f, 0.52f);

                Vector3 baseCenter = outDir * (spreadRadius * 0.12f);
                Vector3 midCenter = baseCenter + outDir * (archOut * 0.45f) + Vector3.up * (cardH * 0.54f);
                Vector3 topCenter = baseCenter + outDir * archOut + Vector3.up * cardH;

                int idx = verts.Count;
                verts.Add(baseCenter - right * (cardW * 0.44f));
                verts.Add(baseCenter + right * (cardW * 0.44f));
                verts.Add(midCenter - right * (cardW * 0.52f));
                verts.Add(midCenter + right * (cardW * 0.52f));
                verts.Add(topCenter - right * (cardW * 0.50f));
                verts.Add(topCenter + right * (cardW * 0.50f));

                Vector3 upN = (Vector3.up * 0.88f + outDir * 0.46f).normalized;
                for (int k = 0; k < 6; k++) norms.Add(upN);

                uvs.Add(new Vector2(0.04f, 0.02f)); uvs.Add(new Vector2(0.96f, 0.02f));
                uvs.Add(new Vector2(0.02f, 0.52f)); uvs.Add(new Vector2(0.98f, 0.52f));
                uvs.Add(new Vector2(0.02f, 0.98f)); uvs.Add(new Vector2(0.98f, 0.98f));

                uv1.Add(new Vector2(0.35f, 0.15f)); uv1.Add(new Vector2(0.35f, 0.15f));
                uv1.Add(new Vector2(0.75f, 0.60f)); uv1.Add(new Vector2(0.75f, 0.60f));
                uv1.Add(new Vector2(1.00f, 1.00f)); uv1.Add(new Vector2(1.00f, 1.00f));

                // Double-sided curved grass ribbon
                int[] q =
                {
                    0,2,3, 0,3,1,  2,4,5, 2,5,3,
                    0,3,2, 0,1,3,  2,5,4, 2,3,5
                };
                for (int i = 0; i < q.Length; i++) tris.Add(idx + q[i]);
            }

            Random.state = prev;
            Mesh m = new Mesh { name = $"ArchingGrassFan_{seed}" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetUVs(1, uv1);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateCarvedRunicSteleMesh(int seed)
        {
            List<Vector3> verts = new List<Vector3>(320);
            List<Vector3> norms = new List<Vector3>(320);
            List<Vector2> uvs = new List<Vector2>(320);
            List<int> stoneTris = new List<int>(480);
            List<int> runeTris = new List<int>(360);

            // Monolit Batu Sabak Pipih Runcing 4.65m dengan pahatan miring tegas (Referensi Sheet 6!)
            Vector3[] ring0 =
            {
                new Vector3(-0.78f, -0.20f, -0.32f), new Vector3( 0.78f, -0.20f, -0.32f),
                new Vector3( 0.86f, -0.20f,  0.00f), new Vector3( 0.78f, -0.20f,  0.32f),
                new Vector3(-0.78f, -0.20f,  0.32f), new Vector3(-0.86f, -0.20f,  0.00f)
            };
            Vector3[] ring1 =
            {
                new Vector3(-0.66f, 3.65f, -0.25f), new Vector3( 0.66f, 3.65f, -0.25f),
                new Vector3( 0.74f, 3.65f,  0.00f), new Vector3( 0.66f, 3.65f,  0.25f),
                new Vector3(-0.66f, 3.65f,  0.25f), new Vector3(-0.74f, 3.65f,  0.00f)
            };
            Vector3 apex = new Vector3(-0.04f, 4.68f, 0f);

            for (int i = 0; i < 6; i++)
            {
                int next = (i + 1) % 6;
                AddFlatQuad(verts, norms, uvs, stoneTris, ring0[i], ring0[next], ring1[next], ring1[i]);

                Vector3 fn = Vector3.Cross(apex - ring1[i], ring1[next] - ring1[i]).normalized;
                int vIdx = verts.Count;
                verts.Add(ring1[i]); verts.Add(ring1[next]); verts.Add(apex);
                norms.Add(fn); norms.Add(fn); norms.Add(fn);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(0.5f, 1f));
                stoneTris.Add(vIdx + 0); stoneTris.Add(vIdx + 2); stoneTris.Add(vIdx + 1);
            }

            // Ukiran Geometri Berlian + Cincin Kompas + Garis Vertikal Rune di sisi depan & belakang!
            for (int side = -1; side <= 1; side += 2)
            {
                float zFace = side * 0.295f;
                Vector3 nFace = new Vector3(0f, 0f, side);

                // Garis sumbu vertikal rune
                AddRuneBar(verts, norms, uvs, runeTris, new Vector3(0f, 0.55f, zFace), new Vector3(0f, 3.75f, zFace), 0.055f, nFace);
                // Berlian luar besar (Outer Diamond)
                Vector3 dTop = new Vector3(0f, 3.05f, zFace);
                Vector3 dRight = new Vector3(0.46f, 2.25f, zFace);
                Vector3 dBot = new Vector3(0f, 1.45f, zFace);
                Vector3 dLeft = new Vector3(-0.46f, 2.25f, zFace);
                AddRuneBar(verts, norms, uvs, runeTris, dTop, dRight, 0.05f, nFace);
                AddRuneBar(verts, norms, uvs, runeTris, dRight, dBot, 0.05f, nFace);
                AddRuneBar(verts, norms, uvs, runeTris, dBot, dLeft, 0.05f, nFace);
                AddRuneBar(verts, norms, uvs, runeTris, dLeft, dTop, 0.05f, nFace);

                // Cincin segi-8 kompas tengah + berlian kecil bawah
                const int ringSegs = 8;
                for (int r = 0; r < ringSegs; r++)
                {
                    float a0 = (r / (float)ringSegs) * Mathf.PI * 2f;
                    float a1 = ((r + 1) / (float)ringSegs) * Mathf.PI * 2f;
                    Vector3 p0 = new Vector3(Mathf.Cos(a0) * 0.24f, 2.25f + Mathf.Sin(a0) * 0.24f, zFace);
                    Vector3 p1 = new Vector3(Mathf.Cos(a1) * 0.24f, 2.25f + Mathf.Sin(a1) * 0.24f, zFace);
                    AddRuneBar(verts, norms, uvs, runeTris, p0, p1, 0.042f, nFace);
                }

                AddRuneBar(verts, norms, uvs, runeTris, new Vector3(-0.30f, 1.05f, zFace), new Vector3(0.30f, 1.05f, zFace), 0.045f, nFace);
            }

            Mesh m = new Mesh { name = $"CarvedRunicStele_{seed}" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs);
            m.subMeshCount = 2;
            m.SetTriangles(stoneTris, 0);
            m.SetTriangles(runeTris, 1);
            m.RecalculateBounds();
            return m;
        }

        private static void AddFlatQuad(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris, Vector3 b0, Vector3 b1, Vector3 t1, Vector3 t0)
        {
            Vector3 fn = Vector3.Cross(t0 - b0, b1 - b0).normalized;
            int idx = verts.Count;
            verts.Add(b0); verts.Add(b1); verts.Add(t1); verts.Add(t0);
            norms.Add(fn); norms.Add(fn); norms.Add(fn); norms.Add(fn);
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
            tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 1);
            tris.Add(idx + 0); tris.Add(idx + 3); tris.Add(idx + 2);
        }

        private static void AddRuneBar(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris, Vector3 a, Vector3 b, float width, Vector3 faceNormal)
        {
            Vector3 dir = (b - a).normalized;
            Vector3 perp = Vector3.Cross(faceNormal, dir).normalized * (width * 0.5f);
            int idx = verts.Count;
            verts.Add(a - perp); verts.Add(a + perp); verts.Add(b + perp); verts.Add(b - perp);
            for (int k = 0; k < 4; k++) norms.Add(faceNormal);
            uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.one); uvs.Add(Vector2.up);
            tris.Add(idx + 0); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 3);
            tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 1);
            tris.Add(idx + 0); tris.Add(idx + 3); tris.Add(idx + 2);
        }

        private static Mesh CreateFlutedSkyPillarMesh(int seed, float baseRadius, float pillarHeight)
        {
            const int radSegs = 20;
            const int hSegs = 12;

            List<Vector3> verts = new List<Vector3>(radSegs * hSegs * 4 + 120);
            List<Vector3> norms = new List<Vector3>(radSegs * hSegs * 4 + 120);
            List<Vector2> uvs = new List<Vector2>(radSegs * hSegs * 4 + 120);
            List<int> rockTris = new List<int>(radSegs * hSegs * 6);
            List<int> turfTris = new List<int>(radSegs * 3);

            Vector3[,] rings = new Vector3[hSegs + 1, radSegs];
            for (int h = 0; h <= hSegs; h++)
            {
                float t = h / (float)hSegs;
                float y = t * pillarHeight;
                float taper = Mathf.Lerp(1.16f, 0.84f, Mathf.Pow(t, 0.65f));
                // Sedikit teras bertingkat di tengah tebing
                if (t > 0.45f && t < 0.60f) taper += 0.05f;

                for (int s = 0; s < radSegs; s++)
                {
                    float a = (s / (float)radSegs) * Mathf.PI * 2f;
                    // Alur vertikal tebing kapur (Fluted Vertical Limestone Ribs - Sheet 12!)
                    float flute = 0.84f + 0.22f * Mathf.Cos(s * 3.0f + seed) + 0.12f * Mathf.PerlinNoise(s * 0.8f + seed, t * 2.4f);
                    float rx = baseRadius * taper * flute * 1.08f;
                    float rz = baseRadius * taper * flute * 0.92f;
                    rings[h, s] = new Vector3(Mathf.Cos(a) * rx, y, Mathf.Sin(a) * rz);
                }
            }

            for (int h = 0; h < hSegs; h++)
            {
                for (int s = 0; s < radSegs; s++)
                {
                    int next = (s + 1) % radSegs;
                    AddFlatQuad(verts, norms, uvs, rockTris, rings[h, s], rings[h, next], rings[h + 1, next], rings[h + 1, s]);
                }
            }

            // Hamparan rumput hijau tebal di puncak monolit (Summit Forest Cap)
            Vector3 topCenter = new Vector3(0f, pillarHeight + 0.45f, 0f);
            for (int s = 0; s < radSegs; s++)
            {
                int next = (s + 1) % radSegs;
                Vector3 p1 = rings[hSegs, next] + Vector3.up * 0.12f;
                Vector3 p2 = rings[hSegs, s] + Vector3.up * 0.12f;
                Vector3 fn = Vector3.Cross(p1 - topCenter, p2 - topCenter).normalized;
                if (fn.y < 0f) fn = -fn;

                int idx = verts.Count;
                verts.Add(topCenter); verts.Add(p1); verts.Add(p2);
                norms.Add(fn); norms.Add(fn); norms.Add(fn);
                uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.up);
                turfTris.Add(idx + 0); turfTris.Add(idx + 1); turfTris.Add(idx + 2);
            }

            Mesh m = new Mesh { name = $"FlutedSkyPillar_{seed}" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs);
            m.subMeshCount = 2;
            m.SetTriangles(rockTris, 0);
            m.SetTriangles(turfTris, 1);
            m.RecalculateBounds();
            return m;
        }

        #endregion

        #region Botanical 3D Tree (Crisp Alpha-Cutout Leaf Cards, Zero Smoothie Blobs!) & Boulder Generators

        private static Mesh CreateAncientBanyanCanopyMesh(int seed)
        {
            Random.State prev = Random.state;
            Random.InitState(seed);

            List<Vector3> verts = new List<Vector3>(1600);
            List<Vector3> norms = new List<Vector3>(1600);
            List<Vector2> uvs = new List<Vector2>(1600);
            List<Vector2> uv1 = new List<Vector2>(1600);
            List<int> tris = new List<int>(2400);

            Vector3 crownOrigin = new Vector3(0f, 0.3f, 0f);
            AddBotanicalLeafBouquet(verts, norms, uvs, uv1, tris, new Vector3(0f, 1.35f, 0f), 2.35f, 1.25f, crownOrigin, 9, seed + 11);
            for (int i = 0; i < 8; i++)
            {
                float a = (i / 8f) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                Vector3 lobePos = new Vector3(Mathf.Cos(a) * 2.25f, Random.Range(-0.15f, 0.55f), Mathf.Sin(a) * 2.25f);
                AddBotanicalLeafBouquet(verts, norms, uvs, uv1, tris, lobePos, 1.85f, 1.05f, crownOrigin, 7, seed + i * 31);
            }

            Random.state = prev;
            Mesh m = new Mesh { name = $"BanyanCanopy_{seed}" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetUVs(1, uv1);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateCrossedFoliageShrubMesh(int seed, float radius, float height)
        {
            Random.State prev = Random.state;
            Random.InitState(seed);

            List<Vector3> verts = new List<Vector3>(256);
            List<Vector3> norms = new List<Vector3>(256);
            List<Vector2> uvs = new List<Vector2>(256);
            List<Vector2> uv1 = new List<Vector2>(256);
            List<int> tris = new List<int>(384);

            AddBotanicalLeafBouquet(verts, norms, uvs, uv1, tris, new Vector3(0f, height * 0.45f, 0f), radius, height, Vector3.zero, 6, seed);

            Random.state = prev;
            Mesh m = new Mesh { name = $"CrispShrub_{seed}" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetUVs(1, uv1);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateDetailedMedievalOakMesh(int seed, float height, float crownSpread)
        {
            Random.State prev = Random.state;
            Random.InitState(seed);

            List<Vector3> verts = new List<Vector3>(2200);
            List<Vector3> norms = new List<Vector3>(2200);
            List<Vector2> uvs = new List<Vector2>(2200);
            List<Vector2> uv1 = new List<Vector2>(2200);
            List<int> barkTris = new List<int>(840);
            List<int> leafTris = new List<int>(2600);

            Vector3 trunkTop = new Vector3(Random.Range(-0.14f, 0.14f), height * 0.44f, Random.Range(-0.14f, 0.14f));
            Vector3 crownCenter = new Vector3(trunkTop.x * 0.5f, height * 0.68f, trunkTop.z * 0.5f);

            AddTaperedTube(verts, norms, uvs, uv1, barkTris, new Vector3(0f, -0.35f, 0f), trunkTop, 0.33f, 0.18f, 9, 5, seed * 0.19f);

            for (int r = 0; r < 6; r++)
            {
                float rAng = (r / 6f) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                Vector3 rootStart = new Vector3(Mathf.Cos(rAng) * 0.56f, -0.28f, Mathf.Sin(rAng) * 0.56f);
                Vector3 rootJoin = new Vector3(Mathf.Cos(rAng) * 0.18f, height * 0.17f, Mathf.Sin(rAng) * 0.18f);
                AddTaperedTube(verts, norms, uvs, uv1, barkTris, rootStart, rootJoin, 0.13f, 0.08f, 5, 2, seed + r);
            }

            const int mainBranches = 6;
            for (int b = 0; b < mainBranches; b++)
            {
                float ang = (b / (float)mainBranches) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                float reach = crownSpread * Random.Range(0.54f, 0.78f);
                float tipY = height * Random.Range(0.62f, 0.80f);
                Vector3 branchEnd = new Vector3(Mathf.Cos(ang) * reach, tipY, Mathf.Sin(ang) * reach);
                Vector3 branchMid = Vector3.Lerp(trunkTop, branchEnd, 0.52f) + Vector3.up * 0.16f;

                AddTaperedTube(verts, norms, uvs, uv1, barkTris, trunkTop - Vector3.up * 0.10f, branchMid, 0.15f, 0.09f, 6, 3, seed + b * 11f);
                AddTaperedTube(verts, norms, uvs, uv1, barkTris, branchMid, branchEnd, 0.09f, 0.04f, 5, 3, seed + b * 17f);

                float subAng = ang + Random.Range(0.45f, 0.78f) * (b % 2 == 0 ? 1f : -1f);
                Vector3 twigEnd = branchMid + new Vector3(Mathf.Cos(subAng) * (crownSpread * 0.38f), height * 0.19f, Mathf.Sin(subAng) * (crownSpread * 0.38f));
                AddTaperedTube(verts, norms, uvs, uv1, barkTris, branchMid, twigEnd, 0.065f, 0.03f, 5, 2, seed + b * 23f);

                // Setiap ujung dahan & ranting memiliki buket kartu daun runcing berlapis (bukan bola icosphere mulus!)
                AddBotanicalLeafBouquet(verts, norms, uvs, uv1, leafTris, branchEnd, crownSpread * 0.46f, height * 0.26f, crownCenter, 7, seed + b * 41);
                AddBotanicalLeafBouquet(verts, norms, uvs, uv1, leafTris, twigEnd, crownSpread * 0.40f, height * 0.23f, crownCenter, 6, seed + b * 59);

                Vector3 innerBough = Vector3.Lerp(branchEnd, crownCenter + Vector3.up * (height * 0.16f), 0.50f);
                AddBotanicalLeafBouquet(verts, norms, uvs, uv1, leafTris, innerBough, crownSpread * 0.48f, height * 0.25f, crownCenter, 6, seed + b * 73);
            }

            // Puncak mahkota pohon terkena sinar matahari penuh
            AddBotanicalLeafBouquet(verts, norms, uvs, uv1, leafTris, crownCenter + Vector3.up * (height * 0.22f), crownSpread * 0.54f, height * 0.28f, crownCenter, 8, seed + 811);

            Random.state = prev;
            return AssembleTwoSubmeshTree($"MedievalOak_{seed}", verts, norms, uvs, uv1, barkTris, leafTris);
        }

        private static Mesh CreateDetailedSprucePineMesh(int seed, float height, float baseSpan)
        {
            Random.State prev = Random.state;
            Random.InitState(seed);

            List<Vector3> verts = new List<Vector3>(1800);
            List<Vector3> norms = new List<Vector3>(1800);
            List<Vector2> uvs = new List<Vector2>(1800);
            List<Vector2> uv1 = new List<Vector2>(1800);
            List<int> barkTris = new List<int>(260);
            List<int> leafTris = new List<int>(2400);

            Vector2 lean = Random.insideUnitCircle * 0.14f;
            AddTaperedTube(verts, norms, uvs, uv1, barkTris, new Vector3(0f, -0.35f, 0f), new Vector3(lean.x, height * 0.96f, lean.y), 0.23f, 0.035f, 7, 5, seed * 0.31f);

            const int whorls = 10;
            for (int w = 0; w < whorls; w++)
            {
                float t = w / (float)(whorls - 1);
                float wy = Mathf.Lerp(height * 0.16f, height * 0.92f, t);
                float span = Mathf.Lerp(baseSpan * 1.08f, baseSpan * 0.16f, Mathf.Pow(t, 0.86f));
                Vector3 hub = new Vector3(lean.x * t, wy, lean.y * t);

                int fronds = Mathf.Max(5, 9 - w / 2);
                float whorlAngleOffset = w * 0.72f + Random.Range(-0.14f, 0.14f);

                for (int f = 0; f < fronds; f++)
                {
                    float ang = whorlAngleOffset + (f / (float)fronds) * Mathf.PI * 2f + Random.Range(-0.12f, 0.12f);
                    float frondLen = span * Random.Range(0.88f, 1.15f);
                    float frondHalfW = frondLen * Mathf.Lerp(0.48f, 0.62f, t);
                    float droop = Mathf.Lerp(-0.34f, -0.02f, t);
                    AddCurvedConiferNeedleSpray(verts, norms, uvs, uv1, leafTris, hub, ang, frondLen, frondHalfW, droop, t);
                }
            }

            // Pucuk jarum meruncing di puncak pohon cemara
            Vector3 apexHub = new Vector3(lean.x, height * 0.91f, lean.y);
            for (int k = 0; k < 4; k++)
            {
                AddCurvedConiferNeedleSpray(verts, norms, uvs, uv1, leafTris, apexHub, k * Mathf.PI * 0.5f, height * 0.13f, baseSpan * 0.14f, 0.10f, 1f);
            }

            Random.state = prev;
            return AssembleTwoSubmeshTree($"SprucePine_{seed}", verts, norms, uvs, uv1, barkTris, leafTris);
        }

        private static void AddCurvedConiferNeedleSpray(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<Vector2> uv1,
            List<int> tris,
            Vector3 hub,
            float angleRad,
            float length,
            float halfWidth,
            float tipDroopY,
            float height01)
        {
            Vector3 fwd = new Vector3(Mathf.Cos(angleRad), 0f, Mathf.Sin(angleRad));
            Vector3 right = new Vector3(-fwd.z, 0f, fwd.x);

            // Kartu ranting jarum pinus melengkung 2-segmen dengan punggung V alami (UV dipetakan ke Tex_ConiferNeedles512!)
            Vector3 p0L = hub - right * (halfWidth * 0.35f) + Vector3.up * 0.05f;
            Vector3 p0C = hub + Vector3.up * 0.10f;
            Vector3 p0R = hub + right * (halfWidth * 0.35f) + Vector3.up * 0.05f;

            Vector3 midOrigin = hub + fwd * (length * 0.52f) + Vector3.up * (tipDroopY * 0.36f);
            Vector3 p1L = midOrigin - right * halfWidth;
            Vector3 p1C = midOrigin + Vector3.up * 0.11f;
            Vector3 p1R = midOrigin + right * halfWidth;

            Vector3 tipOrigin = hub + fwd * length + Vector3.up * tipDroopY;
            Vector3 p2L = tipOrigin - right * (halfWidth * 0.55f);
            Vector3 p2C = tipOrigin + Vector3.up * 0.04f;
            Vector3 p2R = tipOrigin + right * (halfWidth * 0.55f);

            int idx = verts.Count;
            verts.Add(p0L); verts.Add(p0C); verts.Add(p0R);
            verts.Add(p1L); verts.Add(p1C); verts.Add(p1R);
            verts.Add(p2L); verts.Add(p2C); verts.Add(p2R);

            Vector3 nL = (Vector3.up * 0.82f - right * 0.38f + fwd * 0.22f).normalized;
            Vector3 nC = (Vector3.up * 0.90f + fwd * 0.30f).normalized;
            Vector3 nR = (Vector3.up * 0.82f + right * 0.38f + fwd * 0.22f).normalized;

            norms.Add(nL); norms.Add(nC); norms.Add(nR);
            norms.Add(nL); norms.Add(nC); norms.Add(nR);
            norms.Add(nL); norms.Add(nC); norms.Add(nR);

            uvs.Add(new Vector2(0.18f, 0.04f)); uvs.Add(new Vector2(0.50f, 0.04f)); uvs.Add(new Vector2(0.82f, 0.04f));
            uvs.Add(new Vector2(0.04f, 0.52f)); uvs.Add(new Vector2(0.50f, 0.52f)); uvs.Add(new Vector2(0.96f, 0.52f));
            uvs.Add(new Vector2(0.16f, 0.96f)); uvs.Add(new Vector2(0.50f, 0.98f)); uvs.Add(new Vector2(0.84f, 0.96f));

            uv1.Add(new Vector2(0.25f, height01)); uv1.Add(new Vector2(0.25f, height01)); uv1.Add(new Vector2(0.25f, height01));
            uv1.Add(new Vector2(0.65f, height01)); uv1.Add(new Vector2(0.65f, height01)); uv1.Add(new Vector2(0.65f, height01));
            uv1.Add(new Vector2(1.00f, height01)); uv1.Add(new Vector2(1.00f, height01)); uv1.Add(new Vector2(1.00f, height01));

            int[] localQuads =
            {
                0,3,4, 0,4,1,  1,4,5, 1,5,2,
                3,6,7, 3,7,4,  4,7,8, 4,8,5
            };
            for (int i = 0; i < localQuads.Length; i++) tris.Add(idx + localQuads[i]);
        }

        private static Mesh CreateDetailedCypressMesh(int seed, float totalHeight, float radius)
        {
            Random.State prev = Random.state;
            Random.InitState(seed);

            List<Vector3> verts = new List<Vector3>(1100);
            List<Vector3> norms = new List<Vector3>(1100);
            List<Vector2> uvs = new List<Vector2>(1100);
            List<Vector2> uv1 = new List<Vector2>(1100);
            List<int> barkTris = new List<int>(140);
            List<int> leafTris = new List<int>(1500);

            AddTaperedTube(verts, norms, uvs, uv1, barkTris, new Vector3(0f, -0.30f, 0f), new Vector3(0f, totalHeight * 0.42f, 0f), 0.16f, 0.07f, 7, 3, seed * 0.1f);
            Vector3 crownCenter = new Vector3(0f, totalHeight * 0.56f, 0f);

            const int tiers = 9;
            for (int i = 0; i < tiers; i++)
            {
                float t = i / (float)(tiers - 1);
                float cy = Mathf.Lerp(totalHeight * 0.22f, totalHeight * 0.93f, t);
                float rProfile = Mathf.Max(radius * 0.24f, Mathf.Sin(Mathf.Clamp(t * 0.86f + 0.14f, 0.08f, 0.96f) * Mathf.PI) * radius);
                Vector2 jitter = Random.insideUnitCircle * (rProfile * 0.18f);
                AddBotanicalLeafBouquet(verts, norms, uvs, uv1, leafTris, new Vector3(jitter.x, cy, jitter.y), rProfile * 1.15f, totalHeight * 0.17f, crownCenter, 5, seed + i * 37);
            }

            Random.state = prev;
            return AssembleTwoSubmeshTree($"Cypress_{seed}", verts, norms, uvs, uv1, barkTris, leafTris);
        }

        /// <summary>
        /// Membangun tajuk daun berlapis & bervolume 3D (inner shadow core + mid foliage dome + airy sunlit crown sprays)
        /// sehingga tajuk pohon tidak pernah datar/kaku dari sudut kamera isometrik!
        /// </summary>
        private static void AddBotanicalLeafBouquet(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<Vector2> uv1,
            List<int> leafTris,
            Vector3 bouquetCenter,
            float spreadRadius,
            float heightRadius,
            Vector3 treeCrownOrigin,
            int cardCount,
            int seed)
        {
            int totalCards = cardCount + 3; // Tambahan lapisan kubah dalam & pucuk atas bervolume!
            for (int c = 0; c < totalCards; c++)
            {
                float goldenAzimuth = c * 2.39996f + seed * 0.17f;
                float layerT = c / (float)Mathf.Max(1, totalCards - 1);
                float elev = Mathf.Lerp(-0.18f, 0.94f, layerT);

                Vector3 outDir = new Vector3(
                    Mathf.Cos(goldenAzimuth) * Mathf.Cos(elev * 0.82f),
                    Mathf.Sin(elev) * 0.88f + 0.26f,
                    Mathf.Sin(goldenAzimuth) * Mathf.Cos(elev * 0.82f)).normalized;

                // Variasi radius berlapis (inti dalam 0.25x .. kulit luar 0.50x) untuk kedalaman volume 3D nyata
                float radialShell = (c < 3) ? 0.22f : Mathf.Lerp(0.36f, 0.50f, layerT);
                Vector3 cardCenter = bouquetCenter + Vector3.Scale(outDir, new Vector3(spreadRadius * radialShell, heightRadius * (radialShell + 0.06f), spreadRadius * radialShell));
                float cardSize = (c < 3) ? spreadRadius * 1.18f : Mathf.Lerp(spreadRadius * 1.32f, spreadRadius * 1.00f, layerT);

                Quaternion cardRot = Quaternion.LookRotation(outDir, Vector3.up) * Quaternion.Euler(14f, 0f, (seed * 31 + c * 67) % 360);
                Vector3 right = cardRot * Vector3.right * (cardSize * 0.5f);
                Vector3 up = cardRot * Vector3.up * (cardSize * 0.5f);
                Vector3 cupBulge = outDir * (cardSize * 0.22f); // Kubah melengkung 3D lebih bervolume (tidak datar!)

                int idx = verts.Count;
                Vector3 pCenter = cardCenter + cupBulge;
                Vector3 pBL = cardCenter - right - up - outDir * (cardSize * 0.05f);
                Vector3 pBR = cardCenter + right - up - outDir * (cardSize * 0.05f);
                Vector3 pTR = cardCenter + right + up;
                Vector3 pTL = cardCenter - right + up;

                verts.Add(pCenter);
                verts.Add(pBL); verts.Add(pBR); verts.Add(pTR); verts.Add(pTL);

                Vector3[] pts = { pCenter, pBL, pBR, pTR, pTL };
                for (int k = 0; k < 5; k++)
                {
                    Vector3 canopyN = (pts[k] - treeCrownOrigin + Vector3.up * 0.62f).normalized;
                    norms.Add(canopyN);
                    float h01 = Mathf.Clamp01((pts[k].y - treeCrownOrigin.y) / 2.3f + 0.5f);
                    float shell01 = (c < 3) ? 0.18f : (k == 0 ? Mathf.Lerp(0.42f, 0.88f, layerT) : Mathf.Lerp(0.62f, 1.0f, layerT));
                    uv1.Add(new Vector2(shell01, h01));
                }

                uvs.Add(new Vector2(0.5f, 0.5f));
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));

                leafTris.Add(idx + 0); leafTris.Add(idx + 1); leafTris.Add(idx + 2);
                leafTris.Add(idx + 0); leafTris.Add(idx + 2); leafTris.Add(idx + 3);
                leafTris.Add(idx + 0); leafTris.Add(idx + 3); leafTris.Add(idx + 4);
                leafTris.Add(idx + 0); leafTris.Add(idx + 4); leafTris.Add(idx + 1);
            }
        }

        private static Mesh CreateCraggyBoulderMesh(int seed, Vector3 scaleAxes)
        {
            Random.State prev = Random.state;
            Random.InitState(seed);

            BuildSubdividedIcosphere(2, out List<Vector3> baseVerts, out List<int> baseTris);
            // 10 Bidang Patahan Geologi Tajam + Teras Lapisan Sedimen Miring (Faceted/Layered Natural Rock - Point 3!)
            Vector3[] cutPlanes = new Vector3[10];
            float[] cutOffsets = new float[10];
            for (int p = 0; p < 10; p++)
            {
                cutPlanes[p] = Random.onUnitSphere;
                cutOffsets[p] = Random.Range(0.48f, 0.78f);
            }

            Vector3 strataAxis = new Vector3(0.22f, 0.94f, -0.18f).normalized;
            for (int i = 0; i < baseVerts.Count; i++)
            {
                Vector3 v = baseVerts[i];
                float n = Mathf.PerlinNoise(v.x * 2.3f + seed, v.z * 2.3f + v.y * 1.9f);
                v *= Mathf.Lerp(0.78f, 1.22f, n);

                // Patahan berlapis sedimen (layered rock steps)
                float strataProj = Vector3.Dot(v, strataAxis);
                float steppedProj = Mathf.Floor(strataProj * 4.5f) / 4.5f + Mathf.SmoothStep(0f, 1f, Mathf.Repeat(strataProj * 4.5f, 1f)) * 0.16f;
                v += strataAxis * ((steppedProj - strataProj) * 0.32f);

                for (int p = 0; p < 10; p++)
                {
                    float d = Vector3.Dot(v, cutPlanes[p]);
                    if (d > cutOffsets[p]) v -= cutPlanes[p] * ((d - cutOffsets[p]) * 0.88f);
                }

                if (v.y < -0.34f) v.y = -0.34f + (v.y + 0.34f) * 0.18f;
                baseVerts[i] = Vector3.Scale(v, scaleAxes);
            }

            Vector3[] flatVerts = new Vector3[baseTris.Count];
            Vector3[] flatNorms = new Vector3[baseTris.Count];
            Vector2[] flatUvs = new Vector2[baseTris.Count];
            int[] flatTris = new int[baseTris.Count];

            for (int t = 0; t < baseTris.Count; t += 3)
            {
                Vector3 a = baseVerts[baseTris[t]];
                Vector3 b = baseVerts[baseTris[t + 1]];
                Vector3 c = baseVerts[baseTris[t + 2]];
                Vector3 fn = Vector3.Cross(b - a, c - a).normalized;

                flatVerts[t] = a; flatVerts[t + 1] = b; flatVerts[t + 2] = c;
                flatNorms[t] = fn; flatNorms[t + 1] = fn; flatNorms[t + 2] = fn;
                flatUvs[t] = new Vector2(a.x + a.y * 0.5f, a.z + a.y * 0.5f) * 0.42f;
                flatUvs[t + 1] = new Vector2(b.x + b.y * 0.5f, b.z + b.y * 0.5f) * 0.42f;
                flatUvs[t + 2] = new Vector2(c.x + c.y * 0.5f, c.z + c.y * 0.5f) * 0.42f;
                flatTris[t] = t; flatTris[t + 1] = t + 1; flatTris[t + 2] = t + 2;
            }

            Random.state = prev;
            Mesh rock = new Mesh { name = $"Boulder3D_{seed}" };
            rock.vertices = flatVerts; rock.normals = flatNorms; rock.uv = flatUvs; rock.triangles = flatTris;
            rock.RecalculateBounds();
            return rock;
        }

        private static void AddTaperedTube(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<Vector2> uv1,
            List<int> tris,
            Vector3 start,
            Vector3 end,
            float startRadius,
            float endRadius,
            int radialSegs,
            int heightSegs,
            float noiseSeed)
        {
            Vector3 axis = end - start;
            float length = axis.magnitude;
            if (length < 0.001f) return;

            Vector3 dir = axis / length;
            Vector3 tangent = Mathf.Abs(dir.y) > 0.92f ? Vector3.right : Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 bitangent = Vector3.Cross(dir, tangent).normalized;

            int baseVert = verts.Count;
            int ringStride = radialSegs + 1;
            int actualHSegs = Mathf.Max(4, heightSegs + 1);

            for (int h = 0; h <= actualHSegs; h++)
            {
                float t = h / (float)actualHSegs;
                float rootFlare = h == 0 ? 1.44f : (h == 1 ? 1.14f : 1f);
                float r = Mathf.Lerp(startRadius, endRadius, t) * rootFlare;
                // Lekukan S-curve organik pada batang & cabang pohon agar hidup alami!
                Vector3 organicCurve = tangent * (Mathf.Sin(t * Mathf.PI * 1.35f + noiseSeed) * 0.11f * length * 0.35f)
                                     + bitangent * (Mathf.Sin(t * Mathf.PI * 0.95f + noiseSeed * 1.7f) * 0.08f * length * 0.35f);
                if (h == 0 || h == actualHSegs) organicCurve *= 0.15f;
                Vector3 ringCenter = Vector3.Lerp(start, end, t) + organicCurve;

                for (int s = 0; s <= radialSegs; s++)
                {
                    float u = s / (float)radialSegs;
                    float ang = u * Mathf.PI * 2f + t * 0.35f; // Puntiran serat kulit kayu alami
                    float barkBump = 1f + (Mathf.PerlinNoise(u * 4f + noiseSeed, t * 5f) - 0.5f) * 0.20f;
                    Vector3 radialDir = tangent * Mathf.Cos(ang) + bitangent * Mathf.Sin(ang);

                    verts.Add(ringCenter + radialDir * (r * barkBump));
                    norms.Add(radialDir.normalized);
                    uvs.Add(new Vector2(u * 2f, t * length * 0.8f));
                    uv1.Add(new Vector2(0.5f, t));
                }
            }

            for (int h = 0; h < actualHSegs; h++)
            {
                for (int s = 0; s < radialSegs; s++)
                {
                    int i0 = baseVert + h * ringStride + s;
                    int i1 = i0 + 1;
                    int i2 = i0 + ringStride;
                    int i3 = i2 + 1;

                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }
        }

        private static void BuildSubdividedIcosphere(int subdivisions, out List<Vector3> verts, out List<int> tris)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            verts = new List<Vector3>
            {
                new Vector3(-1,  t,  0).normalized, new Vector3( 1,  t,  0).normalized,
                new Vector3(-1, -t,  0).normalized, new Vector3( 1, -t,  0).normalized,
                new Vector3( 0, -1,  t).normalized, new Vector3( 0,  1,  t).normalized,
                new Vector3( 0, -1, -t).normalized, new Vector3( 0,  1, -t).normalized,
                new Vector3( t,  0, -1).normalized, new Vector3( t,  0,  1).normalized,
                new Vector3(-t,  0, -1).normalized, new Vector3(-t,  0,  1).normalized
            };

            tris = new List<int>
            {
                0,11,5,  0,5,1,   0,1,7,   0,7,10,  0,10,11,
                1,5,9,   5,11,4,  11,10,2, 10,7,6,  7,1,8,
                3,9,4,   3,4,2,   3,2,6,   3,6,8,   3,8,9,
                4,9,5,   2,4,11,  6,2,10,  8,6,7,   9,8,1
            };

            Dictionary<long, int> midCache = new Dictionary<long, int>();
            for (int s = 0; s < subdivisions; s++)
            {
                List<int> nextTris = new List<int>(tris.Count * 4);
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int v1 = tris[i], v2 = tris[i + 1], v3 = tris[i + 2];
                    int a = GetMidpointIndex(midCache, verts, v1, v2);
                    int b = GetMidpointIndex(midCache, verts, v2, v3);
                    int c = GetMidpointIndex(midCache, verts, v3, v1);

                    nextTris.Add(v1); nextTris.Add(a); nextTris.Add(c);
                    nextTris.Add(v2); nextTris.Add(b); nextTris.Add(a);
                    nextTris.Add(v3); nextTris.Add(c); nextTris.Add(b);
                    nextTris.Add(a);  nextTris.Add(b); nextTris.Add(c);
                }

                tris = nextTris;
            }
        }

        private static int GetMidpointIndex(Dictionary<long, int> cache, List<Vector3> verts, int i1, int i2)
        {
            long min = Mathf.Min(i1, i2), max = Mathf.Max(i1, i2);
            long key = (min << 32) + max;
            if (cache.TryGetValue(key, out int idx)) return idx;

            verts.Add(((verts[i1] + verts[i2]) * 0.5f).normalized);
            int newIdx = verts.Count - 1;
            cache[key] = newIdx;
            return newIdx;
        }

        private static Mesh AssembleTwoSubmeshTree(
            string name,
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<Vector2> uv1,
            List<int> barkTris,
            List<int> leafTris)
        {
            Mesh m = new Mesh { name = name };
            if (verts.Count > 60000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetUVs(0, uvs);
            m.SetUVs(1, uv1);
            m.subMeshCount = 2;
            m.SetTriangles(barkTris, 0);
            m.SetTriangles(leafTris, 1);
            m.RecalculateBounds();
            return m;
        }

        #endregion

        #region Asset & Material Helpers

        private const string Bg3TerrainTexDir = "Assets/BG3_VerticalSlice/Textures/Terrain";
        private const string Bg3ModelsDir = "Assets/BG3_VerticalSlice/Models";
        private const string Bg3TimberCottageGlbPath = "Assets/Art/BG3_HeroAssets/bg3_timber_cottage.glb";
        private const string Bg3RuinedArchwayGlbPath = "Assets/Art/BG3_HeroAssets/bg3_ruined_archway.glb";
        private const string Bg3WaystoneGlbPath = "Assets/Art/BG3_HeroAssets/bg3_mossy_waystone.glb";
        private const string Bg3WatchtowerGlbPath = "Assets/Art/Buildings/BG3_TestWatchtower/bg3_stone_watchtower.glb";

        public static void ConfigureBg3TerrainTextureImporters()
        {
            string[] prefixes = { "T0_ForestFloor", "T1_MudLeavesRoad", "T2_CliffRock", "T3_MedievalCobble", "T4_CoastalSand" };
            bool anyChanged = false;
            foreach (string prefix in prefixes)
            {
                anyChanged |= EnsureTerrainTexImport($"{Bg3TerrainTexDir}/{prefix}_AlbedoHeight.png", false, true);
                anyChanged |= EnsureTerrainTexImport($"{Bg3TerrainTexDir}/{prefix}_Normal.png", true, false);
                anyChanged |= EnsureTerrainTexImport($"{Bg3TerrainTexDir}/{prefix}_ARM.png", false, false);
            }
            if (anyChanged) AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static bool EnsureTerrainTexImport(string assetPath, bool isNormal, bool isSrgb)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return false;
            bool dirty = false;
            TextureImporterType wantType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != wantType) { ti.textureType = wantType; dirty = true; }
            if (ti.sRGBTexture != isSrgb) { ti.sRGBTexture = isSrgb; dirty = true; }
            if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; dirty = true; }
            if (ti.anisoLevel < 8) { ti.anisoLevel = 8; dirty = true; }
            if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
            if (dirty) ti.SaveAndReimport();
            return dirty;
        }

        public static Material CreateOrUpdateTerrainMaterial()
        {
            ConfigureBg3TerrainTextureImporters();

            string path = $"{MaterialsFolder}/Terrain_SculptedBiome.mat";
            Shader s = Shader.Find("Aethervale/StylizedTerrainBiome") ?? Shader.Find("Aethervale/StylizedPastoralToon");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(s); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = s;

            AssignTerrainPbrLayer(mat, 0, "T0_ForestFloor", 0.14f, 1.25f);
            AssignTerrainPbrLayer(mat, 1, "T1_MudLeavesRoad", 0.18f, 1.35f);
            AssignTerrainPbrLayer(mat, 2, "T2_CliffRock", 0.11f, 1.50f);
            AssignTerrainPbrLayer(mat, 3, "T3_MedievalCobble", 0.30f, 1.45f);
            AssignTerrainPbrLayer(mat, 4, "T4_CoastalSand", 0.16f, 1.15f);

            if (mat.HasProperty("_WaterLevel")) mat.SetFloat("_WaterLevel", WorldTerrainSampler.WaterLevelY);
            if (mat.HasProperty("_WetBandHeight")) mat.SetFloat("_WetBandHeight", 0.58f);
            if (mat.HasProperty("_WetDarken")) mat.SetFloat("_WetDarken", 0.64f);
            if (mat.HasProperty("_WetSmoothness")) mat.SetFloat("_WetSmoothness", 0.72f);
            if (mat.HasProperty("_HeightBlendDepth")) mat.SetFloat("_HeightBlendDepth", 0.14f);
            if (mat.HasProperty("_MacroVariation")) mat.SetFloat("_MacroVariation", 0.22f);
            if (mat.HasProperty("_OcclusionStrength")) mat.SetFloat("_OcclusionStrength", 0.88f);

            // Reset biome colors to natural Baldur's Gate 3 palette (clears any old cartoon grass tints!)
            if (mat.HasProperty("_GrassBright")) mat.SetColor("_GrassBright", new Color(0.76f, 0.84f, 0.60f, 1f));
            if (mat.HasProperty("_GrassDeep")) mat.SetColor("_GrassDeep", new Color(0.54f, 0.66f, 0.44f, 1f));
            if (mat.HasProperty("_ForestMoss")) mat.SetColor("_ForestMoss", new Color(0.46f, 0.56f, 0.38f, 1f));
            if (mat.HasProperty("_GoldenMeadow")) mat.SetColor("_GoldenMeadow", new Color(0.84f, 0.76f, 0.50f, 1f));
            if (mat.HasProperty("_LoamTint")) mat.SetColor("_LoamTint", new Color(0.76f, 0.70f, 0.62f, 1f));
            if (mat.HasProperty("_SandTint")) mat.SetColor("_SandTint", new Color(0.92f, 0.87f, 0.76f, 1f));
            if (mat.HasProperty("_CliffTint")) mat.SetColor("_CliffTint", new Color(0.74f, 0.72f, 0.68f, 1f));
            if (mat.HasProperty("_CobbleTint")) mat.SetColor("_CobbleTint", new Color(0.88f, 0.85f, 0.80f, 1f));
            if (mat.HasProperty("_SnowPeakColor")) mat.SetColor("_SnowPeakColor", new Color(0.90f, 0.92f, 0.95f, 1f));
            if (mat.HasProperty("_FogColor")) mat.SetColor("_FogColor", new Color(0.72f, 0.80f, 0.88f, 1f));
            if (mat.HasProperty("_ValleyMistColor")) mat.SetColor("_ValleyMistColor", new Color(0.82f, 0.86f, 0.90f, 1f));
            if (mat.HasProperty("_FogParams")) mat.SetVector("_FogParams", new Vector4(145f, 440f, 0.44f, 0.14f));

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void AssignTerrainPbrLayer(Material mat, int idx, string prefix, float scale, float bump)
        {
            Texture2D albH = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Bg3TerrainTexDir}/{prefix}_AlbedoHeight.png");
            Texture2D norm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Bg3TerrainTexDir}/{prefix}_Normal.png");
            Texture2D arm  = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Bg3TerrainTexDir}/{prefix}_ARM.png");
            if (albH != null && mat.HasProperty($"_Layer{idx}AlbedoH")) mat.SetTexture($"_Layer{idx}AlbedoH", albH);
            if (norm != null && mat.HasProperty($"_Layer{idx}Normal"))  mat.SetTexture($"_Layer{idx}Normal", norm);
            if (arm  != null && mat.HasProperty($"_Layer{idx}ARM"))     mat.SetTexture($"_Layer{idx}ARM", arm);
            if (mat.HasProperty($"_Layer{idx}Scale")) mat.SetFloat($"_Layer{idx}Scale", scale);
            if (mat.HasProperty($"_Layer{idx}Bump"))  mat.SetFloat($"_Layer{idx}Bump", bump);
        }

        private static GameObject InstantiateGroundedGlb(
            string assetPath, Transform parent, string name,
            Vector3 groundPos, float yawDeg, float targetHeightMeters, float sinkMeters = 0.12f, bool addCollider = false)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return null;

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (go == null) go = Object.Instantiate(prefab);
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.position = groundPos;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.localScale = Vector3.one;

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    b.Encapsulate(renderers[i].bounds);
                }

                if (b.size.y > 0.001f)
                {
                    float s = targetHeightMeters / b.size.y;
                    go.transform.localScale = Vector3.one * s;

                    Bounds sb = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) sb.Encapsulate(renderers[i].bounds);
                    Vector3 delta = new Vector3(
                        groundPos.x - sb.center.x,
                        (groundPos.y - sinkMeters) - sb.min.y,
                        groundPos.z - sb.center.z);
                    go.transform.position += delta;
                }

                foreach (Renderer r in renderers)
                {
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                    foreach (Material m in r.sharedMaterials)
                    {
                        if (m != null && !m.enableInstancing)
                        {
                            m.enableInstancing = true;
                            EditorUtility.SetDirty(m);
                        }
                    }
                    if (addCollider && r is MeshRenderer && r.TryGetComponent<MeshFilter>(out MeshFilter mf) && mf.sharedMesh != null)
                    {
                        MeshCollider mc = r.gameObject.GetComponent<MeshCollider>() ?? r.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                    }
                }
            }

            return go;
        }

        private static void ScatterBg3PhotogrammetryHeroDetails(Transform envRoot)
        {
            GameObject boulderPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Bg3ModelsDir}/boulder_01/boulder_01_1k.gltf");
            GameObject trunkA = AssetDatabase.LoadAssetAtPath<GameObject>($"{Bg3ModelsDir}/dead_tree_trunk/dead_tree_trunk_1k.gltf");
            GameObject trunkB = AssetDatabase.LoadAssetAtPath<GameObject>($"{Bg3ModelsDir}/dead_tree_trunk_02/dead_tree_trunk_02_1k.gltf");
            GameObject fernPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Bg3ModelsDir}/fern_02/fern_02_1k.gltf");
            GameObject grassA = AssetDatabase.LoadAssetAtPath<GameObject>($"{Bg3ModelsDir}/grass_medium_01/grass_medium_01_1k.gltf");
            GameObject grassB = AssetDatabase.LoadAssetAtPath<GameObject>($"{Bg3ModelsDir}/grass_medium_02/grass_medium_02_1k.gltf");
            if (boulderPrefab == null && fernPrefab == null) return;

            Transform detailRoot = new GameObject("BG3_PhotogrammetryHeroDetails").transform;
            detailRoot.SetParent(envRoot, false);

            System.Random rng = new System.Random(20261204);

            // 1. Hero photogrammetry boulders along town banks, bridge, ponds & Teluk Zamrud cove
            Vector2[] boulderAnchors =
            {
                new Vector2(18f, -12f), new Vector2(31f, -11f), new Vector2(12f, -18f), new Vector2(36f, -19f),
                new Vector2(-22f, 23f), new Vector2(-34f, 29f), new Vector2(63f, 32f), new Vector2(73f, 38f),
                new Vector2(96f, -26f), new Vector2(104f, -38f), new Vector2(122f, -28f), new Vector2(118f, -44f),
                new Vector2(-72f, 145f), new Vector2(-84f, 146f), new Vector2(-15f, 46f), new Vector2(45f, 12f),
                new Vector2(5f, 28f), new Vector2(44f, 40f), new Vector2(22f, -26f), new Vector2(27f, -25f)
            };

            if (boulderPrefab != null)
            {
                for (int i = 0; i < boulderAnchors.Length; i++)
                {
                    Vector2 p = boulderAnchors[i];
                    float y = WorldTerrainSampler.SampleHeight(p.x, p.y);
                    float s = 0.85f + (float)rng.NextDouble() * 1.15f;
                    GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(boulderPrefab);
                    if (go == null) continue;
                    go.name = $"BG3_PhotoBoulder_{i + 1}";
                    go.transform.SetParent(detailRoot, false);
                    go.transform.position = new Vector3(p.x, y - 0.18f * s, p.y);
                    go.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 14f - 7f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 14f - 7f);
                    go.transform.localScale = Vector3.one * s;
                }
            }

            // 2. Mossy dead fallen trunks around forest edges & ponds
            Vector2[] trunkAnchors =
            {
                new Vector2(-18f, 22f), new Vector2(56f, 28f), new Vector2(12f, -30f),
                new Vector2(42f, 52f), new Vector2(-28f, 52f), new Vector2(92f, -18f)
            };
            for (int i = 0; i < trunkAnchors.Length; i++)
            {
                GameObject tp = (i % 2 == 0) ? trunkA : trunkB;
                if (tp == null) continue;
                Vector2 p = trunkAnchors[i];
                float y = WorldTerrainSampler.SampleHeight(p.x, p.y);
                if (y < WorldTerrainSampler.WaterLevelY + 0.25f) continue;
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(tp);
                if (go == null) continue;
                go.name = $"BG3_FallenTrunk_{i + 1}";
                go.transform.SetParent(detailRoot, false);
                go.transform.position = new Vector3(p.x, y - 0.08f, p.y);
                go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                go.transform.localScale = Vector3.one * (0.9f + (float)rng.NextDouble() * 0.5f);
            }

            // 3. Clustered photogrammetry ferns & meadow grass around focal town/bridge/pond zone (GTX 1650 GPU-instanced!)
            for (int i = 0; i < 160; i++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = 14f + (float)rng.NextDouble() * 78f;
                float wx = 24f + Mathf.Cos(angle) * radius;
                float wz = 18f + Mathf.Sin(angle) * radius;
                // Keep central paved square & road spine clear
                if (Mathf.Abs(wx - 25f) < 11f && Mathf.Abs(wz - 25f) < 11f) continue;
                if (Mathf.Abs(wx - 24f) < 3.6f && wz > -20f && wz < 32f) continue;

                float wy = WorldTerrainSampler.SampleHeight(wx, wz);
                if (wy < WorldTerrainSampler.WaterLevelY + 0.35f) continue;
                Vector3 n = WorldTerrainSampler.SampleNormal(wx, wz);
                if (n.y < 0.78f) continue;

                GameObject foliagePrefab = (i % 3 == 0 && fernPrefab != null)
                    ? fernPrefab
                    : ((i % 2 == 0 && grassA != null) ? grassA : grassB);
                if (foliagePrefab == null) continue;

                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(foliagePrefab);
                if (go == null) continue;
                go.name = $"BG3_PhotoFlora_{i + 1}";
                go.transform.SetParent(detailRoot, false);
                go.transform.position = new Vector3(wx, wy - 0.04f, wz);
                go.transform.rotation = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                float sc = (foliagePrefab == fernPrefab) ? (0.85f + (float)rng.NextDouble() * 0.65f) : (0.75f + (float)rng.NextDouble() * 0.60f);
                go.transform.localScale = Vector3.one * sc;
            }
        }

        public static Material CreateOrUpdateWaterMaterial()
        {
            string path = $"{MaterialsFolder}/Water_MeanderingRiver.mat";
            Shader s = Shader.Find("Aethervale/StylizedFlowingWater") ?? Shader.Find("Aethervale/StylizedPastoralToon");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(s); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = s;

            // BG3 Photorealistic Refractive Water Colors (clears old cartoon bright cyan!)
            if (mat.HasProperty("_ShallowColor")) mat.SetColor("_ShallowColor", new Color(0.18f, 0.30f, 0.24f, 1f));
            if (mat.HasProperty("_MidColor")) mat.SetColor("_MidColor", new Color(0.06f, 0.17f, 0.20f, 1f));
            if (mat.HasProperty("_DeepColor")) mat.SetColor("_DeepColor", new Color(0.02f, 0.07f, 0.12f, 1f));
            if (mat.HasProperty("_SkyReflectColor")) mat.SetColor("_SkyReflectColor", new Color(0.68f, 0.78f, 0.88f, 1f));
            if (mat.HasProperty("_FoamColor")) mat.SetColor("_FoamColor", new Color(0.86f, 0.89f, 0.90f, 1f));
            if (mat.HasProperty("_FlowSpeed")) mat.SetFloat("_FlowSpeed", 0.72f);
            if (mat.HasProperty("_RefractionStrength")) mat.SetFloat("_RefractionStrength", 0.018f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh SaveMeshAsset(string meshName, Mesh generated)
        {
            generated.name = meshName;
            string path = $"{MeshesFolder}/{meshName}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(generated, path); return generated; }

            existing.Clear();
            existing.indexFormat = generated.indexFormat;
            existing.vertices = generated.vertices;
            existing.normals = generated.normals;

            // Penting: Gunakan List<Vector4> agar kanal uv.z (kedalaman air) & uv.w (arus/air terjun) serta UV1 (canopy AO daun) terjaga 100%!
            List<Vector4> uv0 = new List<Vector4>();
            generated.GetUVs(0, uv0);
            if (uv0.Count > 0) existing.SetUVs(0, uv0);

            List<Vector2> uv1 = new List<Vector2>();
            generated.GetUVs(1, uv1);
            if (uv1.Count > 0) existing.SetUVs(1, uv1);

            existing.subMeshCount = generated.subMeshCount;
            for (int sm = 0; sm < generated.subMeshCount; sm++) existing.SetTriangles(generated.GetTriangles(sm), sm);
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(generated);
            return existing;
        }

        private static Mesh _cachedEnvSmoothBox;

        private static GameObject AddNoColPart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat, bool castShadows = true)
        {
            if (type == PrimitiveType.Cube)
            {
                if (_cachedEnvSmoothBox == null)
                {
                    _cachedEnvSmoothBox = AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshesFolder}/SmoothChamferBox_Unit.asset");
                    if (_cachedEnvSmoothBox == null)
                    {
                        _cachedEnvSmoothBox = SaveMeshAsset("SmoothChamferBox_Unit", ProceduralMeshBuilder.CreateSmoothChamferedBoxMesh(Vector3.one, 0.048f));
                    }
                }

                GameObject smoothGo = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                smoothGo.transform.SetParent(parent, false);
                smoothGo.transform.localPosition = localPos;
                smoothGo.transform.localScale = localScale;
                smoothGo.GetComponent<MeshFilter>().sharedMesh = _cachedEnvSmoothBox;
                MeshRenderer smr = smoothGo.GetComponent<MeshRenderer>();
                if (mat != null) smr.sharedMaterial = mat;
                if (!castShadows) smr.shadowCastingMode = ShadowCastingMode.Off;
                return smoothGo;
            }

            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
                if (!castShadows) mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }

        private static GameObject AddCustomMeshPart(Transform parent, string name, Mesh mesh, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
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

        private static void EnsureFolder(string parent, string folderName)
        {
            string fullPath = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(fullPath)) AssetDatabase.CreateFolder(parent, folderName);
        }

        #endregion
    }
}
