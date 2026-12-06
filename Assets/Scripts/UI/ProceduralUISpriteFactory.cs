using System.Collections.Generic;
using UnityEngine;

namespace Aethervale.UI
{
    public enum UiIconType
    {
        Coin,
        Gem,
        Shield,
        Population,
        Wheat,
        Barn,
        Hammer,
        Sword,
        Portal,
        Save,
        Sound,
        Pickaxe,
        Anvil
    }

    /// <summary>
    /// Generator Sprite & Ikon UI Resolusi Tinggi 2K / 4K UHD (256x256 & 512x512):
    /// - Seluruh ikon digambar menggunakan Signed Distance Field (SDF) anti-aliased mulus pada 256x256 piksel
    ///   lengkap dengan drop-shadow lembut, gradasi metalik/permata berlapis, bevel emas, dan kilau specular!
    /// - Frame jendela, kartu item, tombol permata 3D, dan kapsul kaca-emas dirender pada 256x256 - 512x512 piksel
    ///   agar tampil sangat tajam pada layar monitor 1080p, 1440p (2K), hingga 2160p (4K UHD).
    /// </summary>
    public static class ProceduralUISpriteFactory
    {
        private static Sprite _whiteSprite;
        private static Sprite _roundedRectSprite;
        private static Sprite _darkGlassHudSprite;
        private static Sprite _playStoreButtonSprite;
        private static Sprite _woodWindowSprite;
        private static Sprite _parchmentCardSprite;
        private static Sprite _circleBadgeSprite;
        private static readonly Dictionary<UiIconType, Sprite> IconCache = new Dictionary<UiIconType, Sprite>();

        public static void ClearCache()
        {
            _roundedRectSprite = null;
            _darkGlassHudSprite = null;
            _playStoreButtonSprite = null;
            _woodWindowSprite = null;
            _parchmentCardSprite = null;
            _circleBadgeSprite = null;
            IconCache.Clear();
        }

        public static Sprite GetWhiteSprite()
        {
            if (_whiteSprite != null)
            {
                return _whiteSprite;
            }

            Texture2D tex = new Texture2D(8, 8, TextureFormat.RGBA32, false)
            {
                name = "UI_White8x8_HD",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] pixels = new Color32[64];
            for (int i = 0; i < 64; i++) pixels[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 100f);
            return _whiteSprite;
        }

