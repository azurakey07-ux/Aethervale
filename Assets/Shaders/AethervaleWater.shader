Shader "Aethervale/StylizedFlowingWater"
{
    Properties
    {
        _ShallowColor ("BG3 Shallow Amber-Emerald Water", Color) = (0.18, 0.30, 0.24, 1)
        _MidColor ("BG3 Forest River & Cove Teal", Color) = (0.06, 0.17, 0.20, 1)
        _DeepColor ("BG3 Deep Ocean Slate Blue", Color) = (0.02, 0.07, 0.12, 1)
        _SkyReflectColor ("HDRI Sky Reflection Tint", Color) = (0.68, 0.78, 0.88, 1)
        _FoamColor ("Shoreline & Cascade Foam", Color) = (0.86, 0.89, 0.90, 1)
        _FlowSpeed ("River Flow Speed", Float) = 0.72
        _RefractionStrength ("Underwater Refraction", Range(0, 0.05)) = 0.018
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "ForwardWater"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _MidColor;
                half4 _DeepColor;
                half4 _SkyReflectColor;
                half4 _FoamColor;
                float _FlowSpeed;
                float _RefractionStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 uv         : TEXCOORD2;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x),
                    u.y);
            }

            float WaveHeight(float2 wp, float t)
            {
                float w1 = Noise2D(wp * 0.48 + float2(t * 0.26, -t * 0.34));
                float w2 = Noise2D(wp * 1.35 + float2(-t * 0.42, -t * 0.24));
                float w3 = Noise2D(wp * 2.90 + float2(t * 0.55, t * 0.31));
                return w1 * 0.48 + w2 * 0.34 + w3 * 0.18;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;

                float hasUv4 = step(0.01, IN.uv.w);
                float depthSafe = hasUv4 > 0.5 ? saturate(IN.uv.z) : 0.55;
                float waveMask = saturate(depthSafe * 2.2);

                posOS.y += sin(_Time.y * 2.0 + posOS.x * 0.45 + posOS.z * 0.38) * 0.018 * waveMask;

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float hasUv4 = step(0.01, IN.uv.w);
                float fallbackBank = clamp(1.0 - abs(IN.uv.x * 2.0 - 1.0), 0.18, 0.85);
                float vertexDepth01 = hasUv4 > 0.5 ? saturate(IN.uv.z) : fallbackBank;
                float flowWeight = hasUv4 > 0.5 ? saturate(IN.uv.w) : 0.55;
                float isWaterfall = step(1.25, IN.uv.w);

                // Per-pixel hardware depth sync (safe for both Orthographic & Perspective cameras!)
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                #if !UNITY_REVERSED_Z
                    rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
                #endif
                float3 sceneWS = ComputeWorldSpacePosition(screenUV, rawDepth, UNITY_MATRIX_I_VP);
                float realDepthMeters = max(0.0, IN.positionWS.y - sceneWS.y);
                bool validSceneDepth = (rawDepth > 0.00001 && rawDepth < 0.99999);
                float depth01 = (isWaterfall < 0.5 && validSceneDepth)
                    ? saturate(realDepthMeters / 2.60)
                    : vertexDepth01;

                float t = _Time.y * _FlowSpeed;
                float2 wp = IN.positionWS.xz;

                const float eps = 0.18;
                float hC = WaveHeight(wp, t);
                float hX = WaveHeight(wp + float2(eps, 0.0), t);
                float hZ = WaveHeight(wp + float2(0.0, eps), t);
                half3 waveN = normalize(half3((half)((hC - hX) * 0.95), 1.0h, (half)((hC - hZ) * 0.95)));
                half3 N = normalize(lerp(waveN, normalize((half3)IN.normalWS), (half)(isWaterfall * 0.65)));

                Light mainLight = GetMainLight();
                half3 L = normalize(mainLight.direction);
                half3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half3 H = normalize(L + V);

                // 1. Real Underwater Refraction (SampleSceneColor) + Exponential Depth Absorption (BG3 Realism!)
                float2 refractUV = saturate(screenUV + (float2)waveN.xz * _RefractionStrength * saturate(depth01 * 2.5));
                half3 underwater = SampleSceneColor(refractUV);

                half3 absorbCol = lerp(_ShallowColor.rgb, _MidColor.rgb, (half)smoothstep(0.06, 0.45, depth01));
                absorbCol = lerp(absorbCol, _DeepColor.rgb, (half)smoothstep(0.45, 0.92, depth01));

                half clarity = (half)(exp(-realDepthMeters * 0.85) * (1.0 - isWaterfall));
                if (!validSceneDepth) clarity = 0.12h;
                half3 waterBody = lerp(absorbCol, underwater * lerp(_ShallowColor.rgb * 2.4h, half3(1.0h, 1.0h, 1.0h), 0.45h), saturate(clarity * 0.82h));

                // 2. Subtle Sunlit Caustics in Shallow Riverbeds & Coves
                float c1 = Noise2D(wp * 1.45 + float2(t * 0.30, -t * 0.25));
                float c2 = Noise2D(wp * 1.60 - float2(t * 0.26, t * 0.34));
                float caustic = smoothstep(0.58, 0.88, c1 * c2 * 2.2) * (1.0 - smoothstep(0.04, 0.55, depth01)) * (1.0 - isWaterfall);
                waterBody += mainLight.color * (half)(caustic * 0.14);

                // 3. Real HDRI Environment Sky Reflection via Fresnel (Schlick F0 = 0.02)
                // Softly tone-compress raw HDRI sun disc (>1000 radiance) so river reflections NEVER blow out into white Bloom fog!
                half ndotv = saturate(dot(N, V));
                half fresnel = 0.02h + 0.98h * pow(1.0h - ndotv, 4.2h);
                half3 reflDir = reflect(-V, N);
                half3 rawEnv = GlossyEnvironmentReflection(reflDir, IN.positionWS, 0.12h, 1.0h, screenUV);
                half3 envRefl = rawEnv / (1.0h + rawEnv * 0.95h);
                envRefl = min(envRefl, half3(1.05h, 1.02h, 0.98h));
                half3 skyRefl = lerp(envRefl, envRefl * _SkyReflectColor.rgb, 0.32h);
                half3 waterCol = lerp(waterBody, skyRefl, saturate(fresnel * 0.72h));

                // 4. Crisp Sun Specular Glints (strictly below Bloom threshold so sunlight sparkles cleanly without white washout)
                half specBroad = pow(saturate(dot(N, H)), 96.0h) * 0.14h;
                half specGlint = pow(saturate(dot(N, H)), 420.0h) * 0.48h;

                // 5. Realistic Subtle Shoreline Foam & Waterfall Cascade Whitewater
                float2 streamUv = float2(IN.uv.x * 3.4, IN.uv.y * 2.1 - t * (1.1 + isWaterfall * 2.4));
                float nStream = Noise2D(streamUv);
                float surfWave = sin(_Time.y * 2.2 - depth01 * 18.0 + hC * 4.5) * 0.020;

                float shoreWetMask = (isWaterfall < 0.5 && validSceneDepth)
                    ? smoothstep(0.004, 0.045, realDepthMeters)
                    : 1.0;
                float shoreFoam = (isWaterfall < 0.5)
                    ? (1.0 - smoothstep(0.008, 0.085, depth01 - (hC * 0.045 + surfWave))) * shoreWetMask
                    : 0.0;
                float cascadeFoam = isWaterfall * (0.48 + 0.44 * smoothstep(0.28, 0.74, nStream));
                float currentStreak = smoothstep(0.78, 0.92, nStream * 0.6 + hC * 0.4) * (0.10 + 0.16 * flowWeight);

                half foamMask = (half)saturate(shoreFoam * 0.72 + cascadeFoam + currentStreak);
                half3 litFoam = _FoamColor.rgb * (mainLight.color * 0.65h + half3(0.32h, 0.36h, 0.40h));
                half3 finalCol = lerp(waterCol, litFoam, foamMask);
                finalCol += mainLight.color * min(0.55h, specBroad + specGlint);
                if (any(isnan(finalCol) || isinf(finalCol)))
                {
                    finalCol = _MidColor.rgb;
                }
                finalCol = clamp(finalCol, half3(0.0h, 0.0h, 0.0h), half3(1.32h, 1.28h, 1.24h));

                half edgeAlpha = (isWaterfall > 0.5)
                    ? 0.92h
                    : (half)saturate(max(realDepthMeters / 0.06, (float)foamMask * shoreWetMask));
                if (!validSceneDepth) edgeAlpha = 0.96h;

                return half4(finalCol, edgeAlpha);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
