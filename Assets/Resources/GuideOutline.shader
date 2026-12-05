// Glow for the Next-Step Guide. Two things stacked:
//  1) a soft colored aura: the mesh drawn many times, each a little bigger (back faces),
//     piling up near the object and fading out smoothly. Warm gold -> amber.
//  2) a bright rim on the object's own silhouette (front faces, Fresnel), so the edge
//     glows like real light catching it.
// A slow brightness wave breathes through it. In Resources so builds include it.
Shader "LittleBloom/GuideOutline"
{
    Properties
    {
        _Color ("Inner / rim color", Color) = (1, 0.97, 0.78, 1)
        _ColorMid ("Middle color", Color) = (1, 0.80, 0.38, 1)
        _ColorOuter ("Outer color", Color) = (1, 0.62, 0.30, 1)
        _Width ("Inner width (meters)", Float) = 0.006
        _Intensity ("Intensity", Float) = 1
        _RimPower ("Rim sharpness", Float) = 2.4
    }
    CGINCLUDE
    #include "UnityCG.cginc"

    fixed4 _Color;
    fixed4 _ColorMid;
    fixed4 _ColorOuter;
    float _Width;
    float _Intensity;
    float _RimPower;

    struct appdata
    {
        float4 vertex : POSITION;
        float3 normal : NORMAL;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct v2f
    {
        float4 pos : SV_POSITION;
        UNITY_VERTEX_OUTPUT_STEREO
    };

    v2f grow (appdata v, float widthMultiplier)
    {
        v2f o;
        UNITY_SETUP_INSTANCE_ID(v);
        UNITY_INITIALIZE_OUTPUT(v2f, o);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
        float3 worldNormal = normalize(UnityObjectToWorldNormal(v.normal));
        worldPos += worldNormal * (_Width * widthMultiplier);
        o.pos = UnityWorldToClipPos(worldPos);
        return o;
    }

    float breathe (float phase) { return 0.82 + 0.18 * sin(_Time.y * 2.2 - phase); }

    // t: 0 inner color, 1 outer color
    fixed3 ramp (float t)
    {
        return t < 0.5 ? lerp(_Color.rgb, _ColorMid.rgb, t * 2.0)
                       : lerp(_ColorMid.rgb, _ColorOuter.rgb, (t - 0.5) * 2.0);
    }

    fixed4 shadeHalo (float t, float a, float phase)
    {
        float tt = saturate(t + 0.06 * sin(_Time.y * 1.3));
        return fixed4(ramp(tt), saturate(_Color.a * a * breathe(phase) * _Intensity));
    }

    #define LAYER(ID, WIDTH, T, ALPHA, PHASE) \
        v2f vert##ID (appdata v) { return grow(v, WIDTH); } \
        fixed4 frag##ID (v2f i) : SV_Target { return shadeHalo(T, ALPHA, PHASE); }

    LAYER(15, 9.500, 1.000, 0.012, 3.50)
    LAYER(14, 8.664, 0.933, 0.017, 3.27)
    LAYER(13, 7.858, 0.867, 0.024, 3.03)
    LAYER(12, 7.082, 0.800, 0.033, 2.80)
    LAYER(11, 6.338, 0.733, 0.042, 2.57)
    LAYER(10, 5.627, 0.667, 0.053, 2.33)
    LAYER(9, 4.950, 0.600, 0.064, 2.10)
    LAYER(8, 4.311, 0.533, 0.075, 1.87)
    LAYER(7, 3.710, 0.467, 0.087, 1.63)
    LAYER(6, 3.150, 0.400, 0.100, 1.40)
    LAYER(5, 2.636, 0.333, 0.112, 1.17)
    LAYER(4, 2.171, 0.267, 0.126, 0.93)
    LAYER(3, 1.760, 0.200, 0.139, 0.70)
    LAYER(2, 1.414, 0.133, 0.153, 0.47)
    LAYER(1, 1.146, 0.067, 0.167, 0.23)
    LAYER(0, 1.000, 0.000, 0.182, 0.00)

    // ---- rim on the object's own silhouette ----
    struct appdataRim
    {
        float4 vertex : POSITION;
        float3 normal : NORMAL;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };
    struct v2fRim
    {
        float4 pos : SV_POSITION;
        float3 worldNormal : TEXCOORD0;
        float3 worldView : TEXCOORD1;
        UNITY_VERTEX_OUTPUT_STEREO
    };
    v2fRim vertRim (appdataRim v)
    {
        v2fRim o;
        UNITY_SETUP_INSTANCE_ID(v);
        UNITY_INITIALIZE_OUTPUT(v2fRim, o);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
        o.worldNormal = normalize(UnityObjectToWorldNormal(v.normal));
        worldPos += o.worldNormal * (_Width * 0.2);   // just outside the surface, no z-fight
        o.worldView = normalize(_WorldSpaceCameraPos - worldPos);
        o.pos = UnityWorldToClipPos(worldPos);
        return o;
    }
    fixed4 fragRim (v2fRim i) : SV_Target
    {
        float f = pow(1.0 - saturate(dot(normalize(i.worldView), normalize(i.worldNormal))), _RimPower);
        fixed3 col = lerp(_ColorMid.rgb, _Color.rgb, f);
        float a = f * _Color.a * _Intensity * breathe(0.0);
        return fixed4(col, saturate(a));
    }
    ENDCG

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

        // soft aura (back faces, normal transparency)
        Cull Front
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass { Name "H15" CGPROGRAM
            #pragma vertex vert15
            #pragma fragment frag15
            #pragma multi_compile_instancing
        ENDCG }
        Pass { Name "H14" CGPROGRAM
            #pragma vertex vert14
            #pragma fragment frag14
            #pragma multi_compile_instancing
        ENDCG }
        Pass { Name "H13" CGPROGRAM
            #pragma vertex vert13
            #pragma fragment frag13
            #pragma multi_compile_instancing
        ENDCG }
        Pass { Name "H12" CGPROGRAM
            #pragma vertex vert12
            #pragma fragment frag12
            #pragma multi_compile_instancing
        ENDCG }
        Pass { Name "H11" CGPROGRAM
            #pragma vertex vert11
            #pragma fragment frag11
            #pragma multi_compile_instancing
        ENDCG }
        Pass { Name "H10" CGPROGRAM
            #pragma vertex vert10
            #pragma fragment frag10
            #pragma multi_compile_instancing
        ENDCG }
        Pass { Name "H9" CGPROGRAM
            #pragma vertex vert9
            #pragma fragment frag9
            #pragma multi_compile_instancing
        ENDCG }
        Pass { Name "H8" CGPROGRAM
            #pragma vertex vert8
            #pragma fragment frag8
            #pragma multi_compile_instancing
        ENDCG }
        Pass { Name "H7" CGPROGRAM
            #pragma vertex vert7
            #pragma fragment frag7
            #pragma multi_compile_instancing
        ENDCG }
        Pass { Name "H6" CGPROGRAM
            #pragma vertex vert6
            #pragma fragment frag6
            #pragma multi_compile_instancing
        ENDCG }
        Pass { Name "H5" CGPROGRAM
            #pragma vertex vert5
            #pragma fragment frag5
            #pragma multi_compile_instancing
        ENDCG }
        Pass { Name "H4" CGPROGRAM
            #pragma vertex vert4
            #pragma fragment frag4
            #pragma multi_compile_instancing
        ENDCG }
        Pass { Name "H3" CGPROGRAM
            #pragma vertex vert3
            #pragma fragment frag3
            #pragma multi_compile_instancing
        ENDCG }
        Pass { Name "H2" CGPROGRAM
            #pragma vertex vert2
            #pragma fragment frag2
            #pragma multi_compile_instancing
        ENDCG }
        Pass { Name "H1" CGPROGRAM
            #pragma vertex vert1
            #pragma fragment frag1
            #pragma multi_compile_instancing
        ENDCG }
        Pass { Name "H0" CGPROGRAM
            #pragma vertex vert0
            #pragma fragment frag0
            #pragma multi_compile_instancing
        ENDCG }

        // bright rim on the silhouette (front faces, additive)
        Pass
        {
            Name "RIM"
            Cull Back
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha One
            CGPROGRAM
            #pragma vertex vertRim
            #pragma fragment fragRim
            #pragma multi_compile_instancing
            ENDCG
        }
    }
    Fallback Off
}
