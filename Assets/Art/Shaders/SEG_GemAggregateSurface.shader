Shader "StealEveryGem/Gem Aggregate Surface"
{
    Properties
    {
        _GrainScale("Grain Scale", Range(4, 128)) = 42
        _GrainStrength("Grain Strength", Range(0, 1)) = 0.22
        _GlintStrength("Distant Glint Strength", Range(0, 2)) = 0.45
        _SpecularPower("Specular Power", Range(8, 160)) = 58
        _AmbientStrength("Ambient Strength", Range(0, 1)) = 0.46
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
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _EXPOSURE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _GrainScale;
                float _GrainStrength;
                float _GlintStrength;
                float _SpecularPower;
                float _AmbientStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 color : COLOR;
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash21(float2 value)
            {
                float3 p = frac(float3(value.xyx) * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float grain = Hash21(floor(input.positionWS.xz * _GrainScale));
                float fineFacet = Hash21(floor(input.positionWS.xz * _GrainScale * 2.17) + 19.19);
                float3 baseColor = input.color.rgb * lerp(1.0 - _GrainStrength, 1.0 + _GrainStrength, grain);

                Light mainLight = GetMainLight();
                float wrappedNdotL = saturate((dot(normalWS, mainLight.direction) + 0.42) / 1.42);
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
                        additionalLighting += additionalLight.color * additionalLight.distanceAttenuation * additionalLight.shadowAttenuation * saturate(dot(normalWS, additionalLight.direction));
                    }
                LIGHT_LOOP_END
            #endif
                lighting += additionalLighting;

                float3 halfVector = SafeNormalize(mainLight.direction + viewDirectionWS);
                float specular = pow(saturate(dot(normalWS, halfVector)), _SpecularPower) * (0.12 + fineFacet * _GlintStrength);
                float3 color = baseColor * lighting + mainLight.color * specular;
                color = ClampExposed(color);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
