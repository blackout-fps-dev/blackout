using UnityEngine;
using UnityEngine.Animations.Rigging;

// حطه على نفس الـ GameObject اللي عليه الـ Animator بتاع الدراعين
[RequireComponent(typeof(Animator))]
public class HandWeaponLinker : MonoBehaviour
{
    [Header("IK")]
    [SerializeField] TwoBoneIKConstraint rightIK;
    [SerializeField] TwoBoneIKConstraint leftIK;
    [SerializeField] Transform rightTarget;   // نفس الـ Target المحطوط في rightIK
    [SerializeField] Transform leftTarget;    // نفس الـ Target المحطوط في leftIK

    [Header("السلاح")]
    [Tooltip("Object تحت الكاميرا. ماتحطوش تحت أي عضمة في الدراع")]
    [SerializeField] Transform weaponHolder;
    [SerializeField] WeaponGrip startWeapon;  // Prefab (اختياري)
    [SerializeField] float blendSpeed = 8f;

    static readonly int GripPose = Animator.StringToHash("GripPose");

    Animator animator;
    WeaponGrip weapon;
    bool hasPoseParam;
    bool leftReleased;

    void Awake()
    {
        animator = GetComponent<Animator>();

        if (!rightIK || !leftIK || !rightTarget || !leftTarget || !weaponHolder)
        {
            Debug.LogError("HandWeaponLinker: فيه خانة فاضية في الـ Inspector", this);
            enabled = false;
            return;
        }

        foreach (var p in animator.parameters)
            if (p.nameHash == GripPose) hasPoseParam = true;

        rightIK.weight = 0f;
        leftIK.weight = 0f;
    }

    void Start()
    {
        if (startWeapon) Equip(startWeapon);
    }

    public void Equip(WeaponGrip prefab)
    {
        if (!enabled) return;

        if (weapon) Destroy(weapon.gameObject);
        weapon = null;
        leftReleased = false;

        if (!prefab) return;

        // بيحافظ على مكان ودوران الـ Prefab بالنسبة للـ holder
        weapon = Instantiate(prefab, weaponHolder, false);

        if (!weapon.gripRight)
            Debug.LogError($"{prefab.name}: نقطة gripRight مش متحددة", prefab);

        if (hasPoseParam)
            animator.SetInteger(GripPose, weapon.gripPose);
    }

    // نادِيهم من Animation Events في أول وآخر الـ reload
    public void ReleaseLeftHand() => leftReleased = true;
    public void GrabLeftHand() => leftReleased = false;

    void Update()
    {
        Follow(rightIK, rightTarget, weapon ? weapon.gripRight : null, false);
        Follow(leftIK, leftTarget, weapon ? weapon.gripLeft : null, leftReleased);
    }

    void Follow(TwoBoneIKConstraint ik, Transform target, Transform grip, bool released)
    {
        if (grip)
            target.SetPositionAndRotation(grip.position, grip.rotation);

        float wanted = grip && !released ? 1f : 0f;
        ik.weight = Mathf.MoveTowards(ik.weight, wanted, blendSpeed * Time.deltaTime);
    }
}
