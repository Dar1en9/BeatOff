Shader "BeatOff/VR Peripheral Flash"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Thickness ("Thickness", Range(0.02, 0.4)) = 0.15
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Thickness;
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
                float2 ndc : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                // RawImage supplies a unit quad. Cover each eye independently of the mirror window.
                float2 ndc = input.uv * 2.0 - 1.0;
                output.positionCS = float4(ndc, 0.5, 1.0);
                output.ndc = ndc;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 color = input.color;
                float2 centre = -float2(UNITY_MATRIX_P._m02, UNITY_MATRIX_P._m12);
                float2 p = input.ndc - centre;
                p /= max(0.1, 1.0 - sign(p) * centre);
                float radius = length(p);
                color.a *= 0.82 * smoothstep(max(0.1, 1.0 - 2.6 * _Thickness), 1.0, radius);
                return color;
            }
            ENDHLSL
        }
    }
}
