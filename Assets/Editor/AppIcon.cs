using System.IO;
using UnityEditor;
using UnityEngine;
#if UNITY_ANDROID
using UnityEditor.Android;
using UnityEditor.Build;
#endif

// The launcher icon, through Unity's own icon setting.
//
// The obvious route - dropping the png set into Assets/Plugins/Android/res - is gone: this editor
// refuses to build with a resources folder there ("OBSOLETE - Providing Android resources in
// Assets/Plugins/Android/res was removed"). So the icon is scaled here to every size the Android
// target asks for and handed to PlayerSettings, which is the supported way and produces the
// adaptive icon on its own.
//
// The set is the BLACKOUT emblem from the front end kit: five finished squares (48 to 192), an
// adaptive foreground and background at 432, a 512 that only the store uses, and the 1024 master it
// was all scaled from. They live in Assets/Branding and not in ProjectSettings, because this
// repository keeps no ProjectSettings.asset at all: every player setting is written at build time by
// BuildScript.ApplySettings, so an icon saved into that asset would not exist on the builder and the
// build would pack Unity's default mark instead.
//
// The previous CRIMSON SLASH set is kept whole in Assets/Branding/crimson. Switching back is one
// constant: point Branding at that folder, or copy its files over these.
public static class AppIcon
{
    const string Source = "Assets/Branding/icon_master.png";   // the 1024 master every size is scaled from
    const string Branding = "Assets/Branding";
    const string Dir = "Assets/AppIcons";
    static readonly int[] Sizes = { 48, 72, 96, 144, 192 };

    [MenuItem("FPS/Apply launcher icon")]
    public static void Run()
    {
        int[] sizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Android);
        Directory.CreateDirectory(Dir);
        var icons = new Texture2D[sizes.Length];
        for (int i = 0; i < sizes.Length; i++)
        {
            // The first version of this handed Unity textures that existed only in memory. Player
            // settings cannot serialise those, so the build that ran afterwards saw no icon at all
            // and packed the default Unity mark - which is exactly what the apk check found. Every
            // size is written to a real asset here and the asset is what gets assigned.
            string path = Dir + "/icon_" + sizes[i] + ".png";
            var tex = Finished(sizes[i]);
            if (tex == null)
            {
                var src = Load(Source);
                if (src == null)
                {
                    Debug.LogWarning("ICON: no finished icon in " + Branding + " and no source at " + Source + ", the default mark stays");
                    return;
                }
                tex = Scaled(src, sizes[i]);
            }
            LogAlpha(tex, sizes[i]);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
            icons[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Android, icons);
        AssetDatabase.SaveAssets();
        // read it straight back: if the settings did not keep the textures, this says so in the log
        // instead of leaving it to be discovered on the phone
        var back = PlayerSettings.GetIconsForTargetGroup(BuildTargetGroup.Android);
        int kept = 0;
        for (int i = 0; i < back.Length && i < icons.Length; i++) if (back[i] != null && icons[i] != null && back[i].name == icons[i].name) kept++;
        Debug.Log("ICON: launcher icon applied at " + sizes.Length + " sizes (" + string.Join(",", System.Array.ConvertAll(sizes, v => v.ToString())) +
                  "), read back " + kept + "/" + icons.Length + " from " + Dir);
#if UNITY_ANDROID
        Adaptive();
#endif
    }

    // A new texture at the requested size, made from the finished set: the exact square when the set
    // carries that size, the next larger one scaled down when it does not (the 36 slot is the only
    // one the set leaves out), and the largest scaled up rather than quietly falling back to the old
    // helmet. Always a copy, so the caller can destroy what it gets without touching the asset.
    static Texture2D Finished(int size)
    {
        var exact = Load(Branding + "/icon_" + size + ".png");
        if (exact != null) return Copy(exact);
        int pick = -1;
        for (int i = 0; i < Sizes.Length; i++)
            if (Sizes[i] > size && (pick < 0 || Sizes[i] < Sizes[pick])) pick = i;
        if (pick < 0)
            for (int i = 0; i < Sizes.Length; i++)
                if (pick < 0 || Sizes[i] > Sizes[pick]) pick = i;
        if (pick < 0) return null;
        var big = Load(Branding + "/icon_" + Sizes[pick] + ".png");
        return big == null ? null : Scaled(big, size);
    }

