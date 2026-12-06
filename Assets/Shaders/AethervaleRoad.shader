Shader "Aethervale/StylizedBlendedRoad"
{
    Properties
    {
        [MainColor] _BaseColor ("Road Surface Tint", Color) = (0.86, 0.83, 0.77, 1)
        _CenterCobbleColor ("Center Cobble/Gravel Tint", Color) = (0.94, 0.91, 0.85, 1)
        _ShoulderDirtColor ("Shoulder Mud/Loam Tint", Color) = (0.68, 0.61, 0.52, 1)
        [MainTexture] _BaseMap ("Road Albedo (RGB) Height (A)", 2D) = "white" {}
        [NoScaleOffset] _BumpMap ("Road Normal GL", 2D) = "bump" {}
        [NoScaleOffset] _ARMMap ("Road ARM (R=AO G=Rough B=Met)", 2D) = "white" {}
        [NoScaleOffset] _ShoulderMap ("Shoulder Mud Albedo (RGB) Height (A)", 2D) = "white" {}
        _BumpStrength ("Normal Map Strength", Range(0, 2.5)) = 1.35
        _EdgeFeather ("Shoulder Grass Blend Width", Range(0.08, 0.42)) = 0.26
        _OcclusionStrength ("Ambient Occlusion Strength", Range(0, 1)) = 0.85
        _FogColor ("Atmospheric Mist Color", Color) = (0.72, 0.80, 0.88, 1)
        _FogParams ("Fog (StartDist, EndDist, MaxDensity, ValleyMistY)", Vector) = (145, 440, 0.44, 0.0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry+15"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -2, -2
            Cull Back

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
            TEXTURE2D(_ARMMap);
            TEXTURE2D(_ShoulderMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _CenterCobbleColor;
                half4 _ShoulderDirtColor;
                half _BumpStrength;
                half _EdgeFeather;
                half _OcclusionStrength;
                half4 _FogColor;
                float4 _FogParams;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0; // uv.x = 0..1 across width, uv.y = distance along spline
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 rawUV      : TEXCOORD2;
                float2 texUV      : TEXCOORD3;
                half3  vertexSH   : TEXCOORD4;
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
                    lerp(Hash21(i), Hash21(i + float2(1.0, 0.0)), f.x),
                    lerp(Hash21(i + float2(0.0, 1.0)), Hash21(i + float2(1.0, 1.0)), f.x),
                    f.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.rawUV = IN.uv;
                OUT.texUV = float2(IN.uv.x * _BaseMap_ST.x, IN.uv.y * _BaseMap_ST.y);
                OUT.vertexSH = SampleSHVertex(normInputs.normalWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float3 posWS = IN.positionWS;
                half3 geomNWS = normalize(IN.normalWS);

                // World-space planar PBR UVs so cobblestones never stretch along tight curves
                float2 worldUV = posWS.xz * 0.28;
                half4 roadAH = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, worldUV);
                half3 roadNTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, worldUV), _BumpStrength);
                half3 roadARM = SAMPLE_TEXTURE2D(_ARMMap, sampler_BaseMap, worldUV).rgb;
                half4 shoulderAH = SAMPLE_TEXTURE2D(_ShoulderMap, sampler_BaseMap, posWS.xz * 0.18);

                // Height-modulated organic ragged edge (stones & mud interlock into roadside grass!)
                float edgeDist = min(IN.rawUV.x, 1.0 - IN.rawUV.x);
                float edgeNoise = ValueNoise(posWS.xz * 1.45) * 0.62 + ValueNoise(posWS.xz * 4.8) * 0.38;
                float heightPush = ((float)roadAH.a - 0.5) * 0.11;
                float organicEdge = edgeDist + (edgeNoise - 0.5) * 0.14 + heightPush;

                half alpha = saturate(smoothstep(0.02, _EdgeFeather, organicEdge));
                if (alpha < 0.01h) discard;

                // Subtle wagon wheel tracks without black reflection blotches
                float wheelTrack = exp(-pow((abs(IN.rawUV.x - 0.5) - 0.17) * 10.5, 2.0));
                half dampRut = (half)(wheelTrack * 0.25);

                half centerWeight = smoothstep(_EdgeFeather * 0.55h, 0.42h, (half)organicEdge);
                half3 coreAlb = roadAH.rgb * lerp(_BaseColor.rgb, _CenterCobbleColor.rgb, centerWeight);
                coreAlb *= lerp(1.0h, 0.88h, (half)(wheelTrack * 0.55));

                // Height-blend road core vs muddy shoulder
                half shoulderMix = smoothstep(0.05h, _EdgeFeather * 1.25h, (half)organicEdge + (roadAH.a - shoulderAH.a) * 0.12h);
                half3 shoulderAlb = shoulderAH.rgb * _ShoulderDirtColor.rgb;
                half3 albedo = lerp(shoulderAlb, coreAlb, shoulderMix);
                albedo *= lerp(1.0h, 0.86h, dampRut);

                // World-space analytical tangent basis for planar road normal map
                half3 baseAxis = abs(geomNWS.x) < 0.95h ? half3(1.0h, 0.0h, 0.0h) : half3(0.0h, 0.0h, 1.0h);
                half3 tangentWS = normalize(baseAxis - geomNWS * dot(baseAxis, geomNWS));
                half3 bitangentWS = normalize(cross(tangentWS, geomNWS));
                half3x3 tbn = half3x3(tangentWS, bitangentWS, geomNWS);
                half3 normalWS = normalize(mul(roadNTS, tbn));

                half ao = lerp(1.0h, roadARM.r, _OcclusionStrength);
                half smoothness = lerp(1.0h - saturate(roadARM.g), 0.45h, dampRut);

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
                surfaceData.metallic = saturate(roadARM.b);
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = ao;
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.alpha = alpha;

                half4 col = UniversalFragmentPBR(inputData, surfaceData);

                float planarDist = length(posWS.xz - _WorldSpaceCameraPos.xz);
                half distFog = (half)(saturate((planarDist - _FogParams.x) / max(1.0, _FogParams.y - _FogParams.x)) * _FogParams.z);
                col.rgb = lerp(col.rgb, _FogColor.rgb, distFog);

                return half4(col.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
