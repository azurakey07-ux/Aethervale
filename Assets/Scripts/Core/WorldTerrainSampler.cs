using System.Collections.Generic;
using UnityEngine;

namespace Aethervale.Core
{
    /// <summary>
    /// Sumber tunggal fungsi ketinggian dunia 528m x 528m (dipakai bersama oleh Editor Mesh Generator
    /// dan Runtime GridManager / Pondasi Lereng / Sawah Terasering / Kamera).
    /// Menghasilkan:
    /// - Tebing Plateau Bertingkat (Stepped Mesa Ledges) sesuai referensi EV Ganin Plateau & Steep Slopes.
    /// - Pilar Batu Monolit Meruncing (Wind-Blessed Spires).
    /// - Alur Sungai Berkelok Utuh + Kolam Teratai Tenang + Teluk Laut Tenggara.
    /// </summary>
    public static class WorldTerrainSampler
    {
        // Dunia Diperluas: v1.0 = 1056m x 1056m (-464..+592), v2.0 (BG3 Scale 3m/cell) = 1800m x 1800m (-720..+1080)!
        public const float WorldMinX = -464f;
        public const float WorldMaxX = 592f;
        public const float WorldMinZ = -454f;
        public const float WorldMaxZ = 602f;
        public const float WaterLevelY = -0.35f;

        public static float HorizontalScale { get; private set; } = 1.0f;
        public static float VerticalScale { get; private set; } = 1.0f;
        public static bool IsVersion2 => HorizontalScale > 1.5f;

        public static float ActiveWorldMinX => IsVersion2 ? -720f : WorldMinX;
        public static float ActiveWorldMaxX => IsVersion2 ? 1080f : WorldMaxX;
        public static float ActiveWorldMinZ => IsVersion2 ? -720f : WorldMinZ;
        public static float ActiveWorldMaxZ => IsVersion2 ? 1080f : WorldMaxZ;

        public static void SetWorldScale(float horizontalScale, float verticalScale)
        {
            HorizontalScale = Mathf.Max(0.5f, horizontalScale);
            VerticalScale = Mathf.Max(0.5f, verticalScale);
        }

        private static List<Vector2> _riverSpline;
        private static List<float> _riverHalfWidths;

        // Lokasi Hulu Air Terjun Tebing Gunung & Kolam Terjun (Waterfall Source)
        public static readonly Vector2 HeadwaterPlungePool = new Vector2(-78f, 150f);
        public const float HeadwaterPlungeRadius = 9.6f;
        public static readonly Vector2 WaterfallMiddleLedge = new Vector2(-82.5f, 158.2f);
        public static readonly Vector2 WaterfallUpperSpring = new Vector2(-87f, 166.8f);

        // Lokasi Gua Tambang Kristal Pegunungan (Crystal Mining Cave / Grotto)
        public static readonly Vector2 CrystalCaveCourtyard = new Vector2(-36f, 72f);
        public static readonly Vector2 CrystalCaveMountainDome = new Vector2(-42f, 84f);

        // Lokasi Kolam Teratai Alami & Danau Baru di Dunia 1056m!
        public static readonly Vector2 LilyPondWest = new Vector2(-28f, 26f);
        public const float LilyPondWestRadius = 8.5f;

        public static readonly Vector2 LilyPondEast = new Vector2(68f, 34f);
        public const float LilyPondEastRadius = 7.2f;

        public static readonly Vector2 EmeraldHighlandLake = new Vector2(148f, 236f);
        public const float EmeraldHighlandLakeRadius = 18.5f;

        public static readonly Vector2 AutumnMaplePond = new Vector2(-168f, -64f);
        public const float AutumnMaplePondRadius = 14.0f;

        public static readonly Vector2 EasternGoldenMesa = new Vector2(236f, 136f);
        public static readonly Vector2 HighlandSanctuaryPlateau = new Vector2(-182f, 208f);
        public static readonly Vector2 SkyPillarWaterfallIsland = new Vector2(198f, -118f);
        public static readonly Vector2 EmeraldCoveGorgeCenter = new Vector2(114f, -34f);

