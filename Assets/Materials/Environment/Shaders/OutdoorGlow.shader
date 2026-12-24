// Soft light around the street lamps and on the ground under them. Off during the day.
// In the mesh: uv = corner of the card, vertex alpha = half size / 4.
Shader "LittleBloom/Outdoor Glow"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-50" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "OutdoorCommon.cginc"

            OutdoorV2F vert(OutdoorInput v)
            {
                OutdoorV2F o = OutdoorVertex(v, v.vertex.xyz);
                if (v.normal.y < 0.5)   // around the lamp: turn to the player
                {
                    float2 corner = (v.uv - 0.5) * 2 * v.color.a * 4;
                    float3 center = mul(unity_ObjectToWorld, float4(v.vertex.xyz - float3(corner, 0), 1)).xyz;
                    float3 toEye = normalize(_WorldSpaceCameraPos - center);
                    float3 right = normalize(cross(toEye, float3(0, 1, 0)));
                    float3 up = cross(right, toEye);
                    o.world = center + right * corner.x + up * corner.y + toEye * 0.25;
                    o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1));
                }
                return o;
            }

            float4 frag(OutdoorV2F i) : SV_Target
            {
                float a = saturate(1 - length(i.uv - 0.5) * 2);
                a = i.normal.y > 0.5 ? a * a : a * a * a;
                return float4(i.color.rgb * a * _OutdoorGlow, 1);
            }
            ENDCG
        }
    }
}
