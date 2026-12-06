Shader "BG3/PBRFoliageSSS"
{
    Properties
    {
        _BaseMap ("Albedo (RGB) Alpha (A)", 2D) = "white" {}
        [NoScaleOffset] _BumpMap ("Normal Map GL", 2D) = "bump" {}
        _BaseColor ("Foliage Tint", Color) = (0.76, 0.84, 0.66, 1)
        _SSSColor ("Backlit Translucency Color", Color) = (0.48, 0.58, 0.22, 1)
        _SSSStrength ("Subsurface Translucency", Range(0, 1.5)) = 0.62
        _Cutoff ("Alpha Clip Threshold", Range(0.05, 0.95)) = 0.42
        _Smoothness ("Leaf Smoothness", Range(0, 0.8)) = 0.24
        _BumpScale ("Normal Strength", Range(0, 2.0)) = 1.15
        _WindSpeed ("Wind Speed", Float) = 1.35
        _WindStrength ("Wind Sway Amplitude", Float) = 0.085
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

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _SSSColor;
                half _SSSStrength;
                half _Cutoff;
                half _Smoothness;
                half _BumpScale;
                float _WindSpeed;
                float _WindStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR; // R=Canopy AO, G=Wind Weight
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                half4  tangentWS  : TEXCOORD3;
                half4  vertColor  : TEXCOORD4;
                half   fogFactor  : TEXCOORD5;
                half3  vertexSH   : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float windWeight = IN.color.g;
                float phase = posWS.x * 0.45 + posWS.z * 0.38 + _Time.y * _WindSpeed;
                float flutter = sin(phase * 2.7 + posWS.y) * 0.28;
                posWS.x += (sin(phase) + flutter) * _WindStrength * windWeight;
                posWS.z += (cos(phase * 0.85) - flutter * 0.5) * _WindStrength * 0.75 * windWeight;

                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = half4(normInputs.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.vertColor = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                OUT.vertexSH = SampleSHVertex(normInputs.normalWS);
                return OUT;
            }

            half4 frag(Varyings IN, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                clip(tex.a - _Cutoff);

                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, IN.uv), _BumpScale);
                half3 geomN = normalize(IN.normalWS) * (isFrontFace ? 1.0h : -1.0h);
                half3 tanWS = normalize(IN.tangentWS.xyz);
                half3 bitanWS = cross(geomN, tanWS) * IN.tangentWS.w;
                half3 normalWS = normalize(mul(nTS, half3x3(tanWS, bitanWS, geomN)));

                // Subtle organic tint variation per world position
                half worldVar = (half)(sin(IN.positionWS.x * 0.25 + IN.positionWS.z * 0.21) * 0.08 + 1.0);
                half3 albedo = tex.rgb * _BaseColor.rgb * worldVar;
                half canopyAO = saturate(IN.vertColor.r * 0.72h + 0.28h);

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactor);
                inputData.bakedGI = SampleSHPixel(IN.vertexSH, normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0.0h;
                surfaceData.specular = half3(0, 0, 0);
                surfaceData.smoothness = _Smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = canopyAO;
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.alpha = 1.0h;

                half4 col = UniversalFragmentPBR(inputData, surfaceData);

                // Backlit foliage Subsurface Scattering (golden sun glowing through pine needles)
                Light mainLight = GetMainLight(inputData.shadowCoord);
                half3 backLightDir = normalize(mainLight.direction + normalWS * 0.35h);
                half viewDotBack = pow(saturate(dot(inputData.viewDirectionWS, -backLightDir)), 3.0h);
                half wrapSun = saturate(dot(normalWS, mainLight.direction) * 0.5h + 0.5h);
                half sss = (viewDotBack * 0.85h + wrapSun * 0.22h) * _SSSStrength * canopyAO * lerp(0.35h, 1.0h, mainLight.shadowAttenuation);
                col.rgb += albedo * _SSSColor.rgb * mainLight.color * sss;

                col.rgb = MixFog(col.rgb, inputData.fogCoord);
                return col;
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
            #pragma target 3.5
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _SSSColor;
                half _SSSStrength;
                half _Cutoff;
                half _Smoothness;
                half _BumpScale;
                float _WindSpeed;
                float _WindStrength;
            CBUFFER_END

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vertShadow(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float windWeight = IN.color.g;
                float phase = posWS.x * 0.45 + posWS.z * 0.38 + _Time.y * _WindSpeed;
                posWS.x += sin(phase) * _WindStrength * windWeight;
                posWS.z += cos(phase * 0.85) * _WindStrength * 0.75 * windWeight;

                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDirWS));
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 fragShadow(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a;
                clip(alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}
