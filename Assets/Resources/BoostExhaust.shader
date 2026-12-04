Shader "Fart Fuel Racer/Boost Exhaust"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float distanceFromOutlet : TEXCOORD0;
            };

            Varyings Vertex(float3 position : POSITION)
            {
                Varyings output;
                output.position = TransformObjectToHClip(position);
                // Unity's unit cube spans +0.5 at the pipe to -0.5 at the tail.
                output.distanceFromOutlet = 0.5 - position.z;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float distanceFromOutlet = input.distanceFromOutlet;
                float fade = 1.0 - smoothstep(0.0, 1.0, distanceFromOutlet);
                float outletGlow = 1.0 - smoothstep(0.0, 0.2, distanceFromOutlet);
                float3 light = float3(0.50, 0.085, 1.0) * fade
                             + float3(0.75, 0.45, 1.0) * outletGlow;
                return half4(light, 0.0);
            }
            ENDHLSL
        }
    }
}
