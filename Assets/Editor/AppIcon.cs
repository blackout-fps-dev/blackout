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

    static Texture2D Scaled(Texture2D src, int size)
    {
        var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(src, rt);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        return tex;
    }

}
