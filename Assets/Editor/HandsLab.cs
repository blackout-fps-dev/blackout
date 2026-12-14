using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// THE VIEWMODEL LAB. One street, one rig, three frames.
//
// The rig in this lab is the one he approved in the test build: the SWAT soldier holding the ready-made
// AK-47 AKM from its own right hand bone, built by FPArmsRig - the same class the test app runs - with its
// test street switched off so the frames are the game's street instead of a wall of primitives.
//
// The viewmodel is drawn by the rig's own camera on its own layer, over the world camera's frame, exactly
// as the game draws it: the world camera renders the street, then the viewmodel camera renders the arms and
// the weapon on top with a depth clear. A frame from either camera alone is not the frame the player sees.
//
// Every frame comes with the numbers: each renderer's drawn size in metres, its distance from the eye and
// whether the camera can see the box, so a picture and a measurement always arrive together.
//
//   xvfb-run -a Unity -batchmode -force-glcore -projectPath <copy> \
//     -executeMethod HandsLab.Run -logFile <log>
public static class HandsLab
{
    // THE FRAME THE PLAYER GETS. The rig composes for the phone's tall aspect - its coverage gate asks for
    // the weapon to fill a share of a 1080x2400 frame height - so a landscape render answers a different
    // question than the one he is asking: at 1280x720 the same rig puts a 0.88 m rifle in a frame twice as
    // wide as it is tall and the weapon reads as a toy. Portrait, the same aspect as his screen.
    const int W = 720, H = 1600;
    static string OutDir { get { return Path.GetDirectoryName(Application.dataPath) + "/Shots/lab"; } }

