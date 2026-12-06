Shader "OceanSecrets/Creature"
{
    // Fish, sharks, turtles, crabs and the octopus. Vertex colour carries the base colouring (rgb) and how much of the
    // species pattern applies there (a). The body wiggle is a sine wave that grows towards the tail. Two-sided for fins.
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        [Enum(None,0,Clownfish,1,Angelfish,2,Parrotfish,3,Spots,4,Scutes,5,Gills,6)] _Pattern ("Pattern", Float) = 0
        _ColorA ("Pattern Colour A", Color) = (1, 1, 1, 1)
        _ColorB ("Pattern Colour B", Color) = (0, 0, 0, 1)
        _Length ("Body Length (object space, m)", Float) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.4
        _Metallic ("Metallic", Range(0, 1)) = 0
        _SelfLight ("Colour Kept In Water", Range(0, 1)) = 0.2
        _Iridescence ("Iridescence", Range(0, 2)) = 0

        [Header(Swim wiggle)]
        _Wiggle ("Wiggle Amount (body lengths)", Range(0, 0.3)) = 0
        _WiggleSpeed ("Wiggle Speed", Float) = 8
        _WiggleWave ("Wave Along Body", Float) = 6

        [Toggle] _Billboard ("Flat far-away fish: turn to face the camera", Float) = 0

        [Header(Camouflage)]
        [NoScaleOffset] _CamoMap ("Wall Texture", 2D) = "gray" {}
        _CamoTint ("Wall Tint", Color) = (0.3, 0.25, 0.22, 1)
        _CamoMetallic ("Wall Metallic", Range(0, 1)) = 0
        _CamoSmoothness ("Wall Smoothness", Range(0, 1)) = 0.2
        _Camo ("Camouflage", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint, _ColorA, _ColorB, _CamoTint;
            float _Pattern, _Length, _Smoothness, _Metallic, _SelfLight, _Iridescence;
            float _Wiggle, _WiggleSpeed, _WiggleWave, _Camo, _CamoMetallic, _CamoSmoothness, _Billboard;
        CBUFFER_END

        // vertex offset sideways: sin(time + position along the body) * amount, strongest at the tail
        float3 SwimWiggle(float3 positionOS)
        {
            float along = positionOS.z / max(_Length, 0.01);
            float weight = pow(saturate(0.55 - along), 1.6);
            float size = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
            float phase = frac(size * 97.31) * 6.283;                 // every fish has a slightly different size
            float offset = sin(_Time.y * _WiggleSpeed + along * _WiggleWave + phase) * _Wiggle * _Length * weight;
            return TransformObjectToWorldDir(float3(1, 0, 0), false) * offset;
        }
        // far-away fish are a flat outline: roll it round the body axis so that its face points at the camera
        float3 FaceCamera(float3 positionWS, float3 positionOS)
        {
            if (_Billboard < 0.5) return positionWS;
            float3 axisPoint = TransformObjectToWorld(float3(0, 0, positionOS.z));
            float3 forward = normalize(TransformObjectToWorldDir(float3(0, 0, 1), false));
            float3 up = TransformObjectToWorldDir(float3(0, 1, 0), false);       // keeps the object scale
            float3 turned = cross(forward, _WorldSpaceCameraPos - axisPoint);
            float size = length(turned);
            if (size < 0.001) return positionWS;                                 // seen exactly head-on
            turned *= length(up) / size;
            if (dot(turned, up) < 0.0) turned = -turned;
            return axisPoint + turned * positionOS.y;
        }
        #define OCEAN_VERTEX_COLOR
        #define OCEAN_DEFORM(positionWS, positionOS) positionWS = FaceCamera(positionWS, positionOS) + SwimWiggle(positionOS)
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #define OCEAN_FORWARD_PASS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_CamoMap); SAMPLER(sampler_CamoMap);

            void OceanSurface(float3 positionWS, float3 normalWS, out SurfaceData surface, out float3 shadingNormalWS);
            #include "OceanSecrets_PBRCommon.hlsl"

            float3 Patterned(float3 base, float3 p)
            {
                float z = p.z / _Length, y = p.y / _Length;
                if (_Pattern < 0.5) return base;
                if (_Pattern < 1.5)                                   // clownfish: three white bands edged in black
                {
                    float bend = z - 0.35 * y * y;
                    float d = min(abs(bend - 0.24), min(abs(bend + 0.03), abs(bend + 0.29)));
                    float edge = 1.0 - smoothstep(0.058, 0.064, d);
                    float white = 1.0 - smoothstep(0.04, 0.046, d);
                    return lerp(lerp(base, _ColorB.rgb, edge), _ColorA.rgb, white);
                }
                if (_Pattern < 2.5)                                   // angelfish: curving blue stripes on yellow
                {
                    float s = sin((y + z * z * 0.9 + z * 0.12) * 52.0);
                    float3 c = lerp(base, _ColorA.rgb, smoothstep(0.15, 0.45, s));
                    return lerp(c, _ColorB.rgb, 1.0 - smoothstep(0.018, 0.03, abs(z - 0.27)));
                }
                if (_Pattern < 3.5)                                   // parrotfish: colour patches under large scales
                {
                    float blend = OceanNoise(float2(z * 7.0, y * 9.0 + p.x * 4.0));
                    float3 c = lerp(base, _ColorA.rgb, smoothstep(0.35, 0.65, blend));
                    c = lerp(c, _ColorB.rgb, smoothstep(0.55, 0.8, OceanNoise(float2(z * 4.0 + 5.0, y * 6.0))));
                    float2 s = float2(z * 22.0, y * 26.0);
                    s.x += 0.5 * step(1.0, fmod(abs(s.y), 2.0));
                    float2 f = frac(s) - 0.5;
                    return c * (1.0 - 0.28 * smoothstep(0.3, 0.55, length(f)));
                }
                if (_Pattern < 4.5)                                   // grouper: dark mottling and spots
                {
                    float mottle = OceanNoise(float2(z * 11.0, y * 13.0 + p.x * 9.0));
                    float spots = OceanNoise(float2(z * 38.0, y * 41.0 + p.x * 23.0));
                    return lerp(base, _ColorA.rgb, saturate(smoothstep(0.52, 0.68, mottle) * 0.7 + smoothstep(0.66, 0.76, spots)));
                }
                if (_Pattern < 5.5)                                   // turtle: shell plates with pale seams
                {
                    float2 q = p.xz / _Length * 6.0;
                    float2 cell = floor(q);
                    float first = 8.0, second = 8.0;
                    for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 id = cell + float2(i, j);
                        float d = distance(q, id + 0.25 + 0.5 * float2(OceanHash(id), OceanHash(id + 7.0)));
                        if (d < first) { second = first; first = d; } else second = min(second, d);
                    }
                    float3 plate = lerp(base, _ColorB.rgb, saturate(OceanNoise(q * 3.0) * 1.4 - 0.4) + first * 0.25);
                    return lerp(_ColorA.rgb, plate, smoothstep(0.05, 0.14, second - first));
                }
                // shark: five gill slits behind the head, faint skin mottling
                float slit = 1.0 - smoothstep(0.1, 0.3, abs(sin(z * 190.0)));
                slit *= step(0.14, z) * step(z, 0.23) * step(abs(y - 0.0), 0.05);
                return base * (0.92 + 0.16 * OceanNoise(p.xz * 14.0 + p.y * 9.0)) * (1.0 - slit * 0.6);
            }

            void OceanSurface(float3 positionWS, float3 normalWS, out SurfaceData surface, out float3 shadingNormalWS)
            {
                float3 view = GetWorldSpaceNormalizeViewDir(positionWS);
                float3 n = dot(normalWS, view) < -0.2 ? -normalWS : normalWS;       // back face of a fin
                if (_Billboard > 0.5) n = normalize(view + float3(0.0, 0.6, 0.0));  // lit like a rounded side, not a card
                shadingNormalWS = n;
                float3 p = TransformWorldToObject(positionWS);
                float3 base = oceanVertexColor.rgb * _Tint.rgb;
                float3 albedo = lerp(base, Patterned(base, p), oceanVertexColor.a);

                float glow = _SelfLight;
                if (_Camo > 0.0)
                {
                    float3 w = abs(n);
                    float2 uv = w.y > max(w.x, w.z) ? positionWS.xz : (w.x > w.z ? positionWS.zy : positionWS.xy);
                    float3 wall = SAMPLE_TEXTURE2D(_CamoMap, sampler_CamoMap, uv / 2.0).rgb * _CamoTint.rgb;
                    albedo = lerp(albedo, wall, _Camo);
                    // shade like the flat wall behind (the object's up axis), so the round body stops standing out
                    float3 flat = normalize(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));
                    shadingNormalWS = normalize(lerp(n, flat, _Camo * 0.85));
                    glow *= 1.0 - _Camo;
                }

                float3 emission = albedo * glow;
                if (_Iridescence > 0.0)                               // rainbow rim: view direction against the normal
                {
                    float rim = pow(1.0 - saturate(abs(dot(n, view))), 1.6);
                    float3 rainbow = 0.5 + 0.5 * cos(6.283 * (rim * 1.3 + p.z / _Length * 0.8 + float3(0.0, 0.33, 0.67)));
                    emission += rainbow * rim * _Iridescence * 0.6;
                }

                surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = lerp(_Metallic, _CamoMetallic, _Camo);
                surface.smoothness = lerp(_Smoothness, _CamoSmoothness, _Camo);
                surface.emission = emission;
                surface.occlusion = 1;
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
