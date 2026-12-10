using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEditor.SceneManagement;

// BLACKOUT - night lighting setup for the Built-in Render Pipeline.
// Menu: BLACKOUT / 1. Setup Night Lighting
// Written for this project (CC0). Values match the README table; anything this script
// cannot set on your Unity version is printed as a warning instead of failing.
public static class BlackoutNightSetup
{
    const string SettingsDir = "Assets/Blackout/Settings";

    [MenuItem("BLACKOUT/1. Setup Night Lighting (Built-in)", false, 1)]
    public static void SetupNight()
    {
        EnsureDir(SettingsDir);

        // ---------- Environment ----------
        RenderSettings.skybox = null;                       // solid colour = cheapest on mobile
        RenderSettings.ambientMode = AmbientMode.Flat;      // very low flat ambient, no sky bounce
        RenderSettings.ambientLight = new Color(0.024f, 0.031f, 0.055f);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.reflectionIntensity = 0.6f;
        RenderSettings.reflectionBounces = 1;

        // ---------- Fog ----------
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.022f, 0.029f, 0.048f);
        RenderSettings.fogDensity = 0.03f;

        // ---------- One directional light (moon) ----------
        Light moon = FindDirectional();
        if (moon == null)
        {
            var go = new GameObject("Moon (Directional)");
            moon = go.AddComponent<Light>();
            moon.type = LightType.Directional;
            Undo.RegisterCreatedObjectUndo(go, "Create Moon");
        }
        moon.transform.rotation = Quaternion.LookRotation(new Vector3(0.45f, -0.70f, -0.55f));
        moon.color = new Color(0.34f, 0.44f, 0.68f);
        moon.intensity = 1.1f;
        moon.renderMode = LightRenderMode.ForcePixel;
        moon.shadows = LightShadows.Soft;
        moon.shadowStrength = 0.85f;
        moon.shadowBias = 0.04f;
        moon.shadowNormalBias = 0.3f;
        moon.shadowNearPlane = 0.2f;
        moon.shadowResolution = LightShadowResolution.Medium;   // 1024 on mobile

        // ---------- Baked lighting ----------
        SetupLightingSettings();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[BLACKOUT] Night lighting applied. Next: mark your static geometry as Static, then Window > Rendering > Lighting > Generate Lighting.");
    }

    static Light FindDirectional()
    {
#if UNITY_2023_1_OR_NEWER
        var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
#else
        var lights = Object.FindObjectsOfType<Light>();
#endif
        foreach (var l in lights) if (l.type == LightType.Directional) return l;
        return null;
    }

    static void SetupLightingSettings()
    {
#if UNITY_2020_1_OR_NEWER
        Touched.Clear();
        var ls = new LightingSettings();
        AssetDatabase.CreateAsset(ls, SettingsDir + "/BlackoutLightingSettings.lighting");
        Lightmapping.lightingSettings = ls;

        var so = new SerializedObject(ls);
        // names differ slightly between Unity versions -> try both, warn if neither exists
        SetBool(so, "m_EnableBakedLightmaps", "m_BakedGI", true);
        SetBool(so, "m_EnableRealtimeLightmaps", "m_RealtimeGI", false);
        SetInt(so, "m_BakeResolution", null, 8);          // texels per unit
        SetInt(so, "m_AtlasSize", null, 1024);            // max lightmap size
        SetBool(so, "m_TextureCompression", null, true);
        SetBool(so, "m_AO", null, true);
        SetFloat(so, "m_AOMaxDistance", null, 1f);
        SetFloat(so, "m_CompAOExponent", null, 1f);
        SetFloat(so, "m_CompAOExponentDirect", null, 0f);
        SetFloat(so, "m_IndirectOutputScale", null, 1f);
        SetInt(so, "m_LightmapsBakeMode", null, 1);       // 0 = directional, 1 = non-directional
        SetInt(so, "m_MixedBakeMode", null, 2);           // 2 = Baked (no realtime shadow cost)
        SetInt(so, "m_PVRDirectSampleCount", null, 32);
        SetInt(so, "m_PVRSampleCount", null, 128);
        SetInt(so, "m_PVRBounces", null, 2);
        SetInt(so, "m_PVREnvironmentSampleCount", null, 64);
        SetInt(so, "m_PVRFilteringMode", null, 1);        // advanced
        SetBool(so, "m_PVREnvironmentMIS", null, true);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ls);
        AssetDatabase.SaveAssets();
        // Read every field back off the saved asset instead of trusting the write. A lighting field
        // that the editor renamed, retyped or refused leaves no other mark: the menu says it ran, the
        // asset says nothing changed, and the build bakes with the defaults. The counts below are the
        // difference between "I set it" and "it holds the value".
        so.Update();
        int held = 0, drifted = 0;
        foreach (var set in Touched)
        {
            var p = so.FindProperty(set.Key);
            float now = float.NaN;
            if (p != null)
            {
                switch (p.propertyType)
                {
                    case SerializedPropertyType.Integer: now = p.intValue; break;
                    case SerializedPropertyType.Enum: now = p.intValue; break;
                    case SerializedPropertyType.Float: now = p.floatValue; break;
                    case SerializedPropertyType.Boolean: now = p.boolValue ? 1f : 0f; break;
                }
            }
            if (float.IsNaN(now) || Mathf.Abs(now - set.Value) > 0.0001f)
            {
                drifted++;
                Debug.LogWarning("[BLACKOUT] lighting field did not hold its value: " + set.Key +
                                 " wanted " + set.Value + (float.IsNaN(now) ? " (property gone)" : " got " + now));
            }
            else held++;
        }
        Touched.Clear();
        Debug.Log("[BLACKOUT] LightingSettings created at " + SettingsDir + "/BlackoutLightingSettings.lighting"
                  + ", fields held " + held + " of " + (held + drifted));
