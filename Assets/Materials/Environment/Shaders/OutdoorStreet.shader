// Houses, awnings, cobblestones, tables: one texture atlas for everything.
// Atlas alpha * vertex alpha = the parts that glow in the evening (windows, street lamps).
Shader "LittleBloom/Outdoor Street"
{
    Properties
    {
        _MainTex ("Atlas (alpha = glow)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "OutdoorCommon.cginc"
            sampler2D _MainTex;

            OutdoorV2F vert(OutdoorInput v) { return OutdoorVertex(v, v.vertex.xyz); }

            float4 frag(OutdoorV2F i) : SV_Target
            {
                float4 tex = tex2D(_MainTex, i.uv);
                float3 n = normalize(i.normal);
                float3 c = OutdoorLighting(tex.rgb * i.color.rgb, n, saturate(dot(n, -_OutdoorSunDir)));
                c += tex.a * i.color.a * _OutdoorGlow * float3(1, 0.60, 0.24) * (tex.rgb * 1.1 + 0.12);
                return float4(OutdoorHaze(c, i.world), 1);
            }
            ENDCG
        }
    }
}
