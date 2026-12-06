using System.IO;
using UnityEditor;
using UnityEngine;

// The launcher icon, through Unity's own icon setting.
//
// The obvious route - dropping the png set into Assets/Plugins/Android/res - is gone: this editor
// refuses to build with a resources folder there ("OBSOLETE - Providing Android resources in
// Assets/Plugins/Android/res was removed"). So the helmet is scaled here to every size the Android
// target asks for and handed to PlayerSettings, which is the supported way and produces the
// adaptive icon on its own.
public static class AppIcon
{
    const string Source = "Assets/Editor/AppIconSource.png";
    const string Dir = "Assets/AppIcons";

    [MenuItem("FPS/Apply launcher icon")]
    public static void Run()
    {
        var src = AssetDatabase.LoadAssetAtPath<Texture2D>(Source);
        if (src == null)
        {
            Debug.LogWarning("ICON: no source texture at " + Source + ", the default mark stays");
            return;
        }
        if (!src.isReadable) MakeReadable(Source);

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
            var tex = Scaled(src, sizes[i]);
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
    }

    static void MakeReadable(string path)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;
        ti.isReadable = true;
        ti.mipmapEnabled = false;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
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
