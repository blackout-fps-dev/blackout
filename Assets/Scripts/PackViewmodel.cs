using UnityEngine;

// THE PACK'S OWN PAIR AS THE GAME'S VIEWMODEL.
//
// The Low Poly Shooter Pack ships its first-person arms and its weapon as one hierarchy with its own
// animators, authored together so that the sights and the camera the pack carries agree with each other.
// Nothing here solves a grip or invents a pose: the pack's own clips do that work, and this class only
// puts the hierarchy in front of the game's camera, switches the pack's own cameras off so they do not
// draw, and hands the animator the game's aim and movement.
//
// The pack is not in the repo - Asset Store Extension Asset, per seat - so it is fetched at build time
// into Assets/Resources/LPSP/Pack. A build without it finds no prefab, says so once, and leaves the
// caller to fall back rather than drawing half a viewmodel.
public class PackViewmodel : MonoBehaviour
{
    public const string ResourcePath = "LPSP/Pack/Prefabs/P_LPSP_FP_CH";

    public bool Ready { get; private set; }
    public string Failure { get; private set; } = "";
    public Transform Root { get; private set; }
    public Transform WeaponRoot { get; private set; }

    Animator[] animators = new Animator[0];
    bool[] hasAim, hasAiming, hasMovement, hasRunning, hasHolstered;
    float aim01, speed01;
    bool running;

    public static GameObject LoadPrefab()
    {
        return Resources.Load<GameObject>(ResourcePath);
    }

    // PUTS THE PACK'S CAMERA WHERE OURS IS, and leaves it there. The pack's aim pose is authored against
    // that camera, so the arms only line up with the screen if the pack's own camera sits exactly on our
    // eye - which is the same thing as moving the whole hierarchy until its camera and our camera are one
    // point and one rotation. The pack's cameras are then switched off: ours draws the frame.
    public bool BuildNow(Transform eye)
    {
        if (Ready) return true;
        var prefab = LoadPrefab();
        if (prefab == null)
        {
            Failure = "no prefab at Resources/" + ResourcePath;
            Debug.LogWarning("PACKVM: " + Failure);
            return false;
        }
        if (eye == null) { Failure = "no camera to hang the viewmodel on"; Debug.LogWarning("PACKVM: " + Failure); return false; }

        var go = Instantiate(prefab);
        go.name = "PackViewmodel";
        Root = go.transform;
        Root.SetParent(eye, true);

        var packCam = go.GetComponentInChildren<Camera>(true);
        if (packCam != null)
        {
            // THE BODY TAKES THE PLAYER'S LOOK DIRECTION, AND ONLY THE POSITION IS MATCHED TO THE PACK'S
            // CAMERA. Matching the camera's rotation instead rotates the body by whatever the head bone is
            // doing, and the arms then swing away from the view - the exact failure the lab frames showed.
            Root.rotation = eye.rotation;
            Root.position += eye.position - packCam.transform.position;
            Debug.Log("PACKVM: pack camera aligned, offset from the eye "
                      + (packCam.transform.position - eye.position).magnitude.ToString("F4") + " m");
        }
        else Debug.LogWarning("PACKVM: the pack prefab carries no camera, so the arms are left where they were authored");

        foreach (var c in go.GetComponentsInChildren<Camera>(true)) c.enabled = false;
        foreach (var l in go.GetComponentsInChildren<AudioListener>(true)) l.enabled = false;

        animators = go.GetComponentsInChildren<Animator>(true);
        hasAim = new bool[animators.Length]; hasAiming = new bool[animators.Length];
        hasMovement = new bool[animators.Length]; hasRunning = new bool[animators.Length];
        hasHolstered = new bool[animators.Length];
        for (int i = 0; i < animators.Length; i++)
        {
            var a = animators[i];
            a.enabled = true;
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.applyRootMotion = false;
            foreach (var p in a.parameters)
            {
                if (p.name == "Aim") hasAim[i] = true;
                else if (p.name == "Aiming") hasAiming[i] = true;
                else if (p.name == "Movement") hasMovement[i] = true;
                else if (p.name == "Running") hasRunning[i] = true;
                else if (p.name == "Holstered") hasHolstered[i] = true;
            }
            if (WeaponRoot == null)
                foreach (var t in a.GetComponentsInChildren<Transform>(true))
                    if (t.name.ToLowerInvariant().Contains("weapon") || t.name.StartsWith("SK_AR") || t.name.StartsWith("SK_Handgun"))
                    { WeaponRoot = t; break; }
        }
        // THE DRAW ANIMATION IS OFF. The pack's demo script clears its Holster layer once the weapon has been
        // drawn; a viewmodel that is always in the player's hands never needs to draw, and left on that layer
        // holds the first frame of the unholster forever - the weapon at the hip, which is exactly what the
        // first two lab frames showed.
        for (int i = 0; i < animators.Length; i++)
        {
            var a = animators[i];
            if (a.runtimeAnimatorController == null) continue;
            for (int l = 0; l < a.layerCount; l++)
            {
                string n = a.GetLayerName(l).ToLowerInvariant();
                if (n.Contains("holster") || n.Contains("action")) a.SetLayerWeight(l, 0f);
            }
        }

        Ready = true;
        Debug.Log("PACKVM: built, animators " + animators.Length + ", weapon root "
                  + (WeaponRoot != null ? WeaponRoot.name : "NOT FOUND"));
        return true;
    }

    public void SetAim01(float a) { aim01 = Mathf.Clamp01(a); }

    public void SetMovement(float speed01, bool run) { speed01 = Mathf.Clamp01(speed01); running = run; }

    void LateUpdate()
    {
        if (!Ready) return;
        bool aim = aim01 > 0.5f;
        for (int i = 0; i < animators.Length; i++)
        {
            var a = animators[i];
            if (a == null) continue;
            if (hasAim[i]) a.SetBool("Aim", aim);
            if (hasAiming[i]) a.SetFloat("Aiming", aim01);
            if (hasMovement[i]) a.SetFloat("Movement", speed01);
            if (hasRunning[i]) a.SetBool("Running", running);
            if (hasHolstered[i]) a.SetBool("Holstered", false);
        }
    }
}
