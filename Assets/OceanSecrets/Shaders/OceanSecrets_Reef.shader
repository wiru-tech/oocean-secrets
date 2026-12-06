Shader "OceanSecrets/Reef"
{
    // Corals, kelp, seaweed and bioluminescent plants for URP. Opaque and two-sided. Surface patterns are procedural
    // in object space; kelp-like plants sway in the vertex stage (amplitude grows with height, so the base stays put);
    // translucency is faked with a back-light term; bioluminescence is a pulsing HDR emission.
    Properties
    {
        [NoScaleOffset] _BaseMap ("Albedo", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _TipColor ("Tip Tint", Color) = (1, 1, 1, 1)
        _Tile ("Texture Tile Size (m)", Float) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.25
        _Height ("Plant Height (object space, m)", Float) = 1

        [Header(Pattern)]
        [Enum(None,0,Polyps,1,Brain,2,Fan,3,Rings,4,Veins,5)] _Pattern ("Pattern", Float) = 0
        _PatternScale ("Pattern Scale", Float) = 20
        _PatternDepth ("Pattern Bump", Range(0, 0.05)) = 0.012
        _PatternShade ("Pattern Contrast", Range(0, 1)) = 0.5

        [Header(Sway)]
        _SwayAmount ("Sway At Tip (m)", Range(0, 0.8)) = 0
        _SwaySpeed ("Sway Speed", Float) = 1
        _SwayWave ("Wave Along Stem", Float) = 1

        [Header(Light)]
        _Translucency ("Translucency", Range(0, 2)) = 0
        _SelfLight ("Colour Kept In Water", Range(0, 1)) = 0
        [HDR] _GlowColor ("Glow Colour", Color) = (0, 0, 0, 1)
        _GlowPulse ("Glow Pulse Speed", Float) = 1.2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint, _TipColor, _GlowColor;
            float _Tile, _Smoothness, _Height, _Pattern, _PatternScale, _PatternDepth, _PatternShade;
            float _SwayAmount, _SwaySpeed, _SwayWave, _Translucency, _SelfLight, _GlowPulse;
        CBUFFER_END

        // sine wave sampled at world position + time; weight rises towards the tip
        float3 ReefSway(float3 positionWS, float3 positionOS)
        {
            float weight = pow(saturate(positionOS.y / max(_Height, 0.01)), 1.5) * _SwayAmount;
            float time = _Time.y * _SwaySpeed;
            float x = sin(positionWS.x * 0.6 + time + positionOS.y * _SwayWave);
            float z = cos(positionWS.z * 0.6 + time * 0.8 + positionOS.y * _SwayWave * 0.7);
            return float3(x, 0.0, z * 0.6) * weight;
        }
        #define OCEAN_DEFORM(positionWS, positionOS) positionWS += ReefSway(positionWS, positionOS)
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OceanVertex
            #pragma fragment OceanFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #define OCEAN_FORWARD_PASS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            void OceanSurface(float3 positionWS, float3 normalWS, out SurfaceData surface, out float3 shadingNormalWS);
            #include "OceanSecrets_PBRCommon.hlsl"

            // returns 0..1 surface relief: 1 = raised (and lighter), 0 = groove
            float Relief(float3 p)
            {
                float3 q = p * _PatternScale;
                if (_Pattern < 0.5) return 1.0;
                if (_Pattern < 1.5)                                   // polyps
                {
                    float3 d = frac(q + OceanNoise(p.xz * 9.0) * 0.6) - 0.5;
                    return saturate(1.15 - length(d) * 2.0);
                }
                if (_Pattern < 2.5)                                   // brain coral: meandering ridges
                {
                    float warp = OceanNoise(p.xz * _PatternScale * 0.35) + OceanNoise(p.zy * _PatternScale * 0.35 + 7.0);
                    return smoothstep(0.0, 0.7, abs(sin(warp * 9.0 + q.y * 0.35)));
                }
                if (_Pattern < 3.5)                                   // fan: radial ribs crossed by arcs
                {
                    float2 f = float2(p.x, p.y + 0.15);
                    float ribs = 1.0 - smoothstep(0.1, 0.45, abs(sin(atan2(f.x, f.y) * _PatternScale * 1.6 + OceanNoise(f * 7.0) * 2.5)));
                    float arcs = 1.0 - smoothstep(0.1, 0.45, abs(sin(length(f) * _PatternScale * 2.2 + OceanNoise(f * 11.0) * 2.0)));
                    return max(ribs, arcs * 0.8);
                }
                if (_Pattern < 4.5)                                   // growth rings
                    return smoothstep(0.0, 0.8, abs(sin(q.y + OceanNoise(p.xz * 6.0) * 3.0)));
                float vein = 1.0 - smoothstep(0.0, 0.35, abs(sin((p.x + p.z) * _PatternScale + sin(q.y * 0.4) * 1.5)));
                return saturate(0.55 + vein * 0.45 - OceanNoise(float2(p.x + p.z, p.y) * 9.0) * 0.4);     // veins and blotches
            }

            void OceanSurface(float3 positionWS, float3 normalWS, out SurfaceData surface, out float3 shadingNormalWS)
            {
                float3 view = GetWorldSpaceNormalizeViewDir(positionWS);
                float3 n = dot(normalWS, view) < 0.0 ? -normalWS : normalWS;          // two-sided
                float3 p = TransformWorldToObject(positionWS);
                float tip = saturate(p.y / max(_Height, 0.01));

                float2 uv = float2(p.x + p.z * 0.7, p.y + p.z * 0.3) / _Tile;
                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * lerp(_Tint.rgb, _TipColor.rgb, tip * tip);

                float fade = saturate(1.6 - length(fwidth(p)) * _PatternScale * 1.2);  // no shimmer far away
                float relief = Relief(p);
                float height = relief * fade;
                albedo *= 1.0 - _PatternShade * fade * (1.0 - relief);

                // bump from the screen-space slope of the relief
                float3 dpdx = ddx(positionWS), dpdy = ddy(positionWS);
                float3 r1 = cross(dpdy, n), r2 = cross(n, dpdx);
                float det = dot(dpdx, r1);
                float3 slope = sign(det) * (ddx(height) * r1 + ddy(height) * r2);
                shadingNormalWS = normalize(abs(det) * n - slope * _PatternDepth + n * 1e-6);

                // water swallows warm light; give a little of the true colour back
                float3 emission = albedo * _SelfLight;
                if (_Translucency > 0.0)
                {
                    Light sun = GetMainLight();
                    float through = 0.12 + 0.9 * pow(saturate(dot(-view, sun.direction)), 3.0);
                    emission += albedo * sun.color * through * _Translucency * (0.35 + 0.65 * tip);
                }
                float3 origin = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                float pulse = 0.7 + 0.3 * sin(_Time.y * _GlowPulse + dot(origin, float3(0.7, 0.0, 0.45)) + p.y * 3.0);
                emission += _GlowColor.rgb * pulse * lerp(0.55, 1.0, tip) * lerp(1.0, relief, 0.5 * fade);

                surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = _Smoothness;
                surface.emission = emission;
                surface.occlusion = lerp(0.65, 1.0, saturate(tip * 2.0));
                surface.alpha = 1;
                surface.normalTS = float3(0, 0, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex OceanShadowVertex
            #pragma fragment OceanShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define OCEAN_SHADOW_PASS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "OceanSecrets_PBRCommon.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex OceanVertex
            #pragma fragment OceanDepthFragment
            #pragma multi_compile_instancing
            #define OCEAN_DEPTH_PASS
            #include "OceanSecrets_PBRCommon.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex OceanVertex
            #pragma fragment OceanDepthNormalsFragment
            #pragma multi_compile_instancing
            #define OCEAN_DEPTH_PASS
            #include "OceanSecrets_PBRCommon.hlsl"
            ENDHLSL
        }
    }
}
