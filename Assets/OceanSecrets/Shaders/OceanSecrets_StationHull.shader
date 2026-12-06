Shader "OceanSecrets/StationHull"
{
    // Weathered station hull for URP: box-projected metal plates (no UVs needed), rust streaks, algae on the lower
    // walls and barnacle clusters. Weathering only appears on faces that point away from the station centre,
    // so the same material stays clean on the dry inside.
    Properties
    {
        [NoScaleOffset] _MetalMap ("Plate Albedo", 2D) = "white" {}
        [NoScaleOffset] [Normal] _MetalNormal ("Plate Normal", 2D) = "bump" {}
        [NoScaleOffset] _MetalMetallic ("Plate Metalness", 2D) = "white" {}
        [NoScaleOffset] _MetalRoughness ("Plate Roughness", 2D) = "gray" {}
        [NoScaleOffset] _RustMap ("Rust Albedo", 2D) = "white" {}
        [NoScaleOffset] _AlgaeMap ("Algae Albedo", 2D) = "white" {}
        _Tint ("Paint Tint", Color) = (1, 1, 1, 1)
        _Tile ("Plate Tile Size (m)", Float) = 3
        _NormalStrength ("Normal Strength", Range(0, 2)) = 1
        _Metallic ("Metallic", Range(0, 1)) = 0.5
        _Smoothness ("Smoothness", Range(0, 1)) = 0.45
        _RustTint ("Rust Tint", Color) = (1, 1, 1, 1)
        _RustAmount ("Rust Amount", Range(0, 1)) = 0.45
        _AlgaeTint ("Algae Tint", Color) = (0.75, 0.95, 0.7, 1)
        _AlgaeHeight ("Algae Height Above Base (m)", Float) = 1.6
        _BarnacleAmount ("Barnacle Amount", Range(0, 1)) = 0.5
        _StationCenter ("Station Centre (world, y = hull base)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint, _RustTint, _AlgaeTint;
            float4 _StationCenter;
            float _Tile, _NormalStrength, _Metallic, _Smoothness, _RustAmount, _AlgaeHeight, _BarnacleAmount;
        CBUFFER_END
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

            TEXTURE2D(_MetalMap); SAMPLER(sampler_MetalMap);
            TEXTURE2D(_MetalNormal); TEXTURE2D(_MetalMetallic); TEXTURE2D(_MetalRoughness);
            TEXTURE2D(_RustMap); TEXTURE2D(_AlgaeMap);

            void OceanSurface(float3 positionWS, float3 normalWS, out SurfaceData surface, out float3 shadingNormalWS);
            #include "OceanSecrets_PBRCommon.hlsl"

            // one planar projection along the dominant axis of the face (cheaper than full triplanar)
            float2 BoxProject(float3 p, float3 axis)
            {
                return axis.x > 0.5 ? p.zy : (axis.y > 0.5 ? p.xz : p.xy);
            }

            void OceanSurface(float3 positionWS, float3 normalWS, out SurfaceData surface, out float3 shadingNormalWS)
            {
                float3 a = abs(normalWS);
                float3 axis = a.x >= a.y && a.x >= a.z ? float3(1, 0, 0) : (a.y >= a.z ? float3(0, 1, 0) : float3(0, 0, 1));
                float2 plane = BoxProject(positionWS, axis);
                float2 dx = BoxProject(ddx(positionWS), axis), dy = BoxProject(ddy(positionWS), axis);
                float2 uv = plane / _Tile;

                #define HULL_SAMPLE(tex, coord, size) SAMPLE_TEXTURE2D_GRAD(tex, sampler_MetalMap, coord, dx / (size), dy / (size))

                float3 albedo = HULL_SAMPLE(_MetalMap, uv, _Tile).rgb * _Tint.rgb;
                float metallic = HULL_SAMPLE(_MetalMetallic, uv, _Tile).r * _Metallic;
                float smoothness = (1.0 - HULL_SAMPLE(_MetalRoughness, uv, _Tile).r) * _Smoothness * 2.0;

                float3 tn = UnpackNormalScale(HULL_SAMPLE(_MetalNormal, uv, _Tile), _NormalStrength);
                float3 n = normalWS;
                if (axis.x > 0.5)      shadingNormalWS = float3(tn.xy + n.zy, abs(tn.z) * n.x).zyx;
                else if (axis.y > 0.5) shadingNormalWS = float3(tn.xy + n.xz, abs(tn.z) * n.y).xzy;
                else                   shadingNormalWS = float3(tn.xy + n.xy, abs(tn.z) * n.z);

                // outside faces only: walls looking away from the centre, plus the tops of roofs
                float2 outward = positionWS.xz - _StationCenter.xz;
                float exposed = saturate(max(dot(n.xz, outward / max(length(outward), 0.001)) * 4.0, (n.y - 0.7) * 3.0));
                float height = positionWS.y - _StationCenter.y;

                // rust: vertical streaks (noise stretched downwards) plus a few blotches
                float along = axis.x > 0.5 ? positionWS.z : positionWS.x;
                float streak = OceanNoise(float2(along * 2.3, positionWS.y * 0.22)) * OceanNoise(float2(along * 0.45, positionWS.y * 0.6) + 17.0);
                float blotch = OceanNoise(plane * 0.9 + 5.0) * OceanNoise(plane * 3.7);
                float rust = smoothstep(0.62 - _RustAmount * 0.45, 0.78 - _RustAmount * 0.4, streak + blotch * 0.6) * exposed;
                float3 rustColor = HULL_SAMPLE(_RustMap, plane / (_Tile * 0.8), _Tile * 0.8).rgb * _RustTint.rgb;
                albedo = lerp(albedo, rustColor, rust);

                // algae: thick at the base, ragged upper edge
                float ragged = OceanNoise(plane * 1.4) * 0.8 + OceanNoise(plane * 5.0) * 0.35;
                float algae = saturate((1.0 - height / max(_AlgaeHeight, 0.01) + ragged - 0.75) * 2.5) * exposed;
                float3 algaeColor = HULL_SAMPLE(_AlgaeMap, plane / 1.5, 1.5).rgb * _AlgaeTint.rgb;
                albedo = lerp(albedo, algaeColor, algae);

                // barnacles: small raised rings on a jittered grid, in clusters low on the hull
                float2 cell = plane * 11.0;
                float2 id = floor(cell);
                float2 centre = 0.3 + 0.4 * float2(OceanHash(id), OceanHash(id + 31.7));
                float2 offset = frac(cell) - centre;
                float radius = 0.14 + 0.16 * OceanHash(id + 7.3);
                float cluster = smoothstep(0.62, 0.8, OceanNoise(plane * 1.1 + 40.0)) * saturate(1.0 - (height - _AlgaeHeight) / _AlgaeHeight);
                float present = step(OceanHash(id + 3.1), cluster * _BarnacleAmount * 1.6) * exposed;
                float r = length(offset) / radius;
                float pixel = saturate(1.5 - max(length(dx), length(dy)) * 40.0);        // fade out before they shimmer
                float barnacle = present * pixel * saturate((1.0 - r) * 5.0);
                float3 shell = lerp(float3(0.10, 0.09, 0.07), float3(0.42, 0.40, 0.33), smoothstep(0.2, 0.7, r));
                albedo = lerp(albedo, shell, barnacle);
                float3 bumpDir = axis.x > 0.5 ? float3(0, offset.y, offset.x) : (axis.y > 0.5 ? float3(offset.x, 0, offset.y) : float3(offset.x, offset.y, 0));
                shadingNormalWS = normalize(shadingNormalWS) + bumpDir / radius * barnacle * 0.8;

                float grown = saturate(rust + algae + barnacle);
                surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = lerp(metallic, 0.05, grown);
                surface.smoothness = saturate(lerp(smoothness, 0.15, grown));
                surface.occlusion = 1.0 - 0.25 * algae * saturate(1.0 - height);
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
