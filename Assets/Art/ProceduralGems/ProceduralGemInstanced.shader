Shader "StealEveryGem/ProceduralGemInstanced"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (0.1, 0.25, 1.0, 1.0)
        _Smoothness("Smoothness", Range(0, 1)) = 0.78
        _Metallic("Metallic", Range(0, 1)) = 0.04
        _EmissionIntensity("Facet Glow", Range(0, 2)) = 0.1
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
            Name "GemForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            StructuredBuffer<float4x4> _InstanceMatrices;

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Smoothness;
                half _Metallic;
                half _EmissionIntensity;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input, uint instanceID : SV_InstanceID)
            {
                Varyings output;
                float4x4 objectToWorld = _InstanceMatrices[instanceID];
                float4 worldPosition4 = mul(objectToWorld, float4(input.positionOS, 1.0));
                output.positionWS = worldPosition4.xyz;
                output.normalWS = normalize(mul((float3x3)objectToWorld, input.normalOS));
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                float3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light mainLight = GetMainLight();

                half lightAttenuation = mainLight.distanceAttenuation * mainLight.shadowAttenuation;
                half diffuseTerm = saturate(dot(normalWS, mainLight.direction));
                half3 ambient = SampleSH(normalWS);
                half3 diffuse = _BaseColor.rgb * (ambient + mainLight.color * diffuseTerm * lightAttenuation);

                half3 halfDirection = normalize(mainLight.direction + viewDirectionWS);
                half specularPower = lerp(10.0, 160.0, _Smoothness);
                half specularTerm = pow(saturate(dot(normalWS, halfDirection)), specularPower) * _Smoothness * lightAttenuation;
                half3 specularTint = lerp(half3(1.0, 1.0, 1.0), _BaseColor.rgb, _Metallic);
                half rim = pow(1.0 - saturate(dot(normalWS, viewDirectionWS)), 3.0);
                half3 facetGlow = _BaseColor.rgb * rim * _EmissionIntensity;

                half3 color = diffuse + mainLight.color * specularTerm * specularTint + facetGlow;
                return half4(color, _BaseColor.a);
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
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma target 4.5
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_vertex _ _SHADOW_RECEIVER_NORMAL_BIAS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            StructuredBuffer<float4x4> _InstanceMatrices;
            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float3 positionOS : POSITION;
                half3 normalOS : NORMAL;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings ShadowVert(ShadowAttributes input, uint instanceID : SV_InstanceID)
            {
                ShadowVaryings output;
                float4x4 objectToWorld = _InstanceMatrices[instanceID];
                float3 positionWS = mul(objectToWorld, float4(input.positionOS, 1.0)).xyz;
                float3 normalWS = normalize(mul((float3x3)objectToWorld, input.normalOS));

                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
