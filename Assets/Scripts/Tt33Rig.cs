using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// The TT-33 view model: the pistol, its own two arms, and the eight clips that came with them.
//
// The package ships the arms holding the pistol, so this rig replaces the rifle rig while the pistol is
// the weapon in hand instead of putting a pistol mesh into a rifle hold. The nodes the package names
// are the ones this file binds to: Gun, ArmR, ArmL, MagOld, MagNew, TT33_MuzzleBore,
// TT33_FrontSight, TT33_RearSight. Nothing here guesses an offset: the model is placed by the camera
// node the package carries, the same way HandsRig is placed by the AK's own camera bone.
//
// Clips are played through Playables, the pattern Human already uses in this project, because a
// runtime AnimatorController cannot be built in a player: eight clip playables go into one mixer and
// the state machine here sets their weights. One-shots (Fire, Aim_Fire, Equip) are driven by a timer,
// Reload_Full is driven by the game's own reload timer so the magazine comes out when the reload bar
// says it does, and the two aim poses cross-fade on the aim value.
public class Tt33Rig : MonoBehaviour
{
    const string ModelPath = "Hands/TT33/TT33_mobile";
    // The arms are this package's own meshes with this package's own atlas, so the rifle's arm map
    // cannot be dropped on them: the UVs belong to a different texture. These five are the package's
    // own albedos, pulled out of the glb into loose files so HandsTextureImport pins them the same way
    // it pins the rifle's. An arm material with no map bound draws the shader's white, which is the
    // flat white the phone showed while the rifle's arms were correct.
    static readonly string[] ArmMapKey = { "glove_black_r", "glove_black_l", "sleeve", "barer", "barel" };
    static readonly string[] ArmMapFile = {
        "Hands/TT33/tt33_glove_r_albedo", "Hands/TT33/tt33_glove_l_albedo",
        "Hands/TT33/tt33_sleeve_albedo", "Hands/TT33/tt33_barehand_r_albedo", "Hands/TT33/tt33_barehand_l_albedo" };
    // the package's own reload cues, in seconds into Reload_Full (Sound_Effects/timings.csv)
    static readonly float[] ReloadCueAt = { 0.90f, 2.15f, 2.96f, 3.25f };
    static readonly string[] ReloadCueName = { "mag_out", "mag_in", "slide_back", "slide_forward" };

    Transform camT, muzzle, frontSight, rearSight, armR, armL, magOld, magNew, slide, model;
    Vector3 hipPos; Quaternion hipRot;
    // how far in front of the eye the rear sight sits when the sights are up: the eye relief of a
    // view model, not of a real pistol held at arm's length
    const float EyeRelief = 0.20f;
    // WHERE THE PISTOL IS DRAWN. The package framed its own camera 6 cm behind the slide, inside the near
    // clip, so the weapon was invisible. 0.38 m from the eye is the distance the rifle's own hip pose uses
    // and it keeps the sights readable.
    const float ViewDist = 0.38f;
    // WHERE THE RIG SITS WHEN THE BOB IS ZERO. The bob used to write transform.localPosition outright,
    // which threw away the push that takes the pistol out of the lens and put it back on the camera every
    // frame: the log said the rig had been moved 0.418 m and the slide still measured 0.059 m from the eye.
    Vector3 baseLocal; bool baseLocalOk;
    Animator anim;
    PlayableGraph graph;
    AnimationMixerPlayable mix;
    AnimationClip[] cl = new AnimationClip[8];
    float[] wt = new float[8];
    float aimT, fireT, equipT, reloadLast = -1f;
    int cuesFired; bool sightLogged;
    bool built;
    // Read back on the on-screen overlay, not only in the log. The pistol and its hands went missing in
    // a build with nothing on screen that said so, and a screenshot from the phone is the only evidence
    // that survives a build: the counters below are the ones that answer it.
    int clipsFound, rendBefore, rendAfter, mergedGroups, mergedEaten, mergedEmpty;
    string mergeNote = "";
    Renderer gunRend;
    // read back on the overlay: how many of the arm maps bound, and what the first one really is
    int armMapped, armTotal = 5;
    string armNote = "", armSample = "";
    Color uniformCol = Color.white;

    enum C { Idle, AimIn, AimIdle, AimOut, Fire, AimFire, Reload, Equip }

