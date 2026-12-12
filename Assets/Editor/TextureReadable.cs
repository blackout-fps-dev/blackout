// EVERY TEXTURE THE PREP READS HAS TO BE READABLE, AND THAT IS NOT THE DEFAULT.
// The build's prep calls GetPixels32 on textures, and a texture imported without Read/Write throws
// "texture data is either not readable, corrupted or does not exist" - which killed a build after 4:40 with
// no build error at all, and killed an earlier one the same way. This is applied to every texture under
// Resources/Models rather than to the one that crashed, because the class of failure is the same every time.
using UnityEditor;
using UnityEngine;

public class TextureReadable : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        string p = assetPath.Replace('\\', '/');
        if (!p.Contains("/Resources/Models/") && !p.Contains("/Resources/Blackout/")) return;
        var ti = (TextureImporter)assetImporter;
        if (ti.isReadable) return;
        ti.isReadable = true;
        Debug.Log("TEXTURE: made readable for the prep: " + p);
    }
}
