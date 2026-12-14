Shader "Blackout/HeatHaze"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _NoiseTex ("Noise", 2D) = "gray" {}
        _Strength ("Strength", Range(0,0.05)) = 0.008
        _Speed ("Speed", Float) = 0.35
        _Scale ("Noise Scale", Float) = 6
        _BandBottom ("Band Bottom", Range(0,1)) = 0.0
        _BandTop ("Band Top", Range(0,1)) = 0.45
        _Vertical ("Vertical Bias", Range(0,1)) = 1.0
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            sampler2D _NoiseTex;
            float _Strength, _Speed, _Scale, _BandBottom, _BandTop, _Vertical;
            fixed4 frag (v2f_img i) : SV_Target
            {
                float band = smoothstep(_BandBottom, _BandBottom + 0.18, i.uv.y) *
                             (1.0 - smoothstep(_BandTop - 0.18, _BandTop, i.uv.y));
                float2 nuv = i.uv * _Scale;
                nuv.y += _Time.y * _Speed;
                float n1 = tex2D(_NoiseTex, nuv).r;
                float n2 = tex2D(_NoiseTex, nuv * 1.7 + float2(0.37, -0.21) + _Time.y * _Speed * 0.6).r;
                float2 off = float2(n1 - 0.5, (n2 - 0.5) * _Vertical) * _Strength * band;
                return tex2D(_MainTex, i.uv + off);
            }
            ENDCG
        }
    }
    Fallback Off
}
