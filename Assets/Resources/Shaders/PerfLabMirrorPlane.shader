// The plane the reflected picture is drawn on: an unlit texture, faded, drawn after the stone so it reads
// as light lying on the ground rather than as a second room behind it.
Shader "Blackout/PerfLabMirrorPlane"
{
    Properties
    {
        _MainTex ("Reflection", 2D) = "black" {}
        _Fade ("Fade", Range(0,1)) = 0.42
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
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
            float _Fade;
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed3 c = tex2D(_MainTex, i.uv).rgb;
                return fixed4(c, _Fade);
            }
            ENDCG
        }
    }
    Fallback Off
}
