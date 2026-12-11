using UnityEngine;

namespace Blackout
{
    // ONE OWNER FOR THE FIRST-PERSON RIG, AND IT IS THE CAMERA.
    //
    // Everything about the viewmodel that kept going wrong was a question of who owns the transform. The rig was a
    // sibling of the camera, so it stayed where it was in the world while the camera turned; the weapon was placed
    // in world space by a solver, so the solver could drift it to twelve metres; and the aim and the reload wrote
    // the same transforms the placement wrote, so the last writer of a frame won. This component removes all three
    // at once:
    //   - FP_Hands and FP_Grip are children of the camera, and every pose is camera-local;
    //   - the grip is a FIXED local position, 0.40 m forward. There is no solver and no loop that can drift;
    //   - nothing else writes these transforms: the weapon hangs off FP_Grip, and this is the only code that
    //     touches FP_Hands, FP_Grip or the weapon instance.
    //
    // The two corrections it does make are read off the assets, not chosen: the hands model is moved so its own
    // camera node sits at the eye, and the weapon is moved so its own grip socket sits on the grip. Both are
    // measured from the instantiated prefabs at startup and printed.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(-1000)]
    public sealed class BlackoutFirstPersonRig : MonoBehaviour
    {
        public const float RequiredGripDistance = 0.40f;
        const float DistanceTolerance = 0.001f;

        [Header("First-person assets")]
        public GameObject HandsPrefab;
        public GameObject StartingWeaponPrefab;

        [Header("Mobile")]
        public bool DisableFirstPersonPhysics = true;
        public float NearClipPlane = 0.01f;

        Camera cam;
        Transform handsRoot, grip;
        GameObject handsInstance, weaponInstance;

        // what the assets measured, printed by the debug line
        public float ModelRifleLength = -1f;
        public float WeaponLength = -1f;
        public float HandsScale = 1f;
        public string EyeNode = "none";
        public float HandToGrip = -1f;
        public float DistanceError = -1f;
        public bool RigValid;

        public Transform HandsRoot { get { return handsRoot; } }
        public Transform Grip { get { return grip; } }
        public GameObject CurrentWeapon { get { return weaponInstance; } }
        public Transform HandsInstance { get { return handsInstance != null ? handsInstance.transform : null; } }

        public void Configure(GameObject handsPrefab, GameObject weaponPrefab)
        {
            HandsPrefab = handsPrefab;
            StartingWeaponPrefab = weaponPrefab;
            cam = GetComponent<Camera>();
            gameObject.name = "Cam";
            ValidateCameraScale();
            cam.nearClipPlane = Mathf.Max(0.001f, NearClipPlane);
            BuildRig();
            if (StartingWeaponPrefab != null) EquipWeapon(StartingWeaponPrefab);
            PrintRigDebug();
        }

        void ValidateCameraScale()
        {
            Vector3 s = transform.lossyScale;
            if (Mathf.Abs(s.x - 1f) > 0.001f || Mathf.Abs(s.y - 1f) > 0.001f || Mathf.Abs(s.z - 1f) > 0.001f)
                Debug.LogError("BLACKOUT FP: Cam world scale must be 1,1,1. Current=" + s, this);
        }

        void BuildRig()
        {
            Transform old = transform.Find("FP_Hands");
            if (old != null) { old.SetParent(null, false); Destroy(old.gameObject); }

            var go = new GameObject("FP_Hands");
            handsRoot = go.transform;
            handsRoot.SetParent(transform, false);          // child of the CAMERA, and of nothing else
            handsRoot.localPosition = Vector3.zero;
            handsRoot.localRotation = Quaternion.identity;
            handsRoot.localScale = Vector3.one;

            if (HandsPrefab != null)
            {
                handsInstance = Instantiate(HandsPrefab, handsRoot, false);
                handsInstance.name = HandsPrefab.name + "_FP";
                handsInstance.transform.localPosition = Vector3.zero;
                handsInstance.transform.localRotation = Quaternion.identity;
                PrepareFirstPersonAsset(handsInstance);
                AlignHandsToEye();
            }
            else Debug.LogWarning("BLACKOUT FP: Hands Prefab is empty.", this);

            var gripGo = new GameObject("FP_Grip");
            grip = gripGo.transform;
            grip.SetParent(transform, false);               // a child of the camera: the assertion below is exact
            grip.localPosition = new Vector3(0f, 0f, RequiredGripDistance);
            grip.localRotation = Quaternion.identity;
            grip.localScale = Vector3.one;
        }

        // THE HANDS MODEL IS MOVED SO ITS OWN CAMERA NODE SITS AT THE EYE. This model carries Head_Cam_014, and
        // without this the camera sits at the model's origin, which is inside the arm: that was the frame with a
        // hand at 95 percent of the screen. The offset is measured from the instance, not assumed.
        public void AlignHandsToEye()
        {
            if (handsInstance == null) return;
            var t = handsInstance.transform;
            Transform eye = FindPrefix(t, "Head_Cam");
            if (eye == null)
            {
                EyeNode = "none (model placed at the camera origin)";
                Debug.LogWarning("BLACKOUT FP: hands model has no Head_Cam node", this);
                return;
            }
            EyeNode = eye.name;
            Quaternion eyeInInstance = eye.rotation * Quaternion.Inverse(t.rotation);
            t.localRotation = Quaternion.Inverse(eyeInInstance);
            Vector3 off = t.InverseTransformPoint(eye.position);
            t.localPosition = -(t.localRotation * off);
        }

