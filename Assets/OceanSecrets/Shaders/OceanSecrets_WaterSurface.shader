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

            // non-repeating detail: warped value-noise octaves drifting in different directions
            float Detail(float2 p, float t)
            {
                float h = ValueNoise(p * 0.9 + float2(t * 0.11, t * 0.07)) * 0.50;
                h += ValueNoise(p * 2.1 + float2(-t * 0.19, t * 0.13)) * 0.28;
                h += ValueNoise(p * 4.7 + float2(t * 0.27, -t * 0.22)) * 0.14;
                h += ValueNoise(p * 10.3 + float2(-t * 0.4, -t * 0.31)) * 0.08;
                return h;
            }
            float2 DetailGrad(float2 p, float t)
            {
                const float e = 0.06;
                float h0 = Detail(p, t);
                return float2(Detail(p + float2(e, 0), t) - h0, Detail(p + float2(0, e), t) - h0) / e;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _RippleSpeed;
                float dist = length(_WorldSpaceCameraPos - i.positionWS);
                float fine = saturate(1.0 - (dist - 12.0) / 75.0);
                float2 p = i.positionWS.xz * _RippleScale;
                float2 pw = p + float2(sin(p.y * 0.37 + t * 0.30), cos(p.x * 0.29 - t * 0.25)) * 1.3;     // warp breaks up the regular swell stripes
                float calm = saturate(1.0 - (dist - 80.0) / 400.0);
                float2 swell = RippleGradient(pw, t, 0.0) * _RippleStrength * 0.16;
                float2 detail = DetailGrad(pw * 1.3, t) * _RippleStrength * 0.16 * fine;
                float2 grad = (swell + detail) * (0.3 + 0.7 * calm);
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
                    R.y = abs(R.y);
                    half3 horizon = half3(0.66, 0.79, 0.88), zenith = half3(0.20, 0.40, 0.70);
                    half3 sky = lerp(horizon, zenith, saturate(pow(saturate(R.y), 0.6) * 1.5));
                    // soft cloud variation in the reflection
                    sky = lerp(sky, half3(0.92, 0.95, 0.98), 0.22 * smoothstep(0.55, 0.85, ValueNoise(R.xz / max(R.y, 0.15) * 0.8 + t * 0.02)));
                    float rl = saturate(dot(R, mainLight.direction));
                    half sun = pow(rl, 1400.0) * 14.0 + pow(rl, 180.0) * 0.9 + pow(rl, 24.0) * 0.12;      // glitter + glow around the sun's reflection
                    // body colour: deeper blue when seen from a steep angle, lighter teal near the crests (sub-surface scatter)
                    float h = ValueNoise(pw * 0.8 + t * 0.2) * 0.6 + WaveHeight(pw, t) * 0.2;
                    half sss = smoothstep(0.45, 0.95, h) * saturate(dot(V, -mainLight.direction) * 0.5 + 0.6);
                    half3 body = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(1.0 - ndv) * 0.9);
                    body += half3(0.04, 0.22, 0.20) * sss * 0.9;
                    col = lerp(body, sky, saturate(fres * 1.1));
                    col += sun * mainLight.color * saturate(0.3 + fres * 3.0);
                    // foam: broken streaks on crests, fading with distance
                    float fn = ValueNoise(pw * 3.2 + float2(t * 0.35, -t * 0.2)) * 0.6 + ValueNoise(pw * 8.0 - t * 0.5) * 0.4;
                    half foam = smoothstep(0.80, 0.98, h * 0.55 + fn * 0.55) * fine;
                    col = lerp(col, half3(0.92, 0.97, 1.0), foam * 0.6);
                    alpha = saturate(lerp(_AlphaAbove, 0.99, saturate(fres * 1.4)) + sun * 0.05 + foam * 0.45);
                }
                else
                {
                    // looking up from below: refract the view ray out of the water (n = 1.33); no refracted ray means total internal reflection
                    float3 rd = -V;                                      // from the camera up to the surface
                    float3 rf = refract(rd, -n, 1.33);
                    float tir = step(dot(rf, rf), 0.001);                // 1 where the sea mirrors itself
                    float cosT = saturate(dot(rd, n));
                    // soft Snell window edge that wobbles with the waves
                    half window = (1.0 - tir) * smoothstep(0.0, 0.18, 1.0 - 1.33 * sqrt(saturate(1.0 - cosT * cosT)));
                    // sky seen through the window: bright at the centre, warmer around the sun, a little darker towards the rim
                    half3 skyTop = half3(0.62, 0.86, 0.95), skyLow = half3(0.40, 0.70, 0.82);
                    half3 skyCol = lerp(skyLow, skyTop, saturate(rf.y));
                    float rs = saturate(dot(normalize(rf + 1e-5), mainLight.direction));
                    skyCol += mainLight.color * (pow(rs, 900.0) * 6.0 + pow(rs, 60.0) * 0.5);
                    half shimmer = saturate(0.5 + dot(grad, float2(0.7, 0.4)) * 5.0);
                    half3 seaMirror = _BelowMirrorColor.rgb * (0.7 + 0.6 * shimmer);
                    seaMirror += half3(0.01, 0.06, 0.07) * smoothstep(0.6, 0.95, ValueNoise(pw * 0.9 + t * 0.15));       // faint light bands on the mirrored side
                    col = lerp(seaMirror, skyCol * _BelowWindowColor.rgb * (0.9 + 0.25 * shimmer), window);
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
