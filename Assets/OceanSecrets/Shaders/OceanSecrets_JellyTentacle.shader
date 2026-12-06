Shader "OceanSecrets/JellyTentacle"
{
    // Trailing tentacles on flat strips: the shape is cut out (alpha clip) and the strips wave more towards their ends.
    // Vertex colour r = 0..1 across the strip, g = 0..1 from root to tip, b = strip number.
    Properties
    {
        [HDR] _ColorA ("Glow Colour A", Color) = (0.25, 0.5, 1.4, 1)
        [HDR] _ColorB ("Glow Colour B", Color) = (0.9, 0.35, 1.4, 1)
        _Sway ("Sway At Tip (m)", Float) = 0.18
        _SwaySpeed ("Sway Speed", Float) = 1.7
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Pass
        {
            Name "Tentacles"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA, _ColorB;
                float _Sway, _SwaySpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : TEXCOORD0; float fog : TEXCOORD1; float seed : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                float seed = dot(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m22), float3(17.0, 3.0, 29.0));
                float t = input.color.g;
                float time = _Time.y * _SwaySpeed + seed + input.color.b * 40.0;
                // a wave travelling down the strip, plus a lag against the bell's up and down motion
                world.x += sin(time - t * 5.0) * _Sway * t;
                world.z += cos(time * 0.8 - t * 4.0) * _Sway * t;
                world.y += sin(_Time.y * 0.45 + seed - 1.2) * 0.12 * t;
                o.positionCS = TransformWorldToHClip(world);
                o.color = input.color;
                o.seed = seed;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = i.color.g;
                float across = abs(i.color.r - 0.5) * 2.0;
                float width = lerp(0.95, 0.2, t) * (0.65 + 0.35 * sin(t * 55.0 + i.color.b * 90.0));    // frilled edge
                clip(width - across);
                clip(0.97 - t);
                float hue = saturate(0.5 + 0.5 * sin(i.seed * 3.7));
                float pulse = 0.65 + 0.35 * sin(_Time.y * 1.6 + i.seed - t * 3.0);
                float3 colour = lerp(_ColorA.rgb, _ColorB.rgb, hue) * (0.75 - 0.45 * t) * pulse;
                return half4(MixFog(colour, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
