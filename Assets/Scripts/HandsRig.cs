using UnityEngine;

// One rig for every weapon. The arms and their animations come from a single CC-BY model
// (Cransh, fps_ak-74m_animations) that ships hands, a rifle and eight clips together, so the grip is
// authored rather than solved. Everything a weapon needs to be held lives in the table below, and the
// rig itself is just files under Resources/Hands, so swapping it for a Mixamo rig later is a file swap.
public class HandsRig : MonoBehaviour
{
    public enum Grip { Rifle, Pistol, Knife, Grenade, Empty }

    public static HandsRig I;

    const string ModelPath = "Hands/AK74M/scene";
    const string CtrlPath = "Hands/AK74M/AK";
    const float Blend = 0.25f;

    // where the rig sits for each grip, relative to the camera, plus how far the model's own rifle is
    // allowed to show. A grip point is the transform on the weapon the right hand wraps, per state.
    struct Pose { public Vector3 pos; public Vector3 eul; public float scale; public bool rifle; }
    static readonly Pose[] Poses =
    {
        new Pose { pos = new Vector3(0.16f, -0.19f, 0.34f), eul = new Vector3(0f, 0f, 0f), scale = 1f, rifle = true },   // Rifle
        new Pose { pos = new Vector3(0.15f, -0.17f, 0.30f), eul = new Vector3(0f, 0f, 0f), scale = 1f, rifle = false },  // Pistol
        new Pose { pos = new Vector3(0.16f, -0.18f, 0.30f), eul = new Vector3(0f, -20f, 0f), scale = 1f, rifle = false },// Knife
        new Pose { pos = new Vector3(0.14f, -0.20f, 0.30f), eul = new Vector3(0f, 0f, 0f), scale = 1f, rifle = false },  // Grenade
        new Pose { pos = new Vector3(0.15f, -0.22f, 0.32f), eul = new Vector3(0f, 0f, 0f), scale = 1f, rifle = false },  // Empty
    };

    Transform root, rigGun;
    Animator anim;
    Renderer[] gunRenderers;
    Grip want = Grip.Rifle, shown = Grip.Rifle;
    Vector3 fromPos, toPos, fromEul, toEul;
    float blendT = 1f, aim;
    bool ready;

    public bool Ready { get { return ready; } }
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
        var inst = Instantiate(pf);
        inst.name = "HandsModel";
        root = inst.transform;
        root.SetParent(transform, false);

        anim = inst.GetComponentInChildren<Animator>();
        if (anim == null) anim = inst.AddComponent<Animator>();
        var ctrl = Resources.Load<RuntimeAnimatorController>(CtrlPath);
        if (ctrl != null) { anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
        else Debug.LogWarning("HANDS: no animator controller at " + CtrlPath + ", the rig will stand still");

        // the model carries its own rifle next to the arms: find it by the material it uses so the
        // other weapons can borrow the hands without a second AK in the frame
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (var r0 in inst.GetComponentsInChildren<Renderer>())
        {
            if (r0 == null) continue;
            r0.updateWhenOffscreen = true;
            bool isGun = false;
            foreach (var m in r0.sharedMaterials)
                if (m != null && m.name.ToLower().Contains("ak74m")) isGun = true;
            if (isGun) list.Add(r0);
        }
        gunRenderers = list.ToArray();
        rigGun = gunRenderers.Length > 0 ? gunRenderers[0].transform : null;

        Apply(want, true);
        ready = true;
        Debug.Log("HANDS: rig up, renderers " + inst.GetComponentsInChildren<Renderer>().Length
            + ", rifle renderers " + gunRenderers.Length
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
        // the model's own rifle is never drawn: the weapon in the frame is always the game's, and the
        // rig contributes the hands and their animation only
        for (int i = 0; i < gunRenderers.Length; i++)
            if (gunRenderers[i] != null) gunRenderers[i].enabled = false;
        Debug.Log("HANDS: grip " + g + (p.rifle ? " (model rifle on)" : " (model rifle off)"));
    }

    // aim 0..1 slides the whole rig toward the eye along the same path, so ADS never snaps
    public void SetAim(float a)
    {
        if (!ready) return;
        aim = Mathf.Clamp01(a);
        var p = Poses[(int)want];
        Vector3 aimed = new Vector3(0.02f, -0.075f, 0.26f);
        Vector3 target = Vector3.Lerp(p.pos, aimed, aim);
        Vector3 eul = Vector3.Lerp(p.eul, new Vector3(0f, 0f, 0f), aim);
        if (blendT < 1f)
        {
            blendT = Mathf.Clamp01(blendT + Time.deltaTime / Blend);
            target = Vector3.Lerp(fromPos, target, blendT);
            eul = Vector3.Lerp(fromEul, eul, blendT);
        }
        root.localPosition = target;
        root.localEulerAngles = eul;
    }

    public void Shoot()
    {
        if (anim != null && anim.runtimeAnimatorController != null) anim.SetTrigger("shoot");
    }

    public void Reload()
    {
        if (anim != null && anim.runtimeAnimatorController != null) anim.SetTrigger("reload");
    }
}
