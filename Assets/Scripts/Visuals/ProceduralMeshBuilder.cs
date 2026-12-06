using System.Collections.Generic;
using UnityEngine;

namespace Aethervale.Visuals
{
    /// <summary>
    /// Generator mesh arsitektur medieval 4K ber-bevel mulus (Smooth-Normal Chamfered & Curved Architecture):
    /// - Kotak ber-chamfer C1 halus (CreateSmoothChamferedBoxMesh) pengganti kubus tajam.
    /// - Pelataran ubin batu interlocking tidak beraturan (CreateFlagstoneCourtyardBaseMesh - Gambar 5, 7, 9).
    /// - Atap pelana & Bellcast melengkung mulus ber-resolusi tinggi lengkap dengan bubungan bulat.
    /// - Jendela Oriel gantung, kanopi toko miring melengkung, & jembatan kanal lengkung batu/kayu.
    /// </summary>
    public static class ProceduralMeshBuilder
    {
        private static Mesh _runtimeUnitChamferBox;

        public static Mesh GetOrCreateRuntimeChamferBox()
        {
            if (_runtimeUnitChamferBox == null)
            {
                _runtimeUnitChamferBox = CreateSmoothChamferedBoxMesh(Vector3.one, 0.055f);
            }
            return _runtimeUnitChamferBox;
        }

        /// <summary>
        /// Membangun kotak 3D bersudut bulat/bevel halus (C1-continuous analytical rounded-chamfer box)
        /// sehingga setiap dinding, balok kayu, cerobong, meja, & batu pondasi memantulkan cahaya mulus tanpa siku tajam.
        /// </summary>
        public static Mesh CreateSmoothChamferedBoxMesh(Vector3 size, float bevel = 0.045f)
        {
            Mesh mesh = new Mesh { name = "SmoothChamferBox" };
            Vector3 half = new Vector3(
                Mathf.Max(0.01f, size.x * 0.5f),
                Mathf.Max(0.01f, size.y * 0.5f),
                Mathf.Max(0.01f, size.z * 0.5f));

            Vector3 bVec = new Vector3(
                Mathf.Min(bevel, half.x * 0.36f),
                Mathf.Min(bevel, half.y * 0.36f),
                Mathf.Min(bevel, half.z * 0.36f));

            // 6 non-uniform samples per axis across each face: crisp flat center + 2-step smooth rounded bevel on every edge/corner!
            float[] gridT = { -1f, -0.92f, -0.78f, 0.78f, 0.92f, 1f };
            int gLen = gridT.Length;

            List<Vector3> verts = new List<Vector3>(gLen * gLen * 6);
            List<Vector3> norms = new List<Vector3>(gLen * gLen * 6);
            List<Vector2> uvs = new List<Vector2>(gLen * gLen * 6);
            List<int> tris = new List<int>((gLen - 1) * (gLen - 1) * 36);

            Vector3[] faceNormals =
            {
                Vector3.forward, Vector3.back,
                Vector3.right,   Vector3.left,
                Vector3.up,      Vector3.down
            };
            Vector3[] faceRights =
            {
                Vector3.left,    Vector3.right,
                Vector3.forward, Vector3.back,
                Vector3.right,   Vector3.right
            };
            Vector3[] faceUps =
            {
                Vector3.up,      Vector3.up,
                Vector3.up,      Vector3.up,
                Vector3.forward, Vector3.back
            };

            for (int f = 0; f < 6; f++)
            {
                int baseV = verts.Count;
                Vector3 fn = faceNormals[f];
                Vector3 fr = faceRights[f];
                Vector3 fu = faceUps[f];

                float uvSpanU = Mathf.Abs(Vector3.Dot(fr, size));
                float uvSpanV = Mathf.Abs(Vector3.Dot(fu, size));

                for (int iy = 0; iy < gLen; iy++)
                {
                    for (int ix = 0; ix < gLen; ix++)
                    {
                        // Map gridT onto face so outer rings sit right inside the bevel zone
                        Vector3 unitCube = fn + fr * gridT[ix] + fu * gridT[iy];
                        Vector3 raw = Vector3.Scale(unitCube, half);

                        Vector3 core = new Vector3(
                            Mathf.Clamp(raw.x, -(half.x - bVec.x), half.x - bVec.x),
                            Mathf.Clamp(raw.y, -(half.y - bVec.y), half.y - bVec.y),
                            Mathf.Clamp(raw.z, -(half.z - bVec.z), half.z - bVec.z));

                        Vector3 diff = raw - core;
                        Vector3 scaledN = new Vector3(
                            bVec.x > 1e-5f ? diff.x / bVec.x : 0f,
                            bVec.y > 1e-5f ? diff.y / bVec.y : 0f,
                            bVec.z > 1e-5f ? diff.z / bVec.z : 0f);

                        Vector3 smoothN = scaledN.sqrMagnitude > 1e-6f ? scaledN.normalized : fn;
                        Vector3 roundedPos = core + Vector3.Scale(smoothN, bVec);

                        verts.Add(roundedPos);
                        norms.Add(smoothN);

                        float u01 = (gridT[ix] + 1f) * 0.5f;
                        float v01 = (gridT[iy] + 1f) * 0.5f;
                        uvs.Add(new Vector2(u01 * Mathf.Max(0.5f, uvSpanU * 0.65f), v01 * Mathf.Max(0.5f, uvSpanV * 0.65f)));
                    }
                }

                for (int iy = 0; iy < gLen - 1; iy++)
                {
                    for (int ix = 0; ix < gLen - 1; ix++)
                    {
                        int i0 = baseV + iy * gLen + ix;
                        int i1 = i0 + 1;
                        int i2 = i0 + gLen;
                        int i3 = i2 + 1;

                        tris.Add(i0); tris.Add(i2); tris.Add(i1);
                        tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    }
                }
            }

            ApplyToMesh(mesh, verts, norms, uvs, tris);
            return mesh;
        }

