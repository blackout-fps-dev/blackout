using UnityEditor;
using UnityEngine;

// THE AI MATCHER READS THIS FOLDER BY NAME, SO THE CLIPS HAVE TO BE HUMANOID ON ARRIVAL.
// The ten Mixamo files are animation-only, authored on Mixamo's own skeleton, and the soldiers in this
// game are humanoid: without a humanoid rig the clips do not retarget and the matcher loads nothing
// usable. Bake Into Pose on the root is set for the same reason - these are in-place combat clips, and
// any root motion left in them would walk the soldier away from the pose the AI put him in.
public class AbuSelimAnimImport : AssetPostprocessor
{
    const string Dir = "Assets/Resources/Models/Anim/AbuSelim/";

    void OnPreprocessModel()
    {
        if (assetPath == null || !assetPath.StartsWith(Dir)) return;
        var mi = assetImporter as ModelImporter;
        if (mi == null) return;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = true;
        var clips = mi.defaultClipAnimations;
        foreach (var c in clips)
        {
            c.lockRootRotation = true;
            c.lockRootHeightY = true;
            c.lockRootPositionXZ = true;
            c.keepOriginalOrientation = true;
            c.keepOriginalPositionY = true;
            c.keepOriginalPositionXZ = true;
        }
        mi.clipAnimations = clips;
        Debug.Log("SHOTS: abu-selim import " + assetPath + " clips " + clips.Length + " humanoid " + mi.animationType);
    }
}
