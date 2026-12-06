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
        var icons = new Texture2D[sizes.Length];
        for (int i = 0; i < sizes.Length; i++) icons[i] = Scaled(src, sizes[i]);
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Android, icons);
        Debug.Log("ICON: launcher icon applied at " + sizes.Length + " sizes (" + string.Join(",", System.Array.ConvertAll(sizes, v => v.ToString())) + ")");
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