        /// <summary>
        /// Pelataran pondasi ubin batu krem-sandstone ber-bevel halus dengan batu tepi menjorok organik (Gambar 5, 7, & 9!).
        /// </summary>
        public static Mesh CreateFlagstoneCourtyardBaseMesh(float widthX, float lengthZ, float heightY = 0.18f, int seed = 101)
        {
            Mesh mesh = new Mesh { name = $"FlagstoneCourtyardBase_{Mathf.RoundToInt(widthX)}x{Mathf.RoundToInt(lengthZ)}" };
            List<Vector3> verts = new List<Vector3>(1400);
            List<Vector3> norms = new List<Vector3>(1400);
            List<Vector2> uvs = new List<Vector2>(1400);
            List<int> tris = new List<int>(2200);

            // Inti dasar batu ber-bevel halus
            AppendRoundedBlock(verts, norms, uvs, tris, new Vector3(0f, heightY * 0.44f, 0f), new Vector3(widthX - 0.08f, heightY * 0.88f, lengthZ - 0.08f), 0.045f);

            // Grid ubin batu pelataran individual ber-bevel dengan variasi tinggi mikro & batu tepi menjorok alami!
            int cols = Mathf.Max(3, Mathf.RoundToInt(widthX * 2.2f));
            int rows = Mathf.Max(3, Mathf.RoundToInt(lengthZ * 2.2f));
            float stepX = widthX / cols;
            float stepZ = lengthZ / rows;

            for (int iz = 0; iz < rows; iz++)
            {
                for (int ix = 0; ix < cols; ix++)
                {
                    bool isBorder = ix == 0 || ix == cols - 1 || iz == 0 || iz == rows - 1;
                    float hRand = Hash01(ix * 31 + seed, iz * 47 + seed);
                    float outPush = isBorder ? (hRand - 0.32f) * 0.09f : 0f;

                    float cx = -widthX * 0.5f + (ix + 0.5f) * stepX;
                    float cz = -lengthZ * 0.5f + (iz + 0.5f) * stepZ;
                    if (ix == 0) cx -= outPush;
                    else if (ix == cols - 1) cx += outPush;
                    if (iz == 0) cz -= outPush;
                    else if (iz == rows - 1) cz += outPush;

                    float slabH = 0.055f + hRand * 0.016f;
                    float sx = stepX * (isBorder ? (0.94f + hRand * 0.14f) : 0.94f);
                    float sz = stepZ * (isBorder ? (0.94f + (1f - hRand) * 0.14f) : 0.94f);

                    AppendRoundedBlock(
                        verts, norms, uvs, tris,
                        new Vector3(cx, heightY - slabH * 0.35f, cz),
                        new Vector3(sx, slabH, sz),
                        0.022f);
                }
            }

            ApplyToMesh(mesh, verts, norms, uvs, tris);
            return mesh;
        }