    public Transform MuzzlePoint { get { return muzzle; } }
    public Transform FrontSight { get { return frontSight; } }
    public Transform RearSight { get { return rearSight; } }
    public bool Ready { get { return built; } }
    // Why the last Attach failed, in one short phrase, kept on the type so the overlay can print it even
    // when there is no rig to ask: a package that never built is exactly the case where the player sees
    // hands and no weapon, and it was the one case with nothing on screen.
    public static string LastFail = "";

    public static Tt33Rig Attach(Transform cam, Transform parent, Color uniform)
    {
        if (cam == null) { LastFail = "no camera"; return null; }
        var pf = Resources.Load<GameObject>(ModelPath);
        if (pf == null)
        {
            // glTFast names the imported prefab after the file and puts it in the folder, so a missing
            // one is a packaging problem, not a code problem, and the log has to say which
            Debug.LogWarning("TT33: no prefab at Resources/" + ModelPath);
            LastFail = "no prefab";
            return null;
        }
        var go = new GameObject("Tt33Rig");
        go.transform.SetParent(parent != null ? parent : cam, false);
        var r = go.AddComponent<Tt33Rig>();
        r.Build(pf, cam, uniform);
        if (!r.Ready)
        {
            // A rig that did not finish is not left standing in the frame: it would draw its own arms
            // with no weapon in them, which is the exact picture this is trying to explain. It is thrown
            // away and the reason is kept for the overlay.
            if (string.IsNullOrEmpty(LastFail)) LastFail = "build stopped";
            Destroy(go);
            return null;
        }
        LastFail = "";
        return r;
    }

