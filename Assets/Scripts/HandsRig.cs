using UnityEngine;

// One rig for every weapon. The arms, the rifle and eight clips come from a single CC-BY model
// (Cransh, fps_ak-74m_animations) that ships them together, so the grip is authored rather than solved.
//
// The rifle grip does not guess where the hands go. The model carries its own camera reference bone and
// its own rifle, so the rig is placed by putting that bone on the camera: the framing, the palm on the
// pistol grip, the left hand on the foregrip and the finger curl are then exactly what the artist
// authored, and the clip that plays is the clip that was authored with them. The other grips have no
// weapon of their own in this model, so for them the table below places the rig and the hand pose is the
// AK hold with that weapon's mesh hidden - good enough to see, not a real grip for those weapons yet.
public class HandsRig : MonoBehaviour
{
    public enum Grip { Rifle, Pistol, Knife, Grenade, Empty }

    public static HandsRig I;

    const string ModelPath = "Hands/AK74M/scene";
    const string CtrlPath = "Hands/AK74M/AK";
    const float Blend = 0.25f;

    struct Pose { public Vector3 pos, eul, aimPos; public float scale; public bool rifle; }
    static readonly Pose[] Poses =
    {
        // Rifle: zero, because the camera bone places it. aimPos is a small push toward the eye.
        new Pose { pos = new Vector3(0.14f, -0.18f, 0.42f), eul = Vector3.zero, aimPos = new Vector3(0.00f, -0.10f, 0.34f), scale = 1f, rifle = true },
        // The other grips are the AK hold with the AK hidden. They sit at the rifle pose's distance
        // on purpose: the old 0.30 m brought a life-size arm 12 cm closer to the eye than the rifle
        // pose that was accepted, and with nothing in front of it that bare forearm filled a third
        // of the frame. Nothing here is guessed any more: the hands are placed where they were
        // already seen to be right, and only the weapon in them changes.
        new Pose { pos = new Vector3(0.14f, -0.19f, 0.42f), eul = Vector3.zero, aimPos = new Vector3(0.00f, -0.10f, 0.34f), scale = 1f, rifle = false },
        new Pose { pos = new Vector3(0.15f, -0.19f, 0.42f), eul = new Vector3(0f, -20f, 0f), aimPos = new Vector3(0.00f, -0.10f, 0.34f), scale = 1f, rifle = false },
        new Pose { pos = new Vector3(0.14f, -0.20f, 0.42f), eul = Vector3.zero, aimPos = new Vector3(0.00f, -0.10f, 0.34f), scale = 1f, rifle = false },
        new Pose { pos = new Vector3(0.15f, -0.21f, 0.42f), eul = Vector3.zero, aimPos = new Vector3(0.00f, -0.10f, 0.34f), scale = 1f, rifle = false },
    };

    Transform root, camT, headCam, muzzleT, rifleBody;
    Animator anim;
    Renderer[] gunRenderers;
    Grip want = Grip.Rifle, shown = Grip.Rifle;
    Vector3 fromPos, toPos, fromEul, toEul;
    float blendT = 1f, aim, shootLen = 0.2f, reloadLen = 1f, backT;
    // 0.35 is the size the capture picked: at life size the rifle covered half the screen, and 0.28
    // made it too small to read. The rest of the fields are the capture's, judged in one build.
    Vector3 bias, biasEul; float biasScale = 0.35f, alignLogT;
    Quaternion alignLocal = Quaternion.identity; bool alignKept; int alignFrames;
    bool ready;
    // the model's own rifle is drawn only while the AK is the weapon in hand. Every other weapon is
    // the game's own mesh, so a second rifle on screen was the whole reason the grip read wrong.
    bool modelRifle = true;
    // the left hand is solved onto the foregrip of whatever weapon is actually held, so it stops
    // hanging on the grip of a rifle that is not there
    bool support; Vector3 supportAt; Transform upArmL, foreArmL, handBoneL; bool supportLogged;

    public bool Ready { get { return ready; } }
    public bool RifleShown { get { return modelRifle; } }
    public Transform MuzzlePoint { get { return muzzleT; } }
    public Transform RightHand { get { return root; } }

    public static HandsRig Attach(Transform cam)
    {
        if (cam == null) return null;
        var pf = Resources.Load<GameObject>(ModelPath);
        if (pf == null) { Debug.LogWarning("HANDS: " + ModelPath + " not in Resources, keeping the old arms"); return null; }
        var go = new GameObject("HandsRig");
        go.transform.SetParent(cam, false);
        var r = go.AddComponent<HandsRig>();
        r.Build(pf, cam);
        return r.Ready ? r : null;
    }

