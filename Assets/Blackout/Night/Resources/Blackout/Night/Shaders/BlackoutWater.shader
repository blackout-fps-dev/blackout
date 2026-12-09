// BLACKOUT - night sea. Two scrolling normal layers over a dark body, a fresnel
// sheen toward the horizon colour, and real specular from the moon and the
// street lamps. No reflections of any kind: no reflection probe, no cubemap,
// no planar. Built-in RP surface shader, two texture samples, no extra passes.
Shader "Blackout/Water"
{
    Properties
    {
        _DeepColor ("Deep colour", Color) = (0.010, 0.017, 0.026, 1)
        _HorizonColor ("Horizon sheen", Color) = (0.050, 0.068, 0.086, 1)
        _NormalA ("Ripple normal A", 2D) = "bump" {}
        _NormalB ("Ripple normal B", 2D) = "bump" {}
        _TileA ("Tile A (metres per repeat)", Float) = 14
        _TileB ("Tile B (metres per repeat)", Float) = 31
        _ScrollA ("Scroll A (uv per second)", Vector) = (0.008, 0.005, 0, 0)
        _ScrollB ("Scroll B (uv per second)", Vector) = (-0.006, 0.010, 0, 0)
        _Glossiness ("Smoothness", Range(0,1)) = 0.86
        _FresnelPower ("Fresnel power", Range(1,8)) = 4.5
        _FresnelGain ("Fresnel gain", Range(0,3)) = 1.0
        _WaveStrength ("Wave normal strength", Range(0,2)) = 1.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard
        #pragma target 3.0

        sampler2D _NormalA;
        sampler2D _NormalB;
        fixed4 _DeepColor;
        fixed4 _HorizonColor;
        half _TileA, _TileB, _Glossiness, _FresnelPower, _FresnelGain, _WaveStrength;
        float4 _ScrollA, _ScrollB;

        struct Input
        {
            float3 worldPos;
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float2 base = IN.worldPos.xz;
            float2 uvA = base / max(_TileA, 0.001) + _Time.y * _ScrollA.xy;
            float2 uvB = base / max(_TileB, 0.001) + _Time.y * _ScrollB.xy;

            float3 nA = UnpackNormal(tex2D(_NormalA, uvA));
            float3 nB = UnpackNormal(tex2D(_NormalB, uvB));
            float3 n = normalize(float3((nA.xy + nB.xy) * _WaveStrength * 0.5, max(nA.z * nB.z, 0.05)));
            o.Normal = n;

            // grazing angle sheen: the cheap stand-in for a sky reflection
            float3 viewDir = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float fres = pow(saturate(1.0 - dot(float3(0.0, 1.0, 0.0), viewDir)), _FresnelPower) * _FresnelGain;

            o.Albedo = _DeepColor.rgb;
            o.Metallic = 0.0;
            o.Smoothness = _Glossiness;
            o.Emission = _HorizonColor.rgb * fres;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack Off
}
