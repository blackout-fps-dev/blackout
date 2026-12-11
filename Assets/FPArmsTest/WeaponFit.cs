using UnityEngine;

// HOW BIG A WEAPON IS, DERIVED FROM THE ARMS AND THE WEAPON, NEVER TYPED BY HAND.
//
// A viewmodel weapon is the right size when it looks held. What "held" means differs by class, so there are
// three references and each one is measured on the rig or on the weapon itself:
//
//   RIFLE  (rifles, shotguns, sniper, LMG, launcher) - the butt reaches the shoulder line. Reference: the
//          arm's shoulder-to-palm reach in a gripping pose. Measure: how far the weapon's geometry runs back
//          from the grip socket along its own barrel axis.
//   SMG    - held with the stock collapsed or absent, so the butt-to-shoulder anchor is simply not true of
//          it (the UZI's grip sits at the back of the receiver and its grip-to-butt is 0.05 m). It keeps its
//          authored size, which is life-size, and the fit rule does not touch it.
//   PISTOL - not shouldered at all. Reference: the length of the palm, wrist bone to middle knuckle. Measure:
//          the length of the grip under the hand, from the palm's own point on the grip down to the base.
//
// THE CAP IS THE SAFETY NET, and it is the one thing that must hold for every class: the fit rule may SHRINK
// a weapon and may never ENLARGE one. Every model in the project is authored at life size, so a derived
// scale above 1 means the measure is wrong for that weapon's shape, not that the weapon should grow. Capping
// there is what stops a pistol or a short SMG coming out larger than a rifle.
//
// WHEN THE MEASURE CANNOT BE MADE the answer is -1, and the caller logs it with the weapon's name. A fallback
// number would put back exactly the hand-tuned scale this file exists to remove.
public static class WeaponFit
{
    public enum Class { Rifle, Smg, Pistol }

    // the point a weapon is held at, in the hand: between the wrist bone and the middle knuckle, nearer the
    // knuckles. 0 is the wrist, 1 is the knuckle.
    public const float PalmBlend = 0.65f;

    // how far down its own grip a pistol's palm point sits from the top of the grip, as a share of the grip's
    // length. The authored Socket_Grip on the pistols in this project sits at the BASE of the grip, which
    // measured the grip at 0.05 m instead of 0.11 m and made every pistol come out twice too big.
    public const float PistolPalmDownFromTop = 0.25f;

    public static Class ClassOf(string weaponId)
    {
        if (string.IsNullOrEmpty(weaponId)) return Class.Rifle;
        string id = weaponId.ToLowerInvariant();
        if (id.Contains("pistol") || id.Contains("glock") || id.Contains("makarov") || id.Contains("tt33") || id.Contains("tt-33"))
            return Class.Pistol;
        if (id.Contains("smg") || id.Contains("uzi") || id.Contains("mp5"))
            return Class.Smg;
        return Class.Rifle;
    }

    public static Vector3 Palm(Animator anim)
    {
        if (anim == null) return Vector3.zero;
        var wrist = anim.GetBoneTransform(HumanBodyBones.RightHand);
        var knuckle = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        if (wrist == null) return Vector3.zero;
        if (knuckle == null) return wrist.position + wrist.forward * 0.07f;
        return Vector3.Lerp(wrist.position, knuckle.position, PalmBlend);
    }

    // shoulder to palm, in metres, on the rig as it stands. MEASURE THIS IN A GRIPPING POSE: on the arms model
    // the rest pose is not a T-pose, and reading the reach there gave 0.284 m where the gripping pose gives
    // 0.383 m, which made every scale in the project a third too small.
    public static float ArmReach(Animator anim)
    {
        if (anim == null) return -1f;
        var shoulder = anim.GetBoneTransform(HumanBodyBones.RightShoulder);
        if (shoulder == null) shoulder = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
        if (shoulder == null) return -1f;
        var palm = Palm(anim);
        if (palm == Vector3.zero) return -1f;
        return Vector3.Distance(shoulder.position, palm);
    }

    // wrist bone to middle knuckle: the length of the palm, and the reference for a pistol
    public static float PalmLength(Animator anim)
    {
        if (anim == null) return -1f;
        var wrist = anim.GetBoneTransform(HumanBodyBones.RightHand);
        var knuckle = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        if (wrist == null || knuckle == null) return -1f;
        return Vector3.Distance(wrist.position, knuckle.position);
    }

