Shader "StealEveryGem/ProceduralGemInstanced"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (0.1, 0.25, 1.0, 1.0)
        _Smoothness("Smoothness", Range(0, 1)) = 0.78
        _Metallic("Metallic", Range(0, 1)) = 0.04
        _EmissionIntensity("Facet Glow", Range(0, 2)) = 0.1
        _DeepColor("Shadowed Facet Color", Color) = (0.02, 0.06, 0.35, 1.0)
        _FireColor("Fire Color", Color) = (0.6, 0.75, 1.0, 1.0)
        _Sparkle("Sparkle", Range(0, 2)) = 0.8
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
                half4 _DeepColor;
                half4 _FireColor;
                half _Smoothness;
                half _Metallic;
                half _EmissionIntensity;
                half _Sparkle;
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
                nointerpolation float gemSeed : TEXCOORD2;
            };

            Varyings Vert(Attributes input, uint instanceID : SV_InstanceID)
            {
                Varyings output;
                float4x4 objectToWorld = _InstanceMatrices[instanceID];
                float4 worldPosition4 = mul(objectToWorld, float4(input.positionOS, 1.0));
                output.positionWS = worldPosition4.xyz;
                output.normalWS = normalize(mul((float3x3)objectToWorld, input.normalOS));
                output.positionCS = TransformWorldToHClip(output.positionWS);
                float2 gemOrigin = float2(objectToWorld._m03, objectToWorld._m23);
                output.gemSeed = frac(sin(dot(gemOrigin, float2(12.9898, 78.233))) * 43758.5453);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                float3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light mainLight = GetMainLight();

                half lightAttenuation = mainLight.distanceAttenuation * mainLight.shadowAttenuation;
                half diffuseTerm = saturate(dot(normalWS, mainLight.direction));
                half facing = saturate(dot(normalWS, viewDirectionWS));

                half facetTone = saturate(0.2h + 0.55h * diffuseTerm + 0.35h * normalWS.y * facing);
                half3 gemColor = lerp(_DeepColor.rgb, _BaseColor.rgb, facetTone) * (0.8h + 0.4h * input.gemSeed);
                half3 diffuse = gemColor * (SampleSH(normalWS) + mainLight.color * diffuseTerm * lightAttenuation);

                half3 halfDirection = normalize(mainLight.direction + viewDirectionWS);
                half specularPower = lerp(10.0, 160.0, _Smoothness);
                half specularTerm = pow(saturate(dot(normalWS, halfDirection)), specularPower) * _Smoothness * lightAttenuation;
                half3 specularTint = lerp(half3(1.0, 1.0, 1.0), _BaseColor.rgb, _Metallic);

                // Facets are flat-shaded, so the reflected ray barely varies across one facet: each facet flashes as a unit.
                float3 reflectionWS = reflect(-viewDirectionWS, normalWS);
                half flash = saturate(sin(dot(reflectionWS, float3(7.0, 11.0, 9.0)) + input.gemSeed * 6.2832 + _Time.y * 0.6));
                flash *= flash;
                flash *= flash;
                half distanceFade = saturate(1.4 - distance(_WorldSpaceCameraPos, input.positionWS) * 0.05);
                half3 fire = _FireColor.rgb * (flash * _Sparkle * distanceFade);

                half rim = (1.0h - facing) * (1.0h - facing) * (1.0h - facing);
                half3 facetGlow = _BaseColor.rgb * (0.35h + rim) * _EmissionIntensity;

                half3 color = diffuse + mainLight.color * specularTerm * specularTint + facetGlow + fire;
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
