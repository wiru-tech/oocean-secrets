Shader "OceanSecrets/Jellyfish"
{
    // Translucent jellyfish bell: see-through in the middle, bright at the rim, pulsing blue / purple glow.
    Properties
    {
        [HDR] _ColorA ("Glow Colour A", Color) = (0.25, 0.5, 1.4, 1)
        [HDR] _ColorB ("Glow Colour B", Color) = (0.9, 0.35, 1.4, 1)
        _Alpha ("Body Opacity", Range(0, 1)) = 0.22
        _PulseSpeed ("Pulse Speed", Float) = 1.6
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "Bell"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA, _ColorB;
                float _Alpha, _PulseSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionOS : TEXCOORD2; float4 color : TEXCOORD3; float fog : TEXCOORD4; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionOS = input.positionOS.xyz;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float rim = pow(1.0 - saturate(abs(dot(normalize(i.normalWS), view))), 1.7);
                float seed = dot(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m22), float3(17.0, 3.0, 29.0));
                float pulse = 0.65 + 0.35 * sin(_Time.y * _PulseSpeed + seed);
                float hue = saturate(0.5 + 0.5 * sin(seed * 3.7));
                float3 glow = lerp(_ColorA.rgb, _ColorB.rgb, hue);
                float angle = atan2(i.positionOS.z, i.positionOS.x);
                float veins = pow(abs(sin(angle * 8.0)), 24.0) * 0.6;       // radial canals
                float3 colour = glow * (0.25 + rim * 0.9 + veins + i.color.r * 0.8) * pulse;
                float alpha = saturate(_Alpha + rim * 0.6 + veins * 0.25 + i.color.r * 0.5);
                return half4(MixFog(colour, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
