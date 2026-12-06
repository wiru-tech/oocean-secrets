// Shared URP lighting, shadow and depth code for the OceanSecrets world-space PBR shaders.
// The including shader declares its UnityPerMaterial CBUFFER first, then includes this file,
// and implements:  void OceanSurface(float3 positionWS, float3 normalWS, out SurfaceData surface, out float3 shadingNormalWS)
#ifndef OCEANSECRETS_PBR_COMMON_INCLUDED
#define OCEANSECRETS_PBR_COMMON_INCLUDED

// optional vertex animation: define OCEAN_DEFORM(positionWS, positionOS) before including this file
#ifndef OCEAN_DEFORM
#define OCEAN_DEFORM(positionWS, positionOS)
#endif

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
#ifdef OCEAN_VERTEX_COLOR
    float4 color : COLOR;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float fogFactor : TEXCOORD2;
#ifdef OCEAN_VERTEX_COLOR
    float4 color : TEXCOORD3;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

Varyings OceanVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    OCEAN_DEFORM(output.positionWS, input.positionOS.xyz);
    output.positionCS = TransformWorldToHClip(output.positionWS);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
#ifdef OCEAN_VERTEX_COLOR
    output.color = input.color;
#endif
    return output;
}

// cheap value noise, used to break up texture repetition and to place growth / rust
float OceanHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float OceanNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(OceanHash(i), OceanHash(i + float2(1, 0)), f.x),
                lerp(OceanHash(i + float2(0, 1)), OceanHash(i + float2(1, 1)), f.x), f.y);
}

#ifdef OCEAN_VERTEX_COLOR
static float4 oceanVertexColor;      // filled before OceanSurface runs
#endif

#ifdef OCEAN_FORWARD_PASS
half4 OceanFragment(Varyings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    SurfaceData surface;
    float3 normalWS;
#ifdef OCEAN_VERTEX_COLOR
    oceanVertexColor = input.color;
#endif
    OceanSurface(input.positionWS, normalize(input.normalWS), surface, normalWS);

    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.positionCS = input.positionCS;
    inputData.normalWS = normalize(normalWS);
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    inputData.bakedGI = SampleSH(inputData.normalWS);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    inputData.shadowMask = half4(1, 1, 1, 1);

    half4 color = UniversalFragmentPBR(inputData, surface);
    color.rgb = MixFog(color.rgb, input.fogFactor);
#ifdef OCEAN_ALPHA_OUTPUT
    return half4(color.rgb, surface.alpha);
#else
    return half4(color.rgb, 1);
#endif
}
#endif

#ifdef OCEAN_SHADOW_PASS
float3 _LightDirection;
float3 _LightPosition;

float4 OceanShadowVertex(Attributes input) : SV_POSITION
{
    UNITY_SETUP_INSTANCE_ID(input);
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    OCEAN_DEFORM(positionWS, input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
        float3 lightDirection = normalize(_LightPosition - positionWS);
    #else
        float3 lightDirection = _LightDirection;
    #endif
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
    return ApplyShadowClamping(positionCS);
}

half4 OceanShadowFragment() : SV_Target { return 0; }
#endif

#ifdef OCEAN_DEPTH_PASS
half4 OceanDepthFragment(Varyings input) : SV_Target { return input.positionCS.z; }
half4 OceanDepthNormalsFragment(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
#endif

#endif
