Shader "Aethervale/StylizedTerrainBiome"
{
    Properties
    {
        [Header(Layer 0 Valley Meadow and Forest Floor 2K PBR)]
        _Layer0AlbedoH ("L0 Forest/Meadow Albedo (RGB) Height (A)", 2D) = "white" {}
        [NoScaleOffset] _Layer0Normal ("L0 Normal GL", 2D) = "bump" {}
        [NoScaleOffset] _Layer0ARM ("L0 ARM (R=AO G=Rough B=Met)", 2D) = "white" {}
        _Layer0Scale ("L0 Tiling Scale", Float) = 0.14
        _Layer0Bump ("L0 Normal Strength", Range(0, 2.5)) = 1.25

        [Header(Layer 1 Muddy Loam and Scree Soil 2K PBR)]
        _Layer1AlbedoH ("L1 Mud/Loam Albedo (RGB) Height (A)", 2D) = "white" {}
        [NoScaleOffset] _Layer1Normal ("L1 Normal GL", 2D) = "bump" {}
        [NoScaleOffset] _Layer1ARM ("L1 ARM (R=AO G=Rough B=Met)", 2D) = "white" {}
        _Layer1Scale ("L1 Tiling Scale", Float) = 0.18
        _Layer1Bump ("L1 Normal Strength", Range(0, 2.5)) = 1.35

        [Header(Layer 2 Triplanar Cliff Rock 2K PBR)]
        _Layer2AlbedoH ("L2 Cliff Rock Albedo (RGB) Height (A)", 2D) = "white" {}
        [NoScaleOffset] _Layer2Normal ("L2 Normal GL", 2D) = "bump" {}
        [NoScaleOffset] _Layer2ARM ("L2 ARM (R=AO G=Rough B=Met)", 2D) = "white" {}
        _Layer2Scale ("L2 Triplanar Scale", Float) = 0.11
        _Layer2Bump ("L2 Normal Strength", Range(0, 2.5)) = 1.50

        [Header(Layer 3 Medieval Town Cobblestone 2K PBR)]
        _Layer3AlbedoH ("L3 Cobblestone Albedo (RGB) Height (A)", 2D) = "white" {}
        [NoScaleOffset] _Layer3Normal ("L3 Normal GL", 2D) = "bump" {}
        [NoScaleOffset] _Layer3ARM ("L3 ARM (R=AO G=Rough B=Met)", 2D) = "white" {}
        _Layer3Scale ("L3 Tiling Scale", Float) = 0.30
        _Layer3Bump ("L3 Normal Strength", Range(0, 2.5)) = 1.45

        [Header(Layer 4 Coastal Beach Sand 2K PBR)]
        _Layer4AlbedoH ("L4 Coastal Sand Albedo (RGB) Height (A)", 2D) = "white" {}
        [NoScaleOffset] _Layer4Normal ("L4 Normal GL", 2D) = "bump" {}
        [NoScaleOffset] _Layer4ARM ("L4 ARM (R=AO G=Rough B=Met)", 2D) = "white" {}
        _Layer4Scale ("L4 Tiling Scale", Float) = 0.16
        _Layer4Bump ("L4 Normal Strength", Range(0, 2.5)) = 1.15

        [Header(BG3 Natural Biome Tints)]
        _GrassBright ("Sunlit Meadow Tint", Color) = (0.50, 0.72, 0.34, 1)
        _GrassDeep ("Shaded Valley Turf Tint", Color) = (0.28, 0.49, 0.22, 1)
        _ForestMoss ("Highland Woodland Moss Tint", Color) = (0.22, 0.39, 0.19, 1)
        _GoldenMeadow ("Outer Autumn Plains Tint", Color) = (0.68, 0.66, 0.32, 1)
        _LoamTint ("Muddy Loam / Talus Tint", Color) = (0.78, 0.72, 0.64, 1)
        _SandTint ("Coastal & River Sand Tint", Color) = (0.94, 0.89, 0.78, 1)
        _CliffTint ("Granite / Limestone Cliff Tint", Color) = (0.76, 0.74, 0.70, 1)
        _CobbleTint ("Town Flagstone Tint", Color) = (0.92, 0.89, 0.84, 1)
        _SnowPeakColor ("Alpine Peak Snow", Color) = (0.93, 0.95, 0.98, 1)

        [Header(Height Blend Shoreline Wetness and Atmosphere)]
        _WorldScale ("World Horizontal Scale (1=v1, 3=v2)", Float) = 1.0
        _HeightBlendDepth ("Height Blend Sharpness", Range(0.03, 0.45)) = 0.14
        _WaterLevel ("World Water Level Y", Float) = -0.35
        _WetBandHeight ("Wet Shoreline Band (m)", Float) = 0.65
        _WetDarken ("Wet Porosity Darkening", Range(0.35, 1.0)) = 0.50
        _WetSmoothness ("Wet Shoreline Smoothness", Range(0.5, 0.95)) = 0.86
        _MacroVariation ("Anti-Tiling Macro Variation", Range(0, 0.45)) = 0.22
        _OcclusionStrength ("PBR Ambient Occlusion", Range(0, 1)) = 0.88
        _FogColor ("Atmospheric Horizon Mist", Color) = (0.72, 0.80, 0.88, 1)
        _ValleyMistColor ("Highland & Canyon Mist", Color) = (0.82, 0.86, 0.90, 1)
        _FogParams ("Fog (StartDist, EndDist, MaxDensity, MistStrength)", Vector) = (145, 440, 0.46, 0.14)
        _SnowParams ("Seasonal Snow (StartY, EndY, LowlandMix, MaxAlpha)", Vector) = (19.5, 29.0, 0.0, 0.92)
        _TownCobbleStrength ("Town Cobble Plaza Strength (0=Wild Era0, 1=City)", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Layer0AlbedoH); SAMPLER(sampler_Layer0AlbedoH);
            TEXTURE2D(_Layer0Normal);
            TEXTURE2D(_Layer0ARM);

            TEXTURE2D(_Layer1AlbedoH);
            TEXTURE2D(_Layer1Normal);
            TEXTURE2D(_Layer1ARM);

            TEXTURE2D(_Layer2AlbedoH);
            TEXTURE2D(_Layer2Normal);
            TEXTURE2D(_Layer2ARM);

            TEXTURE2D(_Layer3AlbedoH);
            TEXTURE2D(_Layer3Normal);
            TEXTURE2D(_Layer3ARM);

            TEXTURE2D(_Layer4AlbedoH);
            TEXTURE2D(_Layer4Normal);
            TEXTURE2D(_Layer4ARM);

            CBUFFER_START(UnityPerMaterial)
                float _Layer0Scale;
                half _Layer0Bump;
                float _Layer1Scale;
                half _Layer1Bump;
                float _Layer2Scale;
                half _Layer2Bump;
                float _Layer3Scale;
                half _Layer3Bump;
                float _Layer4Scale;
                half _Layer4Bump;

                half4 _GrassBright;
                half4 _GrassDeep;
                half4 _ForestMoss;
                half4 _GoldenMeadow;
                half4 _LoamTint;
                half4 _SandTint;
                half4 _CliffTint;
                half4 _CobbleTint;
                half4 _SnowPeakColor;

                float _WorldScale;
                half _HeightBlendDepth;
                float _WaterLevel;
                float _WetBandHeight;
                half _WetDarken;
                half _WetSmoothness;
                half _MacroVariation;
                half _OcclusionStrength;
                half4 _FogColor;
                half4 _ValleyMistColor;
                float4 _FogParams;
                float4 _SnowParams;
                half _TownCobbleStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half3  vertexSH   : TEXCOORD2;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1.0, 0.0)), f.x),
                    lerp(Hash21(i + float2(0.0, 1.0)), Hash21(i + float2(1.0, 1.0)), f.x),
                    f.y);
            }

            float Fbm2D(float2 p)
            {
                float sum = 0.0;
                float amp = 0.5;
                sum += ValueNoise2D(p) * amp; p *= 2.04; amp *= 0.5;
                sum += ValueNoise2D(p) * amp; p *= 2.03; amp *= 0.5;
                sum += ValueNoise2D(p) * amp;
                return sum / 0.875;
            }

            // World-space triplanar sampling for steep cliffs & gorges (zero UV stretching!)
            void SampleTriplanarCliff(
                float3 posWS, half3 geomNWS, float scale, half bumpScale,
                out half4 albH, out half3 worldN, out half3 arm)
            {
                half3 w = pow(abs(geomNWS), 4.0h);
                w /= max(w.x + w.y + w.z, 1e-4h);

                float2 uvX = posWS.zy * scale;
                float2 uvY = posWS.xz * scale;
                float2 uvZ = posWS.xy * scale;

                half4 ahX = SAMPLE_TEXTURE2D(_Layer2AlbedoH, sampler_Layer0AlbedoH, uvX);
                half4 ahY = SAMPLE_TEXTURE2D(_Layer2AlbedoH, sampler_Layer0AlbedoH, uvY);
                half4 ahZ = SAMPLE_TEXTURE2D(_Layer2AlbedoH, sampler_Layer0AlbedoH, uvZ);
                albH = ahX * w.x + ahY * w.y + ahZ * w.z;

                half3 armX = SAMPLE_TEXTURE2D(_Layer2ARM, sampler_Layer0AlbedoH, uvX).rgb;
                half3 armY = SAMPLE_TEXTURE2D(_Layer2ARM, sampler_Layer0AlbedoH, uvY).rgb;
                half3 armZ = SAMPLE_TEXTURE2D(_Layer2ARM, sampler_Layer0AlbedoH, uvZ).rgb;
                arm = armX * w.x + armY * w.y + armZ * w.z;

                half3 nX = UnpackNormalScale(SAMPLE_TEXTURE2D(_Layer2Normal, sampler_Layer0AlbedoH, uvX), bumpScale);
                half3 nY = UnpackNormalScale(SAMPLE_TEXTURE2D(_Layer2Normal, sampler_Layer0AlbedoH, uvY), bumpScale);
                half3 nZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_Layer2Normal, sampler_Layer0AlbedoH, uvZ), bumpScale);

                half3 wnX = half3(nX.z * sign(geomNWS.x) + geomNWS.x, nX.y + geomNWS.y, nX.x + geomNWS.z);
                half3 wnY = half3(nY.x + geomNWS.x, nY.z * sign(geomNWS.y) + geomNWS.y, nY.y + geomNWS.z);
                half3 wnZ = half3(nZ.x + geomNWS.x, nZ.y + geomNWS.y, nZ.z * sign(geomNWS.z) + geomNWS.z);
                half3 rawN = wnX * w.x + wnY * w.y + wnZ * w.z;
                worldN = rawN * rsqrt(max(dot(rawN, rawN), 1e-4h));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.vertexSH = SampleSHVertex(normInputs.normalWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 posWS = IN.positionWS;
                half3 geomNWS = normalize(IN.normalWS);
                float geomSlope = 1.0 - saturate((float)geomNWS.y);

                // Analytical orthonormal tangent frame matching planar world-space XZ UVs (+X = U, +Z = V)
                half3 baseAxis = abs(geomNWS.x) < 0.95h ? half3(1.0h, 0.0h, 0.0h) : half3(0.0h, 0.0h, 1.0h);
                half3 tangentWS = normalize(baseAxis - geomNWS * dot(baseAxis, geomNWS));
                half3 bitangentWS = normalize(cross(tangentWS, geomNWS));
                half3x3 tbn = half3x3(tangentWS, bitangentWS, geomNWS);

                // Distance-aware anti-tiling macro blend & v1/v2 scale-normalized biome coordinates
                float invWScale = 1.0 / max(0.01, _WorldScale);
                float2 baseXZ = posWS.xz * invWScale;
                float camPlanarDist = length(posWS.xz - _WorldSpaceCameraPos.xz);
                float farMix = smoothstep(32.0, 140.0, camPlanarDist) * 0.42;

                float macroField = Fbm2D(baseXZ * 0.024);
                float midOrganic = Fbm2D(baseXZ * 0.11 + float2(11.3, 5.7));
                float biomePatch = Fbm2D(baseXZ * 0.0085 + float2(14.2, 7.9));
                float distFromCenter = length(baseXZ - float2(24.0, 24.0));
                float outerDistMask = smoothstep(72.0, 165.0, distFromCenter);

                // --- LAYER 0: Valley Meadow & Woodland Floor (Dual-Scale Anti-Tiled) ---
                float2 uv0Near = posWS.xz * _Layer0Scale;
                float2 uv0Far  = posWS.xz * (_Layer0Scale * 0.27) + float2(0.37, 0.61);
                half4 ah0Near = SAMPLE_TEXTURE2D(_Layer0AlbedoH, sampler_Layer0AlbedoH, uv0Near);
                half4 ah0Far  = SAMPLE_TEXTURE2D(_Layer0AlbedoH, sampler_Layer0AlbedoH, uv0Far);
                half4 ah0 = lerp(ah0Near, ah0Far, (half)farMix);
                half3 n0TS = UnpackNormalScale(SAMPLE_TEXTURE2D(_Layer0Normal, sampler_Layer0AlbedoH, uv0Near), _Layer0Bump);
                half3 arm0 = SAMPLE_TEXTURE2D(_Layer0ARM, sampler_Layer0AlbedoH, uv0Near).rgb;

                half3 meadowTint = lerp(_GrassDeep.rgb, _GrassBright.rgb, (half)smoothstep(0.24, 0.70, macroField));
                meadowTint = lerp(meadowTint, _ForestMoss.rgb, (half)(smoothstep(3.8, 18.0, posWS.y) * 0.58));
                meadowTint = lerp(meadowTint, _GoldenMeadow.rgb, (half)(smoothstep(0.58, 0.84, biomePatch) * outerDistMask * 0.62));
                half3 alb0 = ah0.rgb * meadowTint;
                half3 n0WS = normalize(mul(n0TS, tbn));

                // --- LAYER 1: Muddy Loam, Forest Soil & Country Roads ---
                float2 uv1 = posWS.xz * _Layer1Scale;
                half4 ah1 = SAMPLE_TEXTURE2D(_Layer1AlbedoH, sampler_Layer0AlbedoH, uv1);
                half3 n1TS = UnpackNormalScale(SAMPLE_TEXTURE2D(_Layer1Normal, sampler_Layer0AlbedoH, uv1), _Layer1Bump);
                half3 arm1 = SAMPLE_TEXTURE2D(_Layer1ARM, sampler_Layer0AlbedoH, uv1).rgb;
                half3 alb1 = ah1.rgb * _LoamTint.rgb;
                half3 n1WS = normalize(mul(n1TS, tbn));

                // --- LAYER 2: Triplanar Granite / Limestone Cliffs ---
                half4 ah2;
                half3 n2WS;
                half3 arm2;
                SampleTriplanarCliff(posWS, geomNWS, _Layer2Scale, _Layer2Bump, ah2, n2WS, arm2);

                // Subtle geological rock strata & outer regional biome tints (Red Mesa & Frost Sanctuary)
                float strata = frac(posWS.y * 0.36 + midOrganic * 0.35);
                half strataDark = lerp(1.0h, 0.82h, (half)(1.0 - smoothstep(0.0, 0.12, strata)));
                float redMesaZone = 1.0 - smoothstep(26.0, 96.0, length(baseXZ - float2(236.0, 136.0)));
                float frostSanctZone = 1.0 - smoothstep(24.0, 90.0, length(baseXZ - float2(-182.0, 208.0)));
                half3 cliffTone = _CliffTint.rgb;
                cliffTone = lerp(cliffTone, half3(0.86h, 0.56h, 0.38h), (half)(redMesaZone * 0.58));
                cliffTone = lerp(cliffTone, half3(0.62h, 0.78h, 0.82h), (half)(frostSanctZone * 0.52));
                half3 alb2 = ah2.rgb * cliffTone * strataDark;

                // --- LAYER 3: Medieval Town Cobblestone Avenues & Plazas (Zero floating road strips -> Zero black speckles!) ---
                float edgeJitter = (midOrganic - 0.5) * 1.1;
                float townSquareMask = 1.0 - smoothstep(6.8, 11.2, max(abs(baseXZ.x - 24.5), abs(baseXZ.y - 24.5)) + edgeJitter);
                float citadelMask    = 1.0 - smoothstep(6.2, 10.2, max(abs(baseXZ.x - 34.5), abs(baseXZ.y - 34.5)) + edgeJitter);
                float kingAveMask    = (1.0 - smoothstep(1.6, 3.1, abs(baseXZ.x - 24.0) + edgeJitter * 0.45)) * smoothstep(-18.0, -14.0, baseXZ.y) * (1.0 - smoothstep(34.0, 39.0, baseXZ.y));
                float eastWestRoad   = (1.0 - smoothstep(1.3, 2.7, abs(baseXZ.y - 23.0) + edgeJitter * 0.45)) * smoothstep(7.0, 11.0, baseXZ.x) * (1.0 - smoothstep(38.0, 44.0, baseXZ.x));
                float southGateMask  = (1.0 - smoothstep(9.0, 13.0, abs(baseXZ.x - 28.0))) * (1.0 - smoothstep(1.8, 3.6, abs(baseXZ.y - 6.0) + edgeJitter * 0.4));
                float cobbleMask     = saturate(max(max(townSquareMask, citadelMask), max(kingAveMask, max(eastWestRoad, southGateMask))));

                // Country muddy dirt trail leading from farm barn to west woods & north ruins
                float farmLaneMask   = (1.0 - smoothstep(1.2, 2.8, abs(baseXZ.x - 10.5) + edgeJitter * 0.5)) * smoothstep(6.0, 10.0, baseXZ.y) * (1.0 - smoothstep(32.0, 38.0, baseXZ.y));
                float southTrailMask = (1.0 - smoothstep(1.4, 3.2, abs(baseXZ.x - 24.0) + edgeJitter * 0.5)) * smoothstep(-48.0, -40.0, baseXZ.y) * (1.0 - smoothstep(-16.0, -12.0, baseXZ.y));

                float2 uv3 = posWS.xz * _Layer3Scale;
                half4 ah3 = SAMPLE_TEXTURE2D(_Layer3AlbedoH, sampler_Layer0AlbedoH, uv3);
                half3 n3TS = UnpackNormalScale(SAMPLE_TEXTURE2D(_Layer3Normal, sampler_Layer0AlbedoH, uv3), _Layer3Bump);
                half3 arm3 = SAMPLE_TEXTURE2D(_Layer3ARM, sampler_Layer0AlbedoH, uv3).rgb;
                half3 alb3 = ah3.rgb * _CobbleTint.rgb;
                half3 n3WS = normalize(mul(n3TS, tbn));

                // --- LAYER 4: Coastal Beach & Riverbed Sand ---
                float2 uv4 = posWS.xz * _Layer4Scale;
                half4 ah4 = SAMPLE_TEXTURE2D(_Layer4AlbedoH, sampler_Layer0AlbedoH, uv4);
                half3 n4TS = UnpackNormalScale(SAMPLE_TEXTURE2D(_Layer4Normal, sampler_Layer0AlbedoH, uv4), _Layer4Bump);
                half3 arm4 = SAMPLE_TEXTURE2D(_Layer4ARM, sampler_Layer0AlbedoH, uv4).rgb;
                half3 alb4 = ah4.rgb * _SandTint.rgb;
                half3 n4WS = normalize(mul(n4TS, tbn));

                // --- Compute Ground Biome Weights ---
                float shoreNoise = (midOrganic - 0.5) * 0.28;
                float sandWeight = 1.0 - smoothstep(_WaterLevel + 0.08, _WaterLevel + 0.62 + shoreNoise, posWS.y);

                // Muddy loam along plateau rims, country farm trails, mountain scree chutes, and damp woodland patches
                float plateauRim = smoothstep(0.11, 0.20, geomSlope) * (1.0 - smoothstep(0.22, 0.34, geomSlope));
                float mountainScree = smoothstep(14.0, 32.0, posWS.y) * smoothstep(0.45, 0.78, midOrganic);
                float dampPatch = smoothstep(0.64, 0.86, midOrganic) * 0.26;
                float loamWeight = saturate(max(max(farmLaneMask, southTrailMask) * 0.90, plateauRim * 0.75 + mountainScree * 0.55 + dampPatch));

                // Steep cliff rock injection
                float cliffWeight = smoothstep(0.17, 0.31, geomSlope + (midOrganic - 0.5) * 0.08);
                // Mossy ledges soften horizontal steps on mid-altitude cliffs
                float ledgeMoss = smoothstep(0.56, 0.84, (float)geomNWS.y) * smoothstep(0.42, 0.74, midOrganic) * 0.35;
                cliffWeight = saturate(cliffWeight * (1.0 - ledgeMoss * 0.45));

                // Suppress flat biomes under steep cliffs
                float flatFactor = 1.0 - cliffWeight;
                float wCobble = cobbleMask * flatFactor * _TownCobbleStrength;
                float wSand   = sandWeight * flatFactor * (1.0 - wCobble);
                float wLoam   = loamWeight * flatFactor * (1.0 - wCobble) * (1.0 - wSand * 0.75);
                float wGrass  = saturate(1.0 - wCobble - wSand - wLoam - cliffWeight);

                // --- Height-Based 5-Layer PBR Blending (stone joints, sand edges & rock crags interlock naturally!) ---
                half h0 = ah0.a + (half)wGrass;
                half h1 = ah1.a + (half)wLoam;
                half h2 = ah2.a + (half)cliffWeight;
                half h3 = ah3.a + (half)wCobble;
                half h4 = ah4.a + (half)wSand;

                half maxH = max(max(max(h0, h1), max(h2, h3)), h4) - _HeightBlendDepth;
                half bw0 = max(h0 - maxH, 0.0h) * saturate((half)wGrass * 4.0h + 0.001h);
                half bw1 = max(h1 - maxH, 0.0h) * saturate((half)wLoam * 4.0h);
                half bw2 = max(h2 - maxH, 0.0h) * saturate((half)cliffWeight * 4.0h);
                half bw3 = max(h3 - maxH, 0.0h) * saturate((half)wCobble * 4.0h);
                half bw4 = max(h4 - maxH, 0.0h) * saturate((half)wSand * 4.0h);

                half bwSum = max(bw0 + bw1 + bw2 + bw3 + bw4, 1e-4h);
                bw0 /= bwSum; bw1 /= bwSum; bw2 /= bwSum; bw3 /= bwSum; bw4 /= bwSum;

                half3 albedo   = alb0 * bw0 + alb1 * bw1 + alb2 * bw2 + alb3 * bw3 + alb4 * bw4;
                half3 rawNorm  = n0WS * bw0 + n1WS * bw1 + n2WS * bw2 + n3WS * bw3 + n4WS * bw4;
                half3 normalWS = rawNorm * rsqrt(max(dot(rawNorm, rawNorm), 1e-4h));
                half3 arm      = arm0 * bw0 + arm1 * bw1 + arm2 * bw2 + arm3 * bw3 + arm4 * bw4;

                // --- Anti-Tiling Macro Organic Earthy Variation ---
                half macroMix = (half)(macroField * 0.62 + midOrganic * 0.38);
                half3 earthyVar = lerp(half3(0.84h, 0.87h, 0.80h), half3(1.13h, 1.09h, 0.98h), macroMix);
                albedo *= lerp(half3(1.0h, 1.0h, 1.0h), earthyVar, _MacroVariation);

                // --- Alpine & Seasonal Snow Accumulation ---
                float snowLine = posWS.y + (midOrganic - 0.5) * 4.8 + (1.0 - geomSlope) * 3.2;
                float snowAlt = smoothstep(_SnowParams.x, max(_SnowParams.y, _SnowParams.x + 1.0), snowLine);
                half snowField = (half)(saturate(max(snowAlt, _SnowParams.z * (0.45 + 0.55 * midOrganic))) * smoothstep(0.28, 0.72, (float)geomNWS.y));
                half snowMask = saturate((snowField - (1.0h - ah2.a) * 0.30h) * 2.2h) * snowField;
                albedo = lerp(albedo, _SnowPeakColor.rgb, snowMask * (half)_SnowParams.w);
                normalWS = normalize(lerp(normalWS, geomNWS, snowMask * 0.55h));
                arm.g = lerp(arm.g, 0.42h, snowMask * 0.75h); // Crisp sunlit alpine snow sheen

                // --- Physically-Based Wet Shoreline Only (NO black mud speckles in town plazas!) ---
                float heightAboveWater = posWS.y - _WaterLevel;
                half wetShore = 1.0h - smoothstep(-0.18, _WetBandHeight, heightAboveWater);
                half wetness = saturate(wetShore);

                albedo *= lerp(1.0h, max(0.62h, _WetDarken), wetness);
                half ao = lerp(1.0h, saturate(arm.r), _OcclusionStrength);
                // Clamp smoothness strictly <= 0.78 (prevents roughness=0 GGX NaN/INF Bloom explosions on cobble/rock!)
                half baseSmooth = clamp(1.0h - saturate(arm.g), 0.04h, 0.58h);
                half smoothness = lerp(baseSmooth, min(0.76h, _WetSmoothness), wetness);
                half3 wetN = lerp(normalWS, geomNWS, wetness * 0.35h);
                normalWS = wetN * rsqrt(max(dot(wetN, wetN), 1e-4h));

                // --- Full URP 17.6 PBR Lighting (Cascaded Soft Shadows + Forward+ Lights + SSAO + Reflection Probes) ---
                InputData inputData = (InputData)0;
                inputData.positionWS = posWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(posWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(posWS);
                inputData.fogCoord = 0;
                inputData.bakedGI = SampleSHPixel(IN.vertexSH, normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = clamp(arm.b, 0.0h, 0.15h);
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = ao;
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.alpha = 1.0h;

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                // Guard against NaN/INF fireflies (which blow up URP Bloom into giant white circles!)
                if (any(isnan(col.rgb) || isinf(col.rgb)))
                {
                    col.rgb = albedo * 0.75h;
                }
                col.rgb = clamp(col.rgb, half3(0.0h, 0.0h, 0.0h), half3(1.65h, 1.65h, 1.65h));

                // --- World-Space Atmospheric Depth & Mountain/Canyon Mist (Safe for Orthographic & Perspective!) ---
                float distFogFactor = smoothstep(_FogParams.x, _FogParams.y, max(camPlanarDist * 0.85, distFromCenter * 0.70));
                float peakCloudMist = smoothstep(25.0, 48.0, posWS.y) * smoothstep(90.0, 210.0, distFromCenter) * 0.30;
                float lowCanyonMist = (1.0 - smoothstep(-0.2, 3.4, posWS.y)) * smoothstep(60.0, 145.0, distFromCenter) * _FogParams.w;
                half totalMist = (half)saturate(distFogFactor * _FogParams.z + peakCloudMist + lowCanyonMist);
                half3 mistTint = lerp(_FogColor.rgb, _ValleyMistColor.rgb, (half)saturate(peakCloudMist * 2.0));
                col.rgb = lerp(col.rgb, mistTint, totalMist);

                return half4(col.rgb, 1.0h);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
