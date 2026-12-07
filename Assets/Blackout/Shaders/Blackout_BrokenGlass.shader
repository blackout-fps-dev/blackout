// BLACKOUT - broken glass shader (Built-in Render Pipeline, Standard lighting)
// Original work written for this project. License: CC0 / public domain.
// Alpha-tested cutout (cheapest transparent mode on mobile: no sorting, no blending).
// The opacity map punches the holes in the pane; a fresnel term keeps the remaining
// shards readable against a dark night interior.
Shader "Blackout/BrokenGlass"
{
    Properties
    {
        _Color ("Tint", Color) = (0.75,0.85,0.9,1)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _NormalMap ("Normal", 2D) = "bump" {}
        _OpacityMap ("Opacity (R)", 2D) = "white" {}
        _Metallic ("Metallic", Range(0,1)) = 0.15
        _Smoothness ("Smoothness", Range(0,1)) = 0.95
        _RimPower ("Fresnel Power", Range(0.5,8)) = 3
        _RimBoost ("Fresnel Boost", Range(0,2)) = 0.35
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.45
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "IgnoreProjector"="True" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows alphatest:_Cutoff
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _NormalMap;
        sampler2D _OpacityMap;
        fixed4 _Color;
        half _Metallic;
        half _Smoothness;
        half _RimPower;
        half _RimBoost;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_NormalMap;
            float2 uv_OpacityMap;
            float3 viewDir;
            float3 worldNormal;
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            half a = tex2D(_OpacityMap, IN.uv_OpacityMap).r;
            half fres = pow(1.0h - saturate(dot(normalize(IN.viewDir), normalize(IN.worldNormal))), _RimPower);

            o.Albedo = c.rgb + fres * _RimBoost;
            o.Normal = UnpackNormal(tex2D(_NormalMap, IN.uv_NormalMap));
            o.Metallic = _Metallic;
            o.Smoothness = _Smoothness;
            o.Occlusion = 1;
            o.Alpha = a;
        }
        ENDCG
    }
    FallBack "Legacy Shaders/Transparent/Cutout/Diffuse"
}
