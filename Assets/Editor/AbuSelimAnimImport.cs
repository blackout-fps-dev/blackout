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
        // ONLY THE RIG TYPE IS SET HERE. Writing clipAnimations back from OnPreprocessModel was tried and
        // taken out again: assigning it inside the preprocess marks the importer dirty, the import runs
        // again, the postprocessor runs again, and the editor never finishes opening the project - which is
        // exactly how three capture runs in a row hung right after the licensing lines with no capture log
        // at all. Bake Into Pose is set on the clips from the model's own inspector instead, where it is a
        // stored setting rather than something a preprocessor keeps rewriting.
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = true;
        Debug.Log("SHOTS: abu-selim import " + assetPath + " humanoid " + mi.animationType);
    }
}
