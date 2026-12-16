// THE LEAN BUILD. Same commit, same gameplay, same credits - only import settings that cost size are
// tightened, so the apk is worth downloading on a phone plan. Nothing here deletes an asset or changes a
// script: every knob below is an importer setting Unity applies at build time.
//
// It runs only when LEAN_BUILD=1, so the normal apk is untouched.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class LeanPrep
{
    public static bool Enabled => System.Environment.GetEnvironmentVariable("LEAN_BUILD") == "1";

    static readonly string[] Roots = { "Assets/BlackoutCity", "Assets/Resources" };

    public static void Run()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int models = 0, textures = 0, sounds = 0;

        // ---- ARM64 ALONE. Already the release setting, asserted here so the lean apk cannot quietly grow a
        // 32-bit slice if the setting drifts.
        var arch = PlayerSettings.Android.targetArchitectures;
        if (arch != AndroidArchitecture.ARM64)
        {
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            Debug.Log("LEAN: architectures " + arch + " -> ARM64");
        }
        Debug.Log("LEAN: architectures " + PlayerSettings.Android.targetArchitectures);

        // ---- WHAT FORMATS THE PLATFORM WILL ACCEPT. Read through reflection rather than by naming the enum
        // member: this editor's TextureCompressionFormat has no Astc member, and naming it failed the compile
        // on the first lean run. The list only needs to be reported - if ASTC is missing from it the per-texture
        // settings below are re-compressed at build time and the log has to say so.
        try
        {
            var prop = typeof(PlayerSettings.Android).GetProperty("textureCompressionFormats",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (prop == null) Debug.Log("LEAN: this editor has no android texture format list");
            else
            {
                var arr = prop.GetValue(null) as System.Array;
                var names = new List<string>();
                if (arr != null) foreach (var v in arr) names.Add(v == null ? "null" : v.ToString());
                Debug.Log("LEAN: android texture formats allowed: " + string.Join(",", names.ToArray()));
            }
        }
        catch (System.Exception e) { Debug.LogWarning("LEAN: format list not readable: " + e.Message); }

        // ---- TEXTURES: ASTC 6x6 with mipmaps. Size is decided per asset by the rule below, not by one
        // number for the whole project.
        int bigCount = 0, smallCount = 0, uiCount = 0;
        foreach (var path in Files(Roots, new[] { ".png", ".jpg", ".jpeg", ".tga", ".psd", ".exr", ".hdr" }))
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            try
            {
                string low = path.ToLowerInvariant();
                // THE ATLAS IS THE WHOLE MAP'S SURFACE. Every wall, road and kerb samples this one sheet,
                // so a lean pass that halves it halves the detail of the entire city. It is left alone.
                if (low.Contains("mapatlas")) continue;
                bool isNormal = low.Contains("_normal") || low.Contains("_bump") || low.Contains("_nor_") || low.Contains("_nrm");
                bool isUi = low.Contains("/ui/") || low.Contains("/icons/") || low.Contains("/branding/");
                // THE STREET KEEPS ITS SIZE. Ground, walls and anything big in frame stay where the release
                // pass already put them; only the small and the far are dropped, because those are the ones
                // nobody can tell apart on a phone and they cost the least to lose.
                bool small = low.Contains("/props/") || low.Contains("trashbag") || low.Contains("chair")
                          || low.Contains("tyre") || low.Contains("hydrant") || low.Contains("manhole")
                          || low.Contains("chalkboard") || low.Contains("utility_box") || low.Contains("aircon")
                          || low.Contains("cables") || low.Contains("pipes") || low.Contains("planter")
                          || low.Contains("sign") || low.Contains("generator") || low.Contains("seating");
                // THE RULE, IN THE OWNER'S WORDS: ground, walls and anything big in the frame stay ASTC 6x6
                // at 1024 as they are; only the small or distant things drop to 512 or 256. So the big
                // bucket keeps whatever the asset already had, capped at 1024, and only the small bucket
                // is cut. The earlier pass cut the street to 512 as well, which is not what was asked for.
                int max = isUi ? 256 : (small ? 256 : Mathf.Min(1024, ti.maxTextureSize > 0 ? ti.maxTextureSize : 1024));
                if (isUi) uiCount++; else if (small) smallCount++; else bigCount++;
                if (isNormal && ti.textureType != TextureImporterType.NormalMap) ti.textureType = TextureImporterType.NormalMap;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.maxTextureSize = max;
                ti.mipmapEnabled = !isUi;
                // EXR AND HDR ARE THE ONES THE RELEASE PASS NEVER TOUCHED: it only walked png/jpg/tga/psd,
                // so every normal map that shipped as .exr was imported at full float size.
                if (low.EndsWith(".exr") || low.EndsWith(".hdr")) ti.sRGBTexture = !isNormal;
                var a = ti.GetPlatformTextureSettings("Android");
                a.overridden = true;
                a.maxTextureSize = max;
                a.format = isUi ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
                a.compressionQuality = 50;
                ti.SetPlatformTextureSettings(a);
                ti.SaveAndReimport();
                textures++;
            }
            catch (System.Exception e) { Debug.LogWarning("LEAN texture " + path + ": " + e.Message); }
        }
        Debug.Log("LEAN: textures " + textures + " recompressed - big/street " + bigCount +
            " kept at up to 1024, small/distant " + smallCount + " at 256, ui " + uiCount + " at 256, mipmaps on");

        // ---- MESHES AND CLIPS. Medium mesh compression drops vertex precision nobody sees on a phone, and
        // Optimal animation compression keys the clips by error instead of keeping every authored key. Both
        // are the Unity defaults for a mobile game and neither changes what the clips do.
        foreach (var path in Files(Roots, new[] { ".fbx" }))
        {
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) continue;
            try
            {
                mi.meshCompression = ModelImporterMeshCompression.Medium;
                mi.animationCompression = ModelImporterAnimationCompression.Optimal;
                mi.SaveAndReimport();
                models++;
            }
            catch (System.Exception e) { Debug.LogWarning("LEAN model " + path + ": " + e.Message); }
        }
        Debug.Log("LEAN: models " + models + " set to medium mesh compression and optimal animation compression");

        // ---- SOUND: Vorbis on the music beds, which are the only clips big enough to matter.
        foreach (var path in Files(Roots, new[] { ".wav", ".ogg", ".mp3" }))
        {
            var ai = AssetImporter.GetAtPath(path) as AudioImporter;
            if (ai == null) continue;
            try
            {
                var s = ai.defaultSampleSettings;
                if (s.compressionFormat != AudioCompressionFormat.Vorbis)
                {
                    s.compressionFormat = AudioCompressionFormat.Vorbis;
                    s.quality = 0.4f;
                    ai.defaultSampleSettings = s;
                    ai.SaveAndReimport();
                    sounds++;
                }
            }
            catch (System.Exception e) { Debug.LogWarning("LEAN audio " + path + ": " + e.Message); }
        }
        Debug.Log("LEAN: audio " + sounds + " set to Vorbis 0.4");

        sw.Stop();
        Debug.Log("LEAN: done in " + sw.Elapsed.TotalSeconds.ToString("F0") + " s");
    }

    static IEnumerable<string> Files(string[] roots, string[] exts)
    {
        foreach (var root in roots)
        {
            if (!Directory.Exists(root)) continue;
            foreach (var f in Directory.GetFiles(root, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                foreach (var e in exts) if (ext == e) { yield return f.Replace('\\', '/'); break; }
            }
        }
    }
}
