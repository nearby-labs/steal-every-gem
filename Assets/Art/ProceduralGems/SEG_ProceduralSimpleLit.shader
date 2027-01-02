Shader "StealEveryGem/ProceduralSimpleLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _Color("Legacy Color", Color) = (1, 1, 1, 1)
        _Smoothness("Smoothness", Range(0, 1)) = 0.5
        _Metallic("Metallic", Range(0, 1)) = 0.0
        _VaultDepth("Vault Depth Shading", Range(0, 1)) = 0.0
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)

        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [HideInInspector] _Cull("__cull", Float) = 2.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _Color;
            half4 _EmissionColor;
            half _Smoothness;
            half _Metallic;
            half _VaultDepth;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "SimpleForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                half3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = normalInputs.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half3 ShadeOneLight(Light light, half3 normalWS, half3 albedo, half3 viewDirectionWS)
            {
                half attenuation = light.distanceAttenuation * light.shadowAttenuation;
                half diffuseTerm = saturate(dot(normalWS, light.direction));
                half3 diffuse = albedo * light.color * diffuseTerm * attenuation;
                half3 halfDirection = normalize(light.direction + viewDirectionWS);
                half specularPower = lerp(12.0, 160.0, _Smoothness);
                half specularTerm = pow(saturate(dot(normalWS, halfDirection)), specularPower) * _Smoothness * attenuation;
                half3 specularTint = lerp(half3(1.0, 1.0, 1.0), albedo, _Metallic);
                return diffuse + light.color * specularTerm * specularTint;
            }

            // Stand-in for reflection probes: cool skylight above, warm lamps at the horizon, dark floor below.
            half3 VaultEnvironment(half3 reflectionWS)
            {
                half horizon = 1.0h - abs(reflectionWS.y);
                half3 color = lerp(half3(0.10, 0.07, 0.06), half3(0.42, 0.52, 0.66), saturate(reflectionWS.y * 0.5h + 0.5h));
                return color + half3(0.85, 0.62, 0.38) * horizon * horizon * horizon * horizon * 0.5h;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 baseTexel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 albedoAlpha = baseTexel * _BaseColor;
                half3 normalWS = normalize(input.normalWS);
                half3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirectionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                // Opt-in shading for vault surfaces: walls settle into shadow at floor, pit and cornice, broad tonal drift
                // breaks up flat spans, and metals trade diffuse for contrasting reflections.
                half metal = _Metallic * _VaultDepth;
                half upright = saturate(1.0h - abs(normalWS.y) * 2.0h) * _VaultDepth * (1.0h - _Metallic);
                half contact = 0.62h + 0.38h * smoothstep(0.0, 1.5, input.positionWS.y);
                contact *= 1.0h - 0.3h * smoothstep(4.0, 6.2, input.positionWS.y);
                half drift = sin(dot(input.positionWS, float3(0.9, 0.55, 0.7))) * sin(dot(input.positionWS, float3(-0.5, 0.8, 1.1)));
                albedoAlpha.rgb *= lerp(1.0h, contact, upright) * (1.0h + 0.09h * drift * _VaultDepth) * (1.0h - 0.5h * metal);

                half3 color = albedoAlpha.rgb * SampleSH(normalWS);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS, false), true, false);
                color += ShadeOneLight(mainLight, normalWS, albedoAlpha.rgb, viewDirectionWS);

                uint additionalLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(additionalLightCount)
                    Light additionalLight = GetAdditionalLight(lightIndex, input.positionWS);
                    color += ShadeOneLight(additionalLight, normalWS, albedoAlpha.rgb, viewDirectionWS);
                LIGHT_LOOP_END

                half3 reflection = VaultEnvironment(reflect(-viewDirectionWS, normalWS));
                reflection = lerp(reflection, reflection * reflection * 4.2h, metal);
                color += reflection * albedoAlpha.rgb * (_Metallic * (0.35h + 0.65h * _Smoothness));

                half rim = 1.0h - saturate(dot(normalWS, viewDirectionWS));
                rim *= rim * rim;
                color += albedoAlpha.rgb * rim * (0.08h + 0.9h * metal);
                color += _EmissionColor.rgb;
                return half4(color, albedoAlpha.a);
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 ShadowVert(ShadowAttributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                return ApplyShadowClamping(positionCS);
            }

            half4 ShadowFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
