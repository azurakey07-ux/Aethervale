Shader "Aethervale/CropWindFoliage"
{
    Properties
    {
        _BaseMap ("Foliage Albedo + Alpha", 2D) = "white" {}
        _BumpMap ("Foliage Normal", 2D) = "bump" {}
        _TintRoot ("Base Stem Tint", Color) = (0.34, 0.52, 0.20, 1)
        _TintTip ("Sunlit Tip Tint", Color) = (0.90, 0.76, 0.28, 1)
        _Cutoff ("Alpha Cutout", Range(0.05, 0.85)) = 0.28
        _WindAmp ("Wind Sway Amplitude", Range(0, 0.45)) = 0.14
        _WindSpeed ("Wind Wave Speed", Float) = 2.15
        _Subsurface ("Sun Translucency", Range(0, 0.6)) = 0.24
    }

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _TintRoot;
                half4 _TintTip;
                half _Cutoff;
                float _WindAmp;
                float _WindSpeed;
                half _Subsurface;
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
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 posWS       : TEXCOORD1;
                half3 normalWS     : TEXCOORD2;
                half heightT       : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float tipMask = saturate(IN.positionOS.y * 2.2);

                // Natural travelling European wind wave across entire crop field!
                float gust = sin(_Time.y * _WindSpeed + posWS.x * 0.42 + posWS.z * 0.31)
                           + 0.45 * sin(_Time.y * (_WindSpeed * 1.7) + posWS.x * 0.9 - posWS.z * 0.65);
                posWS.x += gust * _WindAmp * tipMask * tipMask;
                posWS.z += gust * (_WindAmp * 0.55) * tipMask * tipMask;
                posWS.y -= abs(gust) * (_WindAmp * 0.14) * tipMask * tipMask;

                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.posWS = posWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.heightT = (half)tipMask;
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                clip(tex.a - _Cutoff);

                // Preserve fine leaf detail luminance while shifting toward realistic wheat/herb/berry hue
                half luma = dot(tex.rgb, half3(0.30h, 0.59h, 0.11h));
                half3 botanicalGrad = lerp(_TintRoot.rgb, _TintTip.rgb, IN.heightT);
                half3 albedo = lerp(tex.rgb * botanicalGrad * 1.45h, botanicalGrad * (0.55h + luma * 0.95h), 0.55h);

                half3 nWS = normalize(IN.normalWS) * (facing > 0 ? 1.0h : -1.0h);
                nWS = normalize(lerp(nWS, half3(0, 1, 0), 0.42h)); // Soft Manor Lords foliage canopy lighting

                float4 shadowCoord = TransformWorldToShadowCoord(IN.posWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.posWS));

                half ndl = saturate(dot(nWS, mainLight.direction) * 0.72h + 0.28h);
                half shadow = lerp(0.45h, 1.0h, mainLight.shadowAttenuation * mainLight.distanceAttenuation);
                half backLit = pow(saturate(dot(-mainLight.direction, viewDirWS)), 2.5h) * _Subsurface * IN.heightT;

                half3 ambient = SampleSH(nWS) * albedo * 0.78h;
                half3 col = ambient + albedo * mainLight.color * (ndl * shadow) + _TintTip.rgb * mainLight.color * (backLit * shadow);

                if (any(isnan(col)) || any(isinf(col))) col = albedo * 0.5h;
                col = min(col, half3(1.50h, 1.50h, 1.50h));
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
