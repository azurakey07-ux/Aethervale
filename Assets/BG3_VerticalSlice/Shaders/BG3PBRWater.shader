Shader "BG3/PBRForestStream"
{
    Properties
    {
        _ShallowColor ("Shallow Clear Tint", Color) = (0.16, 0.28, 0.24, 1)
        _DeepColor ("Deep Stream Absorption", Color) = (0.03, 0.08, 0.10, 1)
        _FoamColor ("Shoreline Foam Color", Color) = (0.86, 0.88, 0.84, 1)
        _DepthAbsorption ("Depth Absorption Rate", Range(0.2, 4.0)) = 1.45
        _RefractionStrength ("Refraction Strength", Range(0.0, 0.08)) = 0.028
        _FlowSpeed ("Flow Speed", Range(0.0, 2.0)) = 0.42
        _RippleScale ("Ripple Scale", Float) = 1.85
        _RippleStrength ("Ripple Normal Strength", Range(0.05, 1.0)) = 0.34
        _Smoothness ("Water Smoothness", Range(0.7, 0.99)) = 0.94
        _FoamWidth ("Foam Edge Depth (m)", Range(0.05, 0.8)) = 0.28
        _FoamIntensity ("Foam Intensity", Range(0.0, 1.0)) = 0.65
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
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _DepthAbsorption;
                float _RefractionStrength;
                float _FlowSpeed;
                float _RippleScale;
                float _RippleStrength;
                half _Smoothness;
                float _FoamWidth;
                half _FoamIntensity;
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
                float4 screenPos  : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x),
                    f.y);
            }

            float WaterWaveHeight(float2 p, float t)
            {
                float2 f1 = p * _RippleScale + float2(t * 0.45, -t * 0.72);
                float2 f2 = p * (_RippleScale * 2.15) + float2(-t * 0.65, -t * 0.50);
                float2 f3 = p * (_RippleScale * 4.2) + float2(t * 0.9, t * 0.35);
                return Noise2D(f1) * 0.55 + Noise2D(f2) * 0.30 + Noise2D(f3) * 0.15;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                float3 posOS = IN.positionOS.xyz;
                float3 posWS = TransformObjectToWorld(posOS);
                float wave = sin(posWS.x * 1.4 + _Time.y * 1.6) * cos(posWS.z * 1.1 - _Time.y * 1.2) * 0.018;
                posWS.y += wave;

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _FlowSpeed;
                float2 p = IN.positionWS.xz;

                // Finite-difference animated water normal
                const float eps = 0.08;
                float h0 = WaterWaveHeight(p, t);
                float hx = WaterWaveHeight(p + float2(eps, 0.0), t);
                float hz = WaterWaveHeight(p + float2(0.0, eps), t);
                float3 N = normalize(float3((h0 - hx) * _RippleStrength / eps, 1.0, (h0 - hz) * _RippleStrength / eps));
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                // Scene depth & Beer-Lambert optical water depth
                float2 screenUV = IN.screenPos.xy / IN.screenPos.w;
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeZ = LinearEyeDepth(rawDepth, _ZBufferParams);
                float waterEyeZ = LinearEyeDepth(IN.positionCS.z, _ZBufferParams);
                float waterDepth = max(0.0, sceneEyeZ - waterEyeZ);

                // Refracted riverbed background sample
                float2 refrUV = screenUV + N.xz * _RefractionStrength * saturate(waterDepth * 2.0);
                float refrRawDepth = SampleSceneDepth(refrUV);
                float refrEyeZ = LinearEyeDepth(refrRawDepth, _ZBufferParams);
                if (refrEyeZ < waterEyeZ)
                {
                    refrUV = screenUV; // Prevent refracting foreground objects into water
                }
                half3 underwaterBg = SampleSceneColor(refrUV);

                // Beer-Lambert depth tinting
                half transmittance = (half)exp(-waterDepth * _DepthAbsorption);
                half3 waterBody = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(transmittance * 1.35h));
                half3 refractedCol = lerp(waterBody, underwaterBg * lerp(half3(1,1,1), _ShallowColor.rgb * 2.4h, 0.35h), transmittance);

                // Physical Schlick Fresnel & real sky/probe environment reflection
                half ndotv = saturate(dot(N, V));
                half fresnel = 0.02h + 0.98h * pow(1.0h - ndotv, 5.0h);
                float3 R = reflect(-V, N);
                half3 envReflect = GlossyEnvironmentReflection(R, IN.positionWS, 1.0h - _Smoothness, 1.0h, GetNormalizedScreenSpaceUV(IN.positionCS));

                // Sun specular glint + shadow attenuation
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                half ndoth = saturate(dot(N, H));
                half sunGlint = pow(ndoth, 320.0h) * 2.2h * mainLight.shadowAttenuation;
                half broadSpec = pow(ndoth, 36.0h) * 0.18h * mainLight.shadowAttenuation;

                // Subtle organic animated shoreline foam
                float foamNoise = Noise2D(p * 3.8 + float2(t * 0.9, -t * 1.1));
                half edgeMask = 1.0h - smoothstep(0.02, _FoamWidth, waterDepth);
                half foam = smoothstep(0.32h, 0.72h, edgeMask * (half)(0.65 + foamNoise * 0.7)) * _FoamIntensity;

                half3 finalCol = lerp(refractedCol, envReflect, saturate(fresnel * 0.88h));
                finalCol += mainLight.color * (sunGlint + broadSpec);
                half3 litFoam = _FoamColor.rgb * (mainLight.color * lerp(0.55h, 1.0h, mainLight.shadowAttenuation) + SampleSHPixel(half3(0, 0, 0), N) * 0.6h);
                finalCol = lerp(finalCol, litFoam, foam);

                half edgeAlpha = saturate(waterDepth * 6.0);
                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, saturate(max(edgeAlpha, foam)));
            }
            ENDHLSL
        }
    }
}
