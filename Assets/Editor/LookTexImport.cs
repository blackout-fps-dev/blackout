using UnityEditor;
using UnityEngine;

// The street's textures are shipped as plain jpgs and set up here, so there is no editor step to forget
// and no import setting nobody can see in a diff: a normal map has to be imported AS a normal map or the
// Standard shader reads it as colour, and a roughness map has to be readable to be turned into the
// metallic-gloss map at load.
public class LookTexImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("Resources/LookTex/")) return;
        var t = (TextureImporter)assetImporter;
        bool normal = assetPath.Contains("_nor");
        t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        t.sRGBTexture = !normal && !assetPath.Contains("_rough");
        t.maxTextureSize = 1024;
        t.isReadable = true;              // the roughness map is read once at load to build smoothness
        t.mipmapEnabled = true;
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Trilinear;
        t.anisoLevel = 2;
        t.textureCompression = TextureImporterCompression.Compressed;
        t.compressionQuality = 70;
    }
}
