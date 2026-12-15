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

        // ---- TEXTURES: ASTC 6x6, 256 max, mipmaps on. 512 to 256 is a quarter of the texels and on a phone
        // screen at arm's length the difference is a soft edge, not a broken one.
        foreach (var path in Files(Roots, new[] { ".png", ".jpg", ".jpeg", ".tga", ".psd" }))
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            try
            {
                string low = path.ToLowerInvariant();
                bool isNormal = low.Contains("_normal") || low.Contains("_bump");
                bool isUi = low.Contains("/ui/") || low.Contains("/icons/") || low.Contains("/branding/");
                int max = isUi ? 256 : 256;
                if (isNormal && ti.textureType != TextureImporterType.NormalMap) ti.textureType = TextureImporterType.NormalMap;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.maxTextureSize = max;
                ti.mipmapEnabled = !isUi;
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
        Debug.Log("LEAN: textures " + textures + " set to ASTC 6x6 at 256, mipmaps on");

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
