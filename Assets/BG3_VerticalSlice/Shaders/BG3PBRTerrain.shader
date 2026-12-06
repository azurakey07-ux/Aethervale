Shader "BG3/PBRHeightBlendTerrain"
{
    Properties
    {
        [Header(Layer 0 Forest Floor)]
        _Layer0AlbedoH ("L0 Albedo (RGB) Height (A)", 2D) = "white" {}
        [NoScaleOffset] _Layer0Normal ("L0 Normal GL", 2D) = "bump" {}
        [NoScaleOffset] _Layer0ARM ("L0 ARM (R=AO G=Rough B=Met)", 2D) = "white" {}
        _Layer0Tint ("L0 Tint", Color) = (0.86, 0.88, 0.78, 1)
        _Layer0Scale ("L0 Tiling Scale", Float) = 0.22
        _Layer0Bump ("L0 Normal Strength", Range(0, 2.5)) = 1.25

        [Header(Layer 1 Muddy Leaves Path)]
        _Layer1AlbedoH ("L1 Albedo (RGB) Height (A)", 2D) = "white" {}
        [NoScaleOffset] _Layer1Normal ("L1 Normal GL", 2D) = "bump" {}
        [NoScaleOffset] _Layer1ARM ("L1 ARM (R=AO G=Rough B=Met)", 2D) = "white" {}
        _Layer1Tint ("L1 Tint", Color) = (0.82, 0.78, 0.72, 1)
        _Layer1Scale ("L1 Tiling Scale", Float) = 0.26
        _Layer1Bump ("L1 Normal Strength", Range(0, 2.5)) = 1.35

        [Header(Layer 2 Triplanar Cliff Rock)]
        _Layer2AlbedoH ("L2 Albedo (RGB) Height (A)", 2D) = "white" {}
        [NoScaleOffset] _Layer2Normal ("L2 Normal GL", 2D) = "bump" {}
        [NoScaleOffset] _Layer2ARM ("L2 ARM (R=AO G=Rough B=Met)", 2D) = "white" {}
        _Layer2Tint ("L2 Tint", Color) = (0.78, 0.77, 0.74, 1)
        _Layer2Scale ("L2 Triplanar Scale", Float) = 0.16
        _Layer2Bump ("L2 Normal Strength", Range(0, 2.5)) = 1.45

        [Header(Layer 3 Medieval Cobblestone)]
        _Layer3AlbedoH ("L3 Albedo (RGB) Height (A)", 2D) = "white" {}
        [NoScaleOffset] _Layer3Normal ("L3 Normal GL", 2D) = "bump" {}
        [NoScaleOffset] _Layer3ARM ("L3 ARM (R=AO G=Rough B=Met)", 2D) = "white" {}
        _Layer3Tint ("L3 Tint", Color) = (0.84, 0.82, 0.78, 1)
        _Layer3Scale ("L3 Tiling Scale", Float) = 0.36
        _Layer3Bump ("L3 Normal Strength", Range(0, 2.5)) = 1.40

        [Header(Blending and Realism Controls)]
        _HeightBlendDepth ("Height Blend Sharpness", Range(0.02, 0.5)) = 0.14
        _SlopeCliffStart ("Auto Cliff Slope Start", Range(0.3, 0.95)) = 0.62
        _SlopeCliffEnd ("Auto Cliff Slope End", Range(0.4, 0.99)) = 0.84
        _WaterLevel ("Stream Water Level Y", Float) = 0.0
        _WetBandHeight ("Wet Shoreline Band (m)", Float) = 0.75
        _WetDarken ("Wet Porosity Darkening", Range(0.3, 1.0)) = 0.52
        _WetSmoothness ("Wet Shoreline Smoothness", Range(0.5, 0.95)) = 0.86
        _MacroVariation ("Anti-Tiling Macro Variation", Range(0, 0.45)) = 0.18
        _OcclusionStrength ("Ambient Occlusion Strength", Range(0, 1)) = 0.85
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

            TEXTURE2D(_Layer1AlbedoH); SAMPLER(sampler_Layer1AlbedoH);
            TEXTURE2D(_Layer1Normal);
            TEXTURE2D(_Layer1ARM);

            TEXTURE2D(_Layer2AlbedoH); SAMPLER(sampler_Layer2AlbedoH);
            TEXTURE2D(_Layer2Normal);
            TEXTURE2D(_Layer2ARM);

            TEXTURE2D(_Layer3AlbedoH); SAMPLER(sampler_Layer3AlbedoH);
            TEXTURE2D(_Layer3Normal);
            TEXTURE2D(_Layer3ARM);

            CBUFFER_START(UnityPerMaterial)
                half4 _Layer0Tint;
                float _Layer0Scale;
                half _Layer0Bump;

                half4 _Layer1Tint;
                float _Layer1Scale;
                half _Layer1Bump;

                half4 _Layer2Tint;
                float _Layer2Scale;
                half _Layer2Bump;

                half4 _Layer3Tint;
                float _Layer3Scale;
                half _Layer3Bump;

                half _HeightBlendDepth;
                half _SlopeCliffStart;
                half _SlopeCliffEnd;
                float _WaterLevel;
                float _WetBandHeight;
                half _WetDarken;
                half _WetSmoothness;
                half _MacroVariation;
                half _OcclusionStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                half4  color      : COLOR; // R=Forest, G=MudRoad, B=CliffRock, A=Cobblestone
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half4  tangentWS  : TEXCOORD2;
                half4  splatColor : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
                half3  vertexSH   : TEXCOORD5;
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
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // World-space triplanar sampling for steep cliffs (prevents UV stretching!)
            void SampleTriplanarCliff(
                float3 posWS, float3 geomNWS, float scale, half bumpScale,
                out half4 albH, out half3 worldN, out half3 arm)
            {
                half3 w = pow(abs(geomNWS), 4.0h);
                w /= max(w.x + w.y + w.z, 1e-4h);

                float2 uvX = posWS.zy * scale;
                float2 uvY = posWS.xz * scale;
                float2 uvZ = posWS.xy * scale;

                half4 ahX = SAMPLE_TEXTURE2D(_Layer2AlbedoH, sampler_Layer2AlbedoH, uvX);
                half4 ahY = SAMPLE_TEXTURE2D(_Layer2AlbedoH, sampler_Layer2AlbedoH, uvY);
                half4 ahZ = SAMPLE_TEXTURE2D(_Layer2AlbedoH, sampler_Layer2AlbedoH, uvZ);
                albH = ahX * w.x + ahY * w.y + ahZ * w.z;

                half3 armX = SAMPLE_TEXTURE2D(_Layer2ARM, sampler_Layer2AlbedoH, uvX).rgb;
                half3 armY = SAMPLE_TEXTURE2D(_Layer2ARM, sampler_Layer2AlbedoH, uvY).rgb;
                half3 armZ = SAMPLE_TEXTURE2D(_Layer2ARM, sampler_Layer2AlbedoH, uvZ).rgb;
                arm = armX * w.x + armY * w.y + armZ * w.z;

                // Whiteout triplanar normal blending in world space
                half3 nX = UnpackNormalScale(SAMPLE_TEXTURE2D(_Layer2Normal, sampler_Layer2AlbedoH, uvX), bumpScale);
                half3 nY = UnpackNormalScale(SAMPLE_TEXTURE2D(_Layer2Normal, sampler_Layer2AlbedoH, uvY), bumpScale);
                half3 nZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_Layer2Normal, sampler_Layer2AlbedoH, uvZ), bumpScale);

                half3 wnX = half3(nX.z * sign(geomNWS.x) + geomNWS.x, nX.y + geomNWS.y, nX.x + geomNWS.z);
                half3 wnY = half3(nY.x + geomNWS.x, nY.z * sign(geomNWS.y) + geomNWS.y, nY.y + geomNWS.z);
                half3 wnZ = half3(nZ.x + geomNWS.x, nZ.y + geomNWS.y, nZ.z * sign(geomNWS.z) + geomNWS.z);
                worldN = normalize(wnX * w.x + wnY * w.y + wnZ * w.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = half4(normInputs.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.splatColor = IN.color;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                OUT.vertexSH = SampleSHVertex(normInputs.normalWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 posWS = IN.positionWS;
                half3 geomNWS = normalize(IN.normalWS);

                // World-space planar UVs for non-cliff layers
                float2 uv0 = posWS.xz * _Layer0Scale;
                float2 uv1 = posWS.xz * _Layer1Scale;
                float2 uv3 = posWS.xz * _Layer3Scale;

                // Sample 4 PBR layers
                half4 ah0 = SAMPLE_TEXTURE2D(_Layer0AlbedoH, sampler_Layer0AlbedoH, uv0);
                half3 n0TS = UnpackNormalScale(SAMPLE_TEXTURE2D(_Layer0Normal, sampler_Layer0AlbedoH, uv0), _Layer0Bump);
                half3 arm0 = SAMPLE_TEXTURE2D(_Layer0ARM, sampler_Layer0AlbedoH, uv0).rgb;

                half4 ah1 = SAMPLE_TEXTURE2D(_Layer1AlbedoH, sampler_Layer1AlbedoH, uv1);
                half3 n1TS = UnpackNormalScale(SAMPLE_TEXTURE2D(_Layer1Normal, sampler_Layer1AlbedoH, uv1), _Layer1Bump);
                half3 arm1 = SAMPLE_TEXTURE2D(_Layer1ARM, sampler_Layer1AlbedoH, uv1).rgb;

                half4 ah2;
                half3 n2WS;
                half3 arm2;
                SampleTriplanarCliff(posWS, geomNWS, _Layer2Scale, _Layer2Bump, ah2, n2WS, arm2);

                half4 ah3 = SAMPLE_TEXTURE2D(_Layer3AlbedoH, sampler_Layer3AlbedoH, uv3);
                half3 n3TS = UnpackNormalScale(SAMPLE_TEXTURE2D(_Layer3Normal, sampler_Layer3AlbedoH, uv3), _Layer3Bump);
                half3 arm3 = SAMPLE_TEXTURE2D(_Layer3ARM, sampler_Layer3AlbedoH, uv3).rgb;

                // Automatic steep-slope rock injection combined with vertex-painted splats
                half slopeFactor = 1.0h - saturate(geomNWS.y);
                half autoCliff = smoothstep(1.0h - _SlopeCliffEnd, 1.0h - _SlopeCliffStart, slopeFactor);

                half4 rawWeights = IN.splatColor;
                rawWeights.b = max(rawWeights.b, autoCliff);
                rawWeights.r *= (1.0h - autoCliff * 0.85h);
                rawWeights.g *= (1.0h - autoCliff * 0.75h);
                rawWeights.a *= (1.0h - autoCliff * 0.80h);

                // True height-based splat blending (mud fills cobble grooves, rocks poke through turf!)
                half4 heights = half4(ah0.a, ah1.a, ah2.a, ah3.a);
                half4 blendedH = heights + rawWeights;
                half maxH = max(max(blendedH.r, blendedH.g), max(blendedH.b, blendedH.a)) - _HeightBlendDepth;
                half4 w = max(blendedH - maxH, 0.0h) * saturate(rawWeights * 4.0h + 0.001h);
                half wSum = max(w.r + w.g + w.b + w.a, 1e-4h);
                w /= wSum;

                // Build world-space tangent basis for planar layers (0, 1, 3)
                half3 tangentWS = normalize(IN.tangentWS.xyz);
                half3 bitangentWS = cross(geomNWS, tangentWS) * IN.tangentWS.w;
                half3x3 tbn = half3x3(tangentWS, bitangentWS, geomNWS);

                half3 n0WS = normalize(mul(n0TS, tbn));
                half3 n1WS = normalize(mul(n1TS, tbn));
                half3 n3WS = normalize(mul(n3TS, tbn));

                half3 albedo = ah0.rgb * _Layer0Tint.rgb * w.r
                             + ah1.rgb * _Layer1Tint.rgb * w.g
                             + ah2.rgb * _Layer2Tint.rgb * w.b
                             + ah3.rgb * _Layer3Tint.rgb * w.a;

                half3 normalWS = normalize(n0WS * w.r + n1WS * w.g + n2WS * w.b + n3WS * w.a);
                half3 arm = arm0 * w.r + arm1 * w.g + arm2 * w.b + arm3 * w.a;

                // Anti-tiling world-space macro organic variation (moss/dry patches)
                float macro1 = ValueNoise2D(posWS.xz * 0.055);
                float macro2 = ValueNoise2D(posWS.xz * 0.14 + float2(17.3, 9.1));
                half macroMix = (half)(macro1 * 0.65 + macro2 * 0.35);
                half3 earthyVar = lerp(half3(0.84h, 0.87h, 0.78h), half3(1.12h, 1.07h, 0.96h), macroMix);
                albedo *= lerp(half3(1.0h, 1.0h, 1.0h), earthyVar, _MacroVariation);

                // Wet riverbank / damp puddle realism near stream waterline
                float heightAboveWater = posWS.y - _WaterLevel;
                half wetBand = 1.0h - smoothstep(-0.15, _WetBandHeight, heightAboveWater);
                // Natural puddles on flat muddy road sections
                half roadPuddle = smoothstep(0.62h, 0.82h, (half)macro2) * w.g * smoothstep(0.92h, 0.98h, geomNWS.y) * 0.65h;
                half wetness = saturate(max(wetBand, roadPuddle));

                albedo *= lerp(1.0h, _WetDarken, wetness);
                half ao = lerp(1.0h, arm.r, _OcclusionStrength);
                half roughness = saturate(arm.g);
                half smoothness = lerp(1.0h - roughness, _WetSmoothness, wetness);
                // Flatten micro-normals slightly inside standing puddles for crisp reflections
                normalWS = normalize(lerp(normalWS, geomNWS, wetness * 0.45h));

                // Assemble full URP 17.6 PBR InputData & SurfaceData
                InputData inputData = (InputData)0;
                inputData.positionWS = posWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(posWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(posWS);
                inputData.fogCoord = InitializeInputDataFog(float4(posWS, 1.0), IN.fogFactor);
                inputData.bakedGI = SampleSHPixel(IN.vertexSH, normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = saturate(arm.b);
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = ao;
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.alpha = 1.0h;

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                col.rgb = MixFog(col.rgb, inputData.fogCoord);
                return col;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