        /// <summary>
        /// Kapsul Kaca Obsidian & Lis Emas (256x256 9-slice) khusus Bar HUD Strategi 2K/4K.
        /// Gunakan Image.color = Color.white (atau tint).
        /// </summary>
        public static Sprite GetDarkGlassHudSprite()
        {
            if (_darkGlassHudSprite != null)
            {
                return _darkGlassHudSprite;
            }

            const int size = 256;
            const float radius = 48f;
            Texture2D tex = CreateBlankTex(size, size, "UI_DarkGlassGoldHud_256");
            Color32[] pixels = new Color32[size * size];

            Color darkOuter = new Color(0.06f, 0.04f, 0.03f, 0.96f);
            Color goldTop = new Color(0.95f, 0.78f, 0.36f, 0.98f);
            Color goldBot = new Color(0.62f, 0.43f, 0.14f, 0.98f);
            Color bodyTop = new Color(0.22f, 0.17f, 0.13f, 0.93f);
            Color bodyBot = new Color(0.11f, 0.08f, 0.06f, 0.95f);

            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            Vector2 half = new Vector2(size * 0.5f - 3f, size * 0.5f - 3f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                Color goldRim = Color.Lerp(goldBot, goldTop, v);
                Color bodyBase = Color.Lerp(bodyBot, bodyTop, v);
                if (v > 0.62f)
                {
                    bodyBase += new Color(0.06f, 0.05f, 0.04f, 0f) * Mathf.SmoothStep(0f, 1f, (v - 0.62f) / 0.38f);
                }

                for (int x = 0; x < size; x++)
                {
                    float dist = SdfRoundedBox(new Vector2(x + 0.5f, y + 0.5f), center, half, radius);
                    float alpha = SmoothEdge(dist, 1.2f);
                    if (alpha <= 0.001f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color col;
                    if (dist > -4.0f)
                        col = Color.Lerp(goldRim, darkOuter, SmoothStep(-4.0f, -1.2f, dist));
                    else if (dist > -9.5f)
                        col = Color.Lerp(bodyBase, goldRim, SmoothStep(-9.5f, -6.5f, dist));
                    else
                        col = bodyBase;

                    col.a *= alpha;
                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _darkGlassHudSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 220f, 0, SpriteMeshType.FullRect, new Vector4(56, 56, 56, 56));
            return _darkGlassHudSprite;
        }

        public static Sprite GetRoundedRectSprite()
        {
            if (_roundedRectSprite != null)
            {
                return _roundedRectSprite;
            }

            const int size = 256;
            const float radius = 46f;
            Texture2D tex = CreateBlankTex(size, size, "UI_RoundedPill_256");
            Color32[] pixels = new Color32[size * size];
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            Vector2 half = new Vector2(size * 0.5f - 3f, size * 0.5f - 3f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float dist = SdfRoundedBox(new Vector2(x + 0.5f, y + 0.5f), center, half, radius);
                    float alpha = SmoothEdge(dist, 1.2f);
                    if (alpha <= 0.001f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float shade = Mathf.Lerp(0.86f, 1.06f, v);
                    if (dist > -5.5f)
                    {
                        shade = Mathf.Lerp(shade, 0.72f, SmoothStep(-5.5f, -1.5f, dist));
                    }
                    else if (dist > -10.5f && v > 0.5f)
                    {
                        shade += 0.08f * SmoothStep(-10.5f, -6.5f, dist);
                    }

                    float c = Mathf.Clamp01(shade);
                    pixels[y * size + x] = new Color(c, c, c, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _roundedRectSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 220f, 0, SpriteMeshType.FullRect, new Vector4(54, 54, 54, 54));
            return _roundedRectSprite;
        }

        /// <summary>
        /// Tombol 3D Jewel-Bevel HD (256x256 9-slice): garis tepi tajam, bibir 3D bawah, inner highlight, & kilau atas.
        /// </summary>
        public static Sprite GetPlayStoreButtonSprite()
        {
            if (_playStoreButtonSprite != null)
            {
                return _playStoreButtonSprite;
            }

            const int size = 256;
            const float radius = 44f;
            Texture2D tex = CreateBlankTex(size, size, "UI_GlossyBevelBtn_256");
            Color32[] pixels = new Color32[size * size];
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            Vector2 half = new Vector2(size * 0.5f - 3f, size * 0.5f - 3f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float dist = SdfRoundedBox(new Vector2(x + 0.5f, y + 0.5f), center, half, radius);
                    float alpha = SmoothEdge(dist, 1.2f);
                    if (alpha <= 0.001f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float shade = Mathf.Lerp(0.90f, 1.08f, v);

                    // Top specular gloss band
                    if (v > 0.58f && dist < -12f)
                    {
                        shade += 0.11f * SmoothStep(0.58f, 0.92f, v);
                    }

                    // Bottom 3D tactile bevel lip
                    if (y < 28 && dist < -5f)
                    {
                        shade = Mathf.Lerp(0.68f, shade, SmoothStep(14f, 28f, y));
                    }

                    // Crisp inner highlight ring & dark outer border
                    if (dist > -5.5f)
                    {
                        shade = Mathf.Lerp(shade, 0.40f, SmoothStep(-5.5f, -1.5f, dist));
                    }
                    else if (dist > -10.5f && y >= 26)
                    {
                        shade = Mathf.Lerp(shade, 1.18f, SmoothStep(-10.5f, -6.5f, dist) * 0.55f);
                    }

                    float c = Mathf.Clamp01(shade);
                    pixels[y * size + x] = new Color(c, c, c, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _playStoreButtonSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 220f, 0, SpriteMeshType.FullRect, new Vector4(52, 52, 52, 52));
            return _playStoreButtonSprite;
        }

        /// <summary>
        /// Frame Jendela 2K/4K Kayu Walnut & Lis Emas Ganda (512x512 9-slice) dengan tekstur serat kayu & perkamen halus.
        /// </summary>
        public static Sprite GetWoodWindowSprite()
        {
            if (_woodWindowSprite != null)
            {
                return _woodWindowSprite;
            }

            const int size = 512;
            const float radius = 64f;
            Texture2D tex = CreateBlankTex(size, size, "UI_RoyalWoodWindow_512");
            Color32[] pixels = new Color32[size * size];

            Color outerInk = new Color(0.09f, 0.05f, 0.03f, 1f);
            Color walnutDark = new Color(0.22f, 0.13f, 0.08f, 1f);
            Color walnutLight = new Color(0.32f, 0.20f, 0.12f, 1f);
            Color goldBright = new Color(0.96f, 0.78f, 0.34f, 1f);
            Color goldDeep = new Color(0.64f, 0.44f, 0.14f, 1f);
            Color innerRecess = new Color(0.38f, 0.26f, 0.16f, 1f);
            Color parchmentTop = new Color(0.98f, 0.95f, 0.88f, 1f);
            Color parchmentBot = new Color(0.94f, 0.89f, 0.79f, 1f);

            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            Vector2 half = new Vector2(size * 0.5f - 4f, size * 0.5f - 4f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                Color gold = Color.Lerp(goldDeep, goldBright, v);
                Color parchBase = Color.Lerp(parchmentBot, parchmentTop, v);

                for (int x = 0; x < size; x++)
                {
                    float dist = SdfRoundedBox(new Vector2(x + 0.5f, y + 0.5f), center, half, radius);
                    float alpha = SmoothEdge(dist, 1.4f);
                    if (alpha <= 0.001f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Fine procedural grain
                    float grain = Mathf.PerlinNoise(x * 0.08f, y * 0.025f);
                    float paper = Mathf.PerlinNoise(x * 0.12f + 17f, y * 0.12f + 31f);

                    Color col;
                    if (dist > -6f)
                        col = outerInk;
                    else if (dist > -22f)
                        col = Color.Lerp(walnutDark, walnutLight, grain);
                    else if (dist > -30f)
                        col = gold;
                    else if (dist > -35f)
                        col = innerRecess;
                    else if (dist > -40f)
                        col = gold * 0.92f;
                    else
                        col = parchBase * Mathf.Lerp(0.982f, 1.015f, paper);

                    col.a = alpha;
                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _woodWindowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 220f, 0, SpriteMeshType.FullRect, new Vector4(84, 84, 84, 84));
            return _woodWindowSprite;
        }

        /// <summary>
        /// Kartu Item 2K/4K Gading Emas Halus (256x256 9-slice) dengan bevel bawah & garis lis tajam.
        /// </summary>
        public static Sprite GetParchmentCardSprite()
        {
            if (_parchmentCardSprite != null)
            {
                return _parchmentCardSprite;
            }

            const int size = 256;
            const float radius = 36f;
            Texture2D tex = CreateBlankTex(size, size, "UI_LuxuryParchmentCard_256");
            Color32[] pixels = new Color32[size * size];

            Color borderDark = new Color(0.66f, 0.53f, 0.36f, 1f);
            Color borderGold = new Color(0.86f, 0.74f, 0.52f, 1f);
            Color bottomLip = new Color(0.76f, 0.64f, 0.46f, 1f);
            Color fillTop = new Color(1.00f, 0.99f, 0.96f, 1f);
            Color fillBot = new Color(0.96f, 0.92f, 0.84f, 1f);

            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            Vector2 half = new Vector2(size * 0.5f - 3f, size * 0.5f - 3f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                Color body = Color.Lerp(fillBot, fillTop, v);
                for (int x = 0; x < size; x++)
                {
                    float dist = SdfRoundedBox(new Vector2(x + 0.5f, y + 0.5f), center, half, radius);
                    float alpha = SmoothEdge(dist, 1.2f);
                    if (alpha <= 0.001f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color col;
                    if (dist > -4.5f)
                        col = borderDark;
                    else if (dist > -8.0f)
                        col = borderGold;
                    else if (y < 14)
                        col = Color.Lerp(bottomLip, body, SmoothStep(6f, 14f, y));
                    else
                        col = body;

                    col.a = alpha;
                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _parchmentCardSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 220f, 0, SpriteMeshType.FullRect, new Vector4(46, 46, 46, 46));
            return _parchmentCardSprite;
        }

        public static Sprite GetCircleBadgeSprite()
        {
            if (_circleBadgeSprite != null)
            {
                return _circleBadgeSprite;
            }

            const int size = 256;
            Texture2D tex = CreateBlankTex(size, size, "UI_CircleMedallion_256");
            Color32[] pixels = new Color32[size * size];
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            float radius = size * 0.5f - 4f;

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center) - radius;
                    float alpha = SmoothEdge(d, 1.3f);
                    if (alpha <= 0.001f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float shade = Mathf.Lerp(0.80f, 1.12f, v);
                    if (d > -6.5f)
                        shade = 0.42f;
                    else if (d > -14f)
                        shade = Mathf.Lerp(0.88f, 1.24f, v);

                    float c = Mathf.Clamp01(shade);
                    pixels[y * size + x] = new Color(c, c, c, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _circleBadgeSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _circleBadgeSprite;
        }

        /// <summary>
        /// Menghasilkan Ikon 2160p UHD (256x256 piksel) Anti-Aliased Berdetail Tinggi untuk seluruh 11 tipe ikon!
        /// </summary>
        public static Sprite GetIconSprite(UiIconType type)
        {
            if (IconCache.TryGetValue(type, out Sprite cached) && cached != null)
            {
                return cached;
            }

            const int size = 256;
            Texture2D tex = CreateBlankTex(size, size, $"UI_IconHD256_{type}");
            Color32[] pixels = new Color32[size * size];
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            float invHalf = 1f / (size * 0.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 d = (new Vector2(x + 0.5f, y + 0.5f) - center) * invHalf; // -1..+1
                    // Soft drop shadow offset
                    Color shadowSample = RenderIconSdf(type, d - new Vector2(0.035f, -0.048f));
                    Color mainSample = RenderIconSdf(type, d);

                    Color shadow = new Color(0.05f, 0.03f, 0.01f, shadowSample.a * 0.48f);
                    pixels[y * size + x] = BlendOver(shadow, mainSample);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            IconCache[type] = sp;
            return sp;
        }

        private static Color RenderIconSdf(UiIconType type, Vector2 p)
        {
            const float aa = 0.014f;

            switch (type)
            {
                case UiIconType.Coin:
                {
                    float r = p.magnitude;
                    float outerA = SmoothEdge(r - 0.84f, aa);
                    if (outerA <= 0f) return Color.clear;

                    Color rim = Color.Lerp(new Color(0.70f, 0.42f, 0.06f, 1f), new Color(1.00f, 0.90f, 0.42f, 1f), (p.y + 0.85f) * 0.58f);
                    Color face = Color.Lerp(new Color(0.92f, 0.60f, 0.08f, 1f), new Color(1.00f, 0.88f, 0.28f, 1f), (p.y - p.x * 0.4f + 1f) * 0.5f);

                    // Diagonal metallic sheen
                    float sheen = Mathf.Exp(-Mathf.Pow((p.x + p.y - 0.18f) * 4.2f, 2f)) * 0.35f;
                    face += new Color(sheen, sheen, sheen * 0.7f, 0f);

                    float innerMask = SmoothEdge(r - 0.66f, aa);
                    float grooveMask = SmoothEdge(r - 0.70f, aa) * (1f - innerMask);

                    Color col = Color.Lerp(rim, face, innerMask);
                    col = Color.Lerp(col, new Color(0.55f, 0.32f, 0.04f, 1f), grooveMask * 0.75f);

                    // Embossed 4-point royal star crest in center
                    float starD = (Mathf.Abs(p.x) * 0.75f + Mathf.Abs(p.y) * 0.75f) - 0.32f + Mathf.Min(Mathf.Abs(p.x), Mathf.Abs(p.y)) * 0.48f;
                    float starA = SmoothEdge(starD, aa);
                    col = Color.Lerp(col, new Color(1f, 0.97f, 0.74f, 1f), starA * 0.92f);
                    col.a = outerA;
                    return col;
                }

                case UiIconType.Gem:
                {
                    float oct = Mathf.Max(Mathf.Abs(p.x) * 1.18f + Mathf.Abs(p.y) * 0.86f, Mathf.Max(Mathf.Abs(p.x) * 1.32f, Mathf.Abs(p.y) * 1.06f)) - 0.84f;
                    float a = SmoothEdge(oct, aa);
                    if (a <= 0f) return Color.clear;

                    Color deep = new Color(0.06f, 0.40f, 0.76f, 1f);
                    Color mid = new Color(0.14f, 0.74f, 0.98f, 1f);
                    Color bright = new Color(0.72f, 0.98f, 1.00f, 1f);

                    // Faceted crystal planes
                    Color col = (p.y > Mathf.Abs(p.x) * 0.4f) ? bright
                              : (p.x < 0f ? mid : Color.Lerp(deep, mid, (p.y + 0.8f) * 0.6f));

                    float innerTable = Mathf.Max(Mathf.Abs(p.x) * 1.25f + Mathf.Abs(p.y) * 0.92f, Mathf.Abs(p.y) * 1.12f) - 0.46f;
                    float tableA = SmoothEdge(innerTable, aa);
                    col = Color.Lerp(col, Color.Lerp(mid, Color.white, 0.55f), tableA * 0.75f);

                    // Rim outline + star glint
                    float rimMask = 1f - SmoothEdge(oct + 0.08f, aa);
                    col = Color.Lerp(col, new Color(0.04f, 0.25f, 0.52f, 1f), rimMask * 0.65f);
                    float sparkle = SmoothEdge(Vector2.Distance(p, new Vector2(-0.20f, 0.34f)) - 0.09f, aa * 1.5f);
                    col = Color.Lerp(col, Color.white, sparkle * 0.9f);
                    col.a = a;
                    return col;
                }

                case UiIconType.Shield:
                {
                    float taper = Mathf.Clamp01((0.75f - p.y) / 1.58f);
                    float halfW = Mathf.Lerp(0.72f, 0.04f, taper * taper * 0.92f);
                    float dx = Mathf.Abs(p.x) - halfW;
                    float dy = Mathf.Max(p.y - 0.76f, -0.84f - p.y);
                    float d = Mathf.Max(dx, dy);
                    float a = SmoothEdge(d, aa);
                    if (a <= 0f) return Color.clear;

                    float innerD = Mathf.Max(Mathf.Abs(p.x) - (halfW - 0.13f), Mathf.Max(p.y - 0.63f, -0.70f - p.y));
                    float innerA = SmoothEdge(innerD, aa);

                    Color goldFrame = Color.Lerp(new Color(0.72f, 0.48f, 0.12f, 1f), new Color(1.00f, 0.86f, 0.36f, 1f), (p.y + 0.8f) * 0.6f);
                    // Quartered royal blue heraldry
                    bool qAlt = (p.x * p.y) > 0f;
                    Color field = qAlt ? new Color(0.14f, 0.46f, 0.84f, 1f) : new Color(0.22f, 0.60f, 0.95f, 1f);

                    // Golden cross & crown emblem inside shield
                    float cross = Mathf.Min(Mathf.Abs(p.x) - 0.06f, Mathf.Abs(p.y - 0.04f) - 0.06f);
                    field = Color.Lerp(field, goldFrame, SmoothEdge(cross, aa) * 0.85f);

                    Color col = Color.Lerp(goldFrame, field, innerA);
                    col.a = a;
                    return col;
                }

                case UiIconType.Population:
                {
                    // Back villager silhouette (slightly right & behind)
                    float h2 = Vector2.Distance(p, new Vector2(0.28f, 0.30f)) - 0.21f;
                    float b2 = SdfCapsule(p, new Vector2(0.28f, -0.18f), new Vector2(0.28f, -0.58f), 0.32f);
                    float backA = SmoothEdge(Mathf.Min(h2, b2) * (p.y < -0.72f ? 5f : 1f), aa);
                    if (p.y < -0.74f) backA = 0f;

                    // Front villager bust
                    float h1 = Vector2.Distance(p, new Vector2(-0.10f, 0.36f)) - 0.25f;
                    float b1 = SdfCapsule(p, new Vector2(-0.10f, -0.16f), new Vector2(-0.10f, -0.66f), 0.42f);
                    float frontD = Mathf.Min(h1, b1);
                    if (p.y < -0.76f) frontD = Mathf.Max(frontD, -0.76f - p.y);
                    float frontA = SmoothEdge(frontD, aa);

                    Color backCol = new Color(0.86f, 0.66f, 0.44f, backA);
                    Color frontCol = Color.Lerp(new Color(0.95f, 0.78f, 0.58f, 1f), new Color(1f, 0.95f, 0.86f, 1f), (p.y + 0.8f) * 0.6f);
                    frontCol.a = frontA;
                    return BlendOver(backCol, frontCol);
                }

                case UiIconType.Wheat:
                {
                    // Diagonal golden wheat stalk + 6 plump grains + green ribbon leaf
                    float stalk = SdfSegment(p, new Vector2(-0.46f, -0.76f), new Vector2(0.38f, 0.68f)) - 0.055f;
                    float grains = 10f;
                    for (int i = 0; i < 4; i++)
                    {
                        float t = i / 3f;
                        Vector2 spine = Vector2.Lerp(new Vector2(-0.14f, -0.20f), new Vector2(0.28f, 0.52f), t);
                        grains = Mathf.Min(grains, SdfCapsule(p, spine + new Vector2(-0.14f, 0.06f), spine + new Vector2(-0.24f, 0.22f), 0.095f));
                        grains = Mathf.Min(grains, SdfCapsule(p, spine + new Vector2(0.10f, -0.06f), spine + new Vector2(0.26f, 0.04f), 0.095f));
                    }
                    grains = Mathf.Min(grains, SdfCapsule(p, new Vector2(0.32f, 0.58f), new Vector2(0.44f, 0.78f), 0.095f));

                    float leaf = SdfCapsule(p, new Vector2(-0.32f, -0.52f), new Vector2(0.06f, -0.36f), 0.075f);

                    Color stalkCol = new Color(0.84f, 0.58f, 0.12f, SmoothEdge(stalk, aa));
                    Color grainCol = Color.Lerp(new Color(0.95f, 0.68f, 0.10f, 1f), new Color(1.00f, 0.92f, 0.36f, 1f), (p.y + 0.5f) * 0.7f);
                    grainCol.a = SmoothEdge(grains, aa);
                    Color leafCol = new Color(0.34f, 0.78f, 0.26f, SmoothEdge(leaf, aa));

                    return BlendOver(BlendOver(stalkCol, grainCol), leafCol);
                }

                case UiIconType.Barn:
                {
                    // Gambrel red barn roof + cream timber walls + white X double doors + hayloft window
                    float wallD = SdfRoundedBox(p, new Vector2(0f, -0.26f), new Vector2(0.60f, 0.48f), 0.05f);
                    float roofH = 0.76f - Mathf.Abs(p.x) * 0.82f;
                    float roofD = Mathf.Max(Mathf.Abs(p.x) - 0.78f, Mathf.Max(p.y - roofH, 0.04f - p.y));

                    Color outCol = Color.clear;
                    float wallA = SmoothEdge(wallD, aa);
                    if (wallA > 0f)
                    {
                        Color wCol = Color.Lerp(new Color(0.86f, 0.30f, 0.20f, 1f), new Color(0.96f, 0.42f, 0.28f, 1f), (p.y + 0.8f));
                        // White double door frame & X-braces
                        float doorBox = SdfRoundedBox(p, new Vector2(0f, -0.42f), new Vector2(0.30f, 0.30f), 0.03f);
                        if (doorBox < 0.02f)
                        {
                            float dFrame = Mathf.Abs(doorBox) - 0.035f;
                            float x1 = SdfSegment(p, new Vector2(-0.26f, -0.68f), new Vector2(0.26f, -0.16f)) - 0.032f;
                            float x2 = SdfSegment(p, new Vector2(-0.26f, -0.16f), new Vector2(0.26f, -0.68f)) - 0.032f;
                            float whiteM = SmoothEdge(Mathf.Min(dFrame, Mathf.Min(x1, x2)), aa);
                            wCol = Color.Lerp(new Color(0.56f, 0.22f, 0.14f, 1f), new Color(0.98f, 0.96f, 0.90f, 1f), whiteM);
                        }
                        wCol.a = wallA;
                        outCol = wCol;
                    }

                    float roofA = SmoothEdge(roofD, aa);
                    if (roofA > 0f)
                    {
                        Color rCol = Color.Lerp(new Color(0.68f, 0.18f, 0.14f, 1f), new Color(0.96f, 0.36f, 0.24f, 1f), (p.y) * 1.2f);
                        float eave = Mathf.Abs(roofD) - 0.045f;
                        rCol = Color.Lerp(rCol, new Color(0.98f, 0.95f, 0.86f, 1f), SmoothEdge(eave, aa) * 0.85f);
                        float loft = SdfRoundedBox(p, new Vector2(0f, 0.30f), new Vector2(0.13f, 0.13f), 0.03f);
                        rCol = Color.Lerp(rCol, new Color(1f, 0.88f, 0.42f, 1f), SmoothEdge(loft, aa));
                        rCol.a = roofA;
                        outCol = BlendOver(outCol, rCol);
                    }
                    return outCol;
                }

                case UiIconType.Hammer:
                {
                    Vector2 r = new Vector2((p.x + p.y) * 0.7071f, (p.y - p.x) * 0.7071f);
                    float handle = SdfRoundedBox(r, new Vector2(0f, -0.22f), new Vector2(0.095f, 0.56f), 0.045f);
                    float collar = SdfRoundedBox(r, new Vector2(0f, 0.18f), new Vector2(0.15f, 0.07f), 0.02f);
                    float head = SdfRoundedBox(r, new Vector2(0f, 0.38f), new Vector2(0.46f, 0.19f), 0.06f);

                    Color hCol = Color.Lerp(new Color(0.58f, 0.34f, 0.14f, 1f), new Color(0.86f, 0.58f, 0.26f, 1f), r.x * 3f + 0.5f);
                    hCol.a = SmoothEdge(handle, aa);

                    Color headCol = Color.Lerp(new Color(0.58f, 0.65f, 0.74f, 1f), new Color(0.94f, 0.97f, 1.00f, 1f), (r.y - 0.2f) * 2.5f);
                    // Gold trim on hammer head
                    float trim = Mathf.Abs(Mathf.Abs(r.x) - 0.34f) - 0.035f;
                    headCol = Color.Lerp(headCol, new Color(0.98f, 0.80f, 0.28f, 1f), SmoothEdge(trim, aa));
                    headCol.a = SmoothEdge(head, aa);

                    Color colCol = new Color(0.98f, 0.78f, 0.24f, SmoothEdge(collar, aa));
                    return BlendOver(BlendOver(hCol, headCol), colCol);
                }

                case UiIconType.Sword:
                {
                    Vector2 r = new Vector2((p.x + p.y) * 0.7071f, (p.y - p.x) * 0.7071f);
                    float taper = Mathf.Clamp01((r.y - 0.45f) / 0.42f);
                    float bladeW = Mathf.Lerp(0.115f, 0.005f, taper);
                    float blade = Mathf.Max(Mathf.Abs(r.x) - bladeW, Mathf.Max(r.y - 0.86f, -0.22f - r.y));
                    float guard = SdfRoundedBox(r, new Vector2(0f, -0.24f), new Vector2(0.38f, 0.075f), 0.035f);
                    float grip = SdfRoundedBox(r, new Vector2(0f, -0.50f), new Vector2(0.075f, 0.22f), 0.03f);
                    float pommel = Vector2.Distance(r, new Vector2(0f, -0.74f)) - 0.11f;

                    Color bladeCol = r.x > 0f
                        ? new Color(0.96f, 0.98f, 1.00f, 1f)
                        : new Color(0.68f, 0.78f, 0.90f, 1f);
                    float fuller = Mathf.Max(Mathf.Abs(r.x) - 0.025f, Mathf.Max(r.y - 0.55f, -0.15f - r.y));
                    bladeCol = Color.Lerp(bladeCol, new Color(0.32f, 0.88f, 1.00f, 1f), SmoothEdge(fuller, aa) * 0.85f);
                    bladeCol.a = SmoothEdge(blade, aa);

                    Color gripCol = new Color(0.54f, 0.26f, 0.14f, SmoothEdge(grip, aa));
                    Color guardCol = Color.Lerp(new Color(0.78f, 0.52f, 0.12f, 1f), new Color(1.00f, 0.88f, 0.36f, 1f), r.x + 0.5f);
                    guardCol.a = SmoothEdge(Mathf.Min(guard, pommel), aa);

                    return BlendOver(BlendOver(gripCol, bladeCol), guardCol);
                }

                case UiIconType.Portal:
                {
                    Vector2 q = new Vector2(p.x * 1.12f, p.y * 0.94f);
                    float rad = q.magnitude;
                    float outer = SmoothEdge(rad - 0.84f, aa);
                    if (outer <= 0f) return Color.clear;

                    float ang = Mathf.Atan2(q.y, q.x);
                    float swirl = Mathf.Sin(ang * 3f - rad * 9.5f) * 0.5f + 0.5f;

                    Color ringStone = Color.Lerp(new Color(0.36f, 0.26f, 0.56f, 1f), new Color(0.74f, 0.56f, 0.98f, 1f), (p.y + 0.8f) * 0.6f);
                    Color vortex = Color.Lerp(new Color(0.42f, 0.18f, 0.86f, 1f), new Color(0.24f, 0.94f, 1.00f, 1f), swirl);
                    vortex = Color.Lerp(vortex, Color.white, SmoothEdge(rad - 0.22f, 0.08f) * 0.85f);

                    float portalInner = SmoothEdge(rad - 0.66f, aa);
                    Color col = Color.Lerp(ringStone, vortex, portalInner);
                    col.a = outer;
                    return col;
                }

                case UiIconType.Save:
                {
                    // Royal Parchment Scroll with golden top/bottom rollers & crimson wax seal!
                    float paper = SdfRoundedBox(p, Vector2.zero, new Vector2(0.52f, 0.58f), 0.06f);
                    float rollTop = SdfRoundedBox(p, new Vector2(0f, 0.60f), new Vector2(0.68f, 0.11f), 0.09f);
                    float rollBot = SdfRoundedBox(p, new Vector2(0f, -0.60f), new Vector2(0.68f, 0.11f), 0.09f);
                    float waxSeal = Vector2.Distance(p, new Vector2(0.18f, -0.14f)) - 0.22f;

                    Color pCol = Color.Lerp(new Color(0.90f, 0.82f, 0.66f, 1f), new Color(1.00f, 0.97f, 0.88f, 1f), (p.y + 0.6f) * 0.8f);
                    // Ink lines on scroll
                    float line1 = SdfRoundedBox(p, new Vector2(-0.08f, 0.28f), new Vector2(0.30f, 0.032f), 0.01f);
                    float line2 = SdfRoundedBox(p, new Vector2(-0.12f, 0.10f), new Vector2(0.26f, 0.032f), 0.01f);
                    pCol = Color.Lerp(pCol, new Color(0.48f, 0.34f, 0.20f, 1f), SmoothEdge(Mathf.Min(line1, line2), aa) * 0.7f);
                    pCol.a = SmoothEdge(paper, aa);

                    Color rCol = Color.Lerp(new Color(0.76f, 0.50f, 0.14f, 1f), new Color(1.00f, 0.86f, 0.36f, 1f), (p.x + 0.7f) * 0.7f);
                    rCol.a = SmoothEdge(Mathf.Min(rollTop, rollBot), aa);

                    Color sealCol = Color.Lerp(new Color(0.72f, 0.12f, 0.14f, 1f), new Color(0.98f, 0.28f, 0.24f, 1f), (p.y + 0.4f));
                    sealCol.a = SmoothEdge(waxSeal, aa);

                    return BlendOver(BlendOver(pCol, rCol), sealCol);
                }

                case UiIconType.Sound:
                {
                    // Golden Heraldic Speaker Horn + 2 Crisp Acoustic Wave Arcs
                    float box = SdfRoundedBox(p, new Vector2(-0.46f, 0f), new Vector2(0.18f, 0.22f), 0.05f);
                    float coneH = 0.22f + Mathf.Clamp01((p.x + 0.32f) / 0.48f) * 0.34f;
                    float cone = Mathf.Max(Mathf.Max(-0.34f - p.x, p.x - 0.14f), Mathf.Abs(p.y) - coneH);
                    float hornD = Mathf.Min(box, cone);

                    Color hornCol = Color.Lerp(new Color(0.84f, 0.58f, 0.14f, 1f), new Color(1.00f, 0.90f, 0.42f, 1f), (p.y + 0.6f));
                    hornCol.a = SmoothEdge(hornD, aa);

                    Vector2 wc = p - new Vector2(0.08f, 0f);
                    float wr = wc.magnitude;
                    float inCone = wc.x > Mathf.Abs(wc.y) * 0.65f ? 1f : 0f;
                    float arc1 = Mathf.Abs(wr - 0.34f) - 0.055f;
                    float arc2 = Mathf.Abs(wr - 0.58f) - 0.055f;
                    float waveA = SmoothEdge(Mathf.Min(arc1, arc2), aa) * inCone;
                    Color waveCol = new Color(0.68f, 0.96f, 1.00f, waveA);

                    return BlendOver(hornCol, waveCol);
                }

                case UiIconType.Pickaxe:
                {
                    // Beliung Baja Penambang + Kristal Mythril Bercahaya!
                    Vector2 r = new Vector2((p.x + p.y) * 0.7071f, (p.y - p.x) * 0.7071f);
                    float shaft = SdfRoundedBox(r, new Vector2(0f, -0.14f), new Vector2(0.085f, 0.62f), 0.04f);
                    float curveY = 0.36f - r.x * r.x * 0.55f;
                    float pickHead = Mathf.Max(Mathf.Abs(r.x) - 0.62f, Mathf.Abs(r.y - curveY) - Mathf.Lerp(0.12f, 0.02f, Mathf.Abs(r.x) / 0.62f));

                    Color wood = Color.Lerp(new Color(0.56f, 0.32f, 0.14f, 1f), new Color(0.86f, 0.58f, 0.26f, 1f), r.x * 3f + 0.5f);
                    wood.a = SmoothEdge(shaft, aa);

                    Color steel = Color.Lerp(new Color(0.62f, 0.72f, 0.84f, 1f), new Color(0.96f, 0.99f, 1.0f, 1f), (r.y - 0.15f) * 3f);
                    steel.a = SmoothEdge(pickHead, aa);

                    // Small glowing crystal nugget at bottom-right
                    Vector2 cp = p - new Vector2(0.36f, -0.36f);
                    float crys = Mathf.Max(Mathf.Abs(cp.x) * 1.4f + Mathf.Abs(cp.y), Mathf.Abs(cp.y) * 1.2f) - 0.28f;
                    Color crysCol = Color.Lerp(new Color(0.28f, 0.76f, 1.0f, 1f), new Color(0.82f, 0.96f, 1.0f, 1f), (cp.y + 0.3f) * 1.8f);
                    crysCol.a = SmoothEdge(crys, aa);

                    return BlendOver(BlendOver(wood, steel), crysCol);
                }

                case UiIconType.Anvil:
                {
                    // Paron Besi Tempa Pandai Besi + Percikan Api Emas!
                    float baseFoot = SdfRoundedBox(p, new Vector2(0f, -0.54f), new Vector2(0.56f, 0.14f), 0.05f);
                    float waist = SdfRoundedBox(p, new Vector2(0.02f, -0.24f), new Vector2(0.30f, 0.20f), 0.04f);
                    float topBlock = SdfRoundedBox(p, new Vector2(0.10f, 0.12f), new Vector2(0.52f, 0.19f), 0.05f);
                    float horn = SdfCapsule(p, new Vector2(-0.36f, 0.14f), new Vector2(-0.74f, 0.20f), Mathf.Lerp(0.16f, 0.03f, Mathf.Clamp01((-p.x - 0.36f) / 0.38f)));
                    float d = Mathf.Min(Mathf.Min(baseFoot, waist), Mathf.Min(topBlock, horn));

                    Color iron = Color.Lerp(new Color(0.32f, 0.36f, 0.42f, 1f), new Color(0.76f, 0.82f, 0.90f, 1f), (p.y + 0.65f) * 0.85f);
                    iron.a = SmoothEdge(d, aa);

                    // Golden forge spark star above anvil
                    Vector2 sp = p - new Vector2(0.08f, 0.56f);
                    float star = (Mathf.Abs(sp.x) + Mathf.Abs(sp.y)) - 0.26f + Mathf.Min(Mathf.Abs(sp.x), Mathf.Abs(sp.y)) * 0.45f;
                    Color sparkCol = new Color(1.0f, 0.86f, 0.28f, SmoothEdge(star, aa));

                    return BlendOver(iron, sparkCol);
                }

                default:
                {
                    float r = p.magnitude - 0.72f;
                    return new Color(1f, 1f, 1f, SmoothEdge(r, aa));
                }
            }
        }

        #region Anti-Aliased SDF Math Helpers

        private static Texture2D CreateBlankTex(int w, int h, string name)
        {
            // Nonaktifkan mipChain (false) agar GPU tidak pernah menurunkan ketajaman ikon/frame UI ke mipmap buram!
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
        }

        private static float SmoothEdge(float signedDist, float feather)
        {
            return Mathf.Clamp01(0.5f - signedDist / Mathf.Max(0.0001f, feather));
        }

        private static float SmoothStep(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static float SdfRoundedBox(Vector2 p, Vector2 center, Vector2 halfSize, float radius)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - (halfSize - new Vector2(radius, radius));
            float outside = Vector2.Max(q, Vector2.zero).magnitude;
            float inside = Mathf.Min(Mathf.Max(q.x, q.y), 0f);
            return outside + inside - radius;
        }

        private static float SdfSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.00001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude;
        }

        private static float SdfCapsule(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            return SdfSegment(p, a, b) - r;
        }

        private static Color BlendOver(Color bottom, Color top)
        {
            float outA = top.a + bottom.a * (1f - top.a);
            if (outA <= 0.0001f) return Color.clear;
            Color rgb = (top * top.a + bottom * bottom.a * (1f - top.a)) / outA;
            rgb.a = outA;
            return rgb;
        }

        #endregion
    }
}
