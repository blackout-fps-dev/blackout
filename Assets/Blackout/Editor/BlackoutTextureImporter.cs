using UnityEngine;
using UnityEditor;

// BLACKOUT - import settings for the texture pack (Built-in RP, mobile).
// Drop the Textures folder anywhere under Assets/Blackout/ and these rules apply automatically:
//   *_Albedo            sRGB, 1024, ASTC 6x6, mipmaps + streaming
//   *_Normal            linear, normal map, 1024, ASTC 6x6
//   *_MetallicOcclusion linear, 1024, ASTC 6x6, no sRGB
//   *_Opacity           linear, 1024, alpha = from grayscale
public class BlackoutTextureImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Blackout/Textures/")) return;
        var ti = (TextureImporter)assetImporter;
        string n = System.IO.Path.GetFileNameWithoutExtension(assetPath);

        ti.textureType = n.EndsWith("_Normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
        ti.sRGBTexture = n.EndsWith("_Albedo") || n.EndsWith("_AlbedoSmoothness") || n.EndsWith("_Emissive");
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = n.EndsWith("_Opacity");
        ti.mipmapEnabled = true;
        ti.streamingMipmaps = true;
        ti.streamingMipmapsPriority = 0;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.filterMode = FilterMode.Trilinear;
        ti.anisoLevel = 2;
        ti.maxTextureSize = 1024;
        ti.textureCompression = TextureImporterCompression.Compressed;
        ti.compressionQuality = 50;
        ti.npotScale = TextureImporterNPOTScale.None;

        var android = ti.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.maxTextureSize = 1024;
        android.format = TextureImporterFormat.ASTC_6x6;
        android.compressionQuality = 50;
        ti.SetPlatformTextureSettings(android);

        var ios = ti.GetPlatformTextureSettings("iPhone");
        ios.overridden = true;
        ios.maxTextureSize = 1024;
        ios.format = TextureImporterFormat.ASTC_6x6;
        ti.SetPlatformTextureSettings(ios);
    }
}
