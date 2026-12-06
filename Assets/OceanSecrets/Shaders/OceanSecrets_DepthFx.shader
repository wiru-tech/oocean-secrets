Shader "OceanSecrets/DepthFx"
{
    // One screen-filling triangle, drawn after the solid world and before the transparent things:
    //  - depth fog whose colour follows world height: teal towards the surface, dark blue down at the seabed
    //  - god rays: soft shafts that converge towards the sun, added on top (screen space, no volumes, no textures)
    Properties
    {
        _Teal ("Near Surface Colour", Color) = (0.07, 0.43, 0.5, 1)
        _Deep ("Seabed Colour", Color) = (0.012, 0.095, 0.2, 1)
        _Density ("Fog Density", Range(0, 0.1)) = 0.026
        _Clear ("Clear Distance (m)", Float) = 6
        _MaxAmount ("Strongest Fog", Range(0, 1)) = 0.72
        _BottomY ("Seabed Height (world Y)", Float) = -2
        _TopY ("Teal Height (world Y)", Float) = 22
        _RayColor ("Ray Colour", Color) = (0.45, 0.85, 0.9, 1)
        _RayStrength ("Ray Strength", Range(0, 1)) = 0.2
        _WaterY ("Water Surface (world Y)", Float) = 30
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-100" }
        Pass
        {
            Name "DepthFx"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha       // fog replaces by alpha, rays are purely added
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Teal, _Deep, _RayColor;
                float _Density, _Clear, _MaxAmount, _BottomY, _TopY, _RayStrength, _WaterY;
            CBUFFER_END
            // set every frame by UnderwaterDepthFx
            float4 _OceanSunDirection;     // towards the sun
            float _OceanRayFade;           // 0 under a roof

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = float4(input.positionOS.xy, 0.5, 1.0);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw = SampleSceneDepth(uv);
                float eyeDepth = LinearEyeDepth(raw, _ZBufferParams);
            #if !UNITY_REVERSED_Z
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
                float3 world = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 ray = world - _WorldSpaceCameraPos;
                float distanceToPoint = length(ray);
                float3 d = ray / max(distanceToPoint, 0.001);
                if (eyeDepth > _ProjectionParams.z * 0.98) distanceToPoint = 90.0;     // open water
                distanceToPoint = min(distanceToPoint, 90.0);
                if (d.y > 0.001) distanceToPoint = min(distanceToPoint, max(_WaterY - _WorldSpaceCameraPos.y, 0.0) / d.y);   // the water ends at the surface

                // fog colour by the height of what is seen; looking up is always towards teal
                float height = _WorldSpaceCameraPos.y + d.y * distanceToPoint;
                float up = max(saturate((height - _BottomY) / max(_TopY - _BottomY, 0.1)), saturate(d.y * 1.7 + 0.12));
                float3 fogColour = lerp(_Deep.rgb, _Teal.rgb, smoothstep(0.0, 1.0, up));
                float fog = (1.0 - exp(-max(distanceToPoint - _Clear, 0.0) * _Density)) * _MaxAmount;

                // god rays: waves of brightness around the axis that points at the sun
                float3 sun = normalize(_OceanSunDirection.xyz + float3(0.0, 1e-4, 0.0));
                float3 t1 = normalize(cross(sun, float3(0.0, 0.0, 1.0)));
                float3 t2 = cross(sun, t1);
                float angle = atan2(dot(d, t2), dot(d, t1));
                float time = _Time.y;
                float wide = sin(angle * 11.0 + time * 0.21 + 2.1 * sin(angle * 4.0 - time * 0.13));
                float thin = sin(angle * 29.0 - time * 0.34 + 1.7 * sin(angle * 7.0 + time * 0.17));
                float shafts = pow(saturate(wide * 0.5 + 0.5), 3.0) * 0.75 + pow(saturate(thin * 0.5 + 0.5), 6.0) * 0.55;
                shafts *= 0.72 + 0.28 * sin(angle * 5.0 + time * 0.7);
                float facing = dot(d, sun);
                float cone = lerp(0.4, 1.0, smoothstep(-0.3, 0.9, facing)) * saturate((1.0 - facing) * 12.0 + 0.15);
                float thickness = saturate((distanceToPoint - 2.0) / 22.0);       // more water, more visible shaft
                float depthBelow = saturate(1.0 - (_WaterY - _WorldSpaceCameraPos.y) / 55.0);
                float rays = shafts * cone * thickness * saturate(d.y + 0.8) * (0.45 + depthBelow) * _RayStrength * _OceanRayFade;
                float glow = pow(saturate(facing), 5.0) * thickness * 0.35 * _RayStrength * _OceanRayFade;

                float dither = (frac(sin(dot(i.positionCS.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5) / 255.0;
                return half4(fogColour * fog + _RayColor.rgb * (rays + glow) + dither, fog);
            }
            ENDHLSL
        }
    }
}
