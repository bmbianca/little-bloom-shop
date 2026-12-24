// Petals that fall from the blossoming tree. They move only here, in the shader.
// In the mesh: uv = corner of the petal, vertex alpha = half size.
Shader "LittleBloom/Outdoor Petals"
{
    Properties
    {
        _Height ("Fall height (meters)", Float) = 3.8
        _Speed ("Fall speed", Float) = 0.28
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "OutdoorCommon.cginc"
            float _Height;
            float _Speed;

            OutdoorV2F vert(OutdoorInput v)
            {
                float2 corner = (v.uv - 0.5) * 2 * v.color.a;
                float3 center = v.vertex.xyz - float3(corner, 0);
                float k = frac(floor(center.x * 50) * 0.731 + floor(center.z * 50) * 0.377);   // different for every petal
                float t = _Time.y;
                float fall = center.y - t * _Speed * (1 + 0.7 * k);
                center.y = fall - floor(fall / _Height) * _Height;
                center.x += sin(t * 0.9 + k * 40) * 0.25;
                center.z += cos(t * 0.7 + k * 30) * 0.2;

                float a = t * (1 + k * 2) + k * 50;
                float3 right = float3(cos(a), 0.3 * sin(a), sin(a));
                float3 up = normalize(float3(-sin(a) * 0.4, 1, 0.5 * cos(a * 1.3)));
                return OutdoorVertex(v, center + right * corner.x + up * corner.y);
            }

            float4 frag(OutdoorV2F i) : SV_Target
            {
                clip(0.5 - length((i.uv - 0.5) * float2(1, 1.6)));
                float3 c = i.color.rgb * (_OutdoorLight + _OutdoorSunColor * 0.45);
                return float4(OutdoorHaze(c, i.world), 1);
            }
            ENDCG
        }
    }
}
