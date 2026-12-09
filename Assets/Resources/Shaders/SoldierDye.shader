// The soldier's body is one mesh with one material, and its atlas paints the cloth green and the
// skin warm. Tinting the whole material dyed the face as well, which is why the uniform colour was
// left on the added gear boxes and the soldier never really changed colour. This shader dyes only
// the green side of the atlas, so the whole uniform takes the chosen colour and the face stays his.
// The skin side also gets a small lift and the atlas's red battle-wear is pulled back toward plain
// skin, because the CC0 soldier ships weathered and a close-up of the face read as bruised.
Shader "Blackout/SoldierDye"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "white" {}
        _Dye ("Dye", Color) = (1, 1, 1, 1)
        _DyeAmount ("Dye amount", Range(0, 1)) = 0.9
        _ClothBias ("Cloth bias", Range(0, 1)) = 0.35
        _SkinLift ("Skin lift", Range(0.5, 2)) = 1.25
        _WearFade ("Battle-wear fade", Range(0, 1)) = 0.55
        _DyeGain ("Dye brightness gain", Range(0.5, 4)) = 2.0
        _DyeFloor ("Dye floor", Range(0, 0.3)) = 0.05
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 300

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _MetallicGlossMap;
        fixed4 _Dye;
        half _DyeAmount;
        half _ClothBias;
        half _SkinLift;
        half _WearFade;
        half _DyeGain;
        half _DyeFloor;

        struct Input
        {
            float2 uv_MainTex;
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex);
            // cloth is the green side of the atlas, skin and webbing are not: one rule, no second map
            half cloth = saturate((c.g - c.r) * 8.0 + _ClothBias);
            // skin: lift the dark atlas and pull red marks toward the skin's own tone
            half redness = saturate((c.r - max(c.g, c.b)) * 2.5);
            half lum = dot(c.rgb, half3(0.299, 0.587, 0.114));
            half3 skinCol = lerp(c.rgb, lum * half3(1.05, 1.0, 0.94), redness * _WearFade) * _SkinLift;
            // the atlas cloth is near-black, so multiplying by the dye only ever darkens it: the dye
            // carries the colour and the atlas carries the brightness, which keeps the folds readable
            half3 clothCol = lerp(c.rgb, _Dye.rgb * (lum * _DyeGain + _DyeFloor), _DyeAmount);
            o.Albedo = lerp(skinCol, clothCol, cloth);
            o.Normal = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            fixed4 mg = tex2D(_MetallicGlossMap, IN.uv_MainTex);
            o.Metallic = mg.r;
            o.Smoothness = mg.a;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
