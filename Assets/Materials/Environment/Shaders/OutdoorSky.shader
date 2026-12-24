// The sky: color of the hour, sun, soft clouds, and at night the moon and stars.
Shader "LittleBloom/Outdoor Sky"
{
    Properties
    {
        _MoonDir ("Direction to the moon", Vector) = (0.33, 0.40, 0.86, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "OutdoorCommon.cginc"
            float4 _MoonDir;

            struct skyIn { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct skyV2F { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            skyV2F vert(skyIn v)
            {
                skyV2F o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(skyV2F, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float4 frag(skyV2F i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float night = _OutdoorNight * step(0, d.y);   // no moon and stars below the horizon
                d.y = abs(d.y);
                float day = 1 - _OutdoorNight;
                float3 c = lerp(_OutdoorSkyHorizon, _OutdoorSkyTop, pow(saturate(d.y * 1.5), 0.6));

                float s = saturate(dot(d, -_OutdoorSunDir));
                c += _OutdoorSunColor * day * (pow(s, 8) * 0.16 + pow(s, 90) * 0.35 + smoothstep(0.9992, 0.9996, s) * 3);

                float2 p = d.xz / (d.y + 0.18);
                float cloud = OutdoorNoise(p * 1.3 + _Time.y * 0.006) * 0.55
                            + OutdoorNoise(p * 2.9 + 7 + _Time.y * 0.01) * 0.30
                            + OutdoorNoise(p * 6.3) * 0.15;
                cloud = smoothstep(0.50, 0.78, cloud) * saturate(d.y * 5);
                c = lerp(c, _OutdoorSkyHorizon * 0.65 + _OutdoorSunColor * 0.30 * day + _OutdoorLight * 0.25, cloud * 0.75);

                float m = saturate(dot(d, normalize(_MoonDir.xyz)));
                c += night * (smoothstep(0.99955, 0.9997, m) * float3(0.9, 0.9, 0.8) + pow(m, 300) * float3(0.10, 0.12, 0.17));

                float2 g = float2(atan2(d.x, d.z) * 60, d.y * 70);
                float2 id = floor(g);
                float h = OutdoorHash(id);
                float2 f = frac(g) - 0.5 - (float2(OutdoorHash(id + 3), OutdoorHash(id + 9)) - 0.5) * 0.6;
                c += night * step(0.86, h) * smoothstep(0.10, 0.02, length(f)) * (0.4 + 0.6 * h) * (1 - cloud) * smoothstep(0.05, 0.3, d.y);
                return float4(c, 1);
            }
            ENDCG
        }
    }
}
