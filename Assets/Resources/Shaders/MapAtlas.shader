// MAP ATLAS - one material for the whole map.
//
// Every wall used to be its own material (a flat colour, or a tint over a texture), and a material is
// a draw group, so a city map reached 1,676 of them over 668 cells. All of them now share this shader,
// one colour sheet and one normal sheet. A box carries, per vertex:
//
//   uv     world-space tiling (metres / the family's tile size), so it repeats
//   uv2    (x, y, w, h): the family's rectangle in the sheet
//   colour the key's tint, already scaled by the caller
//
// `frac(uv)` is the position inside one tile; scaled by the rectangle and shifted to its origin it
// lands inside the family's patch. Tiling keeps working on a shared sheet because nothing samples
// outside the rectangle except the 4 px gutter the builder leaves around each one for the mip levels.
//
// The normal sheet is a normal map: import it as Texture Type = Normal map, sRGB off, mips on.
// The colour sheet is a plain sRGB texture. If the normal sheet cannot be imported that way, set
// _UseNormalMap to 0 and the surface lights flat instead of lighting wrong.
Shader "Blackout/MapAtlas"
{
    Properties
    {
        _MainTex ("Atlas (colour)", 2D) = "white" {}
        _BumpMap ("Atlas (normal)", 2D) = "bump" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.12
        _Metallic ("Metallic", Range(0,1)) = 0.0
        _TintStrength ("Tint strength", Range(0,1)) = 1.0
        _UseNormalMap ("Use normal sheet", Range(0,1)) = 1.0
        [HideInInspector] _RegionTex ("Region (unused)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        // NEVER SAMPLED. It exists only so the rectangle below can be declared as uv2_RegionTex: Unity's
        // surface compiler binds a second UV channel to a field named uv2_<sampler>, and ignores a bare
        // uv2_<name>. Without this the rectangle arrived as (0,0,0,0), every wall sampled one texel in the
        // corner of the sheet, and the whole city came out a single flat colour.
        sampler2D _RegionTex;
        half _Glossiness;
        half _Metallic;
        half _TintStrength;
        half _UseNormalMap;

        struct Input
        {
            float2 uv_MainTex;      // TEXCOORD0: world tiling
            float4 uv2_RegionTex;   // TEXCOORD1: rectangle (x, y, w, h)
            float4 color : COLOR;   // the key's tint
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            // The folded UV jumps a whole region at every tile seam, so the hardware's own derivative
            // would ask for the top mip and sample the average of the sheet - which is mostly the empty
            // space between regions, i.e. black. The derivatives of the unfolded tiling are the ones
            // that describe how fast the surface is actually being seen, so mip selection uses those.
            float2 cont = IN.uv_MainTex * IN.uv2_RegionTex.zw;
            float2 dx = ddx(cont), dy = ddy(cont);
            float2 uv = frac(IN.uv_MainTex) * IN.uv2_RegionTex.zw + IN.uv2_RegionTex.xy;
            fixed3 tint = lerp(fixed3(1,1,1), IN.color.rgb, _TintStrength);
            // DIAGNOSTIC BUILD, ONE RUN ONLY: show the two per-vertex inputs directly instead of the
            // texture. Red and green are the tiling (uv0) and blue is the rectangle origin (uv2), so a
            // frame of this shader says which of the two actually reaches it. Reverted right after.
            o.Albedo = float3(frac(IN.uv_MainTex), IN.uv2_RegionTex.x * 0.5 + IN.uv2_RegionTex.y);
            o.Normal = fixed3(0,0,1);
            o.Metallic = 0; o.Smoothness = 0; o.Alpha = 1;
            return;
            o.Albedo = tex2Dgrad(_MainTex, uv, dx, dy).rgb * tint;
            o.Normal = (_UseNormalMap > 0.5) ? UnpackNormal(tex2Dgrad(_BumpMap, uv, dx, dy)) : fixed3(0,0,1);
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
