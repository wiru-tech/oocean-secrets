Shader "OceanSecrets/WaterSurface"
{
    // Lightweight two-sided ocean surface for URP. No grab pass, no reflections probes,
    // no depth texture: just animated analytic ripples, fresnel, a sun glint, and a
    // "Snell window" look when seen from below.
    Properties
    {
        _ShallowColor ("Surface Colour (from above)", Color) = (0.10, 0.55, 0.65, 1)
        _DeepColor ("Grazing Colour (from above)", Color) = (0.03, 0.22, 0.34, 1)
        _BelowWindowColor ("Window Colour (from below)", Color) = (0.55, 0.88, 0.95, 1)
        _BelowMirrorColor ("Mirror Colour (from below)", Color) = (0.03, 0.20, 0.28, 1)
        _AlphaAbove ("Alpha From Above", Range(0,1)) = 0.55
        _AlphaBelow ("Alpha From Below", Range(0,1)) = 0.92
        _RippleScale ("Ripple Scale", Float) = 0.35
        _RippleSpeed ("Ripple Speed", Float) = 0.6
        _RippleStrength ("Ripple Strength", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "WaterSurface"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _BelowWindowColor;
                half4 _BelowMirrorColor;
                half _AlphaAbove;
                half _AlphaBelow;
                float _RippleScale;
                float _RippleSpeed;
                half _RippleStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fogFactor : TEXCOORD1;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // height-field gradient of crossing sine waves; the fine octaves fade out with distance so far water does not shimmer/moire
            float2 RippleGradient(float2 p, float t, float fine)
            {
                float2 g = 0;
                float2 d0 = float2(0.95, 0.3);  float k0 = 0.35;
                float2 d1 = float2(0.8, 0.6);   float k1 = 1.0;
                float2 d2 = float2(-0.5, 0.86); float k2 = 1.7;
                float2 d3 = float2(0.2, -0.98); float k3 = 2.6;
                float2 d4 = float2(-0.9, -0.43);float k4 = 3.9;
                float2 d5 = float2(0.6, -0.8);  float k5 = 6.3;
                g += d0 * k0 * cos(dot(d0, p) * k0 + t * 0.6) * 0.9;
                g += d1 * k1 * cos(dot(d1, p) * k1 + t * 1.0) * 0.50;
                g += d2 * k2 * cos(dot(d2, p) * k2 - t * 1.3) * 0.30;
                g += fine * d3 * k3 * cos(dot(d3, p) * k3 + t * 1.7) * 0.15;
                g += fine * d4 * k4 * cos(dot(d4, p) * k4 - t * 2.1) * 0.08;
                g += fine * d5 * k5 * cos(dot(d5, p) * k5 + t * 2.6) * 0.04;
                return g;
            }
            float WaveHeight(float2 p, float t)
            {
                return sin(dot(float2(0.95, 0.3), p) * 0.35 + t * 0.6) * 0.9 + sin(dot(float2(0.8, 0.6), p) + t) * 0.5 + sin(dot(float2(-0.5, 0.86), p) * 1.7 - t * 1.3) * 0.3;
            }
            float Hash21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float ValueNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _RippleSpeed;
                float dist = length(_WorldSpaceCameraPos - i.positionWS);
                float fine = saturate(1.0 - (dist - 20.0) / 70.0);
                float2 p = i.positionWS.xz * _RippleScale;
                float calm = saturate(1.0 - (dist - 60.0) / 300.0);
                float2 grad = RippleGradient(p, t, fine) * _RippleStrength * 0.25 * (0.25 + 0.75 * calm);
                float3 n = normalize(float3(-grad.x, 1.0, -grad.y));

                float3 toCam = _WorldSpaceCameraPos - i.positionWS;
                float3 V = normalize(toCam);
                bool below = _WorldSpaceCameraPos.y < i.positionWS.y;

                Light mainLight = GetMainLight();
                half3 col;
                half alpha;

                if (!below)
                {
                    float ndv = saturate(dot(n, V));
                    half fres = 0.02 + 0.98 * pow(1.0 - ndv, 5.0);
                    float3 R = reflect(-V, n);
                    half3 horizon = half3(0.62, 0.76, 0.84), zenith = half3(0.22, 0.42, 0.68);
                    half3 sky = lerp(horizon, zenith, saturate(R.y * 1.6));
                    half sun = pow(saturate(dot(R, mainLight.direction)), 900.0) * 14.0 + pow(saturate(dot(R, mainLight.direction)), 60.0) * 0.25;
                    sky += sun * mainLight.color;
                    half3 body = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(1.0 - ndv) * 0.9);
                    col = lerp(body, sky, saturate(fres * 1.15));
                    // white caps on the wave crests
                    float h = WaveHeight(p, t) * 0.5 + 0.5 * fine * (ValueNoise(p * 2.2 + t * 0.3) - 0.5);
                    half foam = smoothstep(0.62, 0.92, h) * (0.5 + 0.5 * ValueNoise(p * 5.0 - t * 0.4)) * fine;
                    col = lerp(col, half3(0.9, 0.96, 1.0), foam * 0.55);
                    alpha = saturate(lerp(_AlphaAbove, 0.98, fres) + sun * 0.1 + foam * 0.5);
                }
                else
                {
                    // looking up from below: n flips; direction from camera to surface point
                    float3 rayDir = -V;                    // points up towards surface
                    float3 nb = -n;                        // surface normal as seen from below
                    float cosT = saturate(dot(rayDir, -nb));
                    // Snell window: inside ~48.6 degrees we see the sky, outside it mirrors the sea
                    half window = smoothstep(0.55, 0.72, cosT);
                    half shimmer = saturate(0.5 + 0.5 * dot(grad, float2(1, 1)) * 6.0);
                    col = lerp(_BelowMirrorColor.rgb, _BelowWindowColor.rgb * (0.85 + 0.3 * shimmer), window);
                    alpha = _AlphaBelow;
                }

                col = MixFog(col, i.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
