// BLACKOUT - cheap vertex wind for plants and hanging fabric.
// Vertex only: no extra draw calls, no extra passes, works in the Built-in RP.
// The object pivot must sit at the base of the plant / top edge of the cloth,
// because the bend weight is v.vertex.y / _BendHeight.
Shader "Blackout/Foliage"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.35
        _BendAmount ("Bend amount (m)", Float) = 0.12
        _BendHeight ("Bend height (m)", Float) = 1.1
        _Glossiness ("Smoothness", Range(0,1)) = 0.18
        _Metallic ("Metallic", Range(0,1)) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard alphatest:_Cutoff addshadow fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness;
        half _Metallic;
        half _BendAmount;
        half _BendHeight;
        float4 _BlackoutWind;   // xy = direction, z = strength

        struct Input { float2 uv_MainTex; };

        void vert (inout appdata_full v)
        {
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            // abs() so the same shader works with the pivot at the base of a plant
            // (+y up) or at the hanging edge of a piece of fabric (-y down).
            float h = saturate(abs(v.vertex.y) / max(_BendHeight, 0.001));
            float w = h * h;
            float phase = _Time.y * 1.7 + wp.x * 0.8 + wp.z * 0.6 + abs(v.vertex.y) * 0.9;
            float sway = sin(phase) * 0.65 + sin(phase * 2.3 + 1.7) * 0.35;
            float3 off = float3(_BlackoutWind.x, 0.0, _BlackoutWind.y) * (sway * _BendAmount * w * _BlackoutWind.z);
            off.y -= abs(sway) * _BendAmount * 0.12 * w;
            v.vertex.xyz += mul(unity_WorldToObject, float4(off, 0.0)).xyz;
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = c.a;
        }
        ENDCG
    }
    FallBack "Legacy Shaders/Transparent/Cutout/VertexLit"
}
