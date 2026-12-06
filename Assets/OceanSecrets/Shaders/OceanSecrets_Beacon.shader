Shader "OceanSecrets/Beacon"
{
    // A soft glowing shaft of light above a collectable item. Additive, unlit, no textures.
    Properties
    {
        _Color ("Colour", Color) = (0.3, 0.85, 1, 1)
        _Strength ("Strength", Float) = 1.2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "Beacon"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Strength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 view = normalize(_WorldSpaceCameraPos - i.positionWS);
                float edge = pow(saturate(abs(dot(normalize(i.normalWS), view))), 1.6);     // soft sides, bright core
                float up = saturate(i.uv.y);
                float rise = frac(i.uv.y * 3.0 - _Time.y * 0.6);                              // light slowly climbing
                float fade = pow(1.0 - up, 1.4) * saturate(up * 14.0);
                float pulse = 0.8 + 0.2 * sin(_Time.y * 2.4);
                float dist = distance(_WorldSpaceCameraPos, i.positionWS);
                float far = 1.0 + saturate(dist / 60.0) * 1.2;                                // stays readable from far away
                float a = edge * fade * (0.55 + 0.45 * rise) * pulse * far * _Strength * 0.55;
                return half4(_Color.rgb * (1.0 + edge), saturate(a));
            }
            ENDHLSL
        }
    }
}