        public void EquipWeapon(GameObject weaponPrefab)
        {
            if (weaponPrefab == null || grip == null) { Debug.LogError("BLACKOUT FP: EquipWeapon missing prefab or grip.", this); return; }
            if (weaponInstance != null) { weaponInstance.SetActive(false); Destroy(weaponInstance); weaponInstance = null; }

            weaponInstance = Instantiate(weaponPrefab, grip, false);
            weaponInstance.name = weaponPrefab.name + "_Equipped";
            weaponInstance.transform.localPosition = Vector3.zero;
            weaponInstance.transform.localRotation = Quaternion.identity;
            PrepareFirstPersonAsset(weaponInstance);

            // THE WEAPON'S OWN GRIP SOCKET GOES ON THE GRIP. The pack's pivot is not guaranteed to be at the grip,
            // so the correction is read off the instance: the socket's local position, undone. No theory, and no
            // solver that can drift.
            Transform socket = Find(grip, "Socket_Grip");
            if (socket != null)
            {
                Vector3 socketLocal = weaponInstance.transform.InverseTransformPoint(socket.position);
                weaponInstance.transform.localPosition = -(weaponInstance.transform.localRotation * socketLocal);
                Debug.Log("BLACKOUT FP: weapon corrected by " + weaponInstance.transform.localPosition.ToString("F3")
                    + " so its Socket_Grip sits on FP_Grip", this);
            }
            else Debug.LogWarning("BLACKOUT FP: weapon has no Socket_Grip, its pivot is used as the grip", this);

            WeaponLength = CombinedSize(weaponInstance);
            PrintRigDebug();
        }

        public void UnequipWeapon()
        {
            if (weaponInstance == null) return;
            weaponInstance.SetActive(false);
            Destroy(weaponInstance);
            weaponInstance = null;
            PrintRigDebug();
        }

        void PrepareFirstPersonAsset(GameObject root)
        {
            if (root == null || !DisableFirstPersonPhysics) return;
            var cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) cols[i].enabled = false;
            var bodies = root.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < bodies.Length; i++) { bodies[i].isKinematic = true; bodies[i].detectCollisions = false; }
        }

        // THE ACCEPTANCE TEST. dist, parent and gripLocal are printed exactly, and a wrong distance is an error and
        // not a note, because a note is what let twelve metres pass for a build.
        public void PrintRigDebug()
        {
            if (handsRoot == null || grip == null)
            {
                Debug.LogError("BLACKOUT FP: Rig is incomplete.", this);
                RigValid = false;
                return;
            }
            float dist = Vector3.Distance(transform.position, grip.position);
            DistanceError = Mathf.Abs(dist - RequiredGripDistance);
            string parentName = handsRoot.parent != null ? handsRoot.parent.name : "NULL";
            Vector3 gl = grip.localPosition;
            string gripLocal = "(" + gl.x.ToString("F2") + ", " + gl.y.ToString("F2") + ", " + gl.z.ToString("F2") + ")";
            RigValid = DistanceError <= DistanceTolerance && handsRoot.parent == transform;

            Debug.Log("[BLACKOUT FP] dist=" + dist.ToString("F2") + "m | parent=" + parentName
                + " | gripLocal=" + gripLocal + " | weapon=" + (weaponInstance != null ? weaponInstance.name : "NONE")
                + " | eye=" + EyeNode + " | handsScale=" + HandsScale.ToString("F3")
                + " | handToGrip=" + (HandToGrip >= 0f ? HandToGrip.ToString("F2") + "m" : "na"), this);

            if (DistanceError > DistanceTolerance)
                Debug.LogError("BLACKOUT FP: expected 0.40m but measured " + dist.ToString("F4")
                    + "m. Check scale on Cam and every parent above it.", this);
            if (handsRoot.parent != transform)
                Debug.LogError("BLACKOUT FP: FP_Hands is no longer a direct child of Cam.", this);
        }

        // the distance from the model's right hand to the grip, so a hand that is not on the weapon says so
        public void MeasureHandToGrip()
        {
            if (handsInstance == null || grip == null) { HandToGrip = -1f; return; }
            Transform hand = FindPrefix(handsInstance.transform, "Hand_R");
            HandToGrip = hand != null ? Vector3.Distance(hand.position, grip.position) : -1f;
        }

        static float CombinedSize(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            bool any = false; Bounds b = new Bounds();
            for (int i = 0; i < rs.Length; i++)
            {
                var r = rs[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) return -1f;
            return Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        }

        public static Transform Find(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var r = Find(root.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        public static Transform FindPrefix(Transform root, string prefix)
        {
            if (root == null) return null;
            if (root.name.StartsWith(prefix)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var r = FindPrefix(root.GetChild(i), prefix);
                if (r != null) return r;
            }
            return null;
        }
    }
}
