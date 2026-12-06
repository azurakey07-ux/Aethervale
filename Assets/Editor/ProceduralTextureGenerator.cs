using System.IO;
using UnityEditor;
using UnityEngine;

namespace Aethervale.EditorTools
{
    /// <summary>
    /// Menghasilkan tekstur prosedural resolusi tinggi (.png) untuk atap sirap tanah liat medieval,
    /// susunan batu pahat (masonry), plester dinding tua, serat kayu ek/kulit pohon, kaca jendela timah,
    /// dan dedaunan rimbun agar seluruh model 3D tampak bertekstur detail (bukan warna polos plastik).
    /// </summary>
    public static class ProceduralTextureGenerator
    {
        private const string TexturesFolder = "Assets/Data/Textures";

        public class MedievalTextureSet
        {
            public Texture2D clayShingles;
            public Texture2D stoneMasonry;
            public Texture2D courtyardFlagstone;
            public Texture2D agedPlaster;
            public Texture2D planedTimber;
            public Texture2D stripedAwning;
            public Texture2D roughBark;
            public Texture2D birchBark;
            public Texture2D copperPatina;
            public Texture2D leadedWindow;
            public Texture2D foliageLeaves;
            public Texture2D broadleafCutout512;
            public Texture2D coniferCutout512;
            public Texture2D wildGrassButtercup512;
            public Texture2D steppeReeds512;
        }

        public static MedievalTextureSet GenerateOrLoadAll()
        {
            EnsureFolder("Assets", "Data");
            EnsureFolder("Assets/Data", "Textures");

            MedievalTextureSet set = new MedievalTextureSet
            {
                clayShingles = CreateOrLoadPng("Tex4K_VariegatedClayShingles", 1024, 1024, PaintClayShingles, TextureWrapMode.Repeat),
                stoneMasonry = CreateOrLoadPng("Tex4K_DressedAshlarStone", 1024, 1024, PaintStoneMasonry, TextureWrapMode.Repeat),
                courtyardFlagstone = CreateOrLoadPng("Tex4K_CourtyardFlagstone", 1024, 1024, PaintCourtyardFlagstone, TextureWrapMode.Repeat),
                agedPlaster = CreateOrLoadPng("Tex4K_SmoothLimePlaster", 1024, 1024, PaintAgedPlaster, TextureWrapMode.Repeat),
                planedTimber = CreateOrLoadPng("Tex4K_PlanedOakTimber", 1024, 1024, PaintPlanedTimber, TextureWrapMode.Repeat),
                stripedAwning = CreateOrLoadPng("Tex4K_StripedAwning", 512, 512, PaintStripedAwning, TextureWrapMode.Repeat),
                roughBark = CreateOrLoadPng("Tex_RoughBark", 512, 512, PaintRoughBark, TextureWrapMode.Repeat),
                birchBark = CreateOrLoadPng("Tex_BirchBark", 512, 512, PaintBirchBark, TextureWrapMode.Repeat),
                copperPatina = CreateOrLoadPng("Tex4K_CopperPatina", 512, 512, PaintCopperPatinaRoof, TextureWrapMode.Repeat),
                leadedWindow = CreateOrLoadPng("Tex4K_LeadedWarmGlass", 512, 512, PaintLeadedWindow, TextureWrapMode.Repeat),
                foliageLeaves = CreateOrLoadPng("Tex_FoliageLeaves", 256, 256, PaintFoliageLeaves, TextureWrapMode.Repeat),
                broadleafCutout512 = CreateOrLoadPng("Tex_BroadleafCluster512", 512, 512, PaintBroadleafCluster512, TextureWrapMode.Clamp, true),
                coniferCutout512 = CreateOrLoadPng("Tex_ConiferNeedles512", 512, 512, PaintConiferNeedles512, TextureWrapMode.Clamp, true),
                wildGrassButtercup512 = CreateOrLoadPng("Tex_WildGrassButtercup512", 512, 512, PaintWildGrassAndButtercups512, TextureWrapMode.Clamp, true),
                steppeReeds512 = CreateOrLoadPng("Tex_SteppeReeds512", 512, 512, PaintSteppeGrassAndReeds512, TextureWrapMode.Clamp, true)
            };

            return set;
        }

