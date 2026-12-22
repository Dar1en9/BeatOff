Shader "BeatOff/Greenhouse"
{
    Properties
    {
        [Toggle(_TILED_FLOOR)] _Floor ("Tiled floor", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Conservatory"
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _TILED_FLOOR
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 light : COLOR;
                float2 floorXZ : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.light = input.color.rgb;
                output.floorXZ = input.positionOS.xz;
                return output;
            }

            // Width in tile units. Fade thin joints into their average at grazing angles.
            half Lattice(float2 uv, float width, float softness)
            {
                float2 footprint = max(fwidth(uv), softness);
                float2 d = abs(frac(uv + 0.5) - 0.5);
                float2 lines = saturate((width - d) / footprint + 0.5);
                lines = lerp(lines, 2.0 * width, saturate(footprint * 5.0));
                return max(lines.x, lines.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                #if defined(_TILED_FLOOR)
                    float2 p = input.floorXZ;
                    half joint = Lattice(p * 2.0, 0.011, 0.005);
                    half checker = abs(frac(floor(p.x * 2.0) * 0.5 + floor(p.y * 2.0) * 0.5));
                    half3 stone = half3(0.126, 0.18, 0.186) + checker * 0.028;
                    stone *= 1.0 - 0.36 * joint;
                    float2 beam = float2(0.94 * p.x + 0.34 * p.y, 0.94 * p.y - 0.34 * p.x);
                    half shadow = Lattice(beam + 0.2, 0.056, 0.15);
                    half sun = smoothstep(-3.3, -1.6, beam.x) * (1.0 - smoothstep(2.1, 3.6, beam.x));
                    stone += half3(0.155, 0.119, 0.058) * sun * (1.0 - shadow);
                    stone *= 1.0 - 0.30 * smoothstep(3.1, 5.6, max(abs(p.x), abs(p.y)));
                    return half4(stone, 1);
                #else
                    // Frames and frosted glass share baked vertex lighting. No scene-color copy.
                    return half4(input.light, 1);
                #endif
            }
            ENDHLSL
        }
    }
}
