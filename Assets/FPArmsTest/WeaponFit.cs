using UnityEngine;

// HOW BIG THE WEAPON IS, DERIVED FROM THE ARMS AND NOT FROM A NUMBER ON THE PREFAB.
//
// A viewmodel weapon is the right size when it looks held: the grip sits in the palm and the stock reaches
// the shoulder line. That is a relationship between the gun and the arm, so it is measured from the arm
// every time the rig comes up. A scale typed onto the weapon prefab survives exactly until the arms model
// changes, and then it is silently wrong - which is how this project ended up with a life-size rifle at a
// life-size distance filling two thirds of the screen.
//
// The measure is the reach: shoulder to wrist plus wrist to the middle knuckle, which is the length of the
// arm that has to wrap around the gun. A real AK-74M is 0.94 m from butt to muzzle and its pistol grip sits
// 0.29 m behind the muzzle end of the receiver... those are properties of the gun, not of the arm, so they
// are not what this uses. What it uses is the ratio that must hold: the distance from the grip to the stock
// butt is the distance from the hand to the shoulder, because the butt is against the shoulder and the hand
// is on the grip. That is geometry, not taste, and it is what makes the number follow the arms.
public static class WeaponFit
{
    // the point a rifle is held at, in the hand: between the wrist bone and the middle knuckle, nearer the
    // knuckles. 0 is the wrist, 1 is the knuckle.
    public const float PalmBlend = 0.65f;

    public static Vector3 Palm(Animator anim)
    {
        if (anim == null) return Vector3.zero;
        var wrist = anim.GetBoneTransform(HumanBodyBones.RightHand);
        var knuckle = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        if (wrist == null) return Vector3.zero;
        if (knuckle == null) return wrist.position + wrist.forward * 0.07f;
        return Vector3.Lerp(wrist.position, knuckle.position, PalmBlend);
    }

    // shoulder to palm, in metres, on the rig as it stands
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

    // HOW MUCH TO SCALE THE WEAPON. gunGripToButt is the distance in the weapon's own prefab space from its
    // grip socket back to the butt of the stock. Scaled so that distance equals the arm's reach, which is the
    // distance it has to cover to put the butt against the shoulder.
    // Returns -1 when the weapon has no butt reference, so the caller says so instead of guessing a scale.
    public static float ScaleFor(Animator anim, float gunGripToButt)
    {
        float reach = ArmReach(anim);
        if (reach <= 0.01f || gunGripToButt <= 0.01f) return -1f;
        return reach / gunGripToButt;
    }

    // distance from a weapon's grip socket to the rearmost point of its own geometry, in prefab space. Measured
    // from the renderer bounds so it works on a prefab with no named stock node.
    public static float GripToButt(Transform weapon, Transform gripSocket)
    {
        if (weapon == null || gripSocket == null) return -1f;
        var rs = weapon.GetComponentsInChildren<Renderer>(true);
        if (rs == null || rs.Length == 0) return -1f;
        Bounds b = new Bounds();
        bool any = false;
        foreach (var r in rs)
        {
            if (r == null) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (!any) return -1f;
        // the butt is the end of the gun furthest from the muzzle, so: the furthest point of the box from the
        // grip along the box's own longest axis
        Vector3 g = gripSocket.position;
        Vector3 d = b.center - g;
        if (d.sqrMagnitude < 1e-8f) return b.extents.magnitude;
        Vector3 dir = d.normalized;
        Vector3 far = b.center + Vector3.Scale(b.extents, new Vector3(Mathf.Sign(dir.x), Mathf.Sign(dir.y), Mathf.Sign(dir.z)));
        return Vector3.Distance(g, far);
    }
}
