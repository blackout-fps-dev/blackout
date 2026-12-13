// A four-tap box blur for the depth of field, run at a quarter of the screen: four samples are what a
// quarter-resolution blur needs to read as a blur, and four samples is what a phone can pay for.
Shader "Blackout/PerfLabBlur"
{
    Properties { _MainTex ("Source", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Opaque" }
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            fixed4 frag (v2f_img i) : SV_Target
            {
                float2 t = _MainTex_TexelSize.xy * 1.6;
                fixed4 c = tex2D(_MainTex, i.uv) * 0.4;
                c += tex2D(_MainTex, i.uv + float2( t.x,  t.y)) * 0.15;
                c += tex2D(_MainTex, i.uv + float2(-t.x,  t.y)) * 0.15;
                c += tex2D(_MainTex, i.uv + float2( t.x, -t.y)) * 0.15;
                c += tex2D(_MainTex, i.uv + float2(-t.x, -t.y)) * 0.15;
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
