// BLACKOUT - neon / emissive sign shader (Built-in Render Pipeline)
// Original work written for this project. License: CC0 / public domain.
// Unlit additive HDR emissive: the texture feeds Post Processing v2 Bloom, which is what
// produces the glow. Cheap on mobile (one pass, no lighting, no shadows, no zwrite).
Shader "Blackout/NeonEmissive"
{
    Properties
    {
        _MainTex ("Emissive Mask", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission Color (HDR)", Color) = (1,1,1,1)
        _Intensity ("Intensity", Float) = 4
        _FlickerSpeed ("Flicker Speed (0 = off)", Float) = 0
        _FlickerAmount ("Flicker Amount", Range(0,1)) = 0.15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend One One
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
            fixed4 _EmissionColor;
            float _Intensity;
            float _FlickerSpeed;
            float _FlickerAmount;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float flick = 1.0;
                if (_FlickerSpeed > 0.0)
                {
                    // cheap deterministic-ish flicker: two out-of-phase sines
                    flick = 1.0 - _FlickerAmount * (0.5 + 0.5 * sin(_Time.y * _FlickerSpeed)
                            * sin(_Time.y * _FlickerSpeed * 2.37 + 1.7));
                }
                return c * _EmissionColor * _Intensity * flick;
            }
            ENDCG
        }
    }
    FallBack Off
}