        /// <summary>
        /// Atap pelana melengkung halus (Smooth Bellcast Gabled Roof) dengan normal kontinu mulus + bubungan bulat.
        /// </summary>
        public static Mesh CreateGabledRoofMesh(float widthX, float heightY, float lengthZ, float thickness = 0.08f)
        {
            Mesh mesh = new Mesh { name = "SmoothMedievalGabledRoof" };
            List<Vector3> verts = new List<Vector3>(520);
            List<Vector3> norms = new List<Vector3>(520);
            List<Vector2> uvs = new List<Vector2>(520);
            List<int> tris = new List<int>(920);

            const int segsZ = 8;
            const int segsSlope = 6;
            float hx = widthX * 0.5f;
            float hz = lengthZ * 0.5f;
            float slopeWorldLen = Mathf.Sqrt(hx * hx + heightY * heightY);
            float uvScaleZ = Mathf.Max(1f, lengthZ * 0.72f);
            float uvScaleSlope = Mathf.Max(1f, slopeWorldLen * 0.82f);

            Vector3 EvalSlope(int sideSign, float uSlope, float vLen)
            {
                float z = Mathf.Lerp(-hz, hz, vLen);
                float midSag = Mathf.Sin(vLen * Mathf.PI) * (heightY * 0.065f);
                // Sweeping curved bellcast eave flare (persis kelengkungan atap Gambar 5, 7, & 9!)
                float flareCurve = Mathf.Pow(uSlope, 1.24f);
                float x = Mathf.Lerp(hx * sideSign, 0f, uSlope);
                float y = flareCurve * (heightY - midSag);
                return new Vector3(x, y, z);
            }

            Vector3 EvalSlopeNormal(int sideSign, float uSlope, float vLen)
            {
                const float eps = 0.02f;
                Vector3 pC = EvalSlope(sideSign, uSlope, vLen);
                Vector3 pU = EvalSlope(sideSign, Mathf.Min(1f, uSlope + eps), vLen) - EvalSlope(sideSign, Mathf.Max(0f, uSlope - eps), vLen);
                Vector3 pV = EvalSlope(sideSign, uSlope, Mathf.Min(1f, vLen + eps)) - EvalSlope(sideSign, uSlope, Mathf.Max(0f, vLen - eps));
                Vector3 n = sideSign < 0 ? Vector3.Cross(pV, pU) : Vector3.Cross(pU, pV);
                if (n.y < 0f) n = -n;
                return n.normalized;
            }

            for (int side = -1; side <= 1; side += 2)
            {
                int baseIdx = verts.Count;
                for (int iz = 0; iz <= segsZ; iz++)
                {
                    float v = iz / (float)segsZ;
                    for (int islp = 0; islp <= segsSlope; islp++)
                    {
                        float u = islp / (float)segsSlope;
                        verts.Add(EvalSlope(side, u, v));
                        norms.Add(EvalSlopeNormal(side, u, v));
                        uvs.Add(new Vector2(v * uvScaleZ, u * uvScaleSlope));
                    }
                }

                int stride = segsSlope + 1;
                for (int iz = 0; iz < segsZ; iz++)
                {
                    for (int islp = 0; islp < segsSlope; islp++)
                    {
                        int i0 = baseIdx + iz * stride + islp;
                        int i1 = i0 + 1;
                        int i2 = i0 + stride;
                        int i3 = i2 + 1;

                        if (side < 0)
                        {
                            tris.Add(i2); tris.Add(i0); tris.Add(i1);
                            tris.Add(i2); tris.Add(i1); tris.Add(i3);
                        }
                        else
                        {
                            tris.Add(i0); tris.Add(i2); tris.Add(i1);
                            tris.Add(i1); tris.Add(i2); tris.Add(i3);
                        }
                    }
                }
            }

            // Bubungan atap keramik bulat halus di sepanjang puncak (Smooth Rounded Ridge Crest!)
            AppendRoundedBlock(verts, norms, uvs, tris,
                new Vector3(0f, heightY - 0.01f, 0f),
                new Vector3(0.13f, 0.11f, lengthZ + 0.06f),
                0.045f);

            // Tutup segitiga depan/belakang & fascia bawah halus
            Vector3 fl = new Vector3(-hx, 0f, -hz);
            Vector3 fr = new Vector3(hx, 0f, -hz);
            Vector3 ft = new Vector3(0f, heightY, -hz);
            Vector3 bl = new Vector3(-hx, 0f, hz);
            Vector3 br = new Vector3(hx, 0f, hz);
            Vector3 bt = new Vector3(0f, heightY, hz);

            AddTriUv(verts, norms, uvs, tris, fl, fr, ft, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f));
            AddTriUv(verts, norms, uvs, tris, br, bl, bt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f));

            Vector3 flLow = fl + Vector3.down * thickness;
            Vector3 frLow = fr + Vector3.down * thickness;
            Vector3 blLow = bl + Vector3.down * thickness;
            Vector3 brLow = br + Vector3.down * thickness;

            AddQuadSimple(verts, norms, uvs, tris, blLow, flLow, fl, bl);
            AddQuadSimple(verts, norms, uvs, tris, frLow, brLow, br, fr);
            AddQuadSimple(verts, norms, uvs, tris, flLow, frLow, fr, fl);
            AddQuadSimple(verts, norms, uvs, tris, brLow, blLow, bl, br);
            AddQuadSimple(verts, norms, uvs, tris, blLow, brLow, frLow, flLow);

