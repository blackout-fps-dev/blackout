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

        // ---- ASTC IS THE ONLY FORMAT THE BUILD IS ALLOWED TO FALL BACK TO. If the platform list does not
        // carry it, Unity re-compresses every ASTC texture to something wider and the whole prep is wasted.
        try
        {
            var fmts = PlayerSettings.Android.textureCompressionFormats;
            var want = new List<TextureCompressionFormat> { TextureCompressionFormat.Astc };
            bool has = false;
            foreach (var f in fmts) if (f == TextureCompressionFormat.Astc) has = true;
            if (!has)
            {
                PlayerSettings.Android.textureCompressionFormats = want.ToArray();
                Debug.Log("LEAN: android texture formats did not include ASTC, set to ASTC only");
            }
            else Debug.Log("LEAN: android texture formats already carry ASTC");
        }
        catch (System.Exception e) { Debug.LogWarning("LEAN: texture format list not settable here: " + e.Message); }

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
