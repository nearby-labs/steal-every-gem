Shader "StealEveryGem/ProceduralParticleUnlit"
{
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ParticleForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:ParticleInstancingSetup

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Particles/ParticlesInstancing.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Particles.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = GetParticleVertexPositionInputs(input.positionOS.xyz).positionCS;
                output.uv = input.uv;
                output.color = GetParticleColor(input.color);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 centered = input.uv * 2.0 - 1.0;
                // Solid cut-gem silhouette: a soft falloff shrinks small sprites to sub-pixel cores at software resolutions.
                float inside = 1.0 - abs(centered.x) - abs(centered.y);
                half alpha = saturate(inside * 5.0);
                half facet = centered.y > 0.0 ? (centered.x < 0.0 ? 1.35h : 1.05h) : (centered.x < 0.0 ? 0.85h : 0.6h);
                half core = saturate(inside * 2.5 - 1.1);
                half4 color = input.color * _BaseColor;
                return half4(color.rgb * facet + core * 0.45h, color.a * alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