        private static Texture2D CreateOrLoadPng(
            string baseName,
            int width,
            int height,
            System.Action<Color[], int, int> painter,
            TextureWrapMode wrapMode,
            bool alphaCutout = false)
        {
            string assetPath = $"{TexturesFolder}/{baseName}.png";
            string fullDiskPath = Path.Combine(Application.dataPath, $"Data/Textures/{baseName}.png");

            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (existing != null && File.Exists(fullDiskPath))
            {
                return existing;
            }

            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, !alphaCutout);
            Color[] pixels = new Color[width * height];
            painter(pixels, width, height);
            tex.SetPixels(pixels);
            tex.Apply(!alphaCutout, false);

            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            Directory.CreateDirectory(Path.GetDirectoryName(fullDiskPath) ?? string.Empty);
            File.WriteAllBytes(fullDiskPath, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = alphaCutout;
                importer.wrapMode = wrapMode;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 16;
                importer.maxTextureSize = 4096;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = !alphaCutout;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        /// <summary>
        /// Genteng sirap keramik 4K multi-nada (terakota hangat + oker + sedikit aksen patina lembut, tepi bulat halus & relief tinggi di Alpha).
        /// </summary>
        private static void PaintClayShingles(Color[] px, int w, int h)
        {
            const int cols = 10;
            const int rows = 12;
            float cellW = w / (float)cols;
            float cellH = h / (float)rows;

            for (int y = 0; y < h; y++)
            {
                int row = Mathf.FloorToInt(y / cellH);
                float localY = (y - row * cellH) / cellH;
                float rowOffset = (row % 2) * (cellW * 0.5f);

                for (int x = 0; x < w; x++)
                {
                    float shiftedX = (x + rowOffset) % w;
                    int col = Mathf.FloorToInt(shiftedX / cellW);
                    float localX = (shiftedX - col * cellW) / cellW;

                    float tileSeed = Hash(col + row * 19, row * 37 + 5);
                    float hueSeed = Hash(col * 13 + 7, row * 29 + 11);
                    float grain = Mathf.PerlinNoise(x * 0.045f + 3.1f, y * 0.045f + 7.4f);

                    // Tepi bawah genteng melengkung lembut dengan bevel mulus
                    float curve = Mathf.Sin(localX * Mathf.PI) * 0.09f;
                    float sideDist = Mathf.Min(localX, 1f - localX);
                    float botDist = localY - curve * 0.35f;

                    float sideBevel = Mathf.SmoothStep(0.0f, 0.09f, sideDist);
                    float botBevel = Mathf.SmoothStep(0.0f, 0.14f, botDist);
                    float tileMask = sideBevel * botBevel;

                    // Profil ketinggian genteng bertumpuk (disimpan di Alpha untuk 3D Normal Mapping!)
                    float camber = Mathf.Sin(localX * Mathf.PI) * 0.12f;
                    float heightRelief = Mathf.Clamp01(tileMask * (0.45f + (1f - localY) * 0.38f + camber));

                    float lum = Mathf.Lerp(0.86f, 1.10f, tileSeed) * Mathf.Lerp(0.95f, 1.04f, grain);
                    lum *= Mathf.Lerp(0.76f, 1.05f, Mathf.SmoothStep(0f, 0.85f, localY));
                    lum *= Mathf.Lerp(0.56f, 1.0f, tileMask);

                    // Variasi halus antar-keping genteng seperti Gambar 5, 7, & 9 (beberapa keping lebih hangat krem/sage lembut)
                    float rTint = Mathf.Lerp(0.96f, 1.05f, tileSeed);
                    float gTint = hueSeed > 0.86f ? 1.03f : Mathf.Lerp(0.93f, 1.01f, tileSeed);
                    float bTint = hueSeed > 0.86f ? 0.99f : Mathf.Lerp(0.89f, 0.96f, hueSeed);

                    px[y * w + x] = new Color(
                        Mathf.Clamp01(lum * rTint),
                        Mathf.Clamp01(lum * gTint),
                        Mathf.Clamp01(lum * bTint),
                        heightRelief);
                }
            }
        }

        /// <summary>
        /// Batu pahat Ashlar halus ber-chamfer lembut untuk dinding pemukiman, jembatan, dan pondasi (Gambar 1, 2, 4, 6!).
        /// </summary>
        private static void PaintStoneMasonry(Color[] px, int w, int h)
        {
            const int rows = 8;
            float rowH = h / (float)rows;

            for (int y = 0; y < h; y++)
            {
                int row = Mathf.FloorToInt(y / rowH);
                float ly = (y - row * rowH) / rowH;
                float shift = (row % 2) * (w * 0.24f) + Hash(row, 13) * (w * 0.08f);
                int colsInRow = (row % 2 == 0) ? 4 : 5;
                float colW = w / (float)colsInRow;

                for (int x = 0; x < w; x++)
                {
                    float sx = (x + shift) % w;
                    int col = Mathf.FloorToInt(sx / colW);
                    float lx = (sx - col * colW) / colW;

                    float stoneRand = Hash(col * 23 + row, row * 41 + 9);
                    float warmRand = Hash(col * 11 + 3, row * 17 + 21);
                    float smoothGrain = Mathf.PerlinNoise(x * 0.035f + 11f, y * 0.035f + 23f);

                    // Sudut batu membulat halus (rounded chamfered ashlar blocks!)
                    float dx = Mathf.Min(lx, 1f - lx) * colW;
                    float dy = Mathf.Min(ly, 1f - ly) * rowH;
                    float cornerRadius = rowH * 0.14f;
                    float insetX = Mathf.Max(0f, cornerRadius - dx);
                    float insetY = Mathf.Max(0f, cornerRadius - dy);
                    float roundedEdgeDist = cornerRadius - Mathf.Sqrt(insetX * insetX + insetY * insetY);

                    float mortarMask = Mathf.SmoothStep(-1.5f, rowH * 0.09f, roundedEdgeDist);
                    float pillowBevel = Mathf.SmoothStep(0f, rowH * 0.24f, roundedEdgeDist);

                    float lum = Mathf.Lerp(0.88f, 1.08f, stoneRand) * Mathf.Lerp(0.95f, 1.04f, smoothGrain);
                    lum = Mathf.Lerp(0.60f, lum, mortarMask);
                    lum *= Mathf.Lerp(0.92f, 1.04f, pillowBevel);

                    float relief = Mathf.Clamp01(mortarMask * (0.35f + pillowBevel * 0.60f + (smoothGrain - 0.5f) * 0.08f));

                    px[y * w + x] = new Color(
                        Mathf.Clamp01(lum * Mathf.Lerp(0.97f, 1.04f, warmRand)),
                        Mathf.Clamp01(lum * 0.99f),
                        Mathf.Clamp01(lum * Mathf.Lerp(0.93f, 1.01f, 1f - warmRand)),
                        relief);
                }
            }
        }

        /// <summary>
        /// Ubin batu halaman pemukiman (Courtyard Flagstone Paving) krem-sandstone-sage bersudut bulat mulus (Gambar 5, 7, 9!).
        /// </summary>
        private static void PaintCourtyardFlagstone(Color[] px, int w, int h)
        {
            const int cells = 7;
            Vector2[,] pts = new Vector2[cells, cells];
            float[,] cellSeed = new float[cells, cells];
            float[,] cellHue = new float[cells, cells];

            for (int cy = 0; cy < cells; cy++)
            {
                for (int cx = 0; cx < cells; cx++)
                {
                    float jx = 0.22f + Hash(cx * 17 + 3, cy * 31 + 7) * 0.56f;
                    float jy = 0.22f + Hash(cx * 43 + 11, cy * 19 + 5) * 0.56f;
                    pts[cx, cy] = new Vector2(cx + jx, cy + jy);
                    cellSeed[cx, cy] = Hash(cx * 29 + 1, cy * 53 + 9);
                    cellHue[cx, cy] = Hash(cx * 61 + 13, cy * 37 + 3);
                }
            }

            for (int y = 0; y < h; y++)
            {
                float gy = (y / (float)h) * cells;
                int iy = Mathf.FloorToInt(gy);
                for (int x = 0; x < w; x++)
                {
                    float gx = (x / (float)w) * cells;
                    int ix = Mathf.FloorToInt(gx);

                    float d1 = 99f;
                    float d2 = 99f;
                    float bestSeed = 0.5f;
                    float bestHue = 0.5f;

                    for (int oy = -1; oy <= 1; oy++)
                    {
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int wx = (ix + ox + cells) % cells;
                            int wy = (iy + oy + cells) % cells;
                            Vector2 p = pts[wx, wy] + new Vector2(ix + ox - wx, iy + oy - wy);
                            // Chebyshev-blended rounded rectangular distance so stones look like dressed flagstones!
                            Vector2 diff = new Vector2(Mathf.Abs(gx - p.x), Mathf.Abs(gy - p.y));
                            float d = Mathf.Lerp(diff.magnitude, Mathf.Max(diff.x * 0.92f, diff.y * 1.08f), 0.58f);
                            if (d < d1)
                            {
                                d2 = d1;
                                d1 = d;
                                bestSeed = cellSeed[wx, wy];
                                bestHue = cellHue[wx, wy];
                            }
                            else if (d < d2)
                            {
                                d2 = d;
                            }
                        }
                    }

                    float edgeGap = d2 - d1;
                    float mortar = Mathf.SmoothStep(0.025f, 0.105f, edgeGap);
                    float bevel = Mathf.SmoothStep(0.04f, 0.24f, edgeGap);
                    float fine = Mathf.PerlinNoise(x * 0.03f + 5.2f, y * 0.03f + 9.8f);

                    float lum = Mathf.Lerp(0.90f, 1.07f, bestSeed) * Mathf.Lerp(0.96f, 1.03f, fine);
                    lum = Mathf.Lerp(0.64f, lum, mortar);
                    lum *= Mathf.Lerp(0.93f, 1.03f, bevel);

                    // Sesekali ubin bernuansa hijau-sage lembut atau terakota pucat seperti Gambar 5 & 7!
                    Color tint = new Color(1.01f, 0.99f, 0.94f);
                    if (bestHue > 0.87f) tint = new Color(0.90f, 0.99f, 0.93f);
                    else if (bestHue < 0.12f) tint = new Color(1.03f, 0.94f, 0.89f);

                    float relief = Mathf.Clamp01(mortar * (0.38f + bevel * 0.56f));
                    px[y * w + x] = new Color(
                        Mathf.Clamp01(lum * tint.r),
                        Mathf.Clamp01(lum * tint.g),
                        Mathf.Clamp01(lum * tint.b),
                        relief);
                }
            }
        }