        public static IReadOnlyList<Vector2> GetRiverSpline()
        {
            EnsureRiverBuilt();
            return _riverSpline;
        }

        public static IReadOnlyList<float> GetRiverHalfWidths()
        {
            EnsureRiverBuilt();
            return _riverHalfWidths;
        }

        public static void EnsureRiverBuilt()
        {
            if (_riverSpline != null && _riverSpline.Count > 0)
            {
                return;
            }

            // Sungai berkelok utuh: Berawal tepat dari Kolam Air Terjun (-78, 150) -> Jembatan Kota (24, -8.2) -> Muara Delta Laut (136, -53)
            Vector2[] controlPts =
            {
                new Vector2(-78f, 150f),   // Tepat di pusat Kolam Air Terjun (Plunge Pool)!
                new Vector2(-66f, 128f),
                new Vector2(-58f, 102f),
                new Vector2(-62f, 74f),
                new Vector2(-44f, 48f),
                new Vector2(-46f, 22f),
                new Vector2(-24f, 2f),
                new Vector2(-4f, -10.5f),
                new Vector2(11f, -12.2f),
                new Vector2(24f, -8.2f),   // Jembatan Batu Medieval Utama!
                new Vector2(40f, -14.8f),
                new Vector2(58f, -11.5f),
                new Vector2(78f, -19.5f),
                new Vector2(98f, -29.5f),
                new Vector2(118f, -41.5f),
                new Vector2(138f, -54.0f)  // Melebur halus ke teluk laut tanpa menembus keluar batas peta!
            };

            float[] controlHalfWidths =
            {
                5.2f, 3.6f, 3.8f, 4.1f, 4.3f, 4.6f, 4.8f, 5.0f, 5.1f, 4.8f, 5.5f, 6.8f, 9.2f, 13.8f, 20.0f, 27.0f
            };

            _riverSpline = new List<Vector2>(240);
            _riverHalfWidths = new List<float>(240);

            const int subSteps = 12;
            for (int i = 0; i < controlPts.Length - 1; i++)
            {
                Vector2 p0 = controlPts[Mathf.Max(0, i - 1)];
                Vector2 p1 = controlPts[i];
                Vector2 p2 = controlPts[i + 1];
                Vector2 p3 = controlPts[Mathf.Min(controlPts.Length - 1, i + 2)];

                float w1 = controlHalfWidths[i];
                float w2 = controlHalfWidths[i + 1];

                int steps = (i == controlPts.Length - 2) ? subSteps + 1 : subSteps;
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)subSteps;
                    _riverSpline.Add(CatmullRom(p0, p1, p2, p3, t));
                    _riverHalfWidths.Add(Mathf.Lerp(w1, w2, t));
                }
            }
        }

        public static float SampleHeight(float wx, float wz)
        {
            EnsureRiverBuilt();
            float hScale = HorizontalScale;
            float vScale = VerticalScale;
            float rawH = SampleHeightBase(wx / hScale, wz / hScale);
            return Mathf.Approximately(vScale, 1.0f) ? rawH : WaterLevelY + (rawH - WaterLevelY) * vScale;
        }

        private static float SampleHeightBase(float wx, float wz)
        {

            // 1. Inti Alun-Alun Kota Awal (6..42 X, 4..40 Z) landai nyaman, selebihnya bebas berbukit & ber-plateau!
            float dxCore = Mathf.Max(0f, Mathf.Max(6f - wx, wx - 42f));
            float dzCore = Mathf.Max(0f, Mathf.Max(3f - wz, wz - 38f));
            float distFromTownCore = Mathf.Sqrt(dxCore * dxCore + dzCore * dzCore);
            float townCoreFlat = 1f - SmoothStep(0f, 12f, distFromTownCore);

            // Koridor jalan jembatan selatan (X=24, Z=-24..4) dijaga landai
            float bridgeRoadFlat = (1f - SmoothStep(2.2f, 7.5f, Mathf.Abs(wx - 24f))) *
                                   (1f - SmoothStep(0f, 8f, Mathf.Max(0f, Mathf.Max(-24f - wz, wz - 4f))));
            float flatMask = Mathf.Clamp01(Mathf.Max(townCoreFlat, bridgeRoadFlat * 0.85f));

            // 2. Geografi Benua Eropa Realistis (BG3 x Total War):
            //    - Tengah: Lembah Sungai Rhein/Danube + Perbukitan Hijau Bavaria/Tuscany organik
            //    - Utara: Pegunungan Alpen bergerigi bersalju + Celah Gunung (Mountain Passes) strategis
            //    - Barat: Dataran Tinggi & Tebing Batu Kapur Skotlandia/Highlands
            //    - Selatan/Tenggara: Teluk Mediterania berliku + Kepulauan lepas pantai
            float warpX = wx + (Mathf.PerlinNoise(wx * 0.0075f + 13.1f, wz * 0.0075f + 7.7f) - 0.5f) * 52f;
            float warpZ = wz + (Mathf.PerlinNoise(wx * 0.0075f + 41.9f, wz * 0.0075f + 29.3f) - 0.5f) * 52f;

            // Perbukitan Eropa bergelombang alami (multi-octave FBM rolling countryside)
            float hillOct1 = (Mathf.PerlinNoise(warpX * 0.012f + 5.2f, warpZ * 0.012f + 9.4f) - 0.34f) * 7.8f;
            float hillOct2 = (Mathf.PerlinNoise(warpX * 0.028f + 33.7f, warpZ * 0.028f + 17.2f) - 0.45f) * 3.2f;
            float hillOct3 = (Mathf.PerlinNoise(wx * 0.062f + 21.4f, wz * 0.062f + 11.8f) - 0.5f) * 0.95f;
            float meadowWave = hillOct1 + hillOct2;
            float subUndulation = hillOct3;

            // Tebing & Teras Dataran Tinggi Eropa (Highland Cliffs & Build-Ready Ridges)
            float rawPlateauNoise = Mathf.PerlinNoise(warpX * 0.0095f + 63.2f, warpZ * 0.0095f + 18.5f);
            float westHighlandBoost = SmoothStep(-45f, -155f, wx) * 0.35f;
            float plateauPresence = SmoothStep(20f, 65f, distFromTownCore) * SmoothStep(0.42f, 0.78f, rawPlateauNoise + westHighlandBoost);

            float stepHeight = 4.6f;
            float rawTerraceH = plateauPresence * 15.8f;
            float stepIndex = Mathf.Floor(rawTerraceH / stepHeight);
            float stepFrac = (rawTerraceH / stepHeight) - stepIndex;
            float terracedStep = (stepIndex + SmoothStep(0.62f, 0.92f, stepFrac)) * stepHeight;

            // Pegunungan Alpen Utara dengan 2 Celah Gunung Alami (Alpine Passes di X~18 & X~-65)
            float northPass1 = 1f - 0.72f * (1f - SmoothStep(10f, 28f, Mathf.Abs(wx - 18f)));
            float northPass2 = 1f - 0.65f * (1f - SmoothStep(12f, 32f, Mathf.Abs(wx + 65f)));
            float outerNorth = SmoothStep(128f, 360f, wz) * northPass1 * northPass2;
            float outerWest = SmoothStep(-145f, -340f, wx);
            float outerEast = SmoothStep(230f, 440f, wx) * SmoothStep(15f, 165f, wz);
            float outerSouthWest = SmoothStep(-145f, -340f, wz) * (1f - SmoothStep(35f, 105f, wx));
            float alpineMask = Mathf.Clamp01(Mathf.Max(Mathf.Max(outerNorth, outerWest), Mathf.Max(outerEast, outerSouthWest)));

            // Bebaskan danau & plateau bangunan dari sabuk gunung curam agar tetap nyaman dijelajahi
            Vector2 rawPt = new Vector2(wx, wz);
            float lakeClearance = SmoothStep(24f, 52f, Vector2.Distance(rawPt, EmeraldHighlandLake)) *
                                  SmoothStep(28f, 56f, Vector2.Distance(rawPt, EasternGoldenMesa)) *
                                  SmoothStep(26f, 54f, Vector2.Distance(rawPt, HighlandSanctuaryPlateau));
            alpineMask *= lakeClearance;

            float erodedPeak = SampleErodedAlpine(warpX, warpZ, wx, wz);
            float ridgeSharp = 1f - Mathf.Abs(Mathf.PerlinNoise(warpX * 0.022f + 7.1f, warpZ * 0.022f + 19.3f) * 2f - 1f);
            float foothillApron = Mathf.Pow(alpineMask, 1.3f) * 7.8f;
            float alpineHeight = foothillApron + Mathf.Pow(alpineMask, 1.12f) * (erodedPeak * 44.0f + ridgeSharp * ridgeSharp * 16.0f);

            // Pilar Batu Monolit Meruncing (Wind-Blessed Spires) di luar area inti
            float spireField = Mathf.PerlinNoise(wx * 0.038f + 91.7f, wz * 0.038f + 47.3f);
            float spireMask = SmoothStep(42f, 80f, distFromTownCore) * SmoothStep(0.82f, 0.95f, spireField) * lakeClearance;
            float spireBoost = spireMask * 10.5f;

            float height = (meadowWave + subUndulation) * SmoothStep(0f, 16f, distFromTownCore)
                         + terracedStep
                         + alpineHeight
                         + spireBoost;

            // Plateau khusus Kincir Angin Bukit (64, 72) -> rata di Y = 8.6m
            float distWindmill = Vector2.Distance(rawPt, new Vector2(64f, 72f));
            height = Mathf.Lerp(height, 8.6f, 1f - SmoothStep(4.5f, 11f, distWindmill));

            // Tanjung Tebing Mercusuar (68, -28) -> rata di Y = 4.8m
            float distLighthouse = Vector2.Distance(rawPt, new Vector2(68f, -28f));
            height = Mathf.Lerp(height, 4.8f, 1f - SmoothStep(3.5f, 9f, distLighthouse));

            height *= (1f - flatMask);

            // 2b. Tebing Bukit Batu Berlapis Asimetris Gua Alami (-36, 72 -> -43, 85) - Referensi Gambar 4 "Goblins Caves"!
            Vector2 pt2D = rawPt;
            Vector2 caveOffset = pt2D - CrystalCaveMountainDome;
            // Bentuk tapal kuda / punggungan asimetris (bukan bola mulus!) dengan teras batu bertingkat
            float caveEllipDist = Mathf.Sqrt((caveOffset.x * caveOffset.x) * 0.78f + (caveOffset.y * caveOffset.y) * 0.92f);
            if (caveEllipDist < 28f)
            {
                float cragNoise = Mathf.PerlinNoise(wx * 0.085f + 17.4f, wz * 0.085f + 31.2f);
                float domeRaw = (1f - SmoothStep(5.5f, 27.5f, caveEllipDist)) * (16.5f + cragNoise * 5.2f);
                // Pahat bertingkat (stepped cliff strata) agar punggung bukit gua berlapis alami
                float strataStep = Mathf.Floor(domeRaw / 3.4f) * 3.4f + SmoothStep(0.35f, 0.85f, (domeRaw % 3.4f) / 3.4f) * 3.4f;
                height = Mathf.Max(height, Mathf.Lerp(height, strataStep, 1f - SmoothStep(14f, 28f, caveEllipDist)));
            }

            // Pelataran mulut Gua Tambang (-36, 72) landai alami dengan sedikit cekungan tanah lembap di ambang pintu gua
            float distCaveMouth = Vector2.Distance(pt2D, CrystalCaveCourtyard);
            if (distCaveMouth < 13.5f)
            {
                float courtyardBlend = 1f - SmoothStep(7.0f, 13.5f, distCaveMouth);
                height = Mathf.Lerp(height, 0.62f, courtyardBlend);
            }

            // 3. Tebing Gunung Hulu Air Terjun Bertingkat & Kolam Terjun (Waterfall Source!)
            float distBehindFalls = Vector2.Distance(pt2D, new Vector2(-89f, 170f));
            if (distBehindFalls < 34f)
            {
                // Angkat dinding tebing batu tapal kuda di belakang mata air terjun (hingga Y = 22m)
                float massifBlend = 1f - SmoothStep(10f, 34f, distBehindFalls);
                height = Mathf.Max(height, Mathf.Lerp(height, 21.5f, massifBlend));
            }

            // Cekungan Mata Air Atas (Y = 14.4m) & Teras Batu Tengah (Y = 6.5m) tempat air terjun mengalir turun
            height = CarvePond(wx, wz, height, WaterfallUpperSpring, 5.6f, 14.4f);
            height = CarvePond(wx, wz, height, WaterfallMiddleLedge, 5.0f, 6.5f);

            // Kolam Terjun Utama (Plunge Pool di -78, 150) sebagai titik awal sungai!
            height = CarvePond(wx, wz, height, HeadwaterPlungePool, HeadwaterPlungeRadius, -2.45f);

            // 3b. Kolam Teratai Tenang & Danau Dataran Baru Dunia 1056m
            height = CarvePond(wx, wz, height, LilyPondWest, LilyPondWestRadius, -1.05f);
            height = CarvePond(wx, wz, height, LilyPondEast, LilyPondEastRadius, -1.05f);
            height = CarvePond(wx, wz, height, EmeraldHighlandLake, EmeraldHighlandLakeRadius, -1.85f);
            height = CarvePond(wx, wz, height, AutumnMaplePond, AutumnMaplePondRadius, -1.55f);

            // Plateau Rata Luas Baru untuk Ekspansi Kota Luar (Eastern Golden Mesa & Highland Sanctuary)
            float distEastMesa = Vector2.Distance(pt2D, EasternGoldenMesa);
            if (distEastMesa < 36f)
            {
                height = Mathf.Lerp(height, 12.6f, 1f - SmoothStep(20f, 36f, distEastMesa));
            }

            float distHighlandSanctuary = Vector2.Distance(pt2D, HighlandSanctuaryPlateau);
            if (distHighlandSanctuary < 34f)
            {
                height = Mathf.Lerp(height, 14.2f, 1f - SmoothStep(18f, 34f, distHighlandSanctuary));
            }

            // 4. Teluk Mediterania Berliku + 2 Pulau Strategis Lepas Pantai (bisa disambung jembatan panjang / kapal!)
            float coastWarp = (Mathf.PerlinNoise(wx * 0.015f + 9.2f, wz * 0.015f + 22.1f) - 0.5f) * 28f;
            float seaMask = SmoothStep(72f + coastWarp, 122f + coastWarp, wx) * SmoothStep(-6f + coastWarp * 0.5f, -46f + coastWarp * 0.5f, wz);
            if (seaMask > 0.001f)
            {
                float archipelagoNoise = SmoothStep(0.66f, 0.86f, Mathf.PerlinNoise(wx * 0.016f + 12f, wz * 0.016f + 33f));
                float seaStackNoise = SmoothStep(0.84f, 0.94f, Mathf.PerlinNoise(wx * 0.045f + 71f, wz * 0.045f + 19f));
                float islandMask = SmoothStep(165f, 225f, wx) * SmoothStep(-70f, -130f, wz);
                float islandH = archipelagoNoise * 7.8f + seaStackNoise * 10.5f;
                float seaBed = Mathf.Lerp(-3.3f, islandH, Mathf.Clamp01((archipelagoNoise + seaStackNoise * 0.5f) * islandMask));
                height = Mathf.Lerp(height, seaBed, seaMask);
            }

            // 2 Pulau Eropa Mediterania (Harbor Watch Isle & Mediterranean Trade Isle)
            float distHarborIsle = Vector2.Distance(pt2D, new Vector2(102f, -68f));
            if (distHarborIsle < 24f)
            {
                float isle = (1f - SmoothStep(9f, 23f, distHarborIsle)) * 6.8f;
                height = Mathf.Max(height, -2.0f + isle);
            }
            float distMedIsle = Vector2.Distance(pt2D, new Vector2(158f, -86f));
            if (distMedIsle < 32f)
            {
                float isle = (1f - SmoothStep(14f, 31f, distMedIsle)) * 9.2f;
                height = Mathf.Max(height, -2.2f + isle);
            }

            // 4b. Sinkronisasi Teluk Zamrud (EmeraldCoveGorgeCenter 114, -34) & Bukit Mata Air di Belakang Air Terjunnya!
            Vector2 coveSpringCenter = new Vector2(EmeraldCoveGorgeCenter.x + 2.0f, EmeraldCoveGorgeCenter.y + 21.5f); // (116, -12.5)
            float distCoveBluff = Vector2.Distance(pt2D, coveSpringCenter);
            if (distCoveBluff < 16.5f)
            {
                float bluffBlend = 1f - SmoothStep(7.5f, 16.5f, distCoveBluff);
                height = Mathf.Lerp(height, 10.85f, bluffBlend);
                // Cekungan kolam mata air utuh di puncak bukit tepat di belakang bibir air terjun Teluk Zamrud
                if (distCoveBluff < 6.2f)
                {
                    height = Mathf.Lerp(height, 9.35f, 1f - SmoothStep(3.8f, 6.2f, distCoveBluff));
                }
            }
            // Pastikan dasar laguna di antara dinding ngarai Teluk Zamrud terendam utuh & menyatu mulus ke laut
            Vector2 coveOffset = pt2D - EmeraldCoveGorgeCenter;
            float coveEllip = Mathf.Sqrt((coveOffset.x * coveOffset.x) * 0.55f + (coveOffset.y * coveOffset.y) * 1.15f);
            if (coveEllip < 15.5f && wz < EmeraldCoveGorgeCenter.y + 10.2f)
            {
                height = Mathf.Lerp(height, -2.55f, 1f - SmoothStep(9.5f, 15.5f, coveEllip));
            }

            // Pulau Monolit Pencakar Langit Berair-Terjun (Referensi Gambar 12: "Concept 3" Sky-Pillar Island!)
            float distSkyIsland = Vector2.Distance(pt2D, SkyPillarWaterfallIsland);
            if (distSkyIsland < 24f)
            {
                float pedestal = (1f - SmoothStep(9f, 23f, distSkyIsland)) * 8.5f;
                float sheerSpire = (1f - SmoothStep(4.6f, 8.2f, distSkyIsland)) * 34.0f;
                height = Mathf.Max(height, -0.2f + pedestal + sheerSpire);
            }

            // 5. Pahatan Sungai Utama + Anak Sungai Timur (European River Basin untuk Irigasi & Jembatan!)
            GetClosestRiverInfo(pt2D, out float riverDist, out float halfWidth);
            const float bankWidth = 5.6f;
            if (riverDist < halfWidth + bankWidth)
            {
                float channelFactor = 1f - SmoothStep(halfWidth * 0.80f, halfWidth + bankWidth, riverDist);
                height = Mathf.Lerp(height, -2.45f, channelFactor);
            }

            // Anak Sungai Timur (mengalir dari Dataran Tinggi Timur (92, 96) ke muara Sungai Utama di (58, -11))
            float tribDist = DistancePointToSegment2D(pt2D, new Vector2(92f, 96f), new Vector2(58f, -11f));
            float tribMeander = Mathf.Sin(wz * 0.06f) * 4.5f;
            float tribDistWarped = Mathf.Abs(tribDist + tribMeander * 0.35f);
            if (tribDistWarped < 6.2f && wz > -13f && wz < 98f)
            {
                float tribT = 1f - SmoothStep(2.2f, 6.2f, tribDistWarped);
                height = Mathf.Lerp(height, -1.65f, tribT);
            }

            return height;
        }

        private static float DistancePointToSegment2D(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            float t = lenSq > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        public struct DynamicBridgeDeck
        {
            public Vector3 start;
            public Vector3 end;
            public float halfWidth;
            public float archRise;
        }

        private static readonly List<DynamicBridgeDeck> DynamicBridges = new List<DynamicBridgeDeck>();

        public static void ClearDynamicBridges() => DynamicBridges.Clear();

        public static void RegisterDynamicBridge(Vector3 start, Vector3 end, float width, float archRise)
        {
            DynamicBridges.Add(new DynamicBridgeDeck
            {
                start = start,
                end = end,
                halfWidth = Mathf.Max(1.8f, width * 0.55f),
                archRise = archRise
            });
        }

        public static bool TryGetDynamicBridgeHeight(float wx, float wz, out float deckY)
        {
            Vector2 p = new Vector2(wx, wz);
            for (int i = 0; i < DynamicBridges.Count; i++)
            {
                DynamicBridgeDeck br = DynamicBridges[i];
                Vector2 a = new Vector2(br.start.x, br.start.z);
                Vector2 b = new Vector2(br.end.x, br.end.z);
                Vector2 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                if (lenSq < 1f) continue;
                float t = Vector2.Dot(p - a, ab) / lenSq;
                if (t < -0.05f || t > 1.05f) continue;
                float clampedT = Mathf.Clamp01(t);
                Vector2 proj = a + ab * clampedT;
                if (Vector2.Distance(p, proj) <= br.halfWidth)
                {
                    float baseY = Mathf.Lerp(br.start.y, br.end.y, clampedT);
                    deckY = baseY + Mathf.Sin(clampedT * Mathf.PI) * br.archRise;
                    return true;
                }
            }
            deckY = 0f;
            return false;
        }

        public static float SampleWalkableHeight(float wx, float wz)
        {
            float terrainY = SampleHeight(wx, wz);
            if (TryGetDynamicBridgeHeight(wx, wz, out float bridgeY))
            {
                return Mathf.Max(terrainY, bridgeY);
            }
            return terrainY;
        }

        public static Vector3 SampleNormal(float wx, float wz)
        {
            float eps = 0.55f * HorizontalScale;
            float hL = SampleHeight(wx - eps, wz);
            float hR = SampleHeight(wx + eps, wz);
            float hD = SampleHeight(wx, wz - eps);
            float hU = SampleHeight(wx, wz + eps);
            return new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
        }

        public static bool IsNearBridgeDeck(float wx, float wz)
        {
            if (TryGetDynamicBridgeHeight(wx, wz, out _)) return true;
            float bx = wx / HorizontalScale;
            float bz = wz / HorizontalScale;
            return Mathf.Abs(bx - 24f) < 3.2f && bz > -16.5f && bz < -0.5f;
        }

        public static void GetClosestRiverInfo(Vector2 pt, out float minDist, out float halfWidthAtClosest)
        {
            EnsureRiverBuilt();
            minDist = float.MaxValue;
            halfWidthAtClosest = 4.5f;

            for (int i = 0; i < _riverSpline.Count - 1; i++)
            {
                Vector2 a = _riverSpline[i];
                Vector2 b = _riverSpline[i + 1];
                Vector2 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                float t = lenSq > 0.0001f ? Mathf.Clamp01(Vector2.Dot(pt - a, ab) / lenSq) : 0f;
                Vector2 proj = a + ab * t;
                float d = Vector2.Distance(pt, proj);
                if (d < minDist)
                {
                    minDist = d;
                    halfWidthAtClosest = Mathf.Lerp(_riverHalfWidths[i], _riverHalfWidths[i + 1], t);
                }
            }
        }

        private static float CarvePond(float wx, float wz, float currentH, Vector2 center, float radius, float bedY)
        {
            float d = Vector2.Distance(new Vector2(wx, wz), center);
            // Untuk kolam dataran rendah (bedY < WaterLevelY), ratakan sabuk tepi bukit di sekelilingnya dulu
            // supaya bukit di depannya tidak memotong separuh permukaan air kolam!
            if (bedY < WaterLevelY)
            {
                if (d >= radius + 11.5f)
                {
                    return currentH;
                }
                float bankCollarH = WaterLevelY + 0.62f;
                float collarBlend = 1f - SmoothStep(radius + 3.2f, radius + 11.5f, d);
                float leveledH = Mathf.Lerp(currentH, Mathf.Min(currentH, bankCollarH + 0.85f), collarBlend);
                if (d >= radius + 3.4f)
                {
                    return leveledH;
                }
                float basinT = 1f - SmoothStep(radius * 0.80f, radius + 3.4f, d);
                return Mathf.Lerp(leveledH, bedY, basinT);
            }

            if (d >= radius + 3.2f)
            {
                return currentH;
            }

            float t = 1f - SmoothStep(radius * 0.72f, radius + 3.2f, d);
            return Mathf.Lerp(currentH, bedY, t);
        }

        /// <summary>
        /// Geomorfolgi Gunung Realistis 3D:
        /// 1. Punggungan utama tajam (Tectonic Arête Spine) + cabang punggungan sekunder (Spur Ridges).
        /// 2. Alur lembah erosi air/glasial (Fluvial Chutes & Gullies) di lereng curam.
        /// 3. Puncak piramidal bertingkat asimetris (menghindari bentuk kerucut/gundukan bulat sederhana).
        /// </summary>
        private static float SampleErodedAlpine(float warpX, float warpZ, float rawX, float rawZ)
        {
            // 1. Punggungan Utama (Primary Mountain Spine Ridges)
            float spineN1 = Mathf.PerlinNoise(warpX * 0.0068f + 11.4f, warpZ * 0.0068f + 27.9f);
            float spineRidge1 = 1f - Mathf.Abs(spineN1 * 2f - 1f);
            spineRidge1 = Mathf.Pow(spineRidge1, 1.85f);

            // Cabang Punggungan Silang (Secondary Spur Ridges)
            float rotX = warpX * 0.80f - warpZ * 0.60f;
            float rotZ = warpX * 0.60f + warpZ * 0.80f;
            float spineN2 = Mathf.PerlinNoise(rotX * 0.0115f + 53.2f, rotZ * 0.0115f + 19.6f);
            float spurRidge = 1f - Mathf.Abs(spineN2 * 2f - 1f);
            spurRidge = Mathf.Pow(spurRidge, 2.15f);

            // 2. Multi-Octave Slope-Damped Ridged Multifractal untuk detail tebing puncak
            float detailSum = 0f;
            float amp = 0.42f;
            float freq = 0.018f;
            Vector2 gradAccum = Vector2.zero;

            for (int oct = 0; oct < 4; oct++)
            {
                float sx = rawX * freq + oct * 19.3f;
                float sz = rawZ * freq + oct * 33.7f;
                float n = Mathf.PerlinNoise(sx, sz);
                float nx = Mathf.PerlinNoise(sx + 0.07f, sz) - n;
                float nz = Mathf.PerlinNoise(sx, sz + 0.07f) - n;
                gradAccum += new Vector2(nx, nz) * 11f;

                float r = 1f - Mathf.Abs(n * 2f - 1f);
                r *= r;
                float damp = 1f / (1f + 0.52f * gradAccum.sqrMagnitude);
                detailSum += amp * r * damp;

                freq *= 2.18f;
                amp *= 0.46f;
            }

            // 3. Lembah Erosi Lereng (Fluvial Erosion Gullies / Chutes) yang memahat alur V alami di sisi gunung
            float gullyWave = Mathf.PerlinNoise(rawX * 0.032f + spineN1 * 2.4f, rawZ * 0.032f + spineN2 * 2.4f);
            float gullyChannel = 1f - SmoothStep(0.0f, 0.22f, Mathf.Abs(gullyWave - 0.5f));
            // Erosi paling dalam di lereng menengah, berkurang di puncak tajam & kaki landai
            float baseMassif = spineRidge1 * 0.62f + spurRidge * 0.34f + detailSum * 0.52f;
            float midSlopeMask = SmoothStep(0.18f, 0.55f, baseMassif) * (1f - SmoothStep(0.78f, 1.05f, baseMassif));
            float carved = baseMassif - gullyChannel * midSlopeMask * 0.22f;

            // Variasi ketinggian puncak makro agar siluet barisan gunung naik-turun alami (tidak seragam!)
            float macroPeakMod = Mathf.Lerp(0.62f, 1.28f, Mathf.PerlinNoise(rawX * 0.0042f + 81.2f, rawZ * 0.0042f + 39.5f));
            return Mathf.Max(0f, carved * macroPeakMod);
        }

        private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
