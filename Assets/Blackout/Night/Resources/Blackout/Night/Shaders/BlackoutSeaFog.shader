// BLACKOUT - local sea fog. Height + distance based, thicker toward the water,
// thin inland. One full screen pass with one depth sample; cost does not grow
// with the size of the city.
Shader "Hidden/Blackout/SeaFog"
{
    Properties
    {
        _MainTex ("", 2D) = "white" {}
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
            sampler2D _CameraDepthTexture;
            float4x4 _BlackoutCamToWorld;
            float4 _BlackoutSeaDir;      // xyz = direction toward the water, w unused
            float _BlackoutDensity;
            float _BlackoutHeightScale;
            float _BlackoutSeaStart;     // metres along sea dir where the fog starts thickening
            float _BlackoutSeaFalloff;   // metres of ramp
            float _BlackoutMaxFog;
            float _BlackoutSkyAmount;
            float4 _BlackoutFogColor;

            float3 ViewPosFromDepth(float2 uv, float d)
            {
                float3 ndc = float3(uv * 2.0 - 1.0, d);
                float4 v = mul(unity_CameraInvProjection, float4(ndc, 1.0));
                return v.xyz / v.w;
            }

            fixed4 frag (v2f_img i) : SV_Target
            {
                fixed4 col = tex2D(_MainTex, i.uv);
                float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv);
                float d = Linear01Depth(raw);
                float3 vp = ViewPosFromDepth(i.uv, d);
                float3 wp = mul(_BlackoutCamToWorld, float4(vp, 1.0)).xyz;
                float3 toPix = wp - _WorldSpaceCameraPos;
                float dist = length(toPix);

                // height falloff: fog sits low, rooftops stay clear
                float h = exp(-max(wp.y, 0.0) / max(_BlackoutHeightScale, 0.001));

                // how far this pixel is toward the sea
                float along = dot(toPix, normalize(_BlackoutSeaDir.xyz));
                float sea = saturate((along - _BlackoutSeaStart) / max(_BlackoutSeaFalloff, 0.001));

                float f = 1.0 - exp(-_BlackoutDensity * dist * 0.01 * h * (0.22 + 1.9 * sea));
                f = saturate(f) * _BlackoutMaxFog;

                // do not flatten the night sky
                float sky = step(0.9995, raw);
                f = lerp(f, f * _BlackoutSkyAmount, sky);

                col.rgb = lerp(col.rgb, _BlackoutFogColor.rgb, f);
                return col;
            }
            ENDCG
        }
    }
    FallBack Off
}
