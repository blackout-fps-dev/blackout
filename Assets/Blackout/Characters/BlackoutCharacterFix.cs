// BLACKOUT - character readability + draw-call fix
// Drop-in. No editor step, no scene reference, no change to any existing script.
// Applies itself at runtime (AfterSceneLoad) and keeps watching for soldiers spawned later.
//
// What it does to every soldier material it finds:
//   * caps metallic at 0.20   (a metal with no reflection probe has no diffuse: it renders black)
//   * lifts the albedo value to a floor  (gear 0.075-0.11 by design = a black silhouette at night)
//   * adds a small emission floor        (works with zero lights, so a soldier can never go fully black)
//   * caps smoothness at 0.35
// What it does to every soldier renderer it finds:
//   * shadowCastingMode = Off   (the big draw-call win: submeshes x shadow cascades)
//   * skinnedMotionVectors = false, reflectionProbeUsage = Off, receiveShadows = false
//
// It edits the existing SHARED materials in place, so the project's material cache and batching
// are untouched, and it never creates a material per soldier.

using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Blackout.Characters
{
    [DisallowMultipleComponent]
    public sealed class BlackoutCharacterFix : MonoBehaviour
    {
        // ---- measured defaults -------------------------------------------------
        // Ground in the reference frames sits at 0.17-0.21 sRGB. A soldier has to sit above it.
        public float albedoValueFloor = 0.30f;   // sRGB luminance, minimum for any soldier surface
        public Color emissionFloorSrgb = new Color(0.227f, 0.204f, 0.157f, 1f); // #3A3428
        public float metallicCap = 0.20f;
        public float smoothnessCap = 0.35f;
        public bool stripCharacterShadows = true;
        public float rescanSeconds = 2f;
        public bool verboseLog = true;

        static BlackoutCharacterFix _instance;

        readonly HashSet<int> _seenRenderers = new HashSet<int>();
        readonly HashSet<int> _seenMaterials = new HashSet<int>();
        float _nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject("BLACKOUT_CharacterFix");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<BlackoutCharacterFix>();
        }

        void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            Scan();
        }

        void Update()
        {
            if (Time.unscaledTime < _nextScan) return;
            _nextScan = Time.unscaledTime + Mathf.Max(0.5f, rescanSeconds);
            Scan();
        }

        // ------------------------------------------------------------------
        public void Scan()
        {
            SkinnedMeshRenderer[] skinned = FindObjectsOfType<SkinnedMeshRenderer>();

            int newRenderers = 0, newMaterials = 0;
            var report = verboseLog && _seenRenderers.Count == 0 ? new StringBuilder() : null;
            if (report != null)
            {
                report.Append("[BlackoutCharacterFix] cascades=").Append(QualitySettings.shadowCascades)
                      .Append(" shadowDistance=").Append(QualitySettings.shadowDistance.ToString("0"))
                      .Append(" colorSpace=").Append(QualitySettings.activeColorSpace).Append('\n');
            }

            for (int i = 0; i < skinned.Length; i++)
            {
                var smr = skinned[i];
                if (smr == null || smr.sharedMesh == null) continue;
                if (IsViewmodel(smr.transform)) continue;              // never touch the first-person hands
                if (!_seenRenderers.Add(smr.GetInstanceID())) continue; // already handled
                newRenderers++;

                var mats = smr.sharedMaterials;
                if (mats != null)
                {
                    for (int m = 0; m < mats.Length; m++)
                    {
                        var mat = mats[m];
                        if (mat == null) continue;
                        if (_seenMaterials.Add(mat.GetInstanceID()))
                        {
                            newMaterials++;
                            FixMaterial(mat, report);
                        }
                    }
                }

                if (stripCharacterShadows)
                {
                    smr.shadowCastingMode = ShadowCastingMode.Off;
                    smr.receiveShadows = false;
                    smr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    smr.skinnedMotionVectors = false;
                }

                if (report != null)
                {
                    int subs = mats != null ? mats.Length : 0;
                    int cascades = Mathf.Max(1, QualitySettings.shadowCascades);
                    report.Append("  ").Append(smr.name)
                          .Append(" submeshes=").Append(subs)
                          .Append(" draws before=").Append(subs * (1 + cascades))
                          .Append(" after=").Append(subs).Append('\n');
                }
            }

            if (report != null && newRenderers > 0)
            {
                report.Append("[BlackoutCharacterFix] first scan: renderers=").Append(newRenderers)
                      .Append(" materials=").Append(newMaterials);
                Debug.Log(report.ToString());
            }
        }

        static bool IsViewmodel(Transform t)
        {
            for (int i = 0; i < 8 && t != null; i++, t = t.parent)
            {
                if (t.GetComponent<Camera>() != null) return true;
            }
            return false;
        }

        void FixMaterial(Material mat, StringBuilder report)
        {
            if (mat.shader == null || mat.shader.name != "Standard")
            {
                if (verboseLog) Debug.LogWarning("[BlackoutCharacterFix] skipped non-Standard material: " + mat.name);
                return;
            }

            Color albedoSrgb = ColorFromMaterial(mat, "_Color", Color.white);
            float lumBefore = Luma(albedoSrgb);

            Color lifted = LiftToFloor(albedoSrgb, albedoValueFloor);
            SetColorFromSrgb(mat, "_Color", lifted);

            if (mat.HasProperty("_Metallic"))
            {
                float met = mat.GetFloat("_Metallic");
                if (met > metallicCap) mat.SetFloat("_Metallic", metallicCap);
            }
            if (mat.HasProperty("_Glossiness"))
            {
                float gl = mat.GetFloat("_Glossiness");
                if (gl > smoothnessCap) mat.SetFloat("_Glossiness", smoothnessCap);
            }

            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                Vector3 eLin = SrgbToLinear(emissionFloorSrgb);
                mat.SetColor("_EmissionColor", new Color(eLin.x, eLin.y, eLin.z, 1f));
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }

            if (report != null)
            {
                report.Append("  mat ").Append(mat.name)
                      .Append(" albedo ").Append(lumBefore.ToString("0.000"))
                      .Append(" -> ").Append(Luma(lifted).ToString("0.000"))
                      .Append(" metallic ").Append(mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic").ToString("0.00") : "-")
                      .Append(" tex ").Append(mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") != null ? "yes" : "no")
                      .Append('\n');
            }
        }

        // ---- helpers -------------------------------------------------------
        static float Luma(Color c) { return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b; }

        static Color LiftToFloor(Color srgb, float floorLum)
        {
            float lum = Luma(srgb);
            if (lum >= floorLum) return srgb;
            if (lum <= 1e-4f)
                return new Color(floorLum, floorLum * 0.94f, floorLum * 0.84f, srgb.a); // pure black: neutral warm
            float k = Mathf.Min(6f, floorLum / lum);
            Vector3 lin = SrgbToLinear(srgb);
            return LinearToSrgb(new Color(lin.x * k, lin.y * k, lin.z * k, srgb.a));
        }

        static Vector3 SrgbToLinear(Color c)
        {
            return new Vector3(Ch(c.r), Ch(c.g), Ch(c.b));
        }
        static float Ch(float v) { return v <= 0.04045f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f); }

        static Color LinearToSrgb(Color c)
        {
            return new Color(Inv(c.r), Inv(c.g), Inv(c.b), c.a);
        }
        static float Inv(float v) { return v <= 0.0031308f ? v * 12.92f : 1.055f * Mathf.Pow(v, 1f / 2.4f) - 0.055f; }

        // Materials store _Color in the project's working space.
        static Color ColorFromMaterial(Material mat, string prop, Color fallback)
        {
            if (!mat.HasProperty(prop)) return fallback;
            Color raw = mat.GetColor(prop);
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? LinearToSrgb(raw) : raw;
        }

        static void SetColorFromSrgb(Material mat, string prop, Color srgb)
        {
            if (!mat.HasProperty(prop)) return;
            if (QualitySettings.activeColorSpace == ColorSpace.Linear)
            {
                Vector3 lin = SrgbToLinear(srgb);
                mat.SetColor(prop, new Color(lin.x, lin.y, lin.z, srgb.a));
            }
            else mat.SetColor(prop, srgb);
        }
    }
}
