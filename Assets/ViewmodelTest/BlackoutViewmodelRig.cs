using UnityEngine;

[DisallowMultipleComponent]
public sealed class BlackoutViewmodelRig : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera fpsCamera;
    [SerializeField] private GameObject handsPrefab;
    [SerializeField] private GameObject startingWeapon;

    [Header("Camera Local Pose")]
    [SerializeField] private Vector3 handsLocalPosition = Vector3.zero;
    [SerializeField] private Vector3 gripLocalPosition = new Vector3(0.16f, -0.12f, 0.3464f);
    [SerializeField] private Vector3 gripLocalEuler = Vector3.zero;

    [Header("Weapon Local Pose")]
    [SerializeField] private Vector3 weaponLocalPosition = Vector3.zero;
    [SerializeField] private Vector3 weaponLocalEuler = Vector3.zero;

    private Transform rig;
    private Transform handsRoot;
    private Transform gripPoint;
    private Transform weaponRoot;

    private GameObject currentWeapon;
    private bool initialized;

    public Transform Rig => rig;
    public Transform GripPoint => gripPoint;
    public bool Ready => initialized;

    private void Awake()
    {
        Initialize();
    }

    private void Initialize()
    {
        if (initialized) return;

        if (fpsCamera == null) fpsCamera = GetComponent<Camera>();

        if (fpsCamera == null)
        {
            Debug.LogError("BLACKOUT VM: Camera reference missing.");
            return;
        }

        if (handsPrefab == null)
        {
            Debug.LogError("BLACKOUT VM: Hands prefab missing.");
            return;
        }

        // ADDED: the arms are drawn a few centimetres from the eye, so the near plane is brought in. At the default
        // 0.3 the forearms are clipped away and the frame reads as hands with no sleeves.
        fpsCamera.nearClipPlane = 0.01f;

        Transform cam = fpsCamera.transform;

        GameObject rigObject = new GameObject("FP_Rig");
        rig = rigObject.transform;
        rig.SetParent(cam, false);
        rig.localPosition = Vector3.zero;
        rig.localRotation = Quaternion.identity;
        rig.localScale = Vector3.one;

        GameObject handsObject = new GameObject("Hands");
        handsRoot = handsObject.transform;
        handsRoot.SetParent(rig, false);
        handsRoot.localPosition = handsLocalPosition;
        handsRoot.localRotation = Quaternion.identity;
        handsRoot.localScale = Vector3.one;

        GameObject handsModel = Instantiate(handsPrefab, handsRoot, false);
        handsModel.name = "HandsModel";
        PrepareAsset(handsModel);   // ADDED

        GameObject gripObject = new GameObject("GripPoint");
        gripPoint = gripObject.transform;
        gripPoint.SetParent(handsRoot, false);
        gripPoint.localPosition = gripLocalPosition;
        gripPoint.localRotation = Quaternion.Euler(gripLocalEuler);
        gripPoint.localScale = Vector3.one;

        initialized = true;

        DebugCheck();

        if (startingWeapon != null) Equip(startingWeapon);
    }

    public void Equip(GameObject weaponPrefab)
    {
        if (!initialized || weaponPrefab == null) return;

        if (currentWeapon != null)
        {
            Destroy(currentWeapon);
            currentWeapon = null;
        }

        currentWeapon = Instantiate(weaponPrefab, gripPoint, false);
        currentWeapon.name = "CurrentWeapon";
        PrepareAsset(currentWeapon);   // ADDED

        weaponRoot = currentWeapon.transform;
        weaponRoot.localPosition = weaponLocalPosition;
        weaponRoot.localRotation = Quaternion.Euler(weaponLocalEuler);
        weaponRoot.localScale = Vector3.one;
    }

    public void Holster()
    {
        if (currentWeapon != null)
        {
            Destroy(currentWeapon);
            currentWeapon = null;
            weaponRoot = null;
        }
    }

    // ADDED: a first-person asset must not take part in physics. A collider on the arms sits inside the world's
    // geometry at the eye and the character controller is pushed by it.
    private static void PrepareAsset(GameObject assetRoot)
    {
        if (assetRoot == null) return;
        Collider[] colliders = assetRoot.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
        Rigidbody[] bodies = assetRoot.GetComponentsInChildren<Rigidbody>(true);
        for (int i = 0; i < bodies.Length; i++)
        {
            bodies[i].isKinematic = true;
            bodies[i].detectCollisions = false;
        }
    }

    [ContextMenu("Debug Viewmodel Rig")]
    public void DebugCheck()
    {
        if (fpsCamera == null || rig == null || gripPoint == null) return;

        float distance = Vector3.Distance(fpsCamera.transform.position, gripPoint.position);
        string parentName = rig.parent != null ? rig.parent.name : "NULL";

        Debug.Log($"BLACKOUT VM | dist={distance:F2}m | rigParent={parentName} | gripParent={gripPoint.parent.name} | hands={(handsRoot != null ? "OK" : "MISSING")} | weapon={(currentWeapon != null ? "OK" : "NONE")}");
    }
}
