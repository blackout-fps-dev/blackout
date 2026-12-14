using System.Collections.Generic;
using UnityEngine;

// THE ACR PAIR AS THE GAME'S VIEWMODEL.
//
// One skinned set on one 81-joint skeleton: the first-person arms and the rifle (plus silencer, scope and
// magazine) are rigged together, so the hands cannot come away from the weapon. The eight clips the model
// carries are Draw, OneShot, Walk, Run, Reload_Fast, rifle_inspect, Shoot and Idle - there is no aim idle
// and no aim in/out, so the aimed pose is made here, from the geometry, the way the AK rig did it.
//
// NOTHING IN THIS CLASS IS A TYPED CONSTANT TAKEN FROM ANOTHER WEAPON. The forward axis, the up axis and
// the sight line are measured off this model's own renderers on the frame it is built, and logged, so a
// wrong number shows up in the log instead of in a picture.
public class AcrViewmodel : MonoBehaviour
{
    public const string ResourcePath = "ViewmodelTest/acr";
    public const int VMLayer = 30;

    public bool Ready { get; private set; }
    public string Failure { get; private set; } = "";
    public Transform Root { get; private set; }
    public Camera VmCamera { get; private set; }
    public float HipFov = 66.5f, AdsFov = 74f;

    Animation anim;
    Transform rifle, silencer, scope;
    Vector3 hipPos;
    Quaternion hipRot;
    Vector3 aimPos;
    Quaternion aimRot;
    float aim01;

    public static GameObject LoadPrefab()
    {
        return Resources.Load<GameObject>(ResourcePath);
    }

    public bool BuildNow(Transform eye)
    {
        if (Ready) return true;
        var prefab = LoadPrefab();
        if (prefab == null)
        {
            Failure = "no prefab at Resources/" + ResourcePath;
            Debug.LogWarning("ACRVM: " + Failure);
            return false;
        }
        if (eye == null) { Failure = "no camera"; Debug.LogWarning("ACRVM: " + Failure); return false; }

        // THE VIEWMODEL GETS ITS OWN CAMERA, drawn after the world with the depth cleared, so the pair can
        // sit at 0.3 m from the eye without clipping into the street geometry.
        var vmGo = new GameObject("ACR VM Cam");
        vmGo.transform.SetParent(eye, false);
        VmCamera = vmGo.AddComponent<Camera>();
        VmCamera.clearFlags = CameraClearFlags.Depth;
        VmCamera.cullingMask = 1 << VMLayer;
        VmCamera.fieldOfView = HipFov;
        VmCamera.nearClipPlane = 0.01f;
        VmCamera.farClipPlane = 10f;
        VmCamera.depth = eye.GetComponent<Camera>() != null ? eye.GetComponent<Camera>().depth + 1 : 1;
        VmCamera.allowHDR = false;
        VmCamera.allowMSAA = false;

        var go = Instantiate(prefab);
        go.name = "ACR";
        Root = go.transform;
        Root.SetParent(vmGo.transform, false);
        SetLayer(go, VMLayer);

        foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var r in go.GetComponentsInChildren<Rigidbody>(true)) { r.isKinematic = true; r.detectCollisions = false; }
        foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.updateWhenOffscreen = true;

        rifle = FindByMeshName(go, "Rifle");
        silencer = FindByMeshName(go, "Silencer");
        scope = FindByMeshName(go, "Scope");
        Debug.Log("ACRVM: parts rifle " + (rifle != null) + " silencer " + (silencer != null) + " scope " + (scope != null));

        anim = go.GetComponentInChildren<Animation>();
        if (anim == null) anim = go.AddComponent<Animation>();
        anim.playAutomatically = false;
        Debug.Log("ACRVM: animation component " + (anim != null) + ", clips " + anim.GetClipCount());

        // ---- ORIENT FROM THE MODEL. The long axis of the rifle mesh is the barrel; the scope sits above
        // the bore, so the direction from the barrel axis to the scope is up. Both are measured on the posed
        // hierarchy in the root's own space, and the root is then rotated so the barrel runs down +Z.
        Vector3 fwd, up;
        if (!MeasureAxes(out fwd, out up))
        {
            Failure = "could not measure the rifle's own axes";
            Debug.LogWarning("ACRVM: " + Failure);
            return false;
        }
        Quaternion align = Quaternion.LookRotation(fwd, up);
        Root.localRotation = Quaternion.Inverse(align) * Root.localRotation;

        // ---- SCALE FROM THE MODEL. The file is authored in centimetres under a 100x armature node, so after
        // import the rifle should already be about a metre long. It is measured rather than assumed, and only
        // corrected when the answer is not a rifle's length at all.
        float len = RifleLength();
        Debug.Log("ACRVM: rifle measures " + len.ToString("F3") + " m along its barrel at the model's own scale");
        if (len > 0.001f && (len < 0.35f || len > 1.60f))
        {
            float k = 0.95f / len;
            Root.localScale *= k;
            Debug.Log("ACRVM: that is not a rifle's length, so the pair is scaled by " + k.ToString("F4") + " to 0.95 m");
            len = RifleLength();
            Debug.Log("ACRVM: rifle now " + len.ToString("F3") + " m");
        }

        // ---- THE TWO POSES, BOTH DERIVED FROM THE MEASURED GEOMETRY, IN THE VIEWMODEL CAMERA'S SPACE.
        // A point on the model is brought out with InverseTransformPoint (the root's own frame, unscaled),
        // scaled, and rotated by the root's local rotation - so "put the scope centre at (0,0,d)" is a
        // subtraction rather than a guess.
        hipRot = Root.localRotation;
        aimRot = hipRot;