    // the scale for a weapon of a given class. -1 means the measure could not be made.
    public static float ScaleFor(Class cls, Animator anim, Transform weapon, Transform gripSocket, Transform muzzleSocket)
    {
        if (cls == Class.Smg) return 1f;                 // authored size, see the header
        if (weapon == null || gripSocket == null) return -1f;
        float raw;
        if (cls == Class.Pistol)
        {
            float palmLen = PalmLength(anim);
            float gripLen = GripLengthUnderPalm(weapon, gripSocket);
            if (palmLen <= 0.01f || gripLen <= 0.01f) return -1f;
            raw = palmLen / gripLen;
        }
        else
        {
            float reach = ArmReach(anim);
            float butt = GripToButt(weapon, gripSocket, muzzleSocket);
            if (reach <= 0.01f || butt <= 0.02f) return -1f;
            raw = reach / butt;
        }
        // never enlarge: see the header
        return Mathf.Min(raw, 1f);
    }

    // the point on a pistol's grip where the palm actually sits. The authored socket is at the base of the
    // grip, so the palm point is a quarter of the grip's length below its top, along the grip's own up axis.
    public static Vector3 PistolPalmPoint(Transform weapon, Transform gripSocket)
    {
        if (weapon == null || gripSocket == null) return Vector3.zero;
        if (!Bounds(weapon, out Bounds b)) return gripSocket.position;
        Vector3 axis = gripSocket.up;
        // the grip runs along the weapon's own vertical: take the world up projected off the barrel
        Vector3 barrel = b.center - gripSocket.position;
        if (barrel.sqrMagnitude > 1e-8f) axis = Vector3.ProjectOnPlane(Vector3.up, barrel.normalized);
        if (axis.sqrMagnitude < 1e-6f) axis = Vector3.up;
        axis.Normalize();
        float top = b.center.y + b.extents.y, bottom = b.center.y - b.extents.y;
        float socketAt = Vector3.Dot(gripSocket.position, axis);
        float topAt = Vector3.Dot(b.center + Vector3.Scale(b.extents, axis), axis);
        float botAt = Vector3.Dot(b.center - Vector3.Scale(b.extents, axis), axis);
        float span = Mathf.Abs(topAt - botAt);
        if (span < 0.01f) return gripSocket.position;
        return gripSocket.position + axis * (Mathf.Abs(topAt - socketAt) - PistolPalmDownFromTop * span);
    }

    // length of a pistol's grip from the palm point down to the base
    public static float GripLengthUnderPalm(Transform weapon, Transform gripSocket)
    {
        if (!Bounds(weapon, out Bounds b)) return -1f;
        Vector3 palm = PistolPalmPoint(weapon, gripSocket);
        Vector3 axis = palm - gripSocket.position;
        if (axis.sqrMagnitude < 1e-8f) axis = Vector3.up;
        axis.Normalize();
        float baseAt = Vector3.Dot(b.center - Vector3.Scale(b.extents, axis), axis);
        return Mathf.Abs(Vector3.Dot(palm, axis) - baseAt);
    }

    // how far the weapon's geometry runs back from the grip socket along its own barrel axis
    public static float GripToButt(Transform weapon, Transform gripSocket, Transform muzzleSocket)
    {
        if (weapon == null || gripSocket == null || muzzleSocket == null) return -1f;
        if (!Bounds(weapon, out Bounds b)) return -1f;
        Vector3 axis = muzzleSocket.position - gripSocket.position;
        if (axis.sqrMagnitude < 1e-8f) return -1f;
        axis.Normalize();
        float rear = Vector3.Dot(b.center - Vector3.Scale(b.extents, axis), axis);
        float far = Mathf.Max(rear, Vector3.Dot(b.center + Vector3.Scale(b.extents, axis), axis));
        // the geometry that runs back past the grip is the side away from the muzzle
        float back = Mathf.Max(far - Vector3.Dot(gripSocket.position, axis), Vector3.Dot(gripSocket.position, axis) - rear);
        return back;
    }

    static bool Bounds(Transform t, out Bounds b)
    {
        b = new Bounds();
        var rs = t.GetComponentsInChildren<Renderer>(true);
        if (rs == null || rs.Length == 0) return false;
        bool any = false;
        foreach (var r in rs)
        {
            if (r == null) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any;
    }
}
