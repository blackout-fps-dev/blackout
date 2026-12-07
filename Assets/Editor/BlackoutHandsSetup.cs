// Builds the animator controller for the hands rig out of the clips the CC-BY model carries, the same
// way the old arms controller was built. A cloud build starts with an empty Library, so the model is
// force-imported first or the clips are invisible.
using UnityEditor;
using UnityEngine;

public static class BlackoutHandsSetup
{
    const string Gltf = "Assets/Resources/Hands/AK74M/scene.gltf";
    const string Path = "Assets/Resources/Hands/AK74M/AK.controller";

    public static void Run()
    {
        if (!System.IO.File.Exists(Gltf)) { Debug.Log("HANDS: no " + Gltf); return; }
        AssetDatabase.ImportAsset(Gltf, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);

        AnimationClip idle = null, shoot = null, reload = null;
        int seen = 0;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Gltf))
        {
            var c = o as AnimationClip;
            if (c == null || c.name.StartsWith("__preview__")) continue;
            seen++;
            string n = c.name.ToLower();
            Debug.Log("HANDS: clip " + c.name + " " + c.length.ToString("F2") + "s");
            if (idle == null && n.Contains("idle")) idle = c;
            else if (shoot == null && (n.Contains("shot") || n.Contains("fire"))) shoot = c;
            else if (reload == null && n.Contains("reload")) reload = c;
        }
        Debug.Log("HANDS: " + seen + " clips in the model");
        if (idle == null) { Debug.LogWarning("HANDS: no idle clip in the model"); return; }
        if (AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(Path) != null)
        {
            Debug.Log("HANDS: controller already there");
            return;
        }

        var ac = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(Path);
        ac.AddParameter("shoot", AnimatorControllerParameterType.Trigger);
        ac.AddParameter("reload", AnimatorControllerParameterType.Trigger);
        var sm = ac.layers[0].stateMachine;
        var sIdle = sm.AddState("Idle");
        sIdle.motion = idle;
        sm.defaultState = sIdle;

        if (shoot != null)
        {
            var s = sm.AddState("Shoot");
            s.motion = shoot;
            var t = sm.AddAnyStateTransition(s);
            t.AddCondition(AnimatorConditionMode.If, 0f, "shoot");
            t.hasExitTime = false; t.duration = 0.06f; t.canTransitionToSelf = false;
            var back = s.AddTransition(sIdle);
            back.hasExitTime = true; back.exitTime = 0.85f; back.duration = 0.06f;
        }
        if (reload != null)
        {
            var s = sm.AddState("Reload");
            s.motion = reload;
            var t = sm.AddAnyStateTransition(s);
            t.AddCondition(AnimatorConditionMode.If, 0f, "reload");
            t.hasExitTime = false; t.duration = 0.08f; t.canTransitionToSelf = false;
            var back = s.AddTransition(sIdle);
            back.hasExitTime = true; back.exitTime = 0.95f; back.duration = 0.08f;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("HANDS: controller written with " + sm.states.Length + " states, idle " + idle.name
            + ", shoot " + (shoot != null ? shoot.name : "none") + ", reload " + (reload != null ? reload.name : "none"));
    }
}