    public static void Run()
    {
        int fails = 0;
        try
        {
            BlackoutHandsSetup.Run();

            var camGo = new GameObject("LabCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
            cam.fieldOfView = 65f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 260f;

            Directory.CreateDirectory(OutDir);

            // ---- the street, and the camera at the player's own start and yaw
            GameObject street = null;
            try { street = StreetMap.Build(); }
            catch (System.Exception e) { Debug.Log("LAB: the street did not build: " + e.Message); }
            if (street == null) { Debug.Log("LAB FAILED: no street"); EditorApplication.Exit(1); return; }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.34f, 0.36f, 0.42f);
            RenderSettings.fog = false;
            var sunGo = new GameObject("LabSun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.15f;
            sun.color = new Color(0.86f, 0.89f, 1f);
            sunGo.transform.rotation = Quaternion.Euler(32f, 145f, 0f);

            var start = StreetMap.PlayerStart;
            cam.transform.position = new Vector3(start.x, 1.62f, start.z);
            cam.transform.rotation = Quaternion.Euler(0f, StreetMap.PlayerYaw, 0f);

            // ---- THE CHARACTER'S OWN ARMS, CUT FROM HIS MESH, BEFORE THE RIG ASKS FOR THEM.
            // The rig wants Resources/FPArms/GasMaskArms: the character's forearms and hands cut by bone
            // weight, sleeve and all. It is an asset the editor builds, not one the repo carries, so a fresh
            // checkout has none and the rig silently falls back to the stock arms template - which is bare
            // skin on a mesh cut for a bare arm, and reads as a ragged polygon at the elbow. Cutting it here
            // is the difference between the soldier's sleeve and a placeholder.
            //
            // THIS IS THE STEP THAT WAS MISSING, and it is why the four frames of 14 December showed a bare
            // arm with a torn elbow and a sight 8.5 degrees off the camera. The test build he approved with
            // "حلو اوي" ran ArmMeshSplit before anything read the arms (FPArmsBuild does it first), so its
            // frame was the character's own sleeve on the ready AKM. The lab skipped the split, the rig fell
            // back to the stock template, and two things followed from that one fallback: the bare-skin mesh
            // he rejected, and the socket-bore aim path - because the notch-and-post aim only runs for the
            // character arms. The pair he named was the character's arm with the ready weapon; the template
            // arm was never it.
            ArmMeshSplit.Run();
            AssetDatabase.Refresh();
            var cutArms = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/FPArms/GasMaskArms.prefab");
            if (cutArms == null) cutArms = Resources.Load<GameObject>("FPArms/GasMaskArms");
            if (cutArms == null)
            {
                Debug.Log("LAB FAILED: FPArms/GasMaskArms is still missing after ArmMeshSplit, so the frame "
                          + "would be the stock bare-skin template - the one he rejected");
                fails++;
            }
            else Debug.Log("LAB arms: the character's own cut arms are in the frame, not the stock template");

            // ---- the viewmodel: the test build's own rig, with its test street off
            var fp = camGo.AddComponent<FPArmsRig>();
            fp.TestScene = false;
            fp.BuildNow();
            if (fp.ViewmodelCamera == null) { Debug.Log("LAB FAILED: the viewmodel camera was not built"); EditorApplication.Exit(1); return; }

            // EVERY FRAME SETS ITS OWN POSE, EXPLICITLY, ON THE LINE ABOVE IT. The walk frame used to inherit
            // whatever the aimed pose left behind, which is how it came to be measured on a rig in a state
            // nobody asked for - arms at 0.083 m in one run and outside the frustum in the next, from the same
            // code. A frame now says which pose it is and sets it in the same breath.
            fp.PoseForShot(false);
            Debug.Log("LAB map_hip pose=hip set explicitly");
            fp.PoseSupportForPose("hip");
            Composite(cam, fp, "map_hip");
            fp.PoseForShot(true);
            Debug.Log("LAB map_ads pose=aimed set explicitly");
            fp.PoseSupportForPose("aimed");
            Composite(cam, fp, "map_ads");

            // THE IK TEST, on the developer's two scripts, in this small scene rather than in the game. The
            // grip transform is placed on the fore-end this rig already measures off the weapon mesh, the
            // solver is given the three left-arm bones, and one solve is driven by hand because a batch scene
            // has no frame loop.
            {
                Transform weaponT = fp.WeaponRoot;
                Vector3 hgWorld = Vector3.zero; int hgVerts = 0;
                Transform leftUp = null, leftFore = null, leftHand = null;
                foreach (var t in fp.ArmsRoot.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name.ToLowerInvariant().Replace("_", "").Replace(".", "").Replace(":", "");
                    if (n.EndsWith("leftarm") || n.EndsWith("leftupperarm") || n == "uparml") leftUp = t;
                    else if (n.EndsWith("leftforearm") || n.EndsWith("leftlowerarm") || n == "forearml") leftFore = t;
                    else if (n.EndsWith("lefthand")) leftHand = t;
                }
                // THE FINGER QUESTION, answered with two counts: how many left-hand bones exist, and how many
                // vertices are skinned to them. Zero on either and no IK or curl can close the hand.
                {
                    int bonesL = 0, vertsL = 0;
                    foreach (var t in fp.ArmsRoot.GetComponentsInChildren<Transform>(true))
                    {
                        string n = t.name.ToLowerInvariant();
                        if (n.Contains("lefthand") && n.Length > "lefthand".Length) bonesL++;
                    }
                    var smr = fp.ArmsRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    if (smr != null && smr.sharedMesh != null && smr.bones != null)
                    {
                        var ids = new System.Collections.Generic.HashSet<int>();
                        for (int i = 0; i < smr.bones.Length; i++)
                            if (smr.bones[i] != null && smr.bones[i].name.ToLowerInvariant().Contains("lefthand")) ids.Add(i);
                        var bw = smr.sharedMesh.boneWeights;
                        if (bw != null) for (int i = 0; i < bw.Length; i++) if (ids.Contains(bw[i].boneIndex0)) vertsL++;
                    }
                    Debug.Log("FINGERS: " + bonesL + " left-hand bones beyond the wrist, " + vertsL
                              + " vertices whose dominant weight is one of them");
                }
                if (weaponT == null || !fp.HandguardPoint(out hgWorld, out hgVerts) || leftUp == null || leftFore == null || leftHand == null)
                {
                    Debug.Log("LAB IK TEST SKIPPED: weapon " + (weaponT != null) + " handguard " + (hgVerts > 0)
                              + " bones " + (leftUp != null) + "/" + (leftFore != null) + "/" + (leftHand != null));
                }
                else
                {
                    // THE GRIP TRANSFORM STANDS OFF THE SURFACE, NOT ON IT. Placed exactly on the fore-end point
                    // it puts the palm inside the weapon's skin - measured last run at 0.022 m from the mesh
                    // against 0.005 m for the rig's own target, which stands 2 cm outside on the side the hand
                    // comes from.
                    Vector3 awayDir = hgWorld - leftUp.position;
                    awayDir = awayDir.sqrMagnitude > 1e-8f ? awayDir.normalized : weaponT.up;
                    var gripGo = new GameObject("LeftHandGrip");
                    var grip = gripGo.transform;
                    grip.SetParent(weaponT, true);
                    grip.position = hgWorld + awayDir * 0.02f;
                    grip.rotation = weaponT.rotation;
                    var whg = weaponT.gameObject.AddComponent<WeaponHandGrip>();
                    whg.leftHandGrip = grip;
                    whg.slideBackRange = 0.04f;
                    var solver = fp.ArmsRoot.gameObject.AddComponent<LeftHandGripSolver>();
                    solver.upperArm = leftUp; solver.foreArm = leftFore; solver.hand = leftHand;
                    solver.weapon = whg; solver.weight = 1f;
                    fp.PoseForShot(true);
                    Vector3 before = leftHand.position;
                    solver.Solve();
                    int v2; float toMesh = fp.PalmToHandguardMeshForLab(leftHand, out v2);
                    // WHAT THE HAND ROTATION OFFSET SHOULD BE, MEASURED RATHER THAN GUESSED: the hand's long
                    // axis is wrist to middle knuckle, and the grip's across direction is the weapon's up.
                    {
                        Transform mid = null;
                        foreach (var t in leftHand.GetComponentsInChildren<Transform>(true))
                        {
                            string n = t.name.ToLowerInvariant().Replace("_", "").Replace(".", "").Replace(":", "");
                            if (n.Contains("middle1")) { mid = t; break; }
                        }
                        Vector3 handLong = mid != null ? (mid.position - leftHand.position).normalized : Vector3.zero;
                        Vector3 handFwd = leftHand.forward;
                        float twist = handLong.sqrMagnitude > 1e-6f ? Vector3.Angle(handLong, weaponT.up) : -1f;
                        float fwdErr = Vector3.Angle(handFwd, weaponT.up);
                        Debug.Log("IK OFFSET: hand long axis vs the grip across " + twist.ToString("F1")
                                  + " deg, hand forward vs the grip across " + fwdErr.ToString("F1")
                                  + " deg, hand forward " + handFwd.ToString("F3") + " grip across "
                                  + weaponT.up.ToString("F3"));
                    }
                    Debug.Log("IK TEST: grip placed on the fore-end at " + hgVerts + " vertices, left hand moved "
                              + Vector3.Distance(before, leftHand.position).ToString("F3") + " m, palm to the "
                              + "fore-end mesh now " + toMesh.ToString("F3") + " m, slide axis "
                              + whg.SlideAxisWorld.ToString("F3"));
                    Debug.Log("LAB map_ads_ik pose=aimed with the IK solver, set explicitly");
                    Composite(cam, fp, "map_ads_ik");
                }
            }

            // THE WEAPON ON ITS OWN, close, from the side and from behind, so the rear sight can be found by
            // looking at it rather than by sampling vertices.
            fp.PoseForShot(true);
            WeaponPortrait(fp, "weapon_side", Vector3.right, 0.55f);
            WeaponPortrait(fp, "weapon_rear", Vector3.forward, 0.45f);

            // THE FOV TEST, both directions, same pose and same distance. Narrowing the viewmodel field of view
            // magnifies what is already in front of it, so if the weapon fills the frame at 74 it will fill more
            // at 60; widening it shrinks the weapon without moving it. Both are rendered so the direction is
            // measured rather than argued, and each says what fraction of the frame height the weapon takes.
            foreach (float f in new[] { 60f, 88f })
            {
                fp.ViewmodelCamera.fieldOfView = f;
                float frac = -1f;
                foreach (var r in fp.Root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || r.name != "FP_Weapon") continue;
                    float d = Vector3.Distance(cam.transform.position, r.bounds.center);
                    frac = r.bounds.size.y / (2f * Mathf.Max(0.01f, d) * Mathf.Tan(f * 0.5f * Mathf.Deg2Rad));
                }
                Debug.Log("LAB map_ads_fov" + Mathf.RoundToInt(f) + " vmFov=" + f.ToString("F0")
                          + " weapon height takes " + (frac * 100f).ToString("F1") + "% of the frame height");
                Composite(cam, fp, "map_ads_fov" + Mathf.RoundToInt(f));
            }
            fp.ViewmodelCamera.fieldOfView = fp.VmFovAds;

            // THE SHOULDER TEST, as its own frame. The aimed pose leaves the right shoulder anchor 0.226 m in
            // front of the eye; this one puts it behind the eye plane where a shouldered rifle has it and asks
            // whether the hand still reaches the fore-end and whether the sight has anything behind it.
            fp.PoseForShotShoulderBehind(new Vector3(0.08f, -0.12f, -0.06f));
            Debug.Log("LAB map_ads_shoulder pose=aimed with the right shoulder anchor behind the eye, set explicitly");
            Composite(cam, fp, "map_ads_shoulder");

            // the same aimed pose from the side: the eye cannot show the receiver's side, the hand on the
            // grip, or the sleeve behind the weapon, and those are what this job has to prove
            var cam2Go = new GameObject("LabCamera2");
            var cam2 = cam2Go.AddComponent<Camera>();
            cam2.clearFlags = CameraClearFlags.SolidColor;
            cam2.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
            cam2.fieldOfView = 50f;
            cam2.nearClipPlane = 0.01f;
            cam2.farClipPlane = 260f;
            cam2.cullingMask &= ~(1 << FPArmsRig.VMLayer);
            Vector3 look = cam.transform.position + cam.transform.forward * 0.45f;
            cam2Go.transform.position = cam.transform.position + cam.transform.right * 0.40f
                                      + cam.transform.up * 0.06f - cam.transform.forward * 0.10f;
            cam2Go.transform.rotation = Quaternion.LookRotation((look - cam2Go.transform.position).normalized, Vector3.up);
            fp.PoseForShot(true);
            Debug.Log("LAB map_ads_side pose=aimed set explicitly");
            Composite(cam2, fp, "map_ads_side");

            // ---- and one frame with the feet moving, because the bob and the sway are what he called the
            // shake. The pose is still the code's own - the clip set is built but the rig does not play it yet
            // - so this frame is the motion layer's bob at walking speed, and it says so.
            // THE WALK FRAME IS THE HIP CARRY WITH THE BOB ON IT, so it sets the hip pose itself.
            fp.PoseForShot(false);
            Debug.Log("LAB map_walk pose=hip set explicitly, then the sway simulated");
            fp.PoseSupportForPose("walk");
            var sway = fp.GetComponentInChildren<WeaponSway>();
            if (sway != null)
            {
                for (int i = 0; i < 40; i++) sway.Simulate(1f / 60f, 0f, 0f, 1.4f, 0f);
                Debug.Log("LAB map_walk bob " + sway.PositionOffset.ToString("F4") + " m, rotation "
                          + sway.RotationOffset.ToString("F2") + " deg, walked " + sway.DistanceWalked.ToString("F2") + " m");
            }
            else Debug.Log("LAB map_walk: no sway component, the frame is the standing pose");
            Composite(cam, fp, "map_walk");

            Debug.Log("LAB DONE, fails=" + fails);
            EditorApplication.Exit(fails == 0 ? 0 : 1);
        }
        catch (System.Exception e)
        {
            Debug.Log("LAB THREW: " + e);
            EditorApplication.Exit(1);
        }
    }

