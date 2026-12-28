// Soft glow around a small light bulb. The four corners of each quad sit almost in the middle of the bulb,
// here they open towards the camera, so the glow is round from every side.
Shader "LittleBloom/BulbGlow"
{
    Properties
    {
        _MainTex ("Glow Texture", 2D) = "white" {}
        _TintColor ("Tint", Color) = (1, 0.62, 0.25, 0.35)
        _Size ("Size (m)", Float) = 0.035
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _TintColor;
            float _Size;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 middle = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 toCamera = normalize(_WorldSpaceCameraPos - middle);
                float3 right = normalize(cross(float3(0, 1, 0), toCamera) + float3(0.0001, 0, 0));
                float3 up = cross(toCamera, right);
                float2 corner = (v.uv - 0.5) * _Size;
                float3 world = middle + right * corner.x + up * corner.y + toCamera * 0.01;

                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 glow = tex2D(_MainTex, i.uv);
                return fixed4(_TintColor.rgb * glow.rgb * 2, _TintColor.a * glow.a);
            }
            ENDCG
        }
    }
}
