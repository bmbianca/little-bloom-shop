// Shared by all the shaders of the scenery seen through the shop windows.
// The scenery has its own simple light (no Unity lights, no shadows), so it stays cheap.
// The _Outdoor... colors are sent by OutdoorAmbience.cs and follow the time of the day.
#ifndef OUTDOOR_COMMON_INCLUDED
#define OUTDOOR_COMMON_INCLUDED
#include "UnityCG.cginc"

float3 _OutdoorSunDir;      // where the light goes
float3 _OutdoorSunColor;
float3 _OutdoorLight;       // light from the sky
float3 _OutdoorBounce;      // light from the ground
float3 _OutdoorSkyTop;
float3 _OutdoorSkyHorizon;
float4 _OutdoorFog;         // rgb = color of the haze, a = how thick
float _OutdoorGlow;         // windows and street lamps, 0 = off
float _OutdoorNight;        // 0 = day, 1 = night

struct OutdoorInput
{
    float4 vertex : POSITION;
    float3 normal : NORMAL;
    float2 uv : TEXCOORD0;
    float4 color : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct OutdoorV2F
{
    float4 pos : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 world : TEXCOORD1;
    float3 normal : TEXCOORD2;
    float4 color : COLOR;
    UNITY_VERTEX_OUTPUT_STEREO
};

// p = position in the space of the mesh
OutdoorV2F OutdoorVertex(OutdoorInput v, float3 p)
{
    OutdoorV2F o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(OutdoorV2F, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.world = mul(unity_ObjectToWorld, float4(p, 1)).xyz;
    o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1));
    o.normal = UnityObjectToWorldNormal(v.normal);
    o.uv = v.uv;
    o.color = v.color;
    return o;
}

float3 OutdoorHaze(float3 color, float3 world)
{
    float haze = 1 - exp(-max(0, distance(world, _WorldSpaceCameraPos) - 10) * _OutdoorFog.a);
    return lerp(color, _OutdoorFog.rgb, haze);
}

float3 OutdoorLighting(float3 albedo, float3 normal, float sun)
{
    return albedo * (lerp(_OutdoorBounce, _OutdoorLight, normal.y * 0.5 + 0.5) + _OutdoorSunColor * sun);
}

// small smooth noise, for clouds and ripples
float OutdoorHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float OutdoorNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(OutdoorHash(i), OutdoorHash(i + float2(1, 0)), f.x),
                lerp(OutdoorHash(i + float2(0, 1)), OutdoorHash(i + float2(1, 1)), f.x), f.y);
}
#endif