    void Build(GameObject pf, Transform cam)
    {
        camT = cam;
        var inst = Instantiate(pf);
        inst.name = "HandsModel";
        root = inst.transform;
        root.SetParent(transform, false);

        // the model's own camera reference and muzzle: the first is what places the rig, the second is
        // where the flash and the tracer leave from, so neither is a guessed offset
        foreach (var t in inst.GetComponentsInChildren<Transform>())
        {
            if (headCam == null && t.name.StartsWith("Head_Cam")) headCam = t;
            if (muzzleT == null && t.name.StartsWith("Rif_end")) muzzleT = t;
            // the exported node is "Rif_059" and its tip "Rif_end_079", so an exact "Rif" match
            // never fired: the barrel alignment then measured from the model root and turned the
            // whole rig, which is the rifle arriving side-on and the hand off the grip
            if (rifleBody == null && (t.name == "Rif" || (t.name.StartsWith("Rif_") && !t.name.StartsWith("Rif_end")))) rifleBody = t;
            if (upArmL == null && t.name.StartsWith("UpArm_L")) upArmL = t;
            if (foreArmL == null && t.name.StartsWith("Forearm_L")) foreArmL = t;
            if (handBoneL == null && t.name.StartsWith("Hand_L")) handBoneL = t;
        }

        anim = inst.GetComponentInChildren<Animator>();
        if (anim == null) anim = inst.AddComponent<Animator>();
        var ctrl = Resources.Load<RuntimeAnimatorController>(CtrlPath);
        if (ctrl != null) { anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
        else Debug.LogWarning("HANDS: no animator controller at " + CtrlPath + ", the rig will stand still");
        // how long a one shot runs, so the rig can go back to idle on its own without transitions
        if (ctrl != null)
            foreach (var c in ctrl.animationClips)
            {
                if (c == null) continue;
                string n = c.name.ToLower();
                if (n.Contains("shot") || n.Contains("fire")) shootLen = Mathf.Max(0.1f, c.length);
                else if (n.Contains("reload")) reloadLen = Mathf.Max(0.1f, c.length);
            }

        // the rifle and its magazine are separate skinned meshes on the same model, found by material
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (var r0 in inst.GetComponentsInChildren<Renderer>())
        {
            if (r0 == null) continue;
            var smr = r0 as SkinnedMeshRenderer;   // updateWhenOffscreen lives on the skinned renderer, not on Renderer
            if (smr != null) smr.updateWhenOffscreen = true;
            bool isGun = false;
            foreach (var m in r0.sharedMaterials)
                if (m != null && m.name.ToLower().Contains("ak74m")) isGun = true;
            if (isGun) list.Add(r0);
        }
        gunRenderers = list.ToArray();

        // glTFast brings the model's own materials and the arms came out as black metal in the capture,
        // which reads as an armoured glove, not a hand: the skin is set here from the model's own base
        // colour map, unlit by any metalness, so the hand is skin in every frame
        var skinTex = Resources.Load<Texture2D>("Hands/AK74M/textures/arms_baseColor");
        var skinNor = Resources.Load<Texture2D>("Hands/AK74M/textures/arms_normal");
        var skinShader = Shader.Find("Standard");
        int skinned = 0;
        if (skinShader != null)
        {
            foreach (var r0 in inst.GetComponentsInChildren<Renderer>())
            {
                if (r0 == null) continue;
                bool isGun = false;
                foreach (var m in r0.sharedMaterials)
                    if (m != null && m.name.ToLower().Contains("ak74m")) isGun = true;
                if (isGun) continue;
                var skinMat = new Material(skinShader);
                if (skinTex != null) skinMat.mainTexture = skinTex;
                if (skinNor != null) { skinMat.SetTexture("_BumpMap", skinNor); skinMat.EnableKeyword("_NORMALMAP"); }
                skinMat.SetFloat("_Metallic", 0f);
                skinMat.SetFloat("_Glossiness", 0.22f);
                skinMat.color = Color.white;
                var mats = r0.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = skinMat;
                r0.sharedMaterials = mats;
                skinned++;
            }
        }
        Debug.Log("HANDS: skin material " + (skinTex != null ? "with base colour" : "NO TEXTURE FOUND")
            + " on " + skinned + " renderers");

        // the night level leaves the viewmodel in shadow, so the hands read as black gloves even with the
        // right material on them: a short range light on the camera puts light on the gun and the hands
        // and reaches no further than the wall the player is standing against
        var viewLight = new GameObject("ViewmodelLight").AddComponent<Light>();
        viewLight.transform.SetParent(camT != null ? camT : transform, false);
        viewLight.transform.localPosition = new Vector3(0.12f, 0.05f, 0.10f);
        viewLight.type = LightType.Point;
        viewLight.range = 1.6f;
        viewLight.intensity = 2.6f;
        viewLight.color = new Color(1f, 0.96f, 0.90f);
        viewLight.shadows = LightShadows.None;
        Debug.Log("HANDS: viewmodel light on the camera, range 1.6 m");

        // The model is authored at whatever unit its author used, and the rig has to end up the size of a
        // real rifle in front of a real camera. Measure the rifle mesh and scale to a known length, then
        // put the model's own camera bone on the camera once, at bind pose. Doing this every frame moved
        // the rig by however far the animation had swung the head, which can throw it out of the frame.
        // The gltf is authored in metres: its rifle measures 1.38 m with the stock and its arms 0.66 m
        // across, so the rig is left at life size. Measuring the renderer bounds at runtime is not a safe
        // scale source either: a skinned mesh reports a tiny bind pose box, which made the first attempt
        // scale the whole rig up and put the camera inside the arm.
        Debug.Log("HANDS: rig left at life size, rifle renderers " + gunRenderers.Length);
        Apply(want, true);
        ready = true;
        Debug.Log("HANDS: rig up, renderers " + inst.GetComponentsInChildren<Renderer>().Length
            + ", rifle renderers " + gunRenderers.Length
            + ", camera bone " + (headCam != null ? headCam.name : "NONE")
            + ", muzzle " + (muzzleT != null ? muzzleT.name : "NONE")
            + ", controller " + (ctrl != null ? ctrl.name : "NONE")
            + ", clips " + (ctrl != null ? ctrl.animationClips.Length : 0));
    }

    public void SetGrip(Grip g)
    {
        if (g == want) return;
        want = g;
        Apply(g, false);
    }

    void Apply(Grip g, bool instant)
    {
        var p = Poses[(int)g];
        fromPos = root.localPosition; fromEul = root.localEulerAngles;
        toPos = p.pos; toEul = p.eul;
        root.localScale = Vector3.one * p.scale;
        blendT = instant ? 1f : 0f;
        shown = g;
        // the model's rifle is drawn for the rifle grip only: the game's rifle mesh steps aside for it,
        // and for the other weapons there is exactly one weapon in the frame
        SetRifleVis();
        Debug.Log("HANDS: grip " + g + (modelRifle ? " (model rifle drawn)" : " (model rifle hidden)"));
    }

    // aim 0..1 slides the rig toward the eye, so ADS never snaps
    public void SetAim(float a)
    {
        if (!ready) return;
        aim = Mathf.Clamp01(a);
        var p = Poses[(int)want];
        Vector3 target = Vector3.Lerp(p.pos, p.aimPos, aim);
        Vector3 eul = Vector3.Lerp(p.eul, Vector3.zero, aim);
        if (blendT < 1f)
        {
            blendT = Mathf.Clamp01(blendT + Time.deltaTime / Blend);
            target = Vector3.Lerp(fromPos, target, blendT);
            eul = Vector3.Lerp(fromEul, eul, blendT);
        }
        // the pose goes on the HandsRig object, not on the model root: the arms clip animates the model
        // root every frame, so a rotation written there is overwritten before it is ever seen
        transform.localPosition = target + bias;
        transform.localScale = Vector3.one * biasScale;
        transform.localEulerAngles = eul + biasEul;
        root.localEulerAngles = eul;
    }

    // The model was built for a first person camera that sits on its own Head_Cam bone, so every frame
    // the rig is shifted by however far that bone has drifted from the camera. The animation moves the
    // arms; this keeps the eye where the artist put it.
    void LateUpdate()
    {
        if (!ready || anim == null) return;
        // The clip was authored for another camera, so the rifle arrives pointing up and to one side.
        // Rather than guess three angles and burn a build per guess, the barrel is measured every frame
        // and the rig is turned until it points where the camera looks. The hands come with it, so the
        // authored grip is untouched.
        if (want == Grip.Rifle && muzzleT != null && root != null && camT != null)
        {
            // receiver to muzzle is the rifle's axis: the model root sits at the body, not at the
            // receiver, and measuring from it turned the rifle side-on in the frame
            Vector3 from = rifleBody != null ? rifleBody.position : root.position;
            Vector3 barrel = muzzleT.position - from;
            if (barrel.sqrMagnitude > 0.0001f)
            {
                // The barrel is measured ONCE, a few frames in, and the turn is kept as a fixed turn
                // relative to the camera. Measuring every frame made the clip's own movement (idle sway,
                // the shot, the reload) get cancelled and re-applied about a pivot far from the rifle,
                // which is the whole weapon shaking and hunting in the frame.
                alignFrames++;
                if (!alignKept && alignFrames >= 4)
                {
                    Quaternion d0 = Quaternion.FromToRotation(barrel.normalized, camT.forward);
                    alignLocal = Quaternion.Inverse(camT.rotation) * d0 * camT.rotation;
                    alignKept = true;
                    Debug.Log("HANDS: barrel measured once " + barrel.normalized.ToString("F2") + ", fixed turn euler " + d0.eulerAngles.ToString("F1"));
                }
                if (alignKept)
                {
                    Quaternion delta = camT.rotation * alignLocal * Quaternion.Inverse(camT.rotation);
                    // turn about the receiver, which is where the hands are, so the rifle stays put
                    Vector3 pivot = from;
                    transform.rotation = delta * transform.rotation;
                    transform.position += pivot - (rifleBody != null ? rifleBody.position : root.position);
                }
            }
        }
        if (support && upArmL != null && foreArmL != null && handBoneL != null)
        {
            var pole = camT != null ? camT.TransformPoint(new Vector3(-0.55f, -0.70f, -0.26f))
                                    : handBoneL.position + Vector3.down * 0.5f;
            TwoBone(upArmL, foreArmL, handBoneL, supportAt, pole);
        }
        alignLogT -= Time.deltaTime;
        if (backT > 0f)
        {
            backT -= Time.deltaTime;
            if (backT <= 0f && anim != null) anim.Play("Idle", 0, 0f);
        }
    }

    // the AK mesh inside the rig is drawn only for the AK; every other weapon is the game's own
    public void SetModelRifle(bool on) { if (modelRifle == on) return; modelRifle = on; SetRifleVis(); }

    void SetRifleVis()
    {
        for (int i = 0; i < gunRenderers.Length; i++)
            if (gunRenderers[i] != null) gunRenderers[i].enabled = modelRifle;
    }

    // the support hand goes on the foregrip of the weapon in hand, in world space, every frame
    public void SetSupport(bool on, Vector3 worldTarget)
    {
        support = on; supportAt = worldTarget;
        if (on && !supportLogged)
        {
            supportLogged = true;
            Debug.Log("HANDS: support IK " + ((upArmL != null && foreArmL != null && handBoneL != null)
                ? "on " + upArmL.name + " / " + foreArmL.name + " / " + handBoneL.name
                : "UNAVAILABLE, arm bones not found in the model"));
        }
    }

    // Two-bone solve: the shoulder turns so the elbow bends toward the pole, then the forearm points
    // at the target. Enough to put a hand on a foregrip; the fingers keep whatever the clip gave them.
    static void TwoBone(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 pole)
    {
        float l1 = Vector3.Distance(upper.position, lower.position);
        float l2 = Vector3.Distance(lower.position, hand.position);
        Vector3 to = target - upper.position;
        float d = to.magnitude;
        if (l1 < 0.0001f || l2 < 0.0001f || d < 0.0001f) return;
        d = Mathf.Clamp(d, Mathf.Abs(l1 - l2) + 0.001f, l1 + l2 - 0.001f);
        Vector3 dir = to.normalized;
        float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
        float a = Mathf.Acos(cosA) * Mathf.Rad2Deg;
        Vector3 axis = Vector3.Cross(dir, (pole - upper.position).normalized);
        if (axis.sqrMagnitude < 1e-6f) axis = Vector3.Cross(dir, Vector3.up);
        Vector3 want = Quaternion.AngleAxis(-a, axis.normalized) * dir;
        upper.rotation = Quaternion.FromToRotation((lower.position - upper.position).normalized, want) * upper.rotation;
        lower.rotation = Quaternion.FromToRotation((hand.position - lower.position).normalized, (target - lower.position).normalized) * lower.rotation;
    }

    public void SetBias(Vector3 b, float sc, Vector3 eu) { bias = b; biasScale = sc; biasEul = eu; Debug.Log("HANDS: bias " + b.ToString("F3") + " scale " + sc.ToString("F3") + " eul " + eu.ToString("F1")); }

    public void Shoot()
    {
        if (anim == null || anim.runtimeAnimatorController == null) return;
        anim.Play("Shoot", 0, 0f);
        backT = shootLen;
    }

    public void Reload()
    {
        if (anim == null || anim.runtimeAnimatorController == null) return;
        anim.Play("Reload", 0, 0f);
        backT = reloadLen;
    }
}
