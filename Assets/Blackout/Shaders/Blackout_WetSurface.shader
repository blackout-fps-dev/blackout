// BLACKOUT - wet surface shader (Built-in Render Pipeline / Standard lighting)
// Original work written for this project. License: CC0 / public domain - use freely.
// Adds a wet-mask driven smoothness blend on top of Unity's Standard lighting model,
// which is what gives asphalt the "just rained" look on a phone without a custom lighting model.
Shader "Blackout/WetSurface"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _NormalMap ("Normal", 2D) = "bump" {}
        _MetallicOcclusion ("Metallic (R) Occlusion (G)", 2D) = "white" {}
        _WetMask ("Wet Mask (R)", 2D) = "black" {}
        _Metallic ("Metallic", Range(0,1)) = 0
        _SmoothnessDry ("Smoothness Dry", Range(0,1)) = 0.15
        _SmoothnessWet ("Smoothness Wet", Range(0,1)) = 0.9
        _WetDarken ("Wet Darken", Range(0,1)) = 0.35
        _Tiling ("Tiling", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _NormalMap;
        sampler2D _MetallicOcclusion;
        sampler2D _WetMask;
        fixed4 _Color;
        half _Metallic;
        half _SmoothnessDry;
        half _SmoothnessWet;
        half _WetDarken;
        half _Tiling;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_NormalMap;
            float2 uv_MetallicOcclusion;
            float2 uv_WetMask;
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float2 uvA = IN.uv_MainTex * _Tiling;
            float2 uvN = IN.uv_NormalMap * _Tiling;
            float2 uvM = IN.uv_MetallicOcclusion * _Tiling;
            float2 uvW = IN.uv_WetMask * _Tiling;

            fixed4 c = tex2D(_MainTex, uvA) * _Color;
            half wet = tex2D(_WetMask, uvW).r;

            o.Albedo = c.rgb * lerp(1.0h, 1.0h - _WetDarken, wet);
            o.Normal = UnpackNormal(tex2D(_NormalMap, uvN));
            half4 mo = tex2D(_MetallicOcclusion, uvM);
            o.Metallic = mo.r * _Metallic;
            o.Occlusion = mo.g;
            o.Smoothness = lerp(_SmoothnessDry, _SmoothnessWet, wet);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
