// The same card as Assets/Shaders/ShaftCard.shader, under a name of its own and in Resources, so the lab
// build always has it: a Shader.Find at runtime only reaches a shader the build kept, and a shader that
// only the game's materials reference can be stripped out of a scene that does not use them.
// A light shaft as a card, exactly as the grade spec asks: Blend One One, ZWrite off, depth test on, no
// volumetric pass. Additive, so two shafts crossing each other add up instead of fighting over a sorting
// order, and depth-tested, so a shaft behind a wall stays behind the wall.
Shader "Blackout/PerfLabShaft"
{
    Properties
    {
        _MainTex ("Shaft", 2D) = "white" {}
        _Tint ("Tint", Color) = (0.55, 0.72, 0.85, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend One One
        ZWrite Off
        Cull Off
        Lighting Off
        Fog { Mode Off }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Tint;
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * _Tint;
                return c;
            }
            ENDCG
        }
    }
}