    void Build(GameObject pf, Transform cam, Color uniform)
    {
        camT = cam;
        uniformCol = uniform;
        var inst = Instantiate(pf);
        inst.name = "TT33Model";
        model = inst.transform;
        inst.transform.SetParent(transform, false);
        foreach (var t in inst.GetComponentsInChildren<Transform>())
        {
            string n = t.name;
            if (muzzle == null && n.StartsWith("TT33_MuzzleBore")) muzzle = t;
            if (frontSight == null && n.StartsWith("TT33_FrontSight")) frontSight = t;
            if (rearSight == null && n.StartsWith("TT33_RearSight")) rearSight = t;
            if (armR == null && n == "ArmR") armR = t;
            if (armL == null && n == "ArmL") armL = t;
            if (magOld == null && n == "MagOld") magOld = t;
            if (magNew == null && n == "MagNew") magNew = t;
            if (slide == null && n == "Slide") slide = t;
        }
        // the package's own camera node places the model, exactly as the AK's Head_Cam places HandsRig
        var camNode = FindByName(inst.transform, "GameCam");
        if (camNode != null && cam != null)
        {
            var p = transform;
            // rotate first, then translate so the package's camera node lands on the camera. The old line
            // multiplied the offset by zero, which parked the rig exactly at the camera position and left
            // camNode unused: the pistol sat in the lens.
            // the offset from the rig root to the camera node, taken in the rig's own space before the
            // rotation is applied, so this does not depend on Unity having propagated the new rotation
            Vector3 offLocal = p.InverseTransformPoint(camNode.position);
            p.rotation = cam.rotation * Quaternion.Inverse(camNode.rotation);
            p.position = cam.position - p.rotation * offLocal;
            // AND OUT OF THE LENS. The package's own camera node sits about 6 cm behind the slide, which is
            // inside the camera's 5 cm near clip, so the whole pistol was clipped away and the player
            // holding it saw no weapon at all - the thing he reported. The rig is pushed back along the
            // camera axis until the model's own bounds centre is ViewDist from the eye, so the distance is
            // measured from what is drawn, not assumed.
            var rs0 = inst.GetComponentsInChildren<Renderer>(true);
            bool any0 = false; Bounds b0 = new Bounds();
            for (int i0 = 0; i0 < rs0.Length; i0++)
            {
                if (rs0[i0] == null) continue;
                if (!any0) { b0 = rs0[i0].bounds; any0 = true; } else b0.Encapsulate(rs0[i0].bounds);
            }
            if (any0)
            {
                float dist0 = Vector3.Dot(b0.center - cam.position, cam.forward);
                float push = ViewDist - dist0;
                p.position += cam.forward * push;
                // AND ON THE CAMERA'S AXIS. The package framed its own camera off to one side of the gun, so
                // pushing it out of the lens put it out of the frame instead: the slide measured 0.587 m from
                // the eye and inView was false. The rig is slid sideways until the model's bounds centre sits
                // on the camera axis, so the pistol is in front of the player and not beside him.
                Vector3 off1 = b0.center - cam.position;
                Vector3 lateral = off1 - Vector3.Project(off1, cam.forward);
                p.position -= lateral;
                Debug.Log("TT33: viewmodel centred, " + lateral.magnitude.ToString("F3")
                          + " m of sideways offset taken out");
                baseLocal = p.localPosition; baseLocalOk = true;
                Debug.Log("TT33: viewmodel distance was " + dist0.ToString("F3") + " m, pushed "
                          + push.ToString("F3") + " m to " + ViewDist.ToString("F2") + " m (near clip "
                          + (cam.GetComponent<Camera>() != null ? cam.GetComponent<Camera>().nearClipPlane.ToString("F2") : "?") + ")");
            }
        }
        anim = inst.GetComponentInChildren<Animator>();
        if (anim == null) anim = inst.AddComponent<Animator>();
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var all = Resources.LoadAll<AnimationClip>("Hands/TT33");
        for (int i = 0; i < all.Length; i++)
        {
            string n = all[i].name.ToLowerInvariant();
            int slot = n.Contains("aim_in") ? (int)C.AimIn
                     : n.Contains("aim_out") ? (int)C.AimOut
                     : n.Contains("aim_idle") ? (int)C.AimIdle
                     : n.Contains("aim_fire") ? (int)C.AimFire
                     : n.Contains("reload") ? (int)C.Reload
                     : n.Contains("equip") ? (int)C.Equip
                     : n.Contains("fire") ? (int)C.Fire
                     : n.Contains("idle") ? (int)C.Idle : -1;
            if (slot >= 0 && cl[slot] == null) cl[slot] = all[i];
        }
        int found = 0;
        for (int i = 0; i < cl.Length; i++) if (cl[i] != null) found++;
        if (cl[(int)C.Idle] == null) { Debug.LogWarning("TT33: no idle clip, the rig will stand still"); LastFail = "no idle clip (" + found + "/8)"; return; }

        graph = PlayableGraph.Create("TT33");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        mix = AnimationMixerPlayable.Create(graph, cl.Length);
        for (int i = 0; i < cl.Length; i++)
        {
            var cp = AnimationClipPlayable.Create(graph, cl[i] != null ? cl[i] : cl[(int)C.Idle]);
            cp.SetApplyFootIK(false);
            graph.Connect(cp, 0, mix, i);
            mix.SetInputWeight(i, 0f);
        }
        var output = AnimationPlayableOutput.Create(graph, "TT33Out", anim);
        output.SetSourcePlayable(mix);
        graph.Play();

        // the arm maps first, then the uniform. The map is the colour the artist authored; the uniform
        // is a multiplier on it and never a colour the base is lerped towards. Lerping the base 0.55 of
        // the way to the uniform threw the map away and left the arms flat and pale, which is the white
        // in the screenshot. The gun's own materials are left exactly as the artist authored them.
        int tinted = 0;
        armMapped = 0; armNote = ""; armSample = "";
        var std = Shader.Find("Standard");
        foreach (var r0 in inst.GetComponentsInChildren<Renderer>())
        {
            if (r0 == null) continue;
            var mats = r0.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string mn = mats[i].name.ToLowerInvariant();
                if (!(mn.Contains("glove") || mn.Contains("sleeve") || mn.Contains("bare") || mn.Contains("nail"))) continue;
                int k = -1;
                for (int j = 0; j < ArmMapKey.Length; j++) if (mn.Contains(ArmMapKey[j])) { k = j; break; }
                if (k >= 0)
                {
                    var tex = Resources.Load<Texture2D>(ArmMapFile[k]);
                    if (tex == null)
                    {
                        if (armNote.Length < 90) armNote += " miss" + k;
                    }
                    else
                    {
                        if (mats[i].shader == null || !mats[i].shader.isSupported)
                        {
                            if (std != null) mats[i].shader = std;
                            if (armNote.Length < 90) armNote += " shader" + k;
                        }
                        if (mats[i].HasProperty("_BaseColorMap")) mats[i].SetTexture("_BaseColorMap", tex);
                        mats[i].mainTexture = tex;
                        if (mats[i].HasProperty("_Metallic")) mats[i].SetFloat("_Metallic", 0f);
                        if (mats[i].HasProperty("_Glossiness")) mats[i].SetFloat("_Glossiness", 0.35f);
                        armMapped++;
                        if (armSample.Length == 0)
                            armSample = mats[i].name + " " + (mats[i].shader != null ? mats[i].shader.name : "noShader")
                                + (mats[i].shader != null && mats[i].shader.isSupported ? " sup " : " NOSUP ")
                                + tex.width + "x" + tex.height;
                    }
                    var mul = Color.Lerp(Color.white, uniform, 0.35f);
                    if (mats[i].HasProperty("_Color")) mats[i].color = new Color(mul.r, mul.g, mul.b, 1f);
                    else if (mats[i].HasProperty("_BaseColor")) mats[i].SetColor("_BaseColor", new Color(mul.r, mul.g, mul.b, 1f));
                }
                tinted++;
            }
        }

