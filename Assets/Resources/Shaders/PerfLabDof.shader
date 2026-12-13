// Depth of field: the sharp frame and a quarter-resolution blur, mixed by how far the depth buffer says
// the pixel is from the focus distance. Nothing is sampled twice at full resolution and no depth is
// written: the depth the camera already produced is the whole input.
Shader "Blackout/PerfLabDof"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _BlurTex ("Blurred", 2D) = "white" {}
    }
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
            sampler2D _BlurTex;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float _Focus;
            float _Range;

            fixed4 frag (v2f_img i) : SV_Target
            {
                float d = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv));
                // nothing in focus in the near field is blurred: the sharp band starts at the focus and
                // widens with distance, which is what the eye reads as depth
                float k = saturate((d - _Focus) / max(_Range, 0.001));
                k = k * k;
                fixed4 sharp = tex2D(_MainTex, i.uv);
                fixed4 soft = tex2D(_BlurTex, i.uv);
                return lerp(sharp, soft, k);
            }
            ENDCG
        }
    }
    Fallback Off
}