        Vector3 rifleCentre = ToCameraSpace(rifle);
        Vector3 scopeCentre = scope != null ? ToCameraSpace(scope) : rifleCentre + Vector3.up * 0.06f;
        Debug.Log("ACRVM: rifle centre " + rifleCentre.ToString("F3") + ", scope centre " + scopeCentre.ToString("F3")
                  + " in the viewmodel camera's space");

        // Hip: the receiver sits low and right of the eye, the barrel down the street.
        Vector3 hipTarget = new Vector3(0.15f, -0.17f, 0.32f);
        hipPos = hipTarget - rifleCentre;

        // Aim: the scope's own centre goes on the camera's axis, so the eye looks straight down the optic.
        float scopeDepth = 0.26f;
        aimPos = new Vector3(0f, 0f, scopeDepth) - scopeCentre;

        Root.localPosition = hipPos;
        Root.localRotation = hipRot;

        Ready = true;
        Debug.Log("ACRVM: built. hip pos " + hipPos.ToString("F3") + " aim pos " + aimPos.ToString("F3")
                  + ", rifle " + len.ToString("F3") + " m");
        return true;
    }

    // The barrel's direction and the pair's up, measured: longest axis of the rifle mesh, and the direction
    // from that axis towards the scope's centre.
    bool MeasureAxes(out Vector3 forward, out Vector3 up)
    {
        forward = Vector3.forward;
        up = Vector3.up;
        if (rifle == null) return false;
        Bounds b = PartBounds(rifle);
        Vector3 s = b.size;
        int ax = 0;
        if (s.y > s[ax]) ax = 1;
        if (s.z > s[ax]) ax = 2;
        Vector3 axis = Vector3.zero;
        axis[ax] = 1f;
        // which way along that axis is the muzzle: the silencer is at the front
        if (silencer != null)
        {
            Vector3 toSil = PartBounds(silencer).center - b.center;
            if (Vector3.Dot(toSil, axis) < 0f) axis = -axis;
        }
        forward = (Root.worldToLocalMatrix.rotation * (b.center + axis * 0.5f) - Root.worldToLocalMatrix.rotation * (b.center - axis * 0.5f)).normalized;
        if (scope != null)
        {
            Vector3 toScope = PartBounds(scope).center - b.center;
            up = (toScope - Vector3.Project(toScope, forward)).normalized;
        }
        Debug.Log("ACRVM: measured forward " + forward.ToString("F3") + " up " + up.ToString("F3")
                  + " from rifle bounds size " + s.ToString("F3"));
        return forward.sqrMagnitude > 0.5f && up.sqrMagnitude > 0.5f;
    }

    float RifleLength()
    {
        if (rifle == null) return 0f;
        Bounds b = PartBounds(rifle);
        if (silencer != null) b.Encapsulate(PartBounds(silencer));
        Vector3 s = b.size;
        return Mathf.Max(s.x, Mathf.Max(s.y, s.z));
    }

    // A point on the model, in the viewmodel camera's space, for the pose the root has right now.
    Vector3 ToCameraSpace(Transform part)
    {
        if (part == null) return Vector3.zero;
        var r = part.GetComponent<Renderer>();
        if (r == null) r = part.GetComponentInChildren<Renderer>();
        Vector3 world = r != null ? r.bounds.center : part.position;
        return hipRot * Vector3.Scale(Root.InverseTransformPoint(world), Root.localScale);
    }

    Bounds PartBounds(Transform part)
    {
        if (part == null) return new Bounds(Vector3.zero, Vector3.zero);
        var r = part.GetComponent<Renderer>();
        if (r == null) r = part.GetComponentInChildren<Renderer>();
        if (r == null) return new Bounds(part.position, Vector3.zero);
        // the renderer's bounds are in world space; the root's inverse brings them into the root's own space
        Bounds b = r.bounds;
        Matrix4x4 inv = Root.worldToLocalMatrix;
        Vector3 c = inv.MultiplyPoint3x4(b.center);
        Vector3 e = inv.MultiplyVector(b.extents);
        e = new Vector3(Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z));
        return new Bounds(c, e * 2f);
    }

    static Transform FindByMeshName(GameObject go, string part)
    {
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
            if (t.name.ToLowerInvariant().Contains(part.ToLowerInvariant())) return t;
        return null;
    }

    static void SetLayer(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
    }

    public void SetAim01(float a) { aim01 = Mathf.Clamp01(a); }

    public void ApplyPose()
    {
        if (!Ready) return;
        Root.localPosition = Vector3.Lerp(hipPos, aimPos, aim01);
        Root.localRotation = Quaternion.Slerp(hipRot, aimRot, aim01);
        if (VmCamera != null) VmCamera.fieldOfView = Mathf.Lerp(HipFov, AdsFov, aim01);
    }

    public bool PlayClip(string contains)
    {
        if (anim == null) return false;
        foreach (AnimationState st in anim)
        {
            if (st == null || st.clip == null) continue;
            if (st.clip.name.ToLowerInvariant().Contains(contains.ToLowerInvariant()))
            {
                anim.Stop();
                st.weight = 1f;
                st.enabled = true;
                anim.Play(st.clip.name);
                return true;
            }
        }
        return false;
    }

    public void SampleAt(float t)
    {
        if (anim == null) return;
        foreach (AnimationState st in anim)
        {
            if (st == null || !st.enabled) continue;
            st.time = Mathf.Repeat(t, Mathf.Max(0.01f, st.length));
            st.speed = 0f;
        }
        anim.Sample();
    }

    public string ClipList()
    {
        if (anim == null) return "none";
        var sb = new System.Text.StringBuilder();
        foreach (AnimationState st in anim)
            if (st != null && st.clip != null) sb.Append(st.clip.name).Append('(').Append(st.length.ToString("F2")).Append("s) ");
        return sb.ToString();
    }
}