    // THE FRAME THE PLAYER SEES: the world, then the viewmodel on top of it. The viewmodel camera clears
    // depth only, so the arms and the weapon land in the street instead of on a black rectangle.
    // WHAT THE RIFLE ITSELF POINTS AT, IN CAMERA SPACE.
    // The sight line and the bore are measured from sockets, and both of those are transforms inside the
    // weapon. They can read perfectly while the mesh points somewhere else entirely, because the sight
    // constants are written in weapon space. This logs the weapon's own forward, up and right in camera
    // space, the socket direction, and the mesh box's longest axis - so "downrange" and "at the sky" stop
    // being a reading of a picture.
    static void LogWeaponAxes(Camera cam, Transform root, string name)
    {
        if (cam == null || root == null) return;
        Transform weapon = null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t == null) continue;
            if (t.name == "FP_Weapon" || t.name == "gun_rifle_ak47_akm") { weapon = t; break; }
        }
        if (weapon == null) { Debug.Log("LAB " + name + " weapon axes: no weapon transform found"); return; }

        Transform grip = null, muzzle = null;
        foreach (var t in weapon.GetComponentsInChildren<Transform>(true))
        {
            if (t == null) continue;
            if (t.name == "Socket_Grip") grip = t;
            if (t.name == "Socket_Muzzle") muzzle = t;
        }
        Vector3 f = cam.transform.InverseTransformDirection(weapon.forward).normalized;
        Vector3 u = cam.transform.InverseTransformDirection(weapon.up).normalized;
        Vector3 r = cam.transform.InverseTransformDirection(weapon.right).normalized;
        string sockets = "no sockets";
        if (grip != null && muzzle != null)
        {
            Vector3 d = cam.transform.InverseTransformDirection((muzzle.position - grip.position).normalized);
            sockets = d.ToString("F3") + " off axis " + Vector3.Angle(d, Vector3.forward).ToString("F2") + " deg";
        }
        // the mesh's own extent, in camera axes, so the longest one names the axis the geometry runs along
        var rend = weapon.GetComponentInChildren<Renderer>(true);
        string box = "no renderer";
        if (rend != null)
        {
            Vector3 size = rend.bounds.size;
            Vector3 camSize = new Vector3(
                Mathf.Abs(Vector3.Dot(size, cam.transform.right)),
                Mathf.Abs(Vector3.Dot(size, cam.transform.up)),
                Mathf.Abs(Vector3.Dot(size, cam.transform.forward)));
            string axis = "x";
            float best = camSize.x;
            if (camSize.y > best) { axis = "y"; best = camSize.y; }
            if (camSize.z > best) { axis = "z"; best = camSize.z; }
            box = camSize.ToString("F3") + " longest " + axis;
        }
        Debug.Log("LAB " + name + " weapon axes in camera space: forward " + f.ToString("F3")
                  + " up " + u.ToString("F3") + " right " + r.ToString("F3")
                  + " | grip->muzzle " + sockets + " | mesh box " + box);
    }

    // THE WEAPON ALONE, CLOSE. One camera on the viewmodel layer, the arms hidden, framed on the weapon's own
    // bounds, so the rear sight leaf and the front post can be read off a picture at 1024 square.
    static void WeaponPortrait(FPArmsRig fp, string name, Vector3 dir, float dist)
    {
        Transform w = fp.WeaponRoot;
        if (w == null) { Debug.Log("LAB " + name + " skipped: no weapon"); return; }
        var rends = w.GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0) { Debug.Log("LAB " + name + " skipped: no weapon renderer"); return; }
        Bounds b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
        var hidden = new System.Collections.Generic.List<Renderer>();
        // THE WEAPON IS A CHILD OF THE RIGHT HAND BONE, so hiding everything under the arms root hides the
        // weapon too and the portrait comes out empty - which is exactly what the first attempt did.
        foreach (var r in fp.ArmsRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || !r.enabled) continue;
            if (r.transform.IsChildOf(w)) continue;
            r.enabled = false; hidden.Add(r);
        }
        var go = new GameObject("PortraitCam");
        var c = go.AddComponent<Camera>();
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.10f, 0.12f, 0.15f);
        c.fieldOfView = 30f;
        c.nearClipPlane = 0.001f;
        c.farClipPlane = 20f;
        c.cullingMask = 1 << FPArmsRig.VMLayer;
        c.transform.position = b.center + dir.normalized * dist;
        c.transform.rotation = Quaternion.LookRotation((b.center - c.transform.position).normalized, Vector3.up);
        var rt = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(1024, 1024, TextureFormat.RGB24, false);
        c.targetTexture = rt;
        c.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0);
        tex.Apply();
        c.targetTexture = null;
        RenderTexture.active = null;
        File.WriteAllBytes(OutDir + "/" + name + ".png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(go);
        foreach (var r in hidden) r.enabled = true;
        Debug.Log("LAB " + name + " written, weapon bounds centre " + b.center.ToString("F4") + " size " + b.size.ToString("F4")
                  + " camera at " + c.transform.position.ToString("F4"));
    }

    static void Composite(Camera world, FPArmsRig fp, string name)
    {
        var vm = fp.ViewmodelCamera;
        LogRig(world, fp, name);
        LogBore(world, fp, name);
        LogWeaponAxes(world, fp.Root, name);
        try
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);

            world.targetTexture = rt;
            world.Render();

            vm.targetTexture = rt;
            vm.Render();

            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();

            world.targetTexture = null;
            vm.targetTexture = null;
            RenderTexture.active = null;

            File.WriteAllBytes(OutDir + "/" + name + ".png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Debug.Log("LAB " + name + " written");
        }
        catch (System.Exception e) { Debug.Log("LAB " + name + " render failed " + e.Message); }
    }

    // WHERE THE BORE POINTS, IN DEGREES OFF THE CAMERA'S OWN AXIS. A weapon at the right size pointing the
    // wrong way is still wrong, and this is the number that says which: the grip socket to the muzzle socket
    // is the bore, so the angle between it and the camera's forward is the aim error, and its sign is which
    // side the muzzle has drifted to.
    static void LogBore(Camera cam, FPArmsRig fp, string name)
    {
        var root = fp.Root;
        Transform grip = null, muzzle = null, weapon = null;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Socket_Grip") grip = t;
            else if (t.name == "Socket_Muzzle") muzzle = t;
            else if (t.name == "FP_Weapon") weapon = t;
        }
        if (grip == null || muzzle == null)
        {
            Debug.Log("LAB " + name + " bore: no sockets found (grip " + (grip != null) + ", muzzle " + (muzzle != null) + ")");
            return;
        }
        // THE SIGHT LINE, WHICH IS WHAT THE EYE ACTUALLY LOOKS DOWN. The rig aims by putting the rear
        // notch and the front post on the camera axis, and those two points are constants in the weapon's
        // own space - not the same axis as the artist's grip and muzzle sockets. So both are measured: the
        // sight line is the aim, and the socket bore is where the barrel points, and a weapon can have one
        // on the axis and the other off it.
        Vector3 rear = weapon != null ? weapon.TransformPoint(new Vector3(0f, 0.107f, -0.029f)) : Vector3.zero;
        Vector3 front = weapon != null ? weapon.TransformPoint(new Vector3(0f, 0.117f, -0.372f)) : Vector3.zero;
        if (weapon != null)
        {
            Vector3 sight = (front - rear).normalized;
            Debug.Log("LAB " + name + " sightline rear->post " + sight.ToString("F3")
                      + " off camera axis " + Vector3.Angle(sight, cam.transform.forward).ToString("F2") + " deg"
                      + " (camera space " + cam.transform.InverseTransformDirection(sight).ToString("F3") + ")");
        }
        Vector3 bore = (muzzle.position - grip.position).normalized;
        float off = Vector3.Angle(bore, cam.transform.forward);
        Vector3 local = cam.transform.InverseTransformDirection(bore);
        Debug.Log("LAB " + name + " bore grip->muzzle " + bore.ToString("F3")
                  + " off camera axis " + off.ToString("F2") + " deg"
                  + " (camera space " + local.ToString("F3") + ")"
                  + ", weapon " + (weapon != null ? "found" : "MISSING")
                  + ", length " + (muzzle.position - grip.position).magnitude.ToString("F3") + " m");
    }

    // The numbers that say what is in the frame, measured on the rig's own renderers in the world frame.
    static void LogRig(Camera cam, FPArmsRig fp, string name)
    {
        var root = fp.Root;
        var planes = GeometryUtility.CalculateFrustumPlanes(cam);
        Debug.Log("LAB " + name + " worldFov=" + cam.fieldOfView.ToString("F1")
                  + " vmFov=" + (fp.ViewmodelCamera != null ? fp.ViewmodelCamera.fieldOfView.ToString("F1") : "-")
                  + " cam=" + cam.transform.position.ToString("F2"));
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            var b = r.bounds;
            if (b.size.sqrMagnitude < 1e-9f) continue;
            Debug.Log("LAB " + name + " " + r.name + " on=" + r.enabled + " live=" + r.gameObject.activeInHierarchy
                      + " size=" + b.size.ToString("F3")
                      + " dist=" + Vector3.Distance(cam.transform.position, b.center).ToString("F3")
                      + " inView=" + GeometryUtility.TestPlanesAABB(planes, b));
        }
    }
}
