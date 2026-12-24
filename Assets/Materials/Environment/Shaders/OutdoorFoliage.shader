// Blossoms, leaves and flowers: flat cards that move a little in the wind.
Shader "LittleBloom/Outdoor Foliage"
{
    Properties
    {
        _MainTex ("Leaves (alpha = shape)", 2D) = "white" {}
        _Cutoff ("Cutoff", Range(0, 1)) = 0.45
        _Wind ("Wind (meters)", Range(0, 0.3)) = 0.05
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
            #pragma target 3.0
            #include "OutdoorCommon.cginc"
            sampler2D _MainTex;
            float _Cutoff;
            float _Wind;

            OutdoorV2F vert(OutdoorInput v)
            {
                float3 p = v.vertex.xyz;
                float s = v.color.a * _Wind;
                p.x += sin(_Time.y * 1.3 + p.x * 0.9 + p.z * 0.7) * s;
                p.y += sin(_Time.y * 1.7 + p.x * 1.3) * s * 0.6;
                return OutdoorVertex(v, p);
            }

            float4 frag(OutdoorV2F i) : SV_Target
            {
                float4 tex = tex2D(_MainTex, i.uv);
                // cards seen from the side disappear, so they don't look like thin lines
                float3 card = normalize(cross(ddx(i.world), ddy(i.world)));
                float facing = abs(dot(card, normalize(_WorldSpaceCameraPos - i.world)));
                clip(tex.a - _Cutoff - 0.45 * (1 - smoothstep(0.08, 0.34, facing)));

                float3 n = normalize(i.normal);
                float sun = saturate(dot(n, -_OutdoorSunDir) * 0.55 + 0.45);   // the sun goes through the petals
                float3 c = OutdoorLighting(tex.rgb * i.color.rgb, n, sun);
                return float4(OutdoorHaze(c, i.world), 1);
            }
            ENDCG
        }
    }
}
