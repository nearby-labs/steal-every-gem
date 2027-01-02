Shader "StealEveryGem/ProceduralGemMound"
{
    Properties
    {
        [NoScaleOffset] _CrustMap("Packed Gem Facets", 2D) = "gray" {}
        _CrustTiling("Tiles Per Meter", Range(0.1, 2)) = 0.58
        _FacetStrength("Facet Strength", Range(0, 2)) = 1.0
        _Sparkle("Sparkle", Range(0, 2)) = 0.7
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
            Name "MoundForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _CrustTiling;
                half _FacetStrength;
                half _Sparkle;
            CBUFFER_END

            TEXTURE2D(_CrustMap);
            SAMPLER(sampler_CrustMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                half3 normalOS : NORMAL;
                half4 color : COLOR;
                half4 oddLayer : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half4 oddLayer : TEXCOORD3;
                half3 ambient : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.color = input.color;
                output.oddLayer = input.oddLayer;
                output.ambient = SampleSH(output.normalWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 crust = SAMPLE_TEXTURE2D(_CrustMap, sampler_CrustMap, input.positionWS.xz * _CrustTiling);
                half treasure = input.color.a;
                half2 tilt = (crust.rg * 2.0h - 1.0h) * (_FacetStrength * (0.3h + 0.7h * treasure));
                half3 normalWS = normalize(input.normalWS + half3(tilt.x, 0.0h, tilt.y));
                float3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light mainLight = GetMainLight();

                // Layer boundaries dither gem by gem instead of blending into mud.
                half oddGem = saturate((input.oddLayer.w - crust.b) * 10.0h + 0.5h) * step(0.01h, input.oddLayer.w);
                half3 baseColor = lerp(input.color.rgb, input.oddLayer.rgb, oddGem);
                half tone = frac(crust.b * 7.31h);

                half diffuseTerm = saturate(dot(normalWS, mainLight.direction));
                half facing = saturate(dot(normalWS, viewDirectionWS));
                half facetTone = saturate(0.2h + 0.55h * diffuseTerm + 0.35h * normalWS.y * facing);
                half3 gemColor = lerp(baseColor * baseColor * 0.5h + baseColor * 0.06h, baseColor, facetTone) * (0.7h + 0.6h * tone);
                half3 color = gemColor * (input.ambient + mainLight.color * diffuseTerm) * crust.a;

                float3 reflectionWS = reflect(-viewDirectionWS, normalWS);
                half flash = saturate(sin(dot(reflectionWS, float3(7.0, 11.0, 9.0)) + crust.b * 43.98 + _Time.y * 0.6));
                flash *= flash;
                flash *= flash;
                half3 fire = lerp(baseColor, half3(1.0, 1.0, 1.0), 0.22h) * (flash * crust.a);
                half glint = saturate(dot(reflectionWS, mainLight.direction));
                glint *= glint;
                glint *= glint;
                glint *= glint;
                half distanceFade = saturate(1.4 - distance(_WorldSpaceCameraPos, input.positionWS) * 0.05);
                color += (fire * (_Sparkle * distanceFade) + mainLight.color * (glint * glint * 0.5h) + baseColor * 0.05h) * treasure;
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
