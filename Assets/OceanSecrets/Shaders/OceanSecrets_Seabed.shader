Shader "OceanSecrets/Seabed"
{
    // World-space sandy seabed for URP: sand + pebble patches + rock on steep slopes, parallax near the camera,
    // two sand scales to hide tiling, and a colour that darkens away from the station and with depth.
    Properties
    {
        [NoScaleOffset] _SandMap ("Sand Albedo", 2D) = "white" {}
        [NoScaleOffset] [Normal] _SandNormal ("Sand Normal", 2D) = "bump" {}
        [NoScaleOffset] _SandHeight ("Sand Height (parallax)", 2D) = "gray" {}
        [NoScaleOffset] _PebbleMap ("Pebble Albedo", 2D) = "gray" {}
        [NoScaleOffset] [Normal] _PebbleNormal ("Pebble Normal", 2D) = "bump" {}
        [NoScaleOffset] _RockMap ("Rock Albedo (steep slopes)", 2D) = "gray" {}
        _SandTint ("Sand Tint", Color) = (1, 1, 1, 1)
        _PebbleTint ("Pebble Tint", Color) = (0.85, 0.85, 0.82, 1)
        _RockTint ("Rock Tint", Color) = (0.8, 0.8, 0.82, 1)
        _SandTile ("Sand Tile Size (m)", Float) = 4
        _PebbleTile ("Pebble Tile Size (m)", Float) = 2.5
        _RockTile ("Rock Tile Size (m)", Float) = 6
        _PatchSize ("Pebble Patch Size (m)", Float) = 14
        _PatchAmount ("Pebble Coverage", Range(0, 1)) = 0.35
        _NormalStrength ("Normal Strength", Range(0, 2)) = 1
        _ParallaxDepth ("Parallax Depth (m)", Range(0, 0.15)) = 0.05
        _ParallaxDistance ("Parallax Distance (m)", Float) = 14
        _Smoothness ("Smoothness", Range(0, 1)) = 0.12
        _ShellAmount ("Shell Fragments", Range(0, 1)) = 0
        _ShellRect ("Shell Area xMin zMin xMax zMax (empty = everywhere)", Vector) = (0, 0, 0, 0)
        _StationCenter ("Station Centre (world)", Vector) = (0, 0, 0, 0)
        _NearRadius ("Full Colour Radius (m)", Float) = 28
        _FarRadius ("Darkest Radius (m)", Float) = 120
        _FarTint ("Far Tint", Color) = (0.42, 0.55, 0.66, 1)

        [Header(Soft edged overlay for paths and silt patches)]
        [Toggle] _Overlay ("Fade by vertex alpha", Float) = 0
        _OverlayOpacity ("Overlay Opacity", Range(0, 1)) = 1
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
        [HideInInspector] _Offset ("Depth Offset", Float) = 0

        [Header(Caustics)]
        [NoScaleOffset] _CausticMap ("Caustics (baked, tileable)", 2D) = "black" {}
        _CausticColor ("Caustic Colour", Color) = (0.62, 0.92, 1, 1)
        _CausticStrength ("Caustic Strength", Range(0, 4)) = 0
        _CausticTile ("Caustic Tile Size (m)", Float) = 3
        _CausticSpeed ("Caustic Scroll Speed (tiles per second)", Float) = 0.02
        _CausticDistance ("Caustic Fade Distance (m)", Float) = 40
        _CausticWaterLevel ("Water Level (world Y)", Float) = 30
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _SandTint, _PebbleTint, _RockTint, _FarTint;
            float4 _StationCenter, _ShellRect;
            float _ShellAmount;
            float _SandTile, _PebbleTile, _RockTile, _PatchSize, _PatchAmount, _NormalStrength;
            float _ParallaxDepth, _ParallaxDistance, _Smoothness, _NearRadius, _FarRadius;
            half4 _CausticColor;
            float _CausticStrength, _CausticTile, _CausticSpeed, _CausticDistance, _CausticWaterLevel;
            float _Overlay, _OverlayOpacity;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            Offset [_Offset], [_Offset]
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
            #define OCEAN_VERTEX_COLOR      // only read by overlays
            #define OCEAN_ALPHA_OUTPUT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_SandMap); SAMPLER(sampler_SandMap);
            TEXTURE2D(_SandNormal); TEXTURE2D(_SandHeight);
            TEXTURE2D(_PebbleMap); TEXTURE2D(_PebbleNormal); TEXTURE2D(_RockMap);
            TEXTURE2D(_CausticMap); SAMPLER(sampler_CausticMap);

            // two copies of one baked pattern sliding across each other: only where both are bright does light gather,
            // so the net keeps changing shape instead of just sliding past
            float Caustics(float2 world)
            {
                float2 uv = world / _CausticTile;
                float t = _Time.y * _CausticSpeed;
                float a = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, uv + t * float2(1.0, 0.55)).r;
                float2 turned = float2(0.8 * uv.x - 0.6 * uv.y, 0.6 * uv.x + 0.8 * uv.y) * 0.83;
                float b = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, turned - t * float2(0.65, 1.0)).r;
                return min(a, b) * 1.6 + a * b * 0.6;
            }

            void OceanSurface(float3 positionWS, float3 normalWS, out SurfaceData surface, out float3 shadingNormalWS);
            #include "OceanSecrets_PBRCommon.hlsl"

            void OceanSurface(float3 positionWS, float3 normalWS, out SurfaceData surface, out float3 shadingNormalWS)
            {
                float2 world = positionWS.xz;
                float2 dx = ddx(world), dy = ddy(world);
                float3 view = GetWorldSpaceNormalizeViewDir(positionWS);
                float distanceToCamera = distance(_WorldSpaceCameraPos, positionWS);

                // parallax: a few steps along the view ray through the height map, faded out with distance
                float parallax = _ParallaxDepth * saturate(1.0 - distanceToCamera / max(_ParallaxDistance, 0.01));
                if (parallax > 0.001)
                {
                    float2 stepOffset = -view.xz / max(view.y, 0.35) * (parallax / 6.0);
                    float rayHeight = 1.0;
                    [unroll(6)] for (int i = 0; i < 6; i++)
                    {
                        float height = SAMPLE_TEXTURE2D_GRAD(_SandHeight, sampler_SandMap, world / _SandTile, dx / _SandTile, dy / _SandTile).r;
                        if (height >= rayHeight) break;
                        rayHeight -= 1.0 / 6.0;
                        world += stepOffset;
                    }
                }

                float2 sandUV = world / _SandTile;
                float3 sand = SAMPLE_TEXTURE2D_GRAD(_SandMap, sampler_SandMap, sandUV, dx / _SandTile, dy / _SandTile).rgb;
                // the same texture again, rotated and much larger: hides the repetition from a distance
                float2x2 turn = float2x2(0.8, -0.6, 0.6, 0.8);
                float bigTile = _SandTile * 5.3;
                float3 sandBig = SAMPLE_TEXTURE2D_GRAD(_SandMap, sampler_SandMap, mul(turn, world) / bigTile, mul(turn, dx) / bigTile, mul(turn, dy) / bigTile).rgb;
                sand = lerp(sand, sandBig, 0.4) * _SandTint.rgb;

                float patchNoise = OceanNoise(world / _PatchSize) * 0.7 + OceanNoise(world / (_PatchSize * 0.23)) * 0.3;
                float pebbleWeight = smoothstep(1.0 - _PatchAmount - 0.08, 1.0 - _PatchAmount + 0.08, patchNoise);
                float3 pebble = SAMPLE_TEXTURE2D_GRAD(_PebbleMap, sampler_SandMap, world / _PebbleTile, dx / _PebbleTile, dy / _PebbleTile).rgb * _PebbleTint.rgb;
                float3 albedo = lerp(sand, pebble, pebbleWeight);

                float rockWeight = smoothstep(0.12, 0.32, 1.0 - normalWS.y);
                float3 rock = SAMPLE_TEXTURE2D_GRAD(_RockMap, sampler_SandMap, world / _RockTile, dx / _RockTile, dy / _RockTile).rgb * _RockTint.rgb;
                albedo = lerp(albedo, rock, rockWeight);

                float3 sandN = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_SandNormal, sampler_SandMap, sandUV, dx / _SandTile, dy / _SandTile), _NormalStrength);
                float3 pebbleN = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_PebbleNormal, sampler_SandMap, world / _PebbleTile, dx / _PebbleTile, dy / _PebbleTile), _NormalStrength);
                float3 tangentN = normalize(lerp(sandN, pebbleN, pebbleWeight));
                shadingNormalWS = float3(tangentN.xy + normalWS.xz, abs(tangentN.z) * normalWS.y).xzy;

                // shell fragments: small ribbed ovals scattered on a jittered grid
                if (_ShellAmount > 0.0)
                {
                    float2 cell = positionWS.xz * 2.6;
                    float2 id = floor(cell);
                    float2 offset = frac(cell) - (0.3 + 0.4 * float2(OceanHash(id + 2.0), OceanHash(id + 13.0)));
                    float s, c;
                    sincos(OceanHash(id + 5.0) * 6.283, s, c);
                    offset = float2(c * offset.x - s * offset.y, s * offset.x + c * offset.y);
                    float size = 0.1 + 0.12 * OceanHash(id + 9.0);
                    float shape = length(offset * float2(1.0, 1.45)) / size;
                    float area = 1.0;
                    if (_ShellRect.z > _ShellRect.x)
                    {
                        float2 inner = min(positionWS.xz - _ShellRect.xy, _ShellRect.zw - positionWS.xz);
                        area = saturate(min(inner.x, inner.y) / 4.0);
                    }
                    float here = step(OceanHash(id), _ShellAmount * 0.3 * area) * saturate(1.5 - max(length(dx), length(dy)) * 30.0);
                    float shell = here * saturate((1.0 - shape) * 6.0);
                    float rib = 0.82 + 0.18 * sin(atan2(offset.y, offset.x + size * 0.9) * 22.0);
                    float3 shellColor = lerp(float3(0.82, 0.76, 0.62), float3(0.78, 0.5, 0.46), OceanHash(id + 21.0)) * rib;
                    albedo = lerp(albedo, shellColor, shell);
                }

                // broad light / dark mottling, then darker and bluer away from the station and further down
                albedo *= 0.88 + 0.24 * OceanNoise(world / 31.0);
                float far = smoothstep(_NearRadius, _FarRadius, distance(positionWS.xz, _StationCenter.xz));
                float low = saturate((_StationCenter.y - positionWS.y) / 12.0);
                albedo *= lerp(float3(1, 1, 1), _FarTint.rgb, saturate(far + low * 0.5));

                surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = _Smoothness + pebbleWeight * 0.1;
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.normalTS = float3(0, 0, 1);

                // overlays: vertex alpha is 0 at the rim; noise makes the border ragged like drifted sand
                if (_Overlay > 0.5)
                {
                    float ragged = OceanNoise(positionWS.xz / 1.6) * 0.65 + OceanNoise(positionWS.xz / 0.45) * 0.35;
                    float cover = smoothstep(0.04, 0.85, oceanVertexColor.a * (0.4 + 1.2 * ragged)) * _OverlayOpacity;
                    clip(cover - 0.004);
                    surface.alpha = cover;
                }

                // caustics: sunlight focused by the surface; only under water, on faces looking up, out of shadow
                if (_CausticStrength > 0.0)
                {
                    float seen = saturate((1.0 - distanceToCamera / max(_CausticDistance, 0.01)) * 2.5)
                               * saturate((_CausticWaterLevel - positionWS.y) * 0.5)
                               * saturate(normalWS.y * 1.6 - 0.4)
                               * (1.0 - far * 0.55);
                    if (seen > 0.001)
                    {
                        Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
                        surface.emission = albedo * _CausticColor.rgb * Caustics(positionWS.xz) * _CausticStrength * seen
                                         * lerp(0.15, 1.0, sun.shadowAttenuation);
                    }
                }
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
