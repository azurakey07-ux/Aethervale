Shader "Aethervale/CreatureProceduralAnim"
{
    Properties
    {
        _BaseMap ("Base Albedo", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _Smoothness ("Smoothness", Range(0.0, 0.8)) = 0.28
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.04

        [Header(Procedural Gait and Organic Motion)]
        _AnimPhase ("Walk Phase (Rad)", Float) = 0.0
        _WalkWeight ("Walk Blend (0=Idle, 1=Moving)", Range(0, 1)) = 0.0
        _GrazeWeight ("Graze Blend (0=HeadUp, 1=Grazing)", Range(0, 1)) = 0.0
        _WingFlapStrength ("Wing Flap Strength (Gryphon)", Range(0, 1)) = 0.0
        _BoundsMinY ("Local Bounds Min Y", Float) = 0.0
        _BoundsMaxY ("Local Bounds Max Y", Float) = 1.0
        _BoundsHalfLen ("Local Bounds Half Length", Float) = 0.6
        _ForwardAxis ("Forward Axis (+1=Z, -1=-Z, +2=X, -2=-X)", Float) = 1.0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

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
                half4 _BaseColor;
                half _Smoothness;
                half _Metallic;
                float _AnimPhase;
                float _WalkWeight;
                float _GrazeWeight;
                float _WingFlapStrength;
                float _BoundsMinY;
                float _BoundsMaxY;
                float _BoundsHalfLen;
                float _ForwardAxis;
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
                half3 tangentWS    : TEXCOORD3;
                half3 bitangentWS  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float3 ApplyProceduralCreatureAnim(float3 posOS)
            {
                float heightSpan = max(0.05, _BoundsMaxY - _BoundsMinY);
                float halfLen = max(0.08, _BoundsHalfLen);
                float normY = saturate((posOS.y - _BoundsMinY) / heightSpan);

                // Deteksi sumbu maju (Z default atau X jika mesh GLB miring 90 derajat)
                float fwdCoord = abs(_ForwardAxis) > 1.5 ? posOS.x * sign(_ForwardAxis) : posOS.z * sign(_ForwardAxis);
                float sideCoord = abs(_ForwardAxis) > 1.5 ? posOS.z : posOS.x;
                float foreAft = clamp(fwdCoord / halfLen, -1.2, 1.2);
                float sideNorm = clamp(sideCoord / halfLen, -1.2, 1.2);

                // 1. Langkah Kaki Quadruped Diagonal Bergantian (Depan-Kiri + Belakang-Kanan sefase)
                float legMask = smoothstep(0.48, 0.05, normY);
                float diagSign = (sideCoord * fwdCoord >= 0.0) ? 0.0 : 3.14159;
                float legPhase = _AnimPhase + diagSign;
                float strideFwd = sin(legPhase) * 0.24 * halfLen * legMask * _WalkWeight;
                float strideLift = max(0.0, cos(legPhase)) * 0.11 * heightSpan * legMask * _WalkWeight;

                if (abs(_ForwardAxis) > 1.5)
                    posOS.x += strideFwd * sign(_ForwardAxis);
                else
                    posOS.z += strideFwd * sign(_ForwardAxis);
                posOS.y += strideLift;

                // 2. Ayunan Tubuh & Pernapasan Organik (Anti kaku seperti pion catur)
                float bodyMask = smoothstep(0.20, 0.55, normY);
                float walkBounce = abs(sin(_AnimPhase)) * 0.032 * heightSpan * _WalkWeight * bodyMask;
                float spineSway = sin(_AnimPhase) * 0.038 * halfLen * _WalkWeight * bodyMask;
                float breath = sin(_Time.y * 2.1 + _AnimPhase * 0.15) * 0.012 * heightSpan * bodyMask;
                posOS.y += walkBounce + breath;
                if (abs(_ForwardAxis) > 1.5)
                    posOS.z += spineSway * foreAft;
                else
                    posOS.x += spineSway * foreAft;

                // 3. Leher & Kepala Menunduk Merumput (Grazing) saat berhenti
                float headMask = smoothstep(0.28, 0.85, foreAft) * smoothstep(0.35, 0.72, normY);
                float nibble = sin(_Time.y * 4.5 + _AnimPhase) * 0.035 * heightSpan;
                posOS.y -= headMask * _GrazeWeight * (0.34 * heightSpan + nibble);
                float lookYaw = sin(_Time.y * 0.9 + _AnimPhase * 0.2) * 0.06 * halfLen * (1.0 - _WalkWeight);
                if (abs(_ForwardAxis) > 1.5)
                    posOS.z += headMask * lookYaw;
                else
                    posOS.x += headMask * lookYaw;

                // 4. Ayunan Ekor Alami
                float tailMask = smoothstep(-0.35, -0.95, foreAft) * smoothstep(0.22, 0.65, normY);
                float tailWag = sin(_Time.y * 3.8 + _AnimPhase * 0.8) * 0.11 * halfLen * tailMask;
                if (abs(_ForwardAxis) > 1.5)
                    posOS.z += tailWag;
                else
                    posOS.x += tailWag;

                // 5. Kepakan Sayap Gryphon (khusus makhluk bersayap!)
                if (_WingFlapStrength > 0.01)
                {
                    float wingDist = smoothstep(0.20, 0.95, abs(sideNorm)) * smoothstep(0.32, 0.68, normY);
                    float flapRate = lerp(2.2, 6.8, _WalkWeight);
                    float flap = sin(_Time.y * flapRate + _AnimPhase * 0.5) * 0.38 * heightSpan * wingDist * _WingFlapStrength;
                    posOS.y += flap;
                }

                return posOS;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 animPos = ApplyProceduralCreatureAnim(IN.positionOS.xyz);
                VertexPositionInputs posIn = GetVertexPositionInputs(animPos);
                VertexNormalInputs normIn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionHCS = posIn.positionCS;
                OUT.posWS = posIn.positionWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = normIn.normalWS;
                OUT.tangentWS = normIn.tangentWS;
                OUT.bitangentWS = normIn.bitangentWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 albedoTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = albedoTex.rgb * _BaseColor.rgb;

                half3 nTS = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv));
                half3x3 tbn = half3x3(normalize(IN.tangentWS), normalize(IN.bitangentWS), normalize(IN.normalWS));
                half3 normalWS = normalize(mul(nTS, tbn));

                float4 shadowCoord = TransformWorldToShadowCoord(IN.posWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.posWS));

                half ndl = saturate(dot(normalWS, mainLight.direction));
                half shadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                half3 halfVec = normalize(mainLight.direction + viewDirWS);
                half spec = pow(saturate(dot(normalWS, halfVec)), lerp(12.0h, 64.0h, _Smoothness)) * _Smoothness * 0.25h;

                half3 ambient = SampleSH(normalWS) * albedo * 0.85h;
                half3 diffuse = albedo * mainLight.color * (ndl * shadow);
                half3 col = ambient + diffuse + mainLight.color * (spec * ndl * shadow);

                if (any(isnan(col)) || any(isinf(col))) col = albedo * 0.5h;
                col = min(col, half3(1.55h, 1.55h, 1.55h));
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Smoothness;
                half _Metallic;
                float _AnimPhase;
                float _WalkWeight;
                float _GrazeWeight;
                float _WingFlapStrength;
                float _BoundsMinY;
                float _BoundsMaxY;
                float _BoundsHalfLen;
                float _ForwardAxis;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vertShadow(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                return OUT;
            }

            half4 fragShadow(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
