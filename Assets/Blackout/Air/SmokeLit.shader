Shader "Blackout/SmokeLit"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _Tint ("Tint", Color) = (0.42, 0.42, 0.44, 0.35)
        _Glow ("Fire Glow", Float) = 1.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Tint;
            float _Glow;
            float4 _FirePos;      // xyz world position of the nearest fire
            fixed4 _FireColor;    // rgb colour, a = enabled
            float _FireRange;
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 wpos : TEXCOORD1;
            };
            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                float d = distance(i.wpos, _FirePos.xyz);
                float a = saturate(1.0 - d / max(_FireRange, 0.001));
                float3 glow = _FireColor.rgb * (a * a) * _FireColor.a * _Glow;
                fixed3 col = _Tint.rgb * t.rgb + glow * t.a;
                return fixed4(col, _Tint.a * t.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
