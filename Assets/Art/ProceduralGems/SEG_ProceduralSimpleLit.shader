Shader "StealEveryGem/ProceduralSimpleLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _Color("Legacy Color", Color) = (1, 1, 1, 1)
        _Smoothness("Smoothness", Range(0, 1)) = 0.5
        _Metallic("Metallic", Range(0, 1)) = 0.0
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _Color;
                half4 _EmissionColor;
                half _Smoothness;
                half _Metallic;
            CBUFFER_END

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

            half4 Frag(Varyings input) : SV_Target
            {
                half4 baseTexel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 albedoAlpha = baseTexel * _BaseColor;
                half3 normalWS = normalize(input.normalWS);
                half3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                half3 color = albedoAlpha.rgb * SampleSH(normalWS);
                Light mainLight = GetMainLight();
                color += ShadeOneLight(mainLight, normalWS, albedoAlpha.rgb, viewDirectionWS);

                uint additionalLightCount = GetAdditionalLightsCount();
                for (uint lightIndex = 0; lightIndex < additionalLightCount; lightIndex++)
                {
                    Light additionalLight = GetAdditionalLight(lightIndex, input.positionWS);
                    color += ShadeOneLight(additionalLight, normalWS, albedoAlpha.rgb, viewDirectionWS);
                }

                half rim = pow(1.0 - saturate(dot(normalWS, viewDirectionWS)), 3.0);
                color += albedoAlpha.rgb * rim * 0.08h;
                color += _EmissionColor.rgb;
                return half4(color, albedoAlpha.a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