        /// <summary>
        /// Plester kapur dinding rumah medieval yang sangat mulus & hangat (Smooth Cream Stucco - Gambar 1, 7, 9!).
        /// </summary>
        private static void PaintAgedPlaster(Color[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                float warmBase = Mathf.Lerp(0.92f, 1.02f, Mathf.SmoothStep(0f, 0.55f, v));
                for (int x = 0; x < w; x++)
                {
                    float softCloud = Mathf.PerlinNoise(x * 0.018f + 4.3f, y * 0.018f + 8.7f);
                    float trowel = Mathf.PerlinNoise(x * 0.065f + 19.1f, y * 0.055f + 2.5f);
                    float blend = softCloud * 0.72f + trowel * 0.28f;
                    float lum = warmBase * Mathf.Lerp(0.95f, 1.04f, blend);
                    float relief = Mathf.Clamp01(0.45f + blend * 0.32f);
                    px[y * w + x] = new Color(Mathf.Clamp01(lum), Mathf.Clamp01(lum * 0.99f), Mathf.Clamp01(lum * 0.96f), relief);
                }
            }
        }

        /// <summary>
        /// Papan & balok kayu ek serut halus 4K (Planed Oak Timber Beams & Planks - Gambar 5, 7, 8, 9!).
        /// </summary>
        private static void PaintPlanedTimber(Color[] px, int w, int h)
        {
            const int planks = 6;
            float plankW = w / (float)planks;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int pIdx = Mathf.FloorToInt(x / plankW);
                    float lx = (x - pIdx * plankW) / plankW;
                    float plankSeed = Hash(pIdx * 17 + 5, 31);

                    float grain = Mathf.PerlinNoise(x * 0.08f + plankSeed * 10f, y * 0.014f + 4.2f);
                    float ring = Mathf.Sin((grain * 5.5f + x * 0.012f) * Mathf.PI) * 0.5f + 0.5f;
                    float edgeDist = Mathf.Min(lx, 1f - lx);
                    float bevel = Mathf.SmoothStep(0.0f, 0.09f, edgeDist);

                    float lum = Mathf.Lerp(0.88f, 1.08f, plankSeed) * Mathf.Lerp(0.91f, 1.05f, ring * 0.6f + grain * 0.4f);
                    lum *= Mathf.Lerp(0.68f, 1.0f, bevel);
                    float relief = Mathf.Clamp01(bevel * (0.42f + ring * 0.35f));

                    px[y * w + x] = new Color(
                        Mathf.Clamp01(lum * 1.03f),
                        Mathf.Clamp01(lum * 0.97f),
                        Mathf.Clamp01(lum * 0.90f),
                        relief);
                }
            }
        }

        /// <summary>
        /// Kanopi garis-garis toko & bazar medieval (Striped Storefront Awning - Gambar 1, 2, 5!).
        /// </summary>
        private static void PaintStripedAwning(Color[] px, int w, int h)
        {
            const int stripes = 8;
            float stripeW = w / (float)stripes;
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    int sIdx = Mathf.FloorToInt(x / stripeW);
                    float lx = (x - sIdx * stripeW) / stripeW;
                    float rib = Mathf.Sin(lx * Mathf.PI);
                    float weave = Mathf.PerlinNoise(x * 0.18f, y * 0.18f);

                    bool creamStripe = (sIdx % 2 == 1);
                    Color baseCol = creamStripe
                        ? new Color(1.02f, 0.99f, 0.92f)
                        : new Color(0.84f, 0.88f, 0.84f); // Diwarnai oleh _BaseColor material (sage hijau / terakota hangat!)

                    float shade = Mathf.Lerp(0.86f, 1.05f, rib) * Mathf.Lerp(0.96f, 1.03f, weave) * Mathf.Lerp(0.90f, 1.03f, ny);
                    px[y * w + x] = new Color(
                        Mathf.Clamp01(baseCol.r * shade),
                        Mathf.Clamp01(baseCol.g * shade),
                        Mathf.Clamp01(baseCol.b * shade),
                        Mathf.Clamp01(0.35f + rib * 0.55f));
                }
            }
        }

        /// <summary>
        /// Serat kayu ek tua & kulit batang pohon vertikal.
        /// </summary>
        private static void PaintRoughBark(Color[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float ridge = Mathf.PerlinNoise(x * 0.14f + 7.2f, y * 0.028f + 3.8f);
                    float fine = Mathf.PerlinNoise(x * 0.32f + 21f, y * 0.08f + 13f);
                    float fissure = Mathf.Abs(ridge * 2f - 1f);
                    float lum = Mathf.Lerp(0.62f, 1.12f, fissure) * Mathf.Lerp(0.90f, 1.06f, fine);
                    px[y * w + x] = new Color(Mathf.Clamp01(lum * 1.04f), Mathf.Clamp01(lum * 0.96f), Mathf.Clamp01(lum * 0.88f), fissure);
                }
            }
        }

        /// <summary>
        /// Kaca jendela kisi-kisi kayu & timah hangat beresolusi tinggi (Gambar 1, 6, 7, 9!).
        /// </summary>
        private static void PaintLeadedWindow(Color[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)w;
                    bool outerFrame = nx < 0.075f || nx > 0.925f || ny < 0.075f || ny > 0.925f;
                    bool centerMullion = Mathf.Abs(nx - 0.5f) < 0.032f || Mathf.Abs(ny - 0.52f) < 0.032f;

                    float paneGridX = Mathf.Abs(((nx * 4f) - Mathf.Round(nx * 4f)));
                    float paneGridY = Mathf.Abs(((ny * 4f) - Mathf.Round(ny * 4f)));
                    bool muntin = paneGridX < 0.035f || paneGridY < 0.035f;

                    if (outerFrame || centerMullion)
                    {
                        px[y * w + x] = new Color(0.26f, 0.18f, 0.12f, 0.92f);
                    }
                    else if (muntin)
                    {
                        px[y * w + x] = new Color(0.38f, 0.27f, 0.18f, 0.78f);
                    }
                    else
                    {
                        float distCenter = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.5f, 0.44f));
                        float glow = Mathf.Lerp(1.10f, 0.80f, Mathf.Clamp01(distCenter * 1.35f));
                        px[y * w + x] = new Color(Mathf.Clamp01(glow), Mathf.Clamp01(glow * 0.93f), Mathf.Clamp01(glow * 0.76f), 0.30f);
                    }
                }
            }
        }

        /// <summary>
        /// Tekstur rimbun dedaunan pohon (ribuan helai daun kecil terang-gelap agar tajuk tidak tampak mulus).
        /// </summary>
        private static void PaintFoliageLeaves(Color[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float cluster = Mathf.PerlinNoise(x * 0.11f + 5.5f, y * 0.11f + 9.2f);
                    float leafA = Mathf.PerlinNoise(x * 0.36f + 17.3f, y * 0.36f + 31.7f);
                    float leafB = Mathf.PerlinNoise(x * 0.72f + 43.1f, y * 0.72f + 12.9f);

                    float leafDapple = cluster * 0.45f + leafA * 0.35f + leafB * 0.20f;
                    // Kontras celah bayangan antar helai daun vs pucuk daun terkena sinar matahari
                    float lum = leafDapple < 0.38f
                        ? Mathf.Lerp(0.56f, 0.78f, leafDapple / 0.38f)
                        : Mathf.Lerp(0.86f, 1.18f, (leafDapple - 0.38f) / 0.62f);

                    px[y * w + x] = new Color(
                        Mathf.Clamp01(lum * Mathf.Lerp(0.92f, 1.06f, leafA)),
                        Mathf.Clamp01(lum * 1.02f),
                        Mathf.Clamp01(lum * Mathf.Lerp(0.88f, 0.98f, cluster)),
                        1f);
                }
            }
        }

        /// <summary>
        /// Kulit pohon Birch / Silverwood putih krem dengan guratan lentisel hitam horizontal khas hutan Nordik/Eropa.
        /// </summary>
        private static void PaintBirchBark(Color[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float baseGrain = Mathf.PerlinNoise(x * 0.08f + 3.1f, y * 0.25f + 9.4f);
                    float knot = Mathf.PerlinNoise(x * 0.045f + 17.2f, y * 0.34f + 41.8f);
                    float stripe = Mathf.PerlinNoise(x * 0.03f + 5.7f, y * 0.52f + 12.3f);

                    float lum = Mathf.Lerp(0.84f, 0.99f, baseGrain);
                    if (knot > 0.74f || (stripe > 0.77f && (y % 13 < 4)))
                    {
                        lum = Mathf.Lerp(0.18f, 0.34f, baseGrain);
                    }

                    px[y * w + x] = new Color(lum, lum * 0.98f, lum * 0.94f, 1f);
                }
            }
        }

        /// <summary>
        /// Lembaran atap tembaga verdigris (standing-seam oxidized copper patina) untuk menara & kubah megah.
        /// </summary>
        private static void PaintCopperPatinaRoof(Color[] px, int w, int h)
        {
            const int ribs = 8;
            float ribW = w / (float)ribs;
            for (int y = 0; y < h; y++)
            {
                float panelSeamY = (y % 64) / 64f;
                for (int x = 0; x < w; x++)
                {
                    float lx = (x % ribW) / ribW;
                    float patina = Mathf.PerlinNoise(x * 0.07f + 14f, y * 0.07f + 29f);
                    bool seam = lx < 0.07f || lx > 0.93f || panelSeamY < 0.045f;
                    float lum = seam ? 0.62f : Mathf.Lerp(0.86f, 1.12f, patina);
                    px[y * w + x] = new Color(Mathf.Clamp01(lum * 0.90f), Mathf.Clamp01(lum * 1.04f), Mathf.Clamp01(lum * 0.98f), 1f);
                }
            }
        }

        /// <summary>
        /// Buket 34 helai daun runcing botanikal bertumpuk (512x512 RGBA Alpha-Cutout!)
        /// sehingga siluet tajuk pohon tidak lagi bulat mulus melainkan tajam berhelai-helai seperti game 3D modern!
        /// </summary>
        private static void PaintBroadleafCluster512(Color[] px, int w, int h)
        {
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.75f, 0.85f, 0.72f, 0f);

            const int leafCount = 36;
            for (int l = 0; l < leafCount; l++)
            {
                // Layer 0..17: daun dalam lebih gelap & besar; Layer 18..35: pucuk daun luar lebih cerah terkena matahari!
                float layer01 = l / (float)(leafCount - 1);
                float ringRadius = Mathf.Lerp(0.06f, 0.25f, Hash(l * 13 + 3, 71));
                float angle = l * 2.39996f + (Hash(l, 19) - 0.5f) * 0.35f; // Golden-angle phyllotaxis!

                Vector2 baseUv = new Vector2(0.5f, 0.5f) + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (ringRadius * 0.55f);
                float dirAng = angle + (Hash(l, 43) - 0.5f) * 0.55f;
                Vector2 fwd = new Vector2(Mathf.Cos(dirAng), Mathf.Sin(dirAng));
                Vector2 right = new Vector2(-fwd.y, fwd.x);

                float leafLen = Mathf.Lerp(0.29f, 0.22f, layer01) * Mathf.Lerp(0.88f, 1.14f, Hash(l, 97));
                float leafHalfW = leafLen * Mathf.Lerp(0.36f, 0.44f, Hash(l, 131));

                int minX = Mathf.Max(0, Mathf.FloorToInt((baseUv.x - leafLen - 0.05f) * w));
                int maxX = Mathf.Min(w - 1, Mathf.CeilToInt((baseUv.x + leafLen + 0.05f) * w));
                int minY = Mathf.Max(0, Mathf.FloorToInt((baseUv.y - leafLen - 0.05f) * h));
                int maxY = Mathf.Min(h - 1, Mathf.CeilToInt((baseUv.y + leafLen + 0.05f) * h));

                float baseTone = Mathf.Lerp(0.66f, 1.12f, layer01) * Mathf.Lerp(0.92f, 1.08f, Hash(l, 211));

                for (int y = minY; y <= maxY; y++)
                {
                    float v = (y + 0.5f) / h;
                    for (int x = minX; x <= maxX; x++)
                    {
                        float u = (x + 0.5f) / w;
                        Vector2 rel = new Vector2(u - baseUv.x, v - baseUv.y);
                        float along = Vector2.Dot(rel, fwd) / leafLen; // 0 = tangkai, 1 = ujung runcing daun
                        if (along < -0.05f || along > 1.03f) continue;

                        float t = Mathf.Clamp01(along);
                        // Profil daun meruncing bergerigi lembut (pointed botanical leaf with subtle serration)
                        float serration = 1f + Mathf.Sin(t * Mathf.PI * 5f) * 0.065f;
                        float profile = Mathf.Sin(Mathf.Pow(t, 0.76f) * Mathf.PI) * serration;
                        float maxW = Mathf.Max(0.002f, leafHalfW * profile);

                        float side = Mathf.Abs(Vector2.Dot(rel, right));
                        if (side > maxW) continue;

                        float edgeSoft = Mathf.Clamp01((maxW - side) / (maxW * 0.14f + 0.002f));
                        bool midrib = side < maxW * 0.09f && t < 0.86f;
                        float veinWave = Mathf.Abs(Mathf.Sin((t * 7f - side / maxW * 2.2f) * Mathf.PI));
                        bool subVein = veinWave > 0.94f && t > 0.12f && t < 0.88f;

                        float lum = baseTone * Mathf.Lerp(0.84f, 1.10f, t);
                        // Sedikit bayangan di tepi bawah daun agar tiap helai terpisah tegas dari daun di bawahnya!
                        if (edgeSoft < 0.42f) lum *= 0.74f;
                        else if (midrib || subVein) lum *= 1.10f;

                        Color leafCol = new Color(
                            Mathf.Clamp01(lum * Mathf.Lerp(0.94f, 1.05f, t)),
                            Mathf.Clamp01(lum * 1.02f),
                            Mathf.Clamp01(lum * 0.90f),
                            Mathf.Clamp01(edgeSoft * 1.4f));

                        int idx = y * w + x;
                        if (leafCol.a >= 0.5f || px[idx].a < 0.1f)
                        {
                            px[idx] = Color.Lerp(px[idx], leafCol, leafCol.a);
                            px[idx].a = Mathf.Max(px[idx].a, leafCol.a);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Ranting jarum pinus/cemara tajam menyebar (512x512 RGBA Alpha-Cutout!) untuk pohon Alpine Spruce.
        /// </summary>
        private static void PaintConiferNeedles512(Color[] px, int w, int h)
        {
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.65f, 0.82f, 0.68f, 0f);

            // 5 ranting kipas menyebar dari pangkal bawah tengah (0.5, 0.06) ke atas
            float[] twigAngles = { -0.68f, -0.34f, 0f, 0.34f, 0.68f };
            float[] twigLengths = { 0.66f, 0.80f, 0.88f, 0.80f, 0.66f };

            for (int b = 0; b < twigAngles.Length; b++)
            {
                Vector2 origin = new Vector2(0.5f, 0.05f);
                float ang = Mathf.PI * 0.5f + twigAngles[b];
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector2 perp = new Vector2(-dir.y, dir.x);
                float len = twigLengths[b];

                // Gambar jarum-jarum tajam di kiri-kanan ranting
                const int needlePairs = 26;
                for (int n = 0; n < needlePairs; n++)
                {
                    float nt = (n + 1f) / (needlePairs + 1f);
                    Vector2 stemPt = origin + dir * (nt * len);
                    float needleLen = Mathf.Lerp(0.15f, 0.055f, nt * 0.85f);

                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector2 nDir = (dir * 0.58f + perp * (s * 0.81f)).normalized;
                        float tone = Mathf.Lerp(0.76f, 1.14f, nt) * Mathf.Lerp(0.90f, 1.08f, Hash(b * 31 + n, s + 5));
                        DrawSharpNeedle(px, w, h, stemPt, stemPt + nDir * needleLen, 0.0075f, new Color(tone * 0.92f, tone * 1.04f, tone * 0.94f, 1f));
                    }
                }

                // Batang ranting kayu tipis di tengah
                DrawSharpNeedle(px, w, h, origin, origin + dir * (len * 0.88f), 0.008f, new Color(0.42f, 0.30f, 0.20f, 1f));
            }
        }

        private static void DrawSharpNeedle(Color[] px, int w, int h, Vector2 a, Vector2 b, float radiusUv, Color col)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - radiusUv * 2f) * w));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + radiusUv * 2f) * w));
            int minY = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y) - radiusUv * 2f) * h));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y) + radiusUv * 2f) * h));

            Vector2 ab = b - a;
            float lenSq = Mathf.Max(0.000001f, ab.sqrMagnitude);

            for (int y = minY; y <= maxY; y++)
            {
                float v = (y + 0.5f) / h;
                for (int x = minX; x <= maxX; x++)
                {
                    float u = (x + 0.5f) / w;
                    Vector2 p = new Vector2(u, v);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
                    float r = radiusUv * Mathf.Lerp(1.0f, 0.25f, t);
                    float dist = Vector2.Distance(p, a + ab * t);
                    if (dist <= r)
                    {
                        int idx = y * w + x;
                        px[idx] = col;
                    }
                }
            }
        }

        /// <summary>
        /// Helai rumput liar melengkung panjang + bunga buttercup kuning & semanggi putih (Referensi Gambar 3 & 5: EV Ganin Wild Grass & Buttercups!).
        /// </summary>
        private static void PaintWildGrassAndButtercups512(Color[] px, int w, int h)
        {
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.55f, 0.80f, 0.35f, 0f);

            const int blades = 38;
            for (int b = 0; b < blades; b++)
            {
                float tIdx = b / (float)(blades - 1);
                float startX = Mathf.Lerp(0.14f, 0.86f, tIdx) + (Hash(b, 17) - 0.5f) * 0.04f;
                float archDir = (startX - 0.5f) * 1.45f + (Hash(b, 31) - 0.5f) * 0.35f;
                float bladeH = Mathf.Lerp(0.48f, 0.88f, Hash(b, 53));
                float baseLum = Mathf.Lerp(0.62f, 1.12f, Hash(b, 79));

                Vector2 p0 = new Vector2(startX, 0.02f);
                Vector2 p1 = new Vector2(startX + archDir * 0.16f, bladeH * 0.55f);
                Vector2 p2 = new Vector2(Mathf.Clamp(startX + archDir * 0.38f, 0.03f, 0.97f), bladeH);

                const int segs = 14;
                for (int s = 0; s < segs; s++)
                {
                    float u0 = s / (float)segs;
                    float u1 = (s + 1) / (float)segs;
                    Vector2 a = EvalQuadBezier(p0, p1, p2, u0);
                    Vector2 c = EvalQuadBezier(p0, p1, p2, u1);
                    float rad = Mathf.Lerp(0.016f, 0.0025f, u0);
                    float lum = baseLum * Mathf.Lerp(0.68f, 1.18f, u0);
                    DrawSharpNeedle(px, w, h, a, c, rad, new Color(Mathf.Clamp01(lum * 0.88f), Mathf.Clamp01(lum * 1.05f), Mathf.Clamp01(lum * 0.72f), 1f));
                }

                // Tambahkan kelopak bunga Buttercup kuning cerah atau bunga putih kecil di ujung tangkai terpilih!
                if (b % 5 == 0)
                {
                    bool yellowButtercup = (b % 10 == 0);
                    Color petalCol = yellowButtercup ? new Color(1.0f, 0.86f, 0.18f, 1f) : new Color(0.99f, 0.99f, 0.94f, 1f);
                    float flR = yellowButtercup ? 0.036f : 0.024f;
                    PaintBlossomDot(px, w, h, p2, flR, petalCol);
                }
            }
        }

        /// <summary>
        /// Rumput Steppe keemasan + tangkai bulir alang-alang/cattail cokelat kemerahan (Referensi Gambar 4: EV Ganin Steppe Grass!).
        /// </summary>
        private static void PaintSteppeGrassAndReeds512(Color[] px, int w, int h)
        {
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.72f, 0.78f, 0.38f, 0f);

            const int blades = 34;
            for (int b = 0; b < blades; b++)
            {
                float tIdx = b / (float)(blades - 1);
                float startX = Mathf.Lerp(0.16f, 0.84f, tIdx);
                float archDir = (startX - 0.5f) * 1.25f + (Hash(b, 41) - 0.5f) * 0.25f;
                float bladeH = (b % 6 == 0) ? Mathf.Lerp(0.82f, 0.95f, Hash(b, 61)) : Mathf.Lerp(0.42f, 0.74f, Hash(b, 61));

                Vector2 p0 = new Vector2(startX, 0.02f);
                Vector2 p1 = new Vector2(startX + archDir * 0.14f, bladeH * 0.56f);
                Vector2 p2 = new Vector2(Mathf.Clamp(startX + archDir * 0.30f, 0.04f, 0.96f), bladeH);

                const int segs = 12;
                for (int s = 0; s < segs; s++)
                {
                    float u0 = s / (float)segs;
                    float u1 = (s + 1) / (float)segs;
                    Vector2 a = EvalQuadBezier(p0, p1, p2, u0);
                    Vector2 c = EvalQuadBezier(p0, p1, p2, u1);
                    float lum = Mathf.Lerp(0.68f, 1.15f, u0);
                    DrawSharpNeedle(px, w, h, a, c, Mathf.Lerp(0.014f, 0.0025f, u0), new Color(Mathf.Clamp01(lum * 1.02f), Mathf.Clamp01(lum * 1.00f), Mathf.Clamp01(lum * 0.64f), 1f));
                }

                // Tangkai bulir Cattail / Alang-alang cokelat oranye di atas rumput
                if (b % 6 == 0)
                {
                    Vector2 spikeStart = EvalQuadBezier(p0, p1, p2, 0.74f);
                    DrawSharpNeedle(px, w, h, spikeStart, p2, 0.019f, new Color(0.76f, 0.38f, 0.16f, 1f));
                }
            }
        }

        private static Vector2 EvalQuadBezier(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            float inv = 1f - t;
            return inv * inv * a + 2f * inv * t * b + t * t * c;
        }

        private static void PaintBlossomDot(Color[] px, int w, int h, Vector2 centerUv, float radiusUv, Color petalCol)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt((centerUv.x - radiusUv * 1.3f) * w));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt((centerUv.x + radiusUv * 1.3f) * w));
            int minY = Mathf.Max(0, Mathf.FloorToInt((centerUv.y - radiusUv * 1.3f) * h));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt((centerUv.y + radiusUv * 1.3f) * h));

            for (int y = minY; y <= maxY; y++)
            {
                float v = (y + 0.5f) / h;
                for (int x = minX; x <= maxX; x++)
                {
                    float u = (x + 0.5f) / w;
                    Vector2 d = new Vector2(u - centerUv.x, v - centerUv.y);
                    float ang = Mathf.Atan2(d.y, d.x);
                    float petalR = radiusUv * (0.82f + 0.22f * Mathf.Cos(ang * 5f));
                    float dist = d.magnitude;
                    if (dist <= petalR)
                    {
                        Color final = dist < radiusUv * 0.28f ? new Color(0.96f, 0.58f, 0.12f, 1f) : petalCol;
                        px[y * w + x] = final;
                    }
                }
            }
        }

        private static float Hash(int x, int y)
        {
            int n = x * 374761393 + y * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0x7fffffff) / (float)0x7fffffff;
        }

        private static void EnsureFolder(string parent, string folderName)
        {
            string fullPath = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(fullPath))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }
    }
}
