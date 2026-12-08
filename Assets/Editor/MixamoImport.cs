using UnityEditor;
using UnityEngine;

// Mixamo import: the rig settings this pack needs, applied from a menu item instead of by hand.
//
// All fifteen files carry 66 mixamorig: bones, but not the same 66: the three characters have
// mixamorig:Hips_skin where the twelve clips have mixamorig:Hipsf, and rifle_walk has Hipsd. Under
// Humanoid that difference disappears, because the avatar is built from the bone names and the human
// description rather than from the transform path. Under Generic it does not: Generic binds by path,
// so the clips would come in with nothing driving the hips. That is the whole reason for this file.
//
// Characters: Create From This Model. Clips: Copy From Other Avatar, source = the first character
// avatar. In-place clips get their root baked into the pose, or the model drifts off its transform.
public static class MixamoImport
{
    const string Root = "Assets/Mixamo";

    static readonly string[] Characters = { "swat_guy_clean", "gas_mask_clean", "morak_clean" };

    static readonly string[] Clips =
    {
        "rifle_idle", "rifle_walk", "rifle_run", "firing_rifle", "reload", "hit_reaction",
        "death_front", "knife_stab", "grenade_throw", "crouch_idle", "crouch_walk", "jump_inplace"
    };

    // authored in place: without baking the root into the pose the model slides away from its
    // transform and the soldier walks out of his own collider
    static readonly string[] InPlace = { "rifle_walk", "rifle_run", "crouch_walk", "jump_inplace" };

    [MenuItem("FPS/Mixamo/Import as humanoid")]
    public static void Run()
    {
        Avatar avatar = null;

        foreach (var name in Characters)
        {
            string path = Root + "/Characters/" + name + ".fbx";
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) { Debug.LogError("MIXAMO: no importer at " + path); continue; }
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.SaveAndReimport();
            if (avatar == null) avatar = FindAvatar(path);
            Debug.Log("MIXAMO: character " + name + " imported as humanoid");
        }

        if (avatar == null)
        {
            Debug.LogError("MIXAMO: no avatar was created, so the clips have nothing to retarget to");
            return;
        }

        foreach (var name in Clips)
        {
            string path = Root + "/Clips/" + name + ".fbx";
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) { Debug.LogError("MIXAMO: no importer at " + path); continue; }

            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            imp.sourceAvatar = avatar;

            bool inPlace = System.Array.IndexOf(InPlace, name) >= 0;
            var clips = imp.defaultClipAnimations;
            for (int i = 0; i < clips.Length; i++)
            {
                // bake into pose is the lock set, and keeping the original means the pose does not
                // also carry the offset it was baked from
                clips[i].lockRootRotation = inPlace;
                clips[i].lockRootHeightY = inPlace;
                clips[i].lockRootPositionXZ = inPlace;
                clips[i].keepOriginalOrientation = !inPlace;
                clips[i].keepOriginalPositionY = !inPlace;
                clips[i].keepOriginalPositionXZ = !inPlace;
            }
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
            Debug.Log("MIXAMO: clip " + name + (inPlace ? " imported in place" : " imported") + " on avatar " + avatar.name);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("MIXAMO: done, " + Clips.Length + " clips retargeted to " + avatar.name);
    }

    static Avatar FindAvatar(string modelPath)
    {
        foreach (var a in AssetDatabase.LoadAllAssetsAtPath(modelPath))
            if (a is Avatar) return (Avatar)a;
        return null;
    }
}