            ApplyToMesh(mesh, verts, norms, uvs, tris);
            return mesh;
        }

        public static Mesh CreateSpireRoofMesh(float baseRadiusX, float baseRadiusZ, float heightY, int sides = 4)
        {
            Mesh mesh = new Mesh { name = $"MedievalSpire_{sides}" };
            sides = Mathf.Max(4, sides);
            if (sides >= 8)
            {
                return CreateWitchHatSpireMesh(baseRadiusX, baseRadiusZ, heightY, Mathf.Max(14, sides), 1.32f);
            }

            List<Vector3> verts = new List<Vector3>(sides * 6);
            List<Vector3> norms = new List<Vector3>(sides * 6);
            List<Vector2> uvs = new List<Vector2>(sides * 6);
            List<int> tris = new List<int>(sides * 6);

            Vector3 apex = new Vector3(0f, heightY, 0f);
            Vector3 bottomCenter = Vector3.zero;
            float angleOffset = sides == 4 ? Mathf.PI * 0.25f : 0f;
            float radiusScale = sides == 4 ? 1.4142135f : 1f;
            float uvH = Mathf.Max(1f, heightY * 0.9f);

            for (int i = 0; i < sides; i++)
            {
                float a0 = angleOffset + (i / (float)sides) * Mathf.PI * 2f;
                float a1 = angleOffset + ((i + 1) / (float)sides) * Mathf.PI * 2f;

                Vector3 p0 = new Vector3(Mathf.Cos(a0) * baseRadiusX * radiusScale, 0f, Mathf.Sin(a0) * baseRadiusZ * radiusScale);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * baseRadiusX * radiusScale, 0f, Mathf.Sin(a1) * baseRadiusZ * radiusScale);

                AddTriUv(verts, norms, uvs, tris, p1, p0, apex, new Vector2(0f, 0f), new Vector2(1.2f, 0f), new Vector2(0.6f, uvH));
                AddTriUv(verts, norms, uvs, tris, p0, p1, bottomCenter, Vector2.zero, Vector2.right, new Vector2(0.5f, 0.5f));
            }

            ApplyToMesh(mesh, verts, norms, uvs, tris);
            return mesh;
        }

        /// <summary>
        /// Menara kerucut melengkung mulus ber-normal halus (Smooth Continuous-Normal Witch-Hat Spire, 16 sisi x 8 cincin!).
        /// </summary>
        public static Mesh CreateWitchHatSpireMesh(float baseRadiusX, float baseRadiusZ, float heightY, int sides = 16, float curvePower = 1.62f)
        {
            Mesh mesh = new Mesh { name = $"SmoothWitchSpire_{sides}" };
            sides = Mathf.Max(12, sides);
            const int rings = 8;

            List<Vector3> verts = new List<Vector3>((sides + 1) * (rings + 1) + sides * 3);
            List<Vector3> norms = new List<Vector3>((sides + 1) * (rings + 1) + sides * 3);
            List<Vector2> uvs = new List<Vector2>((sides + 1) * (rings + 1) + sides * 3);
            List<int> tris = new List<int>(sides * rings * 6 + sides * 3);

            float uvH = Mathf.Max(1f, heightY * 0.95f);
            int baseV = verts.Count;

            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float rad = Mathf.Pow(1f - t, curvePower);
                float y = t * heightY;
                float slopeY = Mathf.Max(0.25f, curvePower * Mathf.Pow(Mathf.Max(0.05f, 1f - t), curvePower - 1f) * (baseRadiusX / Mathf.Max(0.2f, heightY)));

                for (int s = 0; s <= sides; s++)
                {
                    float u = s / (float)sides;
                    float a = u * Mathf.PI * 2f;
                    Vector3 radialDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    verts.Add(new Vector3(radialDir.x * baseRadiusX * rad, y, radialDir.z * baseRadiusZ * rad));
                    norms.Add((radialDir + Vector3.up * slopeY).normalized);
                    uvs.Add(new Vector2(u * 3.0f, t * uvH));
                }
            }

            int stride = sides + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int i0 = baseV + r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    tris.Add(i1); tris.Add(i0); tris.Add(i2);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            // Tutup bawah
            for (int s = 0; s < sides; s++)
            {
                float a0 = (s / (float)sides) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * baseRadiusX, 0f, Mathf.Sin(a0) * baseRadiusZ);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * baseRadiusX, 0f, Mathf.Sin(a1) * baseRadiusZ);
                AddTriUv(verts, norms, uvs, tris, b0, b1, Vector3.zero, Vector2.zero, Vector2.right, new Vector2(0.5f, 0.5f));
            }

            ApplyToMesh(mesh, verts, norms, uvs, tris);
            return mesh;
        }

        /// <summary>
        /// Atap limasan 4-sisi Bellcast melengkung halus (Smooth Bellcast Hip/Mansard Roof - Gambar 5, 6, & 8!).
        /// </summary>
        public static Mesh CreateBellcastHipRoofMesh(float widthX, float heightY, float lengthZ, float ridgeRatio = 0.52f)
        {
            Mesh mesh = new Mesh { name = "SmoothBellcastHipRoof" };
            List<Vector3> verts = new List<Vector3>(420);
            List<Vector3> norms = new List<Vector3>(420);
            List<Vector2> uvs = new List<Vector2>(420);
            List<int> tris = new List<int>(680);

            float hx = widthX * 0.5f;
            float hz = lengthZ * 0.5f;
            float rx = hx * 0.08f;
            float rz = hz * Mathf.Clamp(ridgeRatio, 0.15f, 0.85f);
            const int rings = 6;

            Vector3 Corner(int sideX, int sideZ, float u)
            {
                // Kurva bellcast melengkung ke luar di bagian tiris bawah seperti Gambar 5 & 8!
                float curX = Mathf.Lerp(hx, rx, u) * sideX;
                float curZ = Mathf.Lerp(hz, rz, u) * sideZ;
                float curY = Mathf.Pow(u, 1.32f) * heightY;
                return new Vector3(curX, curY, curZ);
            }

            void BuildSmoothHipFace(int sX0, int sZ0, int sX1, int sZ1, float uvWidth)
            {
                int bIdx = verts.Count;
                const int hCols = 5;
                for (int r = 0; r <= rings; r++)
                {
                    float v = r / (float)rings;
                    Vector3 left = Corner(sX0, sZ0, v);
                    Vector3 right = Corner(sX1, sZ1, v);

                    float vPrev = Mathf.Max(0f, v - 0.04f);
                    float vNext = Mathf.Min(1f, v + 0.04f);
                    Vector3 slopeTangent = (Vector3.Lerp(Corner(sX0, sZ0, vNext), Corner(sX1, sZ1, vNext), 0.5f) -
                                            Vector3.Lerp(Corner(sX0, sZ0, vPrev), Corner(sX1, sZ1, vPrev), 0.5f)).normalized;
                    Vector3 horizTangent = (right - left).sqrMagnitude > 1e-5f ? (right - left).normalized : Vector3.right;
                    Vector3 smoothFaceN = Vector3.Cross(horizTangent, slopeTangent).normalized;
                    if (smoothFaceN.y < 0f) smoothFaceN = -smoothFaceN;

                    for (int c = 0; c <= hCols; c++)
                    {
                        float u = c / (float)hCols;
                        verts.Add(Vector3.Lerp(left, right, u));
                        norms.Add(smoothFaceN);
                        uvs.Add(new Vector2(u * uvWidth, v * Mathf.Max(1.2f, heightY * 1.45f)));
                    }
                }

                int stride = hCols + 1;
                for (int r = 0; r < rings; r++)
                {
                    for (int c = 0; c < hCols; c++)
                    {
                        int i0 = bIdx + r * stride + c;
                        int i1 = i0 + 1;
                        int i2 = i0 + stride;
                        int i3 = i2 + 1;
                        tris.Add(i0); tris.Add(i1); tris.Add(i3);
                        tris.Add(i0); tris.Add(i3); tris.Add(i2);
                    }
                }
            }

            BuildSmoothHipFace(-1, 1, -1, -1, lengthZ * 0.7f);
            BuildSmoothHipFace(1, -1, 1, 1, lengthZ * 0.7f);
            BuildSmoothHipFace(-1, -1, 1, -1, widthX * 0.7f);
            BuildSmoothHipFace(1, 1, -1, 1, widthX * 0.7f);

            // Bubungan mahkota atas ber-bevel mulus
            AppendRoundedBlock(verts, norms, uvs, tris,
                new Vector3(0f, heightY, 0f),
                new Vector3(Mathf.Max(0.18f, rx * 2.4f), 0.10f, Mathf.Max(0.22f, rz * 2.1f)),
                0.04f);

            AddQuadSimple(verts, norms, uvs, tris, new Vector3(-hx, 0f, hz), new Vector3(hx, 0f, hz), new Vector3(hx, 0f, -hz), new Vector3(-hx, 0f, -hz));

            ApplyToMesh(mesh, verts, norms, uvs, tris);
            return mesh;
        }

        /// <summary>
        /// Kanopi miring melengkung halus untuk toko, roti, & teras rumah ( Gambar 1, 2, 5, 9!).
        /// </summary>
        public static Mesh CreateSlopedPlankAwningMesh(float widthX, float dropHeightY, float projectionZ)
        {
            Mesh mesh = new Mesh { name = "SmoothStorefrontAwning" };
            List<Vector3> verts = new List<Vector3>(180);
            List<Vector3> norms = new List<Vector3>(180);
            List<Vector2> uvs = new List<Vector2>(180);
            List<int> tris = new List<int>(280);

            const int cols = 8;
            const int rows = 5;
            float hx = widthX * 0.5f;

            int bIdx = verts.Count;
            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows; // 0 = wall top, 1 = front lip
                float z = -v * projectionZ;
                float y = -Mathf.Pow(v, 0.88f) * dropHeightY;
                Vector3 rowN = new Vector3(0f, projectionZ, -dropHeightY * 0.88f).normalized;

                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols;
                    verts.Add(new Vector3(Mathf.Lerp(-hx, hx, u), y, z));
                    norms.Add(rowN);
                    uvs.Add(new Vector2(u * Mathf.Max(1f, widthX * 0.9f), (1f - v)));
                }
            }

            int stride = cols + 1;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int i0 = bIdx + r * stride + c;
                    int i1 = i0 + 1;
                    int i2 = i0 + stride;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    tris.Add(i0); tris.Add(i1); tris.Add(i2);
                    tris.Add(i1); tris.Add(i3); tris.Add(i2);
                }
            }

            // Balok lis depan ber-bevel halus
            AppendRoundedBlock(verts, norms, uvs, tris, new Vector3(0f, -dropHeightY - 0.02f, -projectionZ), new Vector3(widthX + 0.04f, 0.06f, 0.06f), 0.02f);

            ApplyToMesh(mesh, verts, norms, uvs, tris);
            return mesh;
        }

        /// <summary>
        /// Jembatan lengkung batu/kayu kanal pemukiman dengan sandaran melengkung halus (Gambar 1, 2, 3, & 4!).
        /// </summary>
        public static Mesh CreateArchedCanalBridgeMesh(float spanLengthZ, float deckWidthX, float archRiseY, float thickness = 0.28f)
        {
            Mesh mesh = new Mesh { name = "SmoothArchedCanalBridge" };
            List<Vector3> verts = new List<Vector3>(360);
            List<Vector3> norms = new List<Vector3>(360);
            List<Vector2> uvs = new List<Vector2>(360);
            List<int> tris = new List<int>(620);

            const int segs = 12;
            float hx = deckWidthX * 0.5f;
            float hz = spanLengthZ * 0.5f;

            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs;
                float t1 = (i + 1) / (float)segs;
                float z0 = Mathf.Lerp(-hz, hz, t0);
                float z1 = Mathf.Lerp(-hz, hz, t1);
                float y0 = Mathf.Sin(t0 * Mathf.PI) * archRiseY;
                float y1 = Mathf.Sin(t1 * Mathf.PI) * archRiseY;

                Vector3 tl0 = new Vector3(-hx, y0 + thickness, z0);
                Vector3 tr0 = new Vector3(hx, y0 + thickness, z0);
                Vector3 tl1 = new Vector3(-hx, y1 + thickness, z1);
                Vector3 tr1 = new Vector3(hx, y1 + thickness, z1);

                Vector3 bl0 = new Vector3(-hx, y0, z0);
                Vector3 br0 = new Vector3(hx, y0, z0);
                Vector3 bl1 = new Vector3(-hx, y1, z1);
                Vector3 br1 = new Vector3(hx, y1, z1);

                AddQuadUv(verts, norms, uvs, tris, tl0, tl1, tr1, tr0,
                    new Vector2(0f, t0 * 3f), new Vector2(0f, t1 * 3f), new Vector2(1.5f, t1 * 3f), new Vector2(1.5f, t0 * 3f));
                AddQuadSimple(verts, norms, uvs, tris, bl1, bl0, br0, br1);
                AddQuadSimple(verts, norms, uvs, tris, bl0, bl1, tl1, tl0);
                AddQuadSimple(verts, norms, uvs, tris, br1, br0, tr0, tr1);
            }

            ApplyToMesh(mesh, verts, norms, uvs, tris);
            return mesh;
        }

        public static Mesh CreateStoneArchwayMesh(float outerWidth, float totalHeight, float depthZ, float pillarThickness = 0.36f, int archSegs = 14)
        {
            Mesh mesh = new Mesh { name = "SmoothStoneArchway3D" };
            archSegs = Mathf.Max(12, archSegs);
            List<Vector3> verts = new List<Vector3>(520);
            List<Vector3> norms = new List<Vector3>(520);
            List<Vector2> uvs = new List<Vector2>(520);
            List<int> tris = new List<int>(840);

            float outerR = outerWidth * 0.5f;
            float innerR = Mathf.Max(0.20f, outerR - pillarThickness);
            float springY = Mathf.Max(0.25f, totalHeight - outerR);
            float hz = depthZ * 0.5f;

            for (int side = -1; side <= 1; side += 2)
            {
                float xMin = side < 0 ? -outerR : innerR;
                float xMax = side < 0 ? -innerR : outerR;
                AppendRoundedBlock(verts, norms, uvs, tris,
                    new Vector3((xMin + xMax) * 0.5f, springY * 0.5f, 0f),
                    new Vector3(xMax - xMin, springY, depthZ),
                    0.035f);
            }

            for (int i = 0; i < archSegs; i++)
            {
                float a0 = (i / (float)archSegs) * Mathf.PI;
                float a1 = ((i + 1) / (float)archSegs) * Mathf.PI;

                Vector3 in0F = new Vector3(Mathf.Cos(a0) * innerR, springY + Mathf.Sin(a0) * innerR, -hz);
                Vector3 out0F = new Vector3(Mathf.Cos(a0) * outerR, springY + Mathf.Sin(a0) * outerR, -hz);
                Vector3 out1F = new Vector3(Mathf.Cos(a1) * outerR, springY + Mathf.Sin(a1) * outerR, -hz);
                Vector3 in1F = new Vector3(Mathf.Cos(a1) * innerR, springY + Mathf.Sin(a1) * innerR, -hz);

                Vector3 in0B = new Vector3(in0F.x, in0F.y, hz);
                Vector3 out0B = new Vector3(out0F.x, out0F.y, hz);
                Vector3 out1B = new Vector3(out1F.x, out1F.y, hz);
                Vector3 in1B = new Vector3(in1F.x, in1F.y, hz);

                AddQuadSimple(verts, norms, uvs, tris, in1F, out1F, out0F, in0F);
                AddQuadSimple(verts, norms, uvs, tris, in0B, out0B, out1B, in1B);
                AddQuadSimple(verts, norms, uvs, tris, out1F, out1B, out0B, out0F);
                AddQuadSimple(verts, norms, uvs, tris, in0F, in0B, in1B, in1F);
            }

            ApplyToMesh(mesh, verts, norms, uvs, tris);
            return mesh;
        }

        public static Mesh CreateOctagonalPrismMesh(float radiusX, float radiusZ, float heightY, float topTaper = 0.90f, int sides = 12)
        {
            Mesh mesh = new Mesh { name = $"SmoothTowerPrism_{sides}" };
            sides = Mathf.Max(8, sides);
            List<Vector3> verts = new List<Vector3>(sides * 8);
            List<Vector3> norms = new List<Vector3>(sides * 8);
            List<Vector2> uvs = new List<Vector2>(sides * 8);
            List<int> tris = new List<int>(sides * 12);

            Vector3 topCenter = new Vector3(0f, heightY, 0f);
            float uvH = Mathf.Max(1f, heightY * 0.8f);

            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f + Mathf.PI / sides;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f + Mathf.PI / sides;

                Vector3 b0 = new Vector3(Mathf.Cos(a0) * radiusX, 0f, Mathf.Sin(a0) * radiusZ);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * radiusX, 0f, Mathf.Sin(a1) * radiusZ);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * radiusX * topTaper, heightY, Mathf.Sin(a1) * radiusZ * topTaper);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * radiusX * topTaper, heightY, Mathf.Sin(a0) * radiusZ * topTaper);

                // Slightly blended bevel normals so stone towers look smoothly masoned rather than harsh low-poly
                int vIdx = verts.Count;
                Vector3 n0 = new Vector3(Mathf.Cos(a0), 0.08f, Mathf.Sin(a0)).normalized;
                Vector3 n1 = new Vector3(Mathf.Cos(a1), 0.08f, Mathf.Sin(a1)).normalized;
                Vector3 faceN = Vector3.Cross(b0 - b1, t0 - b1).normalized;
                Vector3 smooth0 = Vector3.Slerp(faceN, n0, 0.38f);
                Vector3 smooth1 = Vector3.Slerp(faceN, n1, 0.38f);

                verts.Add(b1); verts.Add(b0); verts.Add(t0); verts.Add(t1);
                norms.Add(smooth1); norms.Add(smooth0); norms.Add(smooth0); norms.Add(smooth1);
                uvs.Add(new Vector2(0.8f, 0f)); uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(0f, uvH)); uvs.Add(new Vector2(0.8f, uvH));
                tris.Add(vIdx); tris.Add(vIdx + 1); tris.Add(vIdx + 2);
                tris.Add(vIdx); tris.Add(vIdx + 2); tris.Add(vIdx + 3);

                AddTriUv(verts, norms, uvs, tris, t0, topCenter, t1, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.right);
                AddTriUv(verts, norms, uvs, tris, b0, b1, Vector3.zero, Vector2.zero, Vector2.right, new Vector2(0.5f, 0.5f));
            }

            ApplyToMesh(mesh, verts, norms, uvs, tris);
            return mesh;
        }

        public static Mesh CreateBeveledPlinthMesh(float bottomWidthX, float bottomLengthZ, float heightY, float bevelInset = 0.12f)
        {
            // Otomatis ditingkatkan menjadi Flagstone Courtyard Base ber-bevel halus (Gambar 5, 7, & 9!)
            int seed = Mathf.RoundToInt(bottomWidthX * 37f + bottomLengthZ * 73f);
            return CreateFlagstoneCourtyardBaseMesh(bottomWidthX, bottomLengthZ, heightY, seed);
        }

        public static Mesh CreateFlatRingMesh(float innerRadius, float outerRadius, int segments = 40)
        {
            Mesh mesh = new Mesh { name = "ProceduralSelectionRing" };
            segments = Mathf.Max(12, segments);
            List<Vector3> verts = new List<Vector3>(segments * 4);
            List<Vector3> norms = new List<Vector3>(segments * 4);
            List<Vector2> uvs = new List<Vector2>(segments * 4);
            List<int> tris = new List<int>(segments * 6);

            for (int i = 0; i < segments; i++)
            {
                float a0 = (i / (float)segments) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segments) * Mathf.PI * 2f;

                Vector3 i0 = new Vector3(Mathf.Cos(a0) * innerRadius, 0f, Mathf.Sin(a0) * innerRadius);
                Vector3 i1 = new Vector3(Mathf.Cos(a1) * innerRadius, 0f, Mathf.Sin(a1) * innerRadius);
                Vector3 o0 = new Vector3(Mathf.Cos(a0) * outerRadius, 0f, Mathf.Sin(a0) * outerRadius);
                Vector3 o1 = new Vector3(Mathf.Cos(a1) * outerRadius, 0f, Mathf.Sin(a1) * outerRadius);

                AddQuadSimple(verts, norms, uvs, tris, i0, i1, o1, o0);
            }

            ApplyToMesh(mesh, verts, norms, uvs, tris);
            return mesh;
        }

        private static void AppendRoundedBlock(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 center,
            Vector3 size,
            float bevel)
        {
            Vector3 half = new Vector3(
                Mathf.Max(0.01f, size.x * 0.5f),
                Mathf.Max(0.01f, size.y * 0.5f),
                Mathf.Max(0.01f, size.z * 0.5f));
            Vector3 bVec = new Vector3(
                Mathf.Min(bevel, half.x * 0.42f),
                Mathf.Min(bevel, half.y * 0.42f),
                Mathf.Min(bevel, half.z * 0.42f));

            float[] gridT = { -1f, -0.82f, 0.82f, 1f };
            const int gLen = 4;

            Vector3[] faceNormals = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
            Vector3[] faceRights  = { Vector3.left, Vector3.right, Vector3.forward, Vector3.back, Vector3.right, Vector3.right };
            Vector3[] faceUps     = { Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.forward, Vector3.back };

            for (int f = 0; f < 6; f++)
            {
                int baseV = verts.Count;
                Vector3 fn = faceNormals[f];
                Vector3 fr = faceRights[f];
                Vector3 fu = faceUps[f];
                float uvU = Mathf.Abs(Vector3.Dot(fr, size));
                float uvV = Mathf.Abs(Vector3.Dot(fu, size));

                for (int iy = 0; iy < gLen; iy++)
                {
                    for (int ix = 0; ix < gLen; ix++)
                    {
                        Vector3 raw = Vector3.Scale(fn + fr * gridT[ix] + fu * gridT[iy], half);
                        Vector3 core = new Vector3(
                            Mathf.Clamp(raw.x, -(half.x - bVec.x), half.x - bVec.x),
                            Mathf.Clamp(raw.y, -(half.y - bVec.y), half.y - bVec.y),
                            Mathf.Clamp(raw.z, -(half.z - bVec.z), half.z - bVec.z));
                        Vector3 diff = raw - core;
                        Vector3 sn = new Vector3(
                            bVec.x > 1e-5f ? diff.x / bVec.x : 0f,
                            bVec.y > 1e-5f ? diff.y / bVec.y : 0f,
                            bVec.z > 1e-5f ? diff.z / bVec.z : 0f);
                        Vector3 smoothN = sn.sqrMagnitude > 1e-6f ? sn.normalized : fn;

                        verts.Add(center + core + Vector3.Scale(smoothN, bVec));
                        norms.Add(smoothN);
                        uvs.Add(new Vector2((gridT[ix] + 1f) * 0.5f * Mathf.Max(0.4f, uvU * 0.55f), (gridT[iy] + 1f) * 0.5f * Mathf.Max(0.4f, uvV * 0.55f)));
                    }
                }

                for (int iy = 0; iy < gLen - 1; iy++)
                {
                    for (int ix = 0; ix < gLen - 1; ix++)
                    {
                        int i0 = baseV + iy * gLen + ix;
                        int i1 = i0 + 1;
                        int i2 = i0 + gLen;
                        int i3 = i2 + 1;
                        tris.Add(i0); tris.Add(i2); tris.Add(i1);
                        tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    }
                }
            }
        }

        private static float Hash01(int x, int y)
        {
            int n = x * 374761393 + y * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0x7FFFFFFF) / (float)0x7FFFFFFF;
        }

        private static void AddTriUv(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Vector2 uva,
            Vector2 uvb,
            Vector2 uvc)
        {
            int idx = verts.Count;
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            if (n.sqrMagnitude < 0.0001f) n = Vector3.up;

            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(n); norms.Add(n); norms.Add(n);
            uvs.Add(uva); uvs.Add(uvb); uvs.Add(uvc);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }

        private static void AddQuadUv(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Vector3 d,
            Vector2 uva,
            Vector2 uvb,
            Vector2 uvc,
            Vector2 uvd)
        {
            int idx = verts.Count;
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            if (n.sqrMagnitude < 0.0001f) n = Vector3.up;

            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
            uvs.Add(uva); uvs.Add(uvb); uvs.Add(uvc); uvs.Add(uvd);

            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
        }

        private static void AddQuadSimple(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Vector3 d)
        {
            AddQuadUv(verts, norms, uvs, tris, a, b, c, d, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        }

        private static void ApplyToMesh(
            Mesh mesh,
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris)
        {
            if (verts.Count > 60000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }
    }
}
