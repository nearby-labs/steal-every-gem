Shader "StealEveryGem/Gem Instanced Surface"
{
    Properties
    {
        _SpecularPower("Facet Specular Power", Range(8, 160)) = 72
        _SpecularStrength("Facet Specular Strength", Range(0, 2)) = 0.72
        _RimStrength("Internal Depth Rim", Range(0, 1)) = 0.28
        _SparkleStrength("Sparse Glint Strength", Range(0, 3)) = 1.25
        _AmbientStrength("Ambient Strength", Range(0, 1)) = 0.42
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "UniversalMaterialType" = "Lit"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile_instancing
            #pragma instancing_options procedural:ConfigureProcedural
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _EXPOSURE
            #pragma multi_compile _ LOD_FADE_CROSSFADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct GemInstanceData
            {
                float4 PositionScale;
                float4 RotationQuaternion;
                uint PackedGemShape;
                uint PackedPrimaryColor;
                uint PackedSecondaryColor;
                uint VariationSeed;
            };

            StructuredBuffer<GemInstanceData> _GemInstances;
            uint _InstanceIndexOffset;

            CBUFFER_START(UnityPerMaterial)
                float _SpecularPower;
                float _SpecularStrength;
                float _RimStrength;
                float _SparkleStrength;
                float _AmbientStrength;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 primaryColor : TEXCOORD2;
                float4 secondaryColor : TEXCOORD3;
                uint variationSeed : TEXCOORD4;
            };

            void ConfigureProcedural()
            {
            }

            float4 UnpackColor(uint packedColor)
            {
                const float inv255 = 1.0 / 255.0;
                return float4(
                    (packedColor & 255u) * inv255,
                    ((packedColor >> 8) & 255u) * inv255,
                    ((packedColor >> 16) & 255u) * inv255,
                    ((packedColor >> 24) & 255u) * inv255);
            }

            float3 RotateVector(float3 value, float4 quaternion)
            {
                float3 q = quaternion.xyz;
                return value + 2.0 * cross(q, cross(q, value) + quaternion.w * value);
            }

            float Hash01(uint value)
            {
                value ^= value >> 16u;
                value *= 2246822519u;
                value ^= value >> 13u;
                value *= 3266489917u;
                value ^= value >> 16u;
                return (value & 0x00FFFFFFu) * (1.0 / 16777216.0);
            }

            Varyings Vert(Attributes input, uint instanceId : SV_InstanceID)
            {
                Varyings output;
                uint instanceIndex = _InstanceIndexOffset + instanceId;
                GemInstanceData instance = _GemInstances[instanceIndex];

                float4 rotation = normalize(instance.RotationQuaternion);
                float3 scaledPosition = input.positionOS * instance.PositionScale.w;
                float3 rotatedPosition = RotateVector(scaledPosition, rotation);
                float3 positionWS = instance.PositionScale.xyz + rotatedPosition;
                float3 normalWS = normalize(RotateVector(input.normalOS, rotation));

                output.positionWS = positionWS;
                output.normalWS = normalWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.primaryColor = UnpackColor(instance.PackedPrimaryColor);
                output.secondaryColor = UnpackColor(instance.PackedSecondaryColor);
                output.variationSeed = instance.VariationSeed;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float hueNoise = Hash01(input.variationSeed);
                float3 baseColor = lerp(input.primaryColor.rgb, input.secondaryColor.rgb, 0.18 + hueNoise * 0.34);

                Light mainLight = GetMainLight();
                float wrappedNdotL = saturate((dot(normalWS, mainLight.direction) + 0.38) / 1.38);
                float3 lighting = mainLight.color * (wrappedNdotL * mainLight.shadowAttenuation * mainLight.distanceAttenuation);
                lighting += SampleSHVertex(normalWS) * _AmbientStrength;

                URP_LIGHT_ACCUM3 additionalLighting = 0.0;
            #ifdef _ADDITIONAL_LIGHTS
                uint pixelLightCount = GetAdditionalLightsCount();
                uint meshRenderingLayers = GetMeshRenderingLayer();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light additionalLight = GetAdditionalLight(lightIndex, input.positionWS);
                    if (IsMatchingLightLayer(additionalLight, meshRenderingLayers))
                    {
                        float attenuatedNdotL = saturate(dot(normalWS, additionalLight.direction));
                        additionalLighting += additionalLight.color * (additionalLight.distanceAttenuation * additionalLight.shadowAttenuation * attenuatedNdotL);
                    }
                LIGHT_LOOP_END
            #endif
                lighting += additionalLighting;

                float3 halfVector = SafeNormalize(mainLight.direction + viewDirectionWS);
                float facetSpecular = pow(saturate(dot(normalWS, halfVector)), _SpecularPower) * _SpecularStrength;
                float rim = pow(1.0 - saturate(dot(normalWS, viewDirectionWS)), 2.0) * _RimStrength;

                float sparkleGate = step(0.986, Hash01(input.variationSeed + (uint)floor(_Time.y * 9.0)));
                float sparkle = sparkleGate * pow(saturate(dot(normalWS, halfVector)), 18.0) * _SparkleStrength;
                float3 secondaryRim = input.secondaryColor.rgb * rim;
                float3 color = baseColor * lighting + (mainLight.color * facetSpecular) + secondaryRim + input.secondaryColor.rgb * sparkle;
                color = ClampExposed(color);

                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
