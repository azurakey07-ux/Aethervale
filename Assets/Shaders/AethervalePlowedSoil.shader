Shader "Aethervale/PlowedSoilPBR"
{
    Properties
    {
        _BaseMap ("Soil Albedo (RGB) Height (A)", 2D) = "white" {}
        _BumpMap ("Soil Normal Map", 2D) = "bump" {}
        _ARMMap ("Soil ARM (R=AO G=Rough B=Met)", 2D) = "white" {}
        _DryTint ("Dry Soil Tint", Color) = (0.58, 0.45, 0.32, 1)
        _WetTint ("Irrigated Moist Soil Tint", Color) = (0.28, 0.19, 0.12, 1)
        _Wetness ("Irrigation Moisture (0=Dry, 1=Wet)", Range(0, 1)) = 0.75
        _FurrowCount ("Furrow Ridges Density", Float) = 6.5
        _FurrowDepth ("Furrow Relief Depth", Range(0, 1)) = 0.65
        _EdgeFeather ("Organic Edge Softness", Range(0.02, 0.28)) = 0.13
        _TileScale ("World UV Tiling", Float) = 0.32
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -2, -2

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
            TEXTURE2D(_ARMMap);  SAMPLER(sampler_ARMMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _DryTint;
                half4 _WetTint;
                half _Wetness;
                float _FurrowCount;
                half _FurrowDepth;
                float _EdgeFeather;
                float _TileScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 posWS       : TEXCOORD1;
                half3 normalWS     : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x),
                    f.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs posIn = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = posIn.positionCS;
                OUT.posWS = posIn.positionWS;
                OUT.uv = IN.uv;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                // Organic feathered border mask (NO harsh 90-degree brown rectangle!)
                float2 uv01 = saturate(IN.uv);
                float edgeX = min(uv01.x, 1.0 - uv01.x);
                float edgeY = min(uv01.y, 1.0 - uv01.y);
                float edgeDist = min(edgeX, edgeY);
                float borderNoise = ValueNoise(IN.posWS.xz * 1.45) * 0.65 + ValueNoise(IN.posWS.xz * 4.2) * 0.35;
                float alpha = smoothstep(0.01, _EdgeFeather, edgeDist + (borderNoise - 0.52) * (_EdgeFeather * 0.95));
                clip(alpha - 0.02);

                float2 worldUV = IN.posWS.xz * _TileScale;
                half4 albH = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, worldUV);
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, worldUV), 1.15h);
                half3 arm = SAMPLE_TEXTURE2D(_ARMMap, sampler_ARMMap, worldUV).rgb;

                // Hand-plowed furrow troughs & ridges (slightly organic wobble, not sterile lines!)
                float wobble = (ValueNoise(IN.posWS.xz * 0.55) - 0.5) * 0.65;
                float furrowWave = sin((IN.posWS.x * _FurrowCount * 0.85) + wobble);
                float furrowSlope = cos((IN.posWS.x * _FurrowCount * 0.85) + wobble);
                half furrowAO = lerp(1.0h, (half)(0.58 + 0.42 * (furrowWave * 0.5 + 0.5)), _FurrowDepth);

                half3 soilTint = lerp(_DryTint.rgb, _WetTint.rgb, _Wetness);
                half3 albedo = albH.rgb * soilTint * furrowAO * lerp(0.75h, 1.12h, arm.r);

                // Perturb world normal with furrow slope + 2K normal map
                half3 geomN = normalize(IN.normalWS);
                half3 tangentW = normalize(cross(geomN, half3(0, 0, 1)));
                half3 bitangentW = normalize(cross(geomN, tangentW));
                half3 furrowN = normalize(geomN + tangentW * (half)(furrowSlope * 0.42 * _FurrowDepth) + tangentW * (nTS.x * 0.65h) + bitangentW * (nTS.y * 0.65h));

                float4 shadowCoord = TransformWorldToShadowCoord(IN.posWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.posWS));

                half ndl = saturate(dot(furrowN, mainLight.direction));
                half shadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                half smooth = lerp(0.08h, 0.46h, _Wetness) * (1.0h - arm.g * 0.45h);
                half3 halfVec = normalize(mainLight.direction + viewDirWS);
                half spec = pow(saturate(dot(furrowN, halfVec)), lerp(12.0h, 48.0h, smooth)) * smooth * 0.22h;

                half3 col = SampleSH(furrowN) * albedo * 0.78h + albedo * mainLight.color * (ndl * shadow) + mainLight.color * (spec * ndl * shadow);
                if (any(isnan(col)) || any(isinf(col))) col = albedo * 0.5h;
                col = min(col, half3(1.45h, 1.45h, 1.45h));

                return half4(col, (half)saturate(alpha));
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
