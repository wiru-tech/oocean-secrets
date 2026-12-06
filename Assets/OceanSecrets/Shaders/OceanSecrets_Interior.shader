Shader "OceanSecrets/Interior"
{
    // Station interior surfaces for URP, box-projected in world space. One shader, features switched by strength:
    // scuff marks and edge grime (floors), panel seams with dirt along floor / ceiling (walls), oil and heat stains
    // (generator room) and a fake mirror reflection of up to three wall screens (control room floor).
    Properties
    {
        [NoScaleOffset] _BaseMap ("Albedo", 2D) = "white" {}
        [NoScaleOffset] [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        [NoScaleOffset] _MetalMap ("Metalness", 2D) = "white" {}
        [NoScaleOffset] _RoughMap ("Roughness", 2D) = "gray" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Detail ("Albedo Texture Contrast", Range(0, 1)) = 1
        _Tile ("Tile Size (m)", Float) = 2
        _NormalStrength ("Normal Strength", Range(0, 2)) = 1
        _Metallic ("Metallic", Range(0, 1)) = 0.3
        _Smoothness ("Smoothness", Range(0, 1)) = 0.4

        [Header(Wear)]
        _ScuffAmount ("Scuff Marks", Range(0, 1)) = 0
        _EdgeDirt ("Edge Dirt", Range(0, 1)) = 0
        _DirtColor ("Dirt Colour", Color) = (0.22, 0.19, 0.15, 1)
        _RoomRect ("Floor edges: room xMin zMin xMax zMax", Vector) = (0, 0, 0, 0)
        _FloorY ("Floor Height (world)", Float) = 0.52
        _CeilingY ("Ceiling Height (world)", Float) = 4.22
        _PanelWidth ("Wall Panel Width (m, 0 = none)", Float) = 0

        [Header(Generator room)]
        _OilAmount ("Oil Stains", Range(0, 1)) = 0
        _HeatAmount ("Heat Stains", Range(0, 1)) = 0
        _Heat0 ("Heat source x z radius", Vector) = (0, 0, 0, 0)
        _Heat1 ("Heat source x z radius", Vector) = (0, 0, 0, 0)
        _Heat2 ("Heat source x z radius", Vector) = (0, 0, 0, 0)
        _SootRect ("Walls: sooty area xMin zMin xMax zMax", Vector) = (0, 0, 0, 0)

        [Header(Screen reflections)]
        _ScreenGlow ("Reflection Strength", Range(0, 2)) = 0
        [HDR] _ScreenColor ("Screen Colour", Color) = (0.15, 0.75, 1, 1)
        _Screen0 ("Screen x y z halfWidth", Vector) = (0, 0, 0, 0)
        _Screen1 ("Screen x y z halfWidth", Vector) = (0, 0, 0, 0)
        _Screen2 ("Screen x y z halfWidth", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint, _DirtColor, _ScreenColor;
            float4 _RoomRect, _Heat0, _Heat1, _Heat2, _SootRect, _Screen0, _Screen1, _Screen2;
            float _Tile, _NormalStrength, _Metallic, _Smoothness, _ScuffAmount, _EdgeDirt;
            float _FloorY, _CeilingY, _PanelWidth, _OilAmount, _HeatAmount, _ScreenGlow, _Detail;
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

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); TEXTURE2D(_MetalMap); TEXTURE2D(_RoughMap);

            void OceanSurface(float3 positionWS, float3 normalWS, out SurfaceData surface, out float3 shadingNormalWS);
            #include "OceanSecrets_PBRCommon.hlsl"

            float2 BoxProject(float3 p, float3 axis)
            {
                return axis.x > 0.5 ? p.zy : (axis.y > 0.5 ? p.xz : p.xy);
            }

            // thin scratches: noise stretched along one direction, only inside some worn areas
            float Scratches(float2 p, float angle, float seed)
            {
                float s, c;
                sincos(angle, s, c);
                float2 r = float2(c * p.x - s * p.y, s * p.x + c * p.y);
                float lines = smoothstep(0.78, 0.9, OceanNoise(r * float2(1.7, 38.0) + seed));
                return lines * smoothstep(0.5, 0.75, OceanNoise(p * 0.8 + seed * 3.1));
            }

            float InRect(float2 p, float4 rect)
            {
                float2 inside = step(rect.xy, p) * step(p, rect.zw);
                return inside.x * inside.y;
            }

            // distance-faded heat tint: dark brown core, bronze middle, blue outer ring (tempered steel)
            void Heat(float2 p, float4 source, inout float3 albedo, float amount)
            {
                if (source.z <= 0.0) return;
                float d = distance(p, source.xy) / source.z + (OceanNoise(p * 2.2) - 0.5) * 0.35;
                float weight = saturate((1.15 - d) * 2.5) * amount;
                float3 colour = d < 0.5 ? lerp(float3(0.10, 0.06, 0.04), float3(0.45, 0.28, 0.10), saturate(d * 2.0))
                                        : lerp(float3(0.45, 0.28, 0.10), float3(0.16, 0.22, 0.48), saturate((d - 0.5) * 2.4));
                albedo = lerp(albedo, colour, weight * 0.8);
            }

            // mirror reflection of a rectangular screen on a wall facing -z
            float ScreenReflection(float3 p, float3 reflected, float4 screen)
            {
                if (screen.w <= 0.0 || reflected.z <= 0.01) return 0.0;
                float t = (screen.z - p.z) / reflected.z;
                if (t <= 0.0) return 0.0;
                float2 hit = p.xy + reflected.xy * t;
                float2 outside = abs(hit - screen.xy) - float2(screen.w, screen.w * 0.54);
                float blur = 0.12 + t * 0.07;                      // rough floor: further screens are softer
                return (1.0 - smoothstep(-blur, blur, max(outside.x, outside.y))) / (1.0 + t * 0.12);
            }

            void OceanSurface(float3 positionWS, float3 normalWS, out SurfaceData surface, out float3 shadingNormalWS)
            {
                float3 a = abs(normalWS);
                float3 axis = a.x >= a.y && a.x >= a.z ? float3(1, 0, 0) : (a.y >= a.z ? float3(0, 1, 0) : float3(0, 0, 1));
                float2 plane = BoxProject(positionWS, axis);
                float2 dx = BoxProject(ddx(positionWS), axis), dy = BoxProject(ddy(positionWS), axis);
                float2 uv = plane / _Tile;

                #define ROOM_SAMPLE(tex) SAMPLE_TEXTURE2D_GRAD(tex, sampler_BaseMap, uv, dx / _Tile, dy / _Tile)

                // flatten blotchy textures towards their average (smallest mip) for clean painted surfaces
                float3 average = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, 12).rgb;
                float3 albedo = lerp(average, ROOM_SAMPLE(_BaseMap).rgb, _Detail) * _Tint.rgb;
                float metallic = ROOM_SAMPLE(_MetalMap).r * _Metallic;
                float smoothness = saturate((1.0 - ROOM_SAMPLE(_RoughMap).r) * _Smoothness * 2.0);
                float3 tn = UnpackNormalScale(ROOM_SAMPLE(_BumpMap), _NormalStrength);
                float3 n = normalWS;
                if (axis.x > 0.5)      shadingNormalWS = float3(tn.xy + n.zy, abs(tn.z) * n.x).zyx;
                else if (axis.y > 0.5) shadingNormalWS = float3(tn.xy + n.xz, abs(tn.z) * n.y).xzy;
                else                   shadingNormalWS = float3(tn.xy + n.xy, abs(tn.z) * n.z);

                bool wall = axis.y < 0.5;
                float pixelSize = max(length(dx), length(dy));

                // wall panels: thin seams with grime collecting beside them
                float seamDirt = 0.0;
                if (wall && _PanelWidth > 0.0)
                {
                    float along = axis.x > 0.5 ? positionWS.z : positionWS.x;
                    float toSeam = abs(frac(along / _PanelWidth + 0.5) - 0.5) * _PanelWidth;
                    toSeam = min(toSeam, abs(positionWS.y - (_FloorY + 1.15)));
                    float seam = 1.0 - smoothstep(0.006, 0.006 + pixelSize * 1.5, toSeam);
                    albedo *= 1.0 - 0.45 * seam;
                    seamDirt = (1.0 - smoothstep(0.0, 0.09, toSeam)) * 0.45;
                }

                // grime: walls near floor and ceiling, floors near the walls of their room
                float edge = 0.0;
                if (wall)
                    edge = max(1.0 - saturate((positionWS.y - _FloorY) / 0.7), 1.0 - saturate((_CeilingY - positionWS.y) / 0.35));
                else if (_RoomRect.z > _RoomRect.x)
                {
                    float2 inner = min(positionWS.xz - _RoomRect.xy, _RoomRect.zw - positionWS.xz);
                    edge = 1.0 - saturate(min(inner.x, inner.y) / 0.9);
                }
                float ragged = OceanNoise(plane * 3.1) * 0.7 + OceanNoise(plane * 13.0) * 0.3;
                float dirt = saturate((edge + seamDirt) * (0.35 + ragged * 1.3)) * _EdgeDirt;
                albedo = lerp(albedo, _DirtColor.rgb, dirt);
                smoothness *= 1.0 - dirt * 0.8;
                metallic *= 1.0 - dirt;

                if (_ScuffAmount > 0.0)
                {
                    float scuff = saturate(Scratches(plane, 0.5, 1.0) + Scratches(plane, 2.2, 9.0) + Scratches(plane, -0.9, 23.0));
                    scuff *= _ScuffAmount * saturate(1.5 - pixelSize * 60.0);        // fade out before they shimmer
                    float rubber = smoothstep(0.68, 0.86, OceanNoise(plane * float2(0.9, 2.6) + 61.0));
                    albedo = lerp(albedo, albedo * 1.9 + 0.12, scuff);
                    albedo *= 1.0 - 0.3 * rubber * _ScuffAmount;
                    smoothness *= 1.0 - scuff * 0.7;
                }

                float soot = wall ? InRect(positionWS.xz, _SootRect) : 0.0;
                if (soot > 0.0)
                {
                    float streak = OceanNoise(float2((axis.x > 0.5 ? positionWS.z : positionWS.x) * 2.6, positionWS.y * 0.5));
                    float grime = saturate(streak * ragged * 1.8 - 0.15);
                    albedo *= 1.0 - grime * 0.65;
                    smoothness = lerp(smoothness, 0.65, grime * 0.5);
                }

                if (!wall && _HeatAmount > 0.0)
                {
                    Heat(positionWS.xz, _Heat0, albedo, _HeatAmount);
                    Heat(positionWS.xz, _Heat1, albedo, _HeatAmount);
                    Heat(positionWS.xz, _Heat2, albedo, _HeatAmount);
                }

                if (!wall && _OilAmount > 0.0)
                {
                    float pool = OceanNoise(plane * 0.75 + 11.0) * 0.75 + OceanNoise(plane * 3.3) * 0.25;
                    float oil = smoothstep(0.72 - _OilAmount * 0.25, 0.8 - _OilAmount * 0.2, pool);
                    albedo = lerp(albedo, albedo * 0.18, oil);
                    smoothness = lerp(smoothness, 0.9, oil);
                    metallic = lerp(metallic, 0.2, oil);
                    shadingNormalWS = lerp(shadingNormalWS, n, oil);              // liquid surface is flat
                    float3 sheen = 0.5 + 0.5 * cos(6.283 * (pool * 7.0 + float3(0.0, 0.33, 0.67)));
                    albedo += sheen * 0.035 * oil;
                }

                float3 emission = 0.0;
                if (!wall && _ScreenGlow > 0.0 && n.y > 0.5)
                {
                    float3 view = GetWorldSpaceNormalizeViewDir(positionWS);
                    float3 wobble = float3(OceanNoise(plane * 9.0) - 0.5, 0.0, OceanNoise(plane * 9.0 + 5.0) - 0.5) * 0.035;
                    float3 reflected = reflect(-view, normalize(float3(0, 1, 0) + wobble));
                    float mirror = ScreenReflection(positionWS, reflected, _Screen0)
                                 + ScreenReflection(positionWS, reflected, _Screen1)
                                 + ScreenReflection(positionWS, reflected, _Screen2);
                    float fresnel = 0.25 + 0.75 * pow(1.0 - saturate(view.y), 3.0);
                    emission = _ScreenColor.rgb * mirror * fresnel * _ScreenGlow * (1.0 - dirt);
                }

                surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = metallic;
                surface.smoothness = smoothness;
                surface.emission = emission;
                surface.occlusion = 1.0 - dirt * 0.35;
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
