using UnityEngine;

// Bloom, ACES tonemap and colour grading for the built-in pipeline.
// The bloom chain runs at a quarter resolution, so the cost stays small on a phone GPU.
public class PostFX : MonoBehaviour
{
    public bool grade = true;
    public int bloom = 1;                 // 0 off, 1 low, 2 high
    public float exposure = 1f, brightness = 1f;
    public float contrast = 1.06f, saturation = 1.14f, tint = 0.12f, vignette = 0.55f;

    Material mat;
    static readonly int Threshold = Shader.PropertyToID("_Threshold");
    static readonly int SoftKnee = Shader.PropertyToID("_SoftKnee");
    static readonly int BloomStrength = Shader.PropertyToID("_BloomStrength");
    static readonly int ExposureId = Shader.PropertyToID("_Exposure");
    static readonly int Contrast = Shader.PropertyToID("_Contrast");
    static readonly int Saturation = Shader.PropertyToID("_Saturation");
    static readonly int Tint = Shader.PropertyToID("_Tint");
    static readonly int Vignette = Shader.PropertyToID("_Vignette");
    static readonly int Lift = Shader.PropertyToID("_Lift");
    static readonly int BlurDir = Shader.PropertyToID("_BlurDir");
    static readonly int BloomTex = Shader.PropertyToID("_BloomTex");

    void Awake()
    {
        var sh = Resources.Load<Shader>("Shaders/PostFX");
        if (sh == null) sh = Shader.Find("Hidden/BlackoutPost");
        if (sh == null) { Debug.LogWarning("POSTFX: shader missing"); enabled = false; return; }
        mat = new Material(sh);
        mat.hideFlags = HideFlags.HideAndDontSave;
        mat.SetFloat(SoftKnee, 0.6f);
        mat.SetFloat(Threshold, 1.05f);
    }

    public bool AnyEffect { get { return grade || bloom > 0; } }

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (mat == null || !AnyEffect) { Graphics.Blit(src, dst); return; }

        float expo = Mathf.Clamp(exposure * brightness, 0.2f, 3f);
        mat.SetFloat(ExposureId, expo);
        mat.SetFloat(Contrast, grade ? contrast : 1f);
        mat.SetFloat(Saturation, grade ? saturation : 1f);
        mat.SetFloat(Tint, grade ? tint : 0f);
        mat.SetFloat(Vignette, FpsSettings.vignette ? vignette : 0f);
        mat.SetFloat(Lift, 0f);

        RenderTexture bright = null, a = null, b = null;
        if (bloom > 0)
        {
            int w = Mathf.Max(8, src.width / 4), h = Mathf.Max(8, src.height / 4);
            bright = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.Default);
            a = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.Default);
            b = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.Default);

            Graphics.Blit(src, bright, mat, 0);                       // bright pass
            mat.SetTexture(BloomTex, bright);
            mat.SetVector(BlurDir, new Vector4(1f, 0f, 0f, 0f));
            Graphics.Blit(bright, a, mat, 1);
            mat.SetTexture(BloomTex, a);
            mat.SetVector(BlurDir, new Vector4(0f, 1f, 0f, 0f));
            Graphics.Blit(a, b, mat, 1);
            // a second, wider pair of passes spreads the glow without more taps per pixel
            mat.SetTexture(BloomTex, b);
            mat.SetVector(BlurDir, new Vector4(2.1f, 0f, 0f, 0f));
            Graphics.Blit(b, a, mat, 1);
            mat.SetTexture(BloomTex, a);
            mat.SetVector(BlurDir, new Vector4(0f, 2.1f, 0f, 0f));
            Graphics.Blit(a, b, mat, 1);
            mat.SetTexture(BloomTex, b);
            mat.SetFloat(BloomStrength, bloom >= 2 ? 0.85f : 0.45f);
        }
        else
        {
            mat.SetTexture(BloomTex, Texture2D.blackTexture);
            mat.SetFloat(BloomStrength, 0f);
        }

        Graphics.Blit(src, dst, mat, 2);

        if (bright != null) RenderTexture.ReleaseTemporary(bright);
        if (a != null) RenderTexture.ReleaseTemporary(a);
        if (b != null) RenderTexture.ReleaseTemporary(b);
    }
}
