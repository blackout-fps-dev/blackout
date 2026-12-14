using UnityEngine;

/// <summary>
/// Put this on the ROOT of every weapon prefab.
/// It only describes where the left hand should hold the weapon.
/// All the reach logic lives in LeftHandGripSolver.
/// </summary>
public class WeaponHandGrip : MonoBehaviour
{
    [Tooltip("Child transform placed on the foregrip. Its ROTATION is the desired rotation of the left-hand bone.")]
    public Transform leftHandGrip;

    [Tooltip("Optional: child transform below/outside the grip showing where the elbow should point. " +
             "If empty, the solver keeps the elbow direction coming from the animation.")]
    public Transform elbowHint;

    [Tooltip("How far (meters) the grip may slide toward the body along the handguard when the arm can't reach.")]
    [Min(0f)] public float slideBackRange = 0.08f;

    [Tooltip("Slide axis in weapon local space, pointing toward the muzzle. LEAVE ZERO to derive it from the " +
             "weapon's Socket_Grip and Socket_Muzzle, which is the only answer that survives a model whose local " +
             "+z points at the stock - this AKM's does.")]
    public Vector3 slideAxisLocal = Vector3.zero;

    static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    public Vector3 SlideAxisWorld
    {
        get
        {
            Vector3 v = slideAxisLocal;
            if (v.sqrMagnitude < 1e-6f)
            {
                // DERIVED FROM THE BORE, NOT FROM THE MODEL'S LOCAL AXES. The imported AKM has +z pointing at
                // the stock, so a default of Vector3.forward slides the grip toward the butt instead of back
                // along the handguard. Grip to muzzle points at the muzzle whatever the axes are.
                Transform g = FindDeep(transform, "Socket_Grip");
                Transform m = FindDeep(transform, "Socket_Muzzle");
                if (g != null && m != null && (m.position - g.position).sqrMagnitude > 1e-10f)
                    v = transform.InverseTransformDirection((m.position - g.position).normalized);
            }
            if (v.sqrMagnitude < 1e-6f) v = Vector3.forward;
            return transform.TransformDirection(v).normalized;
        }
    }

    void OnDrawGizmosSelected()
    {
        if (leftHandGrip == null) return;

        Vector3 a = leftHandGrip.position;
        Vector3 b = a - SlideAxisWorld * slideBackRange;

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(a, 0.015f);

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(a, b);
        Gizmos.DrawWireSphere(b, 0.01f);

        if (elbowHint != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(a, elbowHint.position);
        }
    }
}
