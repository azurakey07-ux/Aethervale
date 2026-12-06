Shader "Aethervale/StylizedCrispFoliage"
{
    Properties
    {
        [MainColor] _BaseColor ("Canopy Sunlit Color", Color) = (0.34, 0.42, 0.22, 1)
        _DeepLeafColor ("Inner Canopy Deep Tint", Color) = (0.12, 0.18, 0.09, 1)
        [MainTexture] _BaseMap ("Leaf Cluster Cutout Map", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0.05, 0.85)) = 0.32
        _ShadowTint ("Sky Shadow Tint", Color) = (0.32, 0.40, 0.52, 1)
        _SubsurfaceColor ("Sunlit Subsurface Glow", Color) = (0.48, 0.58, 0.24, 1)
        _SubsurfaceStrength ("Subsurface Strength", Range(0, 1)) = 0.45
        _WindAmplitude ("Bough Sway Amplitude", Range(0, 0.3)) = 0.055
        _WindSpeed ("Wind Speed", Range(0, 6)) = 1.85
        _FlutterStrength ("Leaf Tip Flutter", Range(0, 0.15)) = 0.028
        _FogColor ("Atmospheric Horizon Mist", Color) = (0.72, 0.80, 0.88, 1)
        _FogParams ("Fog (StartDist, EndDist, MaxDensity, Unused)", Vector) = (145, 440, 0.44, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "AlphaTest"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _DeepLeafColor;
                half _Cutoff;
                half4 _ShadowTint;
                half4 _SubsurfaceColor;
                half _SubsurfaceStrength;
                float _WindAmplitude;
                float _WindSpeed;
                float _FlutterStrength;
                half4 _FogColor;
                float4 _FogParams;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float2 canopyData : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float2 canopyData : TEXCOORD3;
                half3  vertexSH   : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posOS = IN.positionOS.xyz;
                float3 worldOrigin = TransformObjectToWorld(float3(0, 0, 0));

                float heightMask = saturate(posOS.y * 0.35);
                float phase = _Time.y * _WindSpeed + (worldOrigin.x * 0.55 + worldOrigin.z * 0.41);
                posOS.x += sin(phase) * _WindAmplitude * heightMask;
                posOS.z += cos(phase * 0.85) * _WindAmplitude * 0.72 * heightMask;

                float flutterPhase = _Time.y * (_WindSpeed * 2.1) + dot(posOS, float3(5.3, 4.1, 6.2));
                posOS += IN.normalOS * (sin(flutterPhase) * _FlutterStrength * saturate(IN.canopyData.x + 0.35));

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.canopyData = IN.canopyData;
                OUT.vertexSH = SampleSHVertex(normalize(lerp(normInputs.normalWS, float3(0, 1, 0), 0.35)));
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 texSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                clip(texSample.a - _Cutoff);

                float3 posWS = IN.positionWS;
                half3 rawN = IN.normalWS * rsqrt(max(dot(IN.normalWS, IN.normalWS), 1e-4h)) * (facing >= 0.0h ? 1.0h : -1.0h);
                // Keep foliage normals gently upward-biased so pine crowns never flip black/white from top-down camera!
                half3 mixN = lerp(rawN, half3(0.0h, 1.0h, 0.0h), 0.42h);
                half3 N = mixN * rsqrt(max(dot(mixN, mixN), 1e-4h));

                // Per-tree & shell depth variation (grounded inner canopy AO!)
                half shell = saturate(IN.canopyData.x);
                half heightGrad = saturate(IN.canopyData.y);
                half ao = lerp(0.42h, 1.0h, shell * 0.65h + heightGrad * 0.35h);

                float worldVar = sin(posWS.x * 0.14 + posWS.z * 0.11) * 0.5 + 0.5;
                half3 leafTint = lerp(_DeepLeafColor.rgb, _BaseColor.rgb, saturate(shell * 0.70h + heightGrad * 0.35h));
                leafTint *= lerp(0.86h, 1.12h, (half)worldVar);
                half3 albedo = texSample.rgb * leafTint;

                // Full URP PBR diffuse + subtle waxy leaf specular + backlit subsurface scattering!
                InputData inputData = (InputData)0;
                inputData.positionWS = posWS;
                inputData.normalWS = N;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(posWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(posWS);
                inputData.fogCoord = 0;
                inputData.bakedGI = SampleSHPixel(IN.vertexSH, N);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0.0h;
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = 0.24h;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = ao;
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.alpha = 1.0h;

                half4 col = UniversalFragmentPBR(inputData, surfaceData);

                // Translucent backlit golden-hour SSS through leaves
                Light mainLight = GetMainLight(inputData.shadowCoord);
                half backLit = pow(saturate(dot(inputData.viewDirectionWS, -mainLight.direction)), 2.8h);
                half wrapLit = saturate(dot(N, mainLight.direction) * 0.5h + 0.5h);
                half sss = (backLit * 0.72h + wrapLit * 0.28h) * _SubsurfaceStrength * ao * lerp(0.35h, 1.0h, mainLight.shadowAttenuation);
                col.rgb += _SubsurfaceColor.rgb * mainLight.color * sss * 0.45h;
                if (any(isnan(col.rgb) || isinf(col.rgb)))
                {
                    col.rgb = albedo * 0.65h;
                }
                col.rgb = clamp(col.rgb, half3(0.0h, 0.0h, 0.0h), half3(1.55h, 1.55h, 1.55h));

                float distFromCenter = length(posWS.xz - float2(72.0, 72.0));
                float camPlanarDist = length(posWS.xz - _WorldSpaceCameraPos.xz);
                float distFog = smoothstep(max(320.0, _FogParams.x), max(1100.0, _FogParams.y), max(camPlanarDist * 0.85, distFromCenter * 0.55)) * min(0.38, _FogParams.z);
                col.rgb = lerp(col.rgb, _FogColor.rgb, (half)saturate(distFog));

                return half4(col.rgb, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _DeepLeafColor;
                half _Cutoff;
                half4 _ShadowTint;
                half4 _SubsurfaceColor;
                half _SubsurfaceStrength;
                float _WindAmplitude;
                float _WindSpeed;
                float _FlutterStrength;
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
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float3 _LightDirection;

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a;
                clip(alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
