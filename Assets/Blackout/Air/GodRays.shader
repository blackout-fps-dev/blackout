Shader "Blackout/GodRays"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _LightPos ("Light Screen Pos", Vector) = (0.5, 0.5, 0, 0)
        _Intensity ("Intensity", Float) = 1.0
        _Threshold ("Threshold", Float) = 0.75
        _Decay ("Decay", Float) = 0.94
        _Spread ("Spread", Float) = 0.9
        _Tint ("Tint", Color) = (1, 0.92, 0.80, 1)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _LightPos;
            float _Intensity, _Threshold, _Decay, _Spread;
            fixed4 _Tint;
            fixed4 frag (v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float2 dir = (_LightPos.xy - uv);
                float3 acc = 0;
                float wsum = 0;
                [unroll]
                for (int s = 0; s < 12; s++)
                {
                    float t = (float)s / 12.0;
                    float2 suv = uv + dir * t * _Spread;
                    float3 c = tex2D(_MainTex, saturate(suv)).rgb;
                    float b = max(0.0, max(c.r, max(c.g, c.b)) - _Threshold);
                    float w = pow(_Decay, (float)s);
                    acc += c * b * w;
                    wsum += w;
                }
                acc /= max(wsum, 1e-4);
                float falloff = saturate(1.0 - length(dir) * 1.1);
                return fixed4(acc * _Tint.rgb * _Intensity * falloff, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
