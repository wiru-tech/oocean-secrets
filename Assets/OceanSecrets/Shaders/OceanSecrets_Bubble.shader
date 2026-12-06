Shader "OceanSecrets/Bubble"
{
    // An air bubble drawn on a billboard: nearly clear middle, bright rim and a small highlight. No texture.
    Properties
    {
        _Color ("Colour", Color) = (0.75, 0.93, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Bubble"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.color = input.color * _Color;
                o.uv = input.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                clip(1.0 - r);
                float rim = smoothstep(0.55, 0.9, r) * smoothstep(1.0, 0.92, r);
                float spot = smoothstep(0.24, 0.05, length(p - float2(-0.32, 0.36)));
                float alpha = saturate(0.1 + rim * 0.75 + spot * 0.9) * i.color.a;
                half3 colour = i.color.rgb * (0.65 + rim * 0.35 + spot * 0.8);
                return half4(MixFog(colour, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
