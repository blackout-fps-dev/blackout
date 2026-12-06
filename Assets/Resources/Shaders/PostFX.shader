// Bloom + tonemap + colour grading for the built-in pipeline.
// Three passes: bright pass, separable blur, composite. Kept small on purpose so it
// runs on a Mali GPU: the bloom chain works at a quarter of the screen.
Shader "Hidden/BlackoutPost"
{
    Properties
    {
        _MainTex ("Base", 2D) = "white" {}
        _BloomTex ("Bloom", 2D) = "black" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _BloomTex;
    float4 _BloomTex_TexelSize;

    float _Threshold;
    float _SoftKnee;
    float _BloomStrength;
    float _Exposure;
    float _Contrast;
    float _Saturation;
    float _Tint;          // -1 cold, +1 warm
    float _Vignette;
    float _Lift;
    float2 _BlurDir;

    struct v2f
    {
        float4 pos : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    v2f vert(appdata_img v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord;
        return o;
    }

    float3 BrightPass(float3 c)
    {
        float lum = dot(c, float3(0.2126, 0.7152, 0.0722));
        float knee = max(1e-4, _Threshold * _SoftKnee);
        float soft = clamp(lum - _Threshold + knee, 0.0, 2.0 * knee);
        soft = soft * soft / (4.0 * knee);
        float contrib = max(soft, lum - _Threshold) / max(lum, 1e-4);
        return c * contrib;
    }

    float4 fragBright(v2f i) : SV_Target
    {
        float3 c = tex2D(_MainTex, i.uv).rgb;
        return float4(BrightPass(c), 1.0);
    }

    float4 fragBlur(v2f i) : SV_Target
    {
        float2 t = _BloomTex_TexelSize.xy * _BlurDir;
        float3 s = tex2D(_BloomTex, i.uv).rgb * 0.2270270270;
        s += tex2D(_BloomTex, i.uv + t * 1.3846153846).rgb * 0.3162162162;
        s += tex2D(_BloomTex, i.uv - t * 1.3846153846).rgb * 0.3162162162;
        s += tex2D(_BloomTex, i.uv + t * 3.2307692308).rgb * 0.0702702703;
        s += tex2D(_BloomTex, i.uv - t * 3.2307692308).rgb * 0.0702702703;
        return float4(s, 1.0);
    }

    // Narkowicz ACES fit: cheap, keeps highlights from clipping to white
    float3 TonemapACES(float3 x)
    {
        x *= _Exposure;
        const float a = 2.51, b = 0.03, c = 2.43, d = 0.59, e = 0.14;
        return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
    }

    float4 fragComposite(v2f i) : SV_Target
    {
        float3 c = tex2D(_MainTex, i.uv).rgb;
        float3 bloom = tex2D(_BloomTex, i.uv).rgb;
        c += bloom * _BloomStrength;
        c = TonemapACES(c);

        // grading: contrast around mid grey, saturation, warm/cold tint, slight lift
        c = (c - 0.5) * _Contrast + 0.5;
        float lum = dot(c, float3(0.2126, 0.7152, 0.0722));
        c = lerp(lum.xxx, c, _Saturation);
        // the grade: push the shadows towards crimson and the highlights very slightly cool, which is
        // what makes the night read as the same world as the menu art instead of a neutral dark street
        float luma = dot(c, float3(0.2126, 0.7152, 0.0722));
        c += float3(_Tint * 0.085, _Tint * 0.010, -_Tint * 0.105) * (1.0 - saturate(luma * 1.6));
        c += _Lift;
        c = saturate(c);

        // vignette
        float2 d = i.uv - 0.5;
        float v = saturate(1.0 - dot(d, d) * _Vignette);
        c *= v;

        return float4(c, 1.0);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass // 0 bright
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBright
            ENDCG
        }
        Pass // 1 blur
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlur
            ENDCG
        }
        Pass // 2 composite
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragComposite
            ENDCG
        }
    }
    Fallback Off
}
