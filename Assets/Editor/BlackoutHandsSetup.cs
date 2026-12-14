// Builds the animator controller for the hands rig out of the clips the CC-BY model carries, the same
// way the old arms controller was built. A cloud build starts with an empty Library, so the model is
// force-imported first or the clips are invisible.
using UnityEditor;
using UnityEngine;

public static class BlackoutHandsSetup
{
    // the self-contained .glb, not the .gltf: the .gltf's external .bin and textures are what the
    // importer could not resolve in a clean checkout, which is why this log said NULL and 0 clips
    const string Gltf = "Assets/Resources/Hands/AK74M/AK74M_mobile.glb";
    const string Path = "Assets/Resources/Hands/AK74M/AK.controller";

    public static void Run()
    {
        if (!System.IO.File.Exists(Gltf)) { Debug.Log("HANDS: no " + Gltf); return; }
        // A COLD LIBRARY HAS NOT IMPORTED ANYTHING YET. The frames workflow checks out fresh and starts a
        // second editor with no Library; there every texture in this folder answered "no importer, file
        // missing" and the model came back null on four attempts in a row, because the four attempts ran
        // milliseconds apart inside the same un-imported moment. The folder is imported recursively first,
        // so the model's own .bin and textures exist before anything asks for the model.
        try
        {
            AssetDatabase.ImportAsset("Assets/Resources/Hands/AK74M",
                ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }
        catch (System.Exception e) { Debug.LogWarning("HANDS: folder import " + e.Message); }
        // THE FIRST IMPORT OF A SCRIPTED ASSET CAN COME BACK EMPTY. In the log of one build the same
        // script ran twice and the first run reported "editor model NULL, 0 clips" while a later run in
        // the same build reported the model, its three renderers and all eight clips. A cloud build
        // starts from an empty Library, so the importer has not finished when the synchronous import
        // returns. Importing once and trusting the answer is what makes the result depend on the order
        // the build happens to call this in, so it is retried until the asset is really there.
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(Gltf);
        for (int attempt = 1; pf == null && attempt <= 4; attempt++)
        {
            Debug.Log("HANDS: import attempt " + attempt + " came back empty, importing again");
            AssetDatabase.ImportAsset(Gltf, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.SaveAssets();
            pf = AssetDatabase.LoadAssetAtPath<GameObject>(Gltf);
        }
        // the player loads this by Resources path, so say here whether it is a GameObject at all: a null
        // here is why the rig would silently stay out of the game
        Debug.Log("HANDS: editor model " + (pf != null
            ? "ok " + pf.name + " renderers " + pf.GetComponentsInChildren<Renderer>(true).Length
              + " animator " + (pf.GetComponentInChildren<Animator>() != null)
            : "NULL - the player will not find it either"));

        AnimationClip idle = null, shoot = null, reload = null, walk = null, run = null, draw = null;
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
            // THREE RELOAD CLIPS IN THIS MODEL: AK_Reload, AK_Reload_var2 and AK_Reload_full. Taking the
            // first name that contains "reload" makes which one plays depend on the order the importer
            // lists them in, which is not a decision anybody made. The plain one is the reload; the
            // other two are alternates and are named as such.
            else if (n.Contains("reload") && !n.Contains("_var") && !n.Contains("full")) reload = c;
            // THE TWO CLIPS THAT WERE ALWAYS IN THE MODEL AND NEVER IN THE CONTROLLER. He said the hands do not
            // move when he runs, and he is right: AK_Walk and AK_Run are in this .glb and the controller was
            // written with idle, shoot and reload only, so the arms sat in the idle hold however fast he moved.
            else if (walk == null && n.Contains("walk")) walk = c;
            else if (run == null && n.Contains("run")) run = c;
            else if (draw == null && n.Contains("draw")) draw = c;
        }
        Debug.Log("HANDS: " + seen + " clips in the model");
        if (idle == null) { Debug.LogWarning("HANDS: no idle clip in the model"); return; }
        var existing = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(Path);
        if (existing != null)
        {
            // A CONTROLLER THAT IS ALREADY THERE IS BROUGHT UP TO DATE, NOT SKIPPED. It is a generated asset, and
            // skipping it is why a workspace that already had one kept the three states and never got walk, run
            // or draw. Only the missing states are added, so nothing that already works is rewritten.
            var sm0 = existing.layers[0].stateMachine;
            int added = 0;
            added += AddIfMissing(sm0, "Walk", walk);
            added += AddIfMissing(sm0, "Run", run);
            added += AddIfMissing(sm0, "Draw", draw);
            added += AddIfMissing(sm0, "Shoot", shoot);
            added += AddIfMissing(sm0, "Reload", reload);
            if (added > 0) { EditorUtility.SetDirty(existing); AssetDatabase.SaveAssets(); }
            Debug.Log("HANDS: controller already there, " + added + " states added, now " + sm0.states.Length);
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
        }
        if (reload != null)
        {
            var s = sm.AddState("Reload");
            s.motion = reload;
        }
        if (walk != null) { var s = sm.AddState("Walk"); s.motion = walk; }
        if (run != null) { var s = sm.AddState("Run"); s.motion = run; }
        if (draw != null) { var s = sm.AddState("Draw"); s.motion = draw; }
        // no transitions and no conditions: the rig plays a state by name and comes back on its own
        // timer. AnimatorConditionMode is not in this project's editor namespaces, and a controller with
        // states only is enough when the caller decides what plays.
        AssetDatabase.SaveAssets();
        Debug.Log("HANDS: controller written with " + sm.states.Length + " states, idle " + idle.name
            + ", shoot " + (shoot != null ? shoot.name : "none") + ", reload " + (reload != null ? reload.name : "none")
            + ", walk " + (walk != null ? walk.name : "none") + ", run " + (run != null ? run.name : "none")
            + ", draw " + (draw != null ? draw.name : "none"));
    }

    // adds a state only when the name is not already there and the clip exists
    static int AddIfMissing(UnityEditor.Animations.AnimatorStateMachine sm, string name, AnimationClip clip)
    {
        if (clip == null) return 0;
        foreach (var st in sm.states)
            if (st.state != null && st.state.name == name) return 0;
        var s2 = sm.AddState(name);
        s2.motion = clip;
        return 1;
    }
}