    // Android 8 and up draws the icon from two layers, and both arrive finished at 432, so nothing
    // is scaled here: layer 0 is the foreground (the slash on transparency), layer 1 the background.
#if UNITY_ANDROID
    static void Adaptive()
    {
        var fg = Load(Branding + "/icon_adaptive_fg_432.png");
        var bg = Load(Branding + "/icon_adaptive_bg_432.png");
        if (fg == null || bg == null)
        {
            Debug.LogWarning("ICON: adaptive layers missing under " + Branding + ", the launcher falls back to the square");
            return;
        }
        try
        {
            var kind = AndroidPlatformIconKind.Adaptive;
            var slots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            int filled = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].maxLayerCount < 2) continue;
                slots[i].SetTextures(fg, bg);
                filled++;
            }
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, slots);
            Debug.Log("ICON: adaptive layers set on " + filled + "/" + slots.Length + " slots");
        }
        catch (System.Exception e) { Debug.LogWarning("ICON: adaptive icon not set: " + e.Message); }
    }
#endif

    static Texture2D Copy(Texture2D src)
    {
        var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        t.SetPixels32(src.GetPixels32());
        t.Apply();
        return t;
    }

    // Loaded textures have to be readable before their pixels can be read: an icon imported with the
    // default settings is not, and reading it throws instead of returning the colour.
    static Texture2D Load(string path)
    {
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (t == null) return null;
        if (!t.isReadable)
        {
            MakeReadable(path);
            t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        return t;
    }

    static void MakeReadable(string path)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;
        ti.isReadable = true;
        ti.mipmapEnabled = false;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.alphaIsTransparency = true;
        ti.SaveAndReimport();
    }

    // The first version of this resized on the GPU with a RenderTexture. On the cloud builder there is
    // no graphics device, so the blit produced nothing and every launcher icon came out transparent -
    // packed in the apk, visible nowhere. This is a plain box filter over the pixels: slower, but it
    // gives the same result on a build server as on a desk with a graphics card.
    static Texture2D Scaled(Texture2D src, int size)
    {
        var sp = src.GetPixels32();
        int sw = src.width, sh = src.height;
        var dst = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            int y0 = y * sh / size, y1 = Mathf.Max(y0 + 1, (y + 1) * sh / size);
            for (int x = 0; x < size; x++)
            {
                int x0 = x * sw / size, x1 = Mathf.Max(x0 + 1, (x + 1) * sw / size);
                int r = 0, g = 0, b = 0, a = 0, n = 0;
                for (int yy = y0; yy < y1; yy++)
                    for (int xx = x0; xx < x1; xx++)
                    {
                        var c = sp[yy * sw + xx];
                        r += c.r; g += c.g; b += c.b; a += c.a; n++;
                    }
                if (n == 0) n = 1;
                dst[y * size + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), (byte)(a / n));
            }
        }
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels32(dst);
        tex.Apply();
        return tex;
    }

    // What the generated icon actually contains: a transparent icon is packed without complaint, so
    // the only way to know is to print the numbers next to it in the build log.
    static void LogAlpha(Texture2D t, int size)
    {
        var px = t.GetPixels32();
        long sum = 0; int opaque = 0;
        for (int i = 0; i < px.Length; i++) { sum += px[i].a; if (px[i].a > 200) opaque++; }
        float avg = px.Length > 0 ? (float)sum / px.Length : 0f;
        Debug.Log("ICON: " + size + "x" + size + " avg alpha " + avg.ToString("F1") + "/255, opaque pixels " + opaque + "/" + px.Length);
    }

}