#else
        Debug.LogWarning("[BLACKOUT] LightingSettings assets need Unity 2020.1+. Set the Lighting values by hand from the README table.");
#endif
    }

    // what was written, so it can be read back off the asset afterwards
    static readonly System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, float>> Touched =
        new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, float>>();

    static void SetBool(SerializedObject so, string a, string b, bool v)
    {
        var p = so.FindProperty(a) ?? (b != null ? so.FindProperty(b) : null);
        if (p != null) { p.boolValue = v; Touched.Add(new System.Collections.Generic.KeyValuePair<string, float>(p.propertyPath, v ? 1f : 0f)); }
        else Debug.LogWarning("[BLACKOUT] lighting field not found: " + a);
    }
    // Unity 6 turned some of these lighting fields from int into float, and setting intValue on a float
    // property only logs "type is not a supported int value" and drops the value silently. The setter
    // follows the property's real type instead of assuming one, and says which type it found when it
    // has to skip a field, so a renamed or retyped field shows up in the log instead of going missing.
    static void SetInt(SerializedObject so, string a, string b, int v)
    {
        var p = so.FindProperty(a) ?? (b != null ? so.FindProperty(b) : null);
        if (p == null) { Debug.LogWarning("[BLACKOUT] lighting field not found: " + a); return; }
        switch (p.propertyType)
        {
            case SerializedPropertyType.Integer: p.intValue = v; break;
            case SerializedPropertyType.Enum: p.intValue = v; break;
            case SerializedPropertyType.Float: p.floatValue = v; break;
            case SerializedPropertyType.Boolean: p.boolValue = v != 0; break;
            default:
                Debug.LogWarning("[BLACKOUT] lighting field " + a + " is " + p.propertyType + ", not a number, skipped");
                return;
        }
        Touched.Add(new System.Collections.Generic.KeyValuePair<string, float>(p.propertyPath, v));
    }
    static void SetFloat(SerializedObject so, string a, string b, float v)
    {
        var p = so.FindProperty(a) ?? (b != null ? so.FindProperty(b) : null);
        if (p != null) { p.floatValue = v; Touched.Add(new System.Collections.Generic.KeyValuePair<string, float>(p.propertyPath, v)); }
        else Debug.LogWarning("[BLACKOUT] lighting field not found: " + a);
    }

    static void EnsureDir(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parts = path.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }
}
