Shader "Aethervale/StylizedPastoralToon"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [MainTexture] _BaseMap ("Base Map (2K PBR Albedo)", 2D) = "white" {}
        [NoScaleOffset] _BumpMap ("Normal Map (GL)", 2D) = "bump" {}
        [NoScaleOffset] _MetallicGlossMap ("Metallic (R) Occlusion (G) Smoothness (A)", 2D) = "black" {}
        _BumpStrength ("Normal Map Strength", Range(0, 2.5)) = 1.15
        _Metallic ("Metallic", Range(0, 1)) = 0.0
        _Smoothness ("Surface Smoothness", Range(0.05, 0.95)) = 0.34
        _UsePbrMaps ("Use Real PBR Normal & MetSmooth (0/1)", Range(0, 1)) = 0.0
        _OcclusionStrength ("Ambient Occlusion", Range(0, 1)) = 0.85

        // Kept for full backwards compatibility with existing scripts/materials
        _ShadowTint ("Sky Shadow Tint", Color) = (0.45, 0.50, 0.62, 1)
        _ShadowStrength ("Shadow Strength", Range(0, 1)) = 0.42
        _RampThreshold ("Lighting Midpoint", Range(0, 1)) = 0.42
        _RampSmoothness ("Lighting Smoothness", Range(0.05, 0.65)) = 0.34
        _RimColor ("Warm Sunlight Rim", Color) = (1.0, 0.92, 0.78, 1)
        _RimPower ("Rim Power", Range(1, 8)) = 4.0
        _RimStrength ("Rim Strength", Range(0, 0.6)) = 0.08
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 0)
        _WindAmplitude ("Wind Sway Amplitude", Range(0, 0.25)) = 0.0
        _WindSpeed ("Wind Sway Speed", Range(0, 6)) = 2.0
        _WindBaseY ("Wind Base Local Y", Float) = 0.0
        _OutlineColor ("Legacy Outline (Disabled in BG3 PBR)", Color) = (0.20, 0.15, 0.12, 1)
        _OutlineWidth ("Legacy Outline Width", Range(0, 0.04)) = 0.0
        _GroundMossStrength ("Rock & Wall Base Moss Weathering", Range(0, 1)) = 0.0
        _FogColor ("Atmospheric Horizon Mist", Color) = (0.72, 0.80, 0.88, 1)
        _FogParams ("Fog (StartDist, EndDist, MaxDensity, Unused)", Vector) = (145, 440, 0.44, 0)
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
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            TEXTURE2D(_MetallicGlossMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpStrength;
                half _Metallic;
                half _Smoothness;
                half _UsePbrMaps;
                half _OcclusionStrength;
                half4 _ShadowTint;
                half _ShadowStrength;
                half _RampThreshold;
                half _RampSmoothness;
                half4 _RimColor;
                half _RimPower;
                half _RimStrength;
                half4 _EmissionColor;
                float _WindAmplitude;
                float _WindSpeed;
                float _WindBaseY;
                half4 _OutlineColor;
                float _OutlineWidth;
                half _GroundMossStrength;
                half4 _FogColor;
                float4 _FogParams;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  localY     : TEXCOORD3;
                half3  vertexSH   : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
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

            // Screen-space cotangent frame so real 2K normal maps work on EVERY procedural & box mesh cleanly!
            half3 PerturbNormalCotangent(half3 N, float3 posWS, float2 uv, half3 mapN)
            {
                float3 dp1 = ddx(posWS);
                float3 dp2 = ddy(posWS);
                float2 duv1 = ddx(uv);
                float2 duv2 = ddy(uv);

                float3 dp2perp = cross(dp2, N);
                float3 dp1perp = cross(N, dp1);
                float3 T = dp2perp * duv1.x + dp1perp * duv2.x;
                float3 B = dp2perp * duv1.y + dp1perp * duv2.y;

                float maxLen = max(dot(T, T), dot(B, B));
                if (maxLen < 1e-8) return N;
                float invmax = rsqrt(maxLen);
                half3x3 tbn = half3x3((half3)(T * invmax), (half3)(B * invmax), N);
                return normalize(mul(mapN, tbn));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posOS = IN.positionOS.xyz;
                if (_WindAmplitude > 0.0001)
                {
                    float3 worldOrigin = TransformObjectToWorld(float3(0, 0, 0));
                    float mask = saturate((posOS.y - _WindBaseY) * 1.4);
                    float phase = _Time.y * _WindSpeed + (worldOrigin.x * 0.65 + worldOrigin.z * 0.43);
                    posOS.x += sin(phase) * _WindAmplitude * mask;
                    posOS.z += cos(phase * 0.82) * _WindAmplitude * 0.65 * mask;
                }

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.localY = IN.positionOS.y;
                OUT.vertexSH = SampleSHVertex(normInputs.normalWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float3 posWS = IN.positionWS;
                half3 geomNWS = normalize(IN.normalWS);

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;

                // Subtle organic weathering & damp moss near ground contact / upward rock ledges (BG3 realism!)
                float weatherNoise = ValueNoise2D(posWS.xz * 0.42 + posWS.y * 0.25);
                half ageVar = lerp(0.88h, 1.08h, (half)weatherNoise);
                albedo *= ageVar;

                if (_GroundMossStrength > 0.01h)
                {
                    float mossNoise = ValueNoise2D(posWS.xz * 0.85 + float2(7.1, 13.4));
                    half topMoss = smoothstep(0.55h, 0.88h, geomNWS.y) * smoothstep(0.32h, 0.74h, (half)mossNoise);
                    half baseDamp = (1.0h - smoothstep(0.0h, 0.75h, (half)max(0.0, IN.localY))) * 0.55h;
                    half mossMask = saturate((topMoss * 0.72h + baseDamp) * _GroundMossStrength);
                    half3 bg3Moss = lerp(half3(0.14h, 0.19h, 0.09h), half3(0.24h, 0.29h, 0.14h), (half)mossNoise);
                    albedo = lerp(albedo, bg3Moss, mossMask * 0.75h);
                }

                // Normal map & PBR Metallic/Smoothness/AO
                half3 normalWS = geomNWS;
                half metallic = _Metallic;
                half smoothness = _Smoothness;
                half occlusion = 1.0h;

                if (_UsePbrMaps > 0.45h)
                {
                    half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, IN.uv), _BumpStrength);
                    normalWS = PerturbNormalCotangent(geomNWS, posWS, IN.uv, nTS);

                    if (_UsePbrMaps > 0.85h)
                    {
                        half4 ms = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_BaseMap, IN.uv);
                        metallic = saturate(max(_Metallic, ms.r));
                        smoothness = saturate(ms.a * max(0.35h, _Smoothness * 1.65h));
                        occlusion = lerp(1.0h, saturate(ms.g), _OcclusionStrength);
                    }
                    else
                    {
                        occlusion = lerp(1.0h, saturate(0.72h + baseSample.a * 0.28h), _OcclusionStrength * 0.55h);
                    }
                }
                else
                {
                    // Micro relief from alpha height / luminance for procedural accents
                    float relief = baseSample.a * 0.65 + weatherNoise * 0.35;
                    float3 dp1 = ddx(posWS);
                    float3 dp2 = ddy(posWS);
                    float dh1 = ddx(relief);
                    float dh2 = ddy(relief);
                    float3 surfGrad = cross(dp2, geomNWS) * dh1 + cross(geomNWS, dp1) * dh2;
                    float det = dot(dp1, cross(dp2, geomNWS));
                    if (abs(det) > 1e-6)
                    {
                        normalWS = normalize(geomNWS - surfGrad * (clamp(_BumpStrength * 0.12 / det, -0.35, 0.35)));
                    }
                    occlusion = lerp(1.0h, saturate(0.75h + baseSample.a * 0.25h), _OcclusionStrength * 0.5h);
                }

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
                surfaceData.metallic = clamp(metallic, 0.0h, 0.90h);
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = clamp(smoothness, 0.04h, 0.82h);
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = occlusion;
                surfaceData.emission = _EmissionColor.rgb;
                surfaceData.alpha = 1.0h;

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                if (any(isnan(col.rgb) || isinf(col.rgb)))
                {
                    col.rgb = albedo * 0.75h;
                }
                col.rgb = clamp(col.rgb, half3(0.0h, 0.0h, 0.0h), half3(1.85h, 1.85h, 1.85h));

                // World-space atmospheric horizon mist matching terrain & roads
                float distFromCenter = length(posWS.xz - float2(24.0, 24.0));
                float camPlanarDist = length(posWS.xz - _WorldSpaceCameraPos.xz);
                float distFog = smoothstep(_FogParams.x, _FogParams.y, max(camPlanarDist * 0.85, distFromCenter * 0.70)) * _FogParams.z;
                col.rgb = lerp(col.rgb, _FogColor.rgb, (half)saturate(distFog));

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
