// Copies the resource asset that ships inside the Post Processing package into Resources, so the layer
// this game creates in code can load it. A script-created layer has no asset reference of its own.
#if UNITY_POST_PROCESSING_STACK_V2
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

public static class BlackoutPostFXSetup
{
    const string Dst = "Assets/Resources/PostProcessResources.asset";

    public static void Run()
    {
        if (AssetDatabase.LoadAssetAtPath<PostProcessResources>(Dst) != null)
        {
            Debug.Log("GFX: PostFX resources already in Resources");
            return;
        }
        foreach (var g in AssetDatabase.FindAssets("PostProcessResources"))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            if (!p.EndsWith("PostProcessResources.asset")) continue;
            if (p.StartsWith("Assets/")) continue;
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            AssetDatabase.DeleteAsset(Dst);
            if (AssetDatabase.CopyAsset(p, Dst))
            {
                AssetDatabase.ImportAsset(Dst, ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("GFX: PostFX resources copied from " + p);
                return;
            }
        }
        Debug.LogWarning("GFX: PostFX resources asset not found inside the package");
    }
}
#endif
