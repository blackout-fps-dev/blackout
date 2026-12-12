// THE CIVILIAN CHARACTER IS IMPORTED AS A HUMANOID, NOT AS A GENERIC RIG.
// A generic import gives no avatar, so a Mixamo clip cannot drive it and the character stands in its A-pose in
// every frame - which is the same picture as a broken rig, and it wastes a run to find out. Humanoid with
// CreateFromThisModel is the same import path the clips needed today: the file's own avatar, and the clip
// retargeted onto it at runtime.
using UnityEditor;

public class CivilianImport : AssetPostprocessor
{
    private static readonly string[] Targets =
    {
        "Models/Civilian/Civilian_LOD0.fbx",
        "Models/Civilian/Civilian_LOD1.fbx",
        "Models/Karim/josh_final.fbx",
        "Models/Tactical/Soldier_Tactical_LOD0.fbx",
        // THE HERO'S OWN FILE. It arrived Generic, so it had no avatar and no Animator at all - the arms prefab
        // built from it came out with 48 bone transforms and nothing to drive them, and the rig gave up on the
        // line after "viewmodel mesh". Humanoid with CreateFromThisModel gives it the same import path the rifle
        // clips use, so the clips retarget onto it instead of playing nothing.
        "Mixamo/Characters/gas_mask_clean.fbx",
    };

    void OnPreprocessModel()
    {
        string path = assetPath.Replace('\\', '/');
        bool match = false;
        foreach (var t in Targets)
            if (path.EndsWith(t, System.StringComparison.OrdinalIgnoreCase)) { match = true; break; }
        if (!match) return;

        ModelImporter mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = true;
        mi.importBlendShapes = false;
        mi.optimizeGameObjects = false;   // the hand bone has to stay addressable to hang the weapon on it
    }
}
