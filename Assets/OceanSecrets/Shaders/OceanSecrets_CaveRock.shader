Shader "OceanSecrets/CaveRock"
{
    // Cave rock for URP, projected in world space from three sides so that it needs no UVs: dark rock with a gravel
    // relief, moss on upward faces and silt settled on flat ground. Kept matte (wet look only as a faint sheen).
    Properties
    {
        [NoScaleOffset] _RockMap ("Rock Albedo", 2D) = "gray" {}
        [NoScaleOffset] [Normal] _RockNormal ("Rock Relief", 2D) = "bump" {}
        [NoScaleOffset] _MossMap ("Moss Albedo", 2D) = "gray" {}
        [NoScaleOffset] _SiltMap ("Silt Albedo", 2D) = "gray" {}
        _Tint ("Rock Tint", Color) = (1, 1, 1, 1)
        _MossTint ("Moss Tint", Color) = (0.7, 0.9, 0.6, 1)
        _SiltTint ("Silt Tint", Color) = (1, 1, 1, 1)
        _Tile ("Rock Tile Size (m)", Float) = 3
        _NormalStrength ("Relief Strength", Range(0, 2)) = 1
        _MossAmount ("Moss", Range(0, 1)) = 0.5
        _SiltAmount ("Silt On Flat Ground", Range(0, 1)) = 0.35
        _Smoothness ("Smoothness", Range(0, 0.4)) = 0.15
        _Wet ("Wet Sheen", Range(0, 1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint, _MossTint, _SiltTint;
            float _Tile, _NormalStrength, _MossAmount, _SiltAmount, _Smoothness, _Wet;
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

            TEXTURE2D(_RockMap); SAMPLER(sampler_RockMap);
            TEXTURE2D(_RockNormal); TEXTURE2D(_MossMap); TEXTURE2D(_SiltMap);

            void OceanSurface(float3 positionWS, float3 normalWS, out SurfaceData surface, out float3 shadingNormalWS);
            #include "OceanSecrets_PBRCommon.hlsl"

            void OceanSurface(float3 positionWS, float3 normalWS, out SurfaceData surface, out float3 shadingNormalWS)
            {
                float3 n = normalWS;
                float3 w = pow(abs(n), 4.0);
                w /= max(w.x + w.y + w.z, 0.001);
                float2 uvX = positionWS.zy / _Tile, uvY = positionWS.xz / _Tile, uvZ = positionWS.xy / _Tile;

                // rock colour from three sides; a second, larger copy breaks up the repetition
                float3 rock = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uvX).rgb * w.x
                            + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uvY).rgb * w.y
                            + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uvZ).rgb * w.z;
                float3 rockBig = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, positionWS.xz * 0.17 + positionWS.y * 0.11).rgb;
                float broad = OceanNoise(positionWS.xz / 7.0 + positionWS.y / 9.0);
                float3 albedo = lerp(rock, rockBig, 0.3) * _Tint.rgb * (0.75 + 0.5 * broad);

                // relief from the dominant side only
                float3 tn;
                if (w.y >= w.x && w.y >= w.z)
                {
                    tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockMap, uvY), _NormalStrength);
                    shadingNormalWS = float3(tn.xy + n.xz, abs(tn.z) * n.y).xzy;
                }
                else if (w.x >= w.z)
                {
                    tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockMap, uvX), _NormalStrength);
                    shadingNormalWS = float3(tn.xy + n.zy, abs(tn.z) * n.x).zyx;
                }
                else
                {
                    tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockMap, uvZ), _NormalStrength);
                    shadingNormalWS = float3(tn.xy + n.xy, abs(tn.z) * n.z);
                }

                // moss: on the upper faces, in patches
                float patches = OceanNoise(positionWS.xz / 2.2 + positionWS.y * 0.4) * 0.65 + OceanNoise(positionWS.xz / 0.7) * 0.35;
                float moss = smoothstep(0.42, 0.68, patches + (n.y - 0.4) * 0.9) * saturate(n.y * 2.0 - 0.2) * _MossAmount;
                float3 mossColour = SAMPLE_TEXTURE2D(_MossMap, sampler_RockMap, uvY * 1.3).rgb * _MossTint.rgb;
                albedo = lerp(albedo, mossColour, moss);

                // silt: settles on nearly flat ground
                float flat = smoothstep(0.72, 0.94, n.y) * (0.45 + 0.9 * OceanNoise(positionWS.xz / 1.8)) * _SiltAmount;
                float3 silt = SAMPLE_TEXTURE2D(_SiltMap, sampler_RockMap, uvY * 0.8).rgb * _SiltTint.rgb;
                albedo = lerp(albedo, silt, saturate(flat));

                float sheen = _Wet * smoothstep(0.45, 0.8, OceanNoise(positionWS.xz / 1.1 + positionWS.y)) * 0.25;
                surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = min(_Smoothness + sheen, 0.4) * (1.0 - flat * 0.6);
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