        hipPos = model.localPosition;
        hipRot = model.localRotation;
        int before = CountRenderers(inst);
        MergeStatic(inst);
        int after = CountRenderers(inst);
        int rends = 0, mats2 = 0;
        foreach (var r0 in inst.GetComponentsInChildren<Renderer>()) { if (r0 == null) continue; rends++; mats2 += r0.sharedMaterials.Length; }
        rendBefore = before; rendAfter = after; clipsFound = found;
        // the frame of the pistol itself, taken after the merge so the line reports what is drawing
        var gunT = FindByName(inst.transform, "Gun");
        if (gunT != null) gunRend = gunT.GetComponentInChildren<Renderer>(true);
        built = true;
        // the draw-call number the merge has to beat, read off the object rather than guessed
        Debug.Log("TT33: built clips=" + found + "/8 renderers=" + rends + " after_merge=" + after + " material_slots=" + mats2
                  + " muzzle=" + (muzzle != null) + " sights=" + (frontSight != null && rearSight != null)
                  + " tinted_mats=" + tinted + " arm_maps=" + armMapped + "/" + armTotal + armNote);
    }

    static int CountRenderers(GameObject go)
    {
        int n = 0;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r != null) n++;
        return n;
    }

    // The package arrives as 45 separate meshes, and every one of them is a draw call. The parts that
    // never move on their own are merged here, one mesh per material: the frame, the grips, the pins,
    // the guard, and the nine parts that ride the slide. The slide itself, the hammer, the magazine and
    // the trigger stay separate because a clip moves them, and the two arms stay separate because they
    // are skinned.
    //
    // A merge is only safe when the meshes can be read, and an imported model usually cannot: if any
    // one of them is not readable this does nothing at all and the log says so, rather than producing a
    // pistol with its barrel in the wrong place.
    static readonly string[] StaticParts =
    {
        "TT33_Barrel", "TT33_BarrelChamber", "TT33_ClipPin_Front", "TT33_ClipPin_Rear", "TT33_Frame",
        "TT33_GripL", "TT33_GripLanyardBoss", "TT33_GripR", "TT33_MagReleasePinR", "TT33_RetainingClip",
        "TT33_SlideStop", "TT33_TriggerGuard"
    };
    static readonly string[] SlideParts =
    {
        "TT33_Bushing", "TT33_BushingLug", "TT33_EjectionPortInterior", "TT33_Extractor",
        "TT33_FiringPinRetainer", "TT33_RecoilPlug"
    };

    void MergeStatic(GameObject inst)
    {
        var gun = FindByName(inst.transform, "Gun");
        if (gun == null) return;
        var slide = FindByName(inst.transform, "Slide");
        MergeGroup(gun, gun, StaticParts, "frame");
        if (slide != null) MergeGroup(slide, slide, SlideParts, "slide");
    }

    void MergeGroup(Transform searchRoot, Transform keepUnder, string[] names, string label)
    {
        var byMat = new Dictionary<string, List<Renderer>>();
        var order = new List<string>();
        foreach (var r in searchRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r is SkinnedMeshRenderer) continue;
            if (System.Array.IndexOf(names, r.gameObject.name) < 0) continue;
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            if (!mf.sharedMesh.isReadable)
            {
                Debug.Log("TT33: merge skipped for " + label + ", " + mf.sharedMesh.name + " is not readable");
                return;
            }
            string key = r.sharedMaterial != null ? r.sharedMaterial.name : "none";
            if (!byMat.ContainsKey(key)) { byMat[key] = new List<Renderer>(); order.Add(key); }
            byMat[key].Add(r);
        }
        int made = 0, eaten = 0;
        foreach (var key in order)
        {
            var group = byMat[key];
            if (group.Count < 2) continue;
            var combines = new CombineInstance[group.Count];
            for (int i = 0; i < group.Count; i++)
            {
                var mf = group[i].GetComponent<MeshFilter>();
                combines[i].mesh = mf.sharedMesh;
                combines[i].transform = keepUnder.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            }
            var mesh = new Mesh();
            mesh.name = "TT33_" + label + "_" + key;
            mesh.CombineMeshes(combines, true, true);
            // An empty combine with the sources destroyed afterwards is a pistol that silently vanishes:
            // the parts are kept, the counter goes up and the overlay says which group did it. If the
            // combine is fine this costs nothing, and if it is not, the next screenshot says so instead
            // of the player holding a pair of empty hands.
            if (mesh.vertexCount == 0)
            {
                mergedEmpty++;
                mergeNote = " EMPTY " + label + "/" + key;
                Debug.Log("TT33: merge produced an empty mesh for " + label + "/" + key + ", originals kept");
                Destroy(mesh);
                continue;
            }
            var go = new GameObject("TT33_" + label + "_" + key);
            go.transform.SetParent(keepUnder, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = group[0].sharedMaterial;
            for (int i = 0; i < group.Count; i++) Destroy(group[i].gameObject);
            eaten += group.Count; made++;
            mergedGroups++; mergedEaten += group.Count;
        }
        if (made > 0) Debug.Log("TT33: merged " + label + " " + eaten + " meshes into " + made + " (" + label + " by material)");
    }

    static Transform FindByName(Transform t, string n)
    {
        if (t.name == n) return t;
        for (int i = 0; i < t.childCount; i++) { var r = FindByName(t.GetChild(i), n); if (r != null) return r; }
        return null;
    }

    // aim: 0 hip, 1 looking down the sights. rp01: -1 when not reloading, else 0..1 through it.
    public void Drive(float dt, float aim, float rp01, float sprint, float bob, float stride)
    {
        if (!built) return;
        aimT = Mathf.MoveTowards(aimT, Mathf.Clamp01(aim), dt * 6f);
        if (fireT > 0f) fireT = Mathf.Max(0f, fireT - dt);
        if (equipT > 0f) equipT = Mathf.Max(0f, equipT - dt);
        for (int i = 0; i < wt.Length; i++) wt[i] = 0f;

        bool aiming = aimT > 0.5f;
        if (rp01 >= 0f)
        {
            int i = (int)C.Reload;
            wt[i] = 1f;
            SetTime(i, rp01 * Length(i));
            // the package's own timings: magazine out, magazine in, slide back, slide forward
            if (rp01 < reloadLast) cuesFired = 0;                 // a new reload starts from the top
            float at = rp01 * Length(i);
            while (cuesFired < ReloadCueAt.Length && at >= ReloadCueAt[cuesFired])
            {
                if (Sfx.I != null) Sfx.I.Tt33(ReloadCueName[cuesFired]);
                cuesFired++;
            }
            reloadLast = rp01;
        }
        else
        {
            reloadLast = -1f;
            if (fireT > 0f)
            {
                int i = aiming ? (int)C.AimFire : (int)C.Fire;
                wt[i] = 1f;
                SetTime(i, Length(i) - fireT);
            }
            else if (equipT > 0f)
            {
                wt[(int)C.Equip] = 1f;
                SetTime((int)C.Equip, Length((int)C.Equip) - equipT);
            }
            else
            {
                wt[(int)C.AimIdle] = aimT;
                wt[(int)C.Idle] = 1f - aimT;
            }
        }
        for (int i = 0; i < wt.Length; i++) mix.SetInputWeight(i, wt[i]);
        AlignSights(aimT);
        // the walk cycle is carried by the body under the view model, so the rig only takes a small
        // amount of bob here: a view model that sways on its own reads as detached from the player
        transform.localPosition = (baseLocalOk ? baseLocal : Vector3.zero)
            + new Vector3(Mathf.Sin(stride) * 0.004f * bob, -Mathf.Abs(Mathf.Cos(stride)) * 0.004f * bob, 0f);
    }

    // The sights the package names are the ones used here: the rear sight is put on the camera axis at
    // the eye relief distance and the model is turned until the line from the rear sight to the front
    // sight is the camera's forward axis. Nothing is measured off the old rifle's numbers, and the
    // remaining error is logged once so a build says how far off the two sights actually are.
    void AlignSights(float t)
    {
        if (model == null) return;
        model.localPosition = hipPos;
        model.localRotation = hipRot;
        if (t <= 0.001f || camT == null || rearSight == null || frontSight == null) return;
        Vector3 line = frontSight.position - rearSight.position;
        if (line.sqrMagnitude < 1e-8f) return;
        Quaternion fix = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(line.normalized, camT.forward), t);
        model.rotation = fix * model.rotation;
        Vector3 want = camT.position + camT.forward * EyeRelief;
        model.position += (want - rearSight.position) * t;
        if (!sightLogged)
        {
            sightLogged = true;
            float off = Vector3.Distance(rearSight.position, want);
            Debug.Log("TT33: sights aligned, rear_sight_to_eye=" + off.ToString("F3") + " m, front_to_rear=" + line.magnitude.ToString("F3") + " m");
        }
    }

    float Length(int i) { return cl[i] != null ? Mathf.Max(0.05f, cl[i].length) : 1f; }
    void SetTime(int i, float t) { var p = (AnimationClipPlayable)mix.GetInput(i); if (p.IsValid()) p.SetTime(Mathf.Clamp(t, 0f, Length(i))); }

    public void Fire()
    {
        if (!built) return;
        fireT = Length((int)C.Fire);
        if (Sfx.I != null) Sfx.I.Tt33("fire");
    }
    public void Equip() { equipT = Length((int)C.Equip); }

    // The pistol's own readout, on the same overlay as the rifle's and with the same rule: it reports
    // the objects that are drawing, not what the build meant to do.
    static string TexOf(Material m, string prop)
    {
        if (m == null) return "-";
        if (!m.HasProperty(prop)) return "no" + prop;
        var t = m.GetTexture(prop);
        return t == null ? prop + ":none" : t.name + " " + t.width + "x" + t.height;
    }
    public string[] Diag
    {
        get
        {
            string gun = "gun none";
            if (gunRend != null)
            {
                var m = gunRend.sharedMaterial;
                gun = "gun " + (m != null ? m.name : "NULL")
                    + " " + (m != null && m.shader != null ? m.shader.name : "noShader")
                    + (m != null && m.shader != null && m.shader.isSupported ? " sup" : " NOSUP")
                    + " " + TexOf(m, "_BaseColorMap") + " " + TexOf(m, "_MainTex");
            }
            int en = 0, tot = 0;
            var all = model != null ? model.GetComponentsInChildren<Renderer>(true) : null;
            if (all != null) for (int i = 0; i < all.Length; i++) { if (all[i] == null) continue; tot++; if (all[i].enabled) en++; }
            return new string[] {
                "TT33 built " + (built ? 1 : 0) + " clips " + clipsFound + "/8 rend " + rendBefore + "->" + rendAfter,
                "TT33 merge " + mergedGroups + "grp " + mergedEaten + "eaten " + mergedEmpty + "empty" + mergeNote,
                "TT33 " + gun,
                "TT33 en " + en + "/" + tot + " gvis " + (gunRend != null && gunRend.isVisible ? 1 : 0)
                    + " s " + (model != null ? model.localScale.x.ToString("F3") : "?"),
                "TT33 arm maps " + armMapped + "/" + armTotal + armNote + " uni #" + ColorUtility.ToHtmlStringRGB(uniformCol),
                "TT33 arm " + (armSample.Length > 0 ? armSample : "none bound"),
            };
        }
    }

    void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }
}
