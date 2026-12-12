// THE PLAYER'S OWN ARMS, CUT FROM HIS OWN MESH BY THE MESH'S OWN WEIGHTS.
//
// A first-person camera cannot draw a whole body: it is parented to a head inside a chest, and measured 56.3%
// of the body sat inside the near plane. Moving the body back breaks the poses the clips were authored for.
// What a first-person view needs is the arms - and the mesh already knows which vertices those are, because
// that is what skinning records. So this cuts the vertices whose dominant weight is an arm bone into a new
// skinned mesh with its own bone list, and leaves the body behind.
//
// It runs in the editor at asset-build time (MakeAssets) and writes a prefab under Resources, so the player
// loads it like any other asset. Nothing here runs in the built game.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class ArmMeshSplit
{
    // Anything down an arm chain: shoulder, upper arm, forearm, hand and every finger segment.
    static bool IsArmBone(string n)
    {
        n = n.ToLowerInvariant();
        if (n.Contains("shoulder") || n.Contains("clavicle")) return true;
        if (n.Contains("arm") && !n.Contains("forearmroll")) return true;
        if (n.Contains("hand")) return true;
        foreach (var f in new[] { "thumb", "index", "middle", "ring", "pinky", "little" })
            if (n.Contains(f)) return true;
        return false;
    }

    [MenuItem("BLACKOUT/Cut first-person arms")]
    public static void Run()
    {
        const string src = "Assets/Mixamo/Characters/gas_mask_clean.fbx";
        const string outPrefab = "Assets/Resources/FPArms/GasMaskArms.prefab";

        // IMPORT IT FIRST, THEN LOOK. In a batchmode run the model may not be in the asset database yet, and
        // LoadAssetAtPath returns null for a file that exists on disk - which is exactly what happened: the
        // split logged "not found" for a file that was there, and the workflow's log filter hid the line.
        AssetDatabase.ImportAsset(src, ImportAssetOptions.ForceSynchronousImport);
        var root = AssetDatabase.LoadAssetAtPath<GameObject>(src);
        if (root == null)
        {
            var all = AssetDatabase.LoadAllAssetsAtPath(src);
            foreach (var o in all) { if (o is GameObject g) { root = g; break; } }
        }
        if (root == null)
        {
            var msg = "ARMS: " + src + " not found (assets at that path: " + AssetDatabase.LoadAllAssetsAtPath(src).Length + ")";
            Debug.LogError(msg); System.Console.WriteLine(msg); return;
        }
        var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (smr == null) { Describe(src, root); return; }

        Mesh srcMesh = smr.sharedMesh;
        var weights = srcMesh.boneWeights;
        var bones = smr.bones;
        var bindposes = srcMesh.bindposes;

        // Which bones count as arm bones, and which of them survive into the new mesh.
        var keepBone = new bool[bones.Length];
        int armBones = 0;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] != null && IsArmBone(bones[i].name)) { keepBone[i] = true; armBones++; }
        }
        if (armBones == 0) { Debug.LogError("ARMS: no bone in " + src + " looks like an arm bone"); return; }

        // Finger webs, palms and sleeve folds often split influence over several arm bones.
        // Require the dominant bone to be an arm bone and the arm to own at least half the
        // total weight, not half the weight on one bone. The latter punched holes in fingers.
        var keepVert = new bool[srcMesh.vertexCount];
        int kept = 0;
        for (int i = 0; i < weights.Length && i < keepVert.Length; i++)
        {
            BoneWeight w = weights[i];
            int dom = w.boneIndex0; float best = w.weight0;
            if (w.weight1 > best) { best = w.weight1; dom = w.boneIndex1; }
            if (w.weight2 > best) { best = w.weight2; dom = w.boneIndex2; }
            if (w.weight3 > best) { best = w.weight3; dom = w.boneIndex3; }
            float armWeight = ArmWeight(keepBone, w.boneIndex0, w.weight0) + ArmWeight(keepBone, w.boneIndex1, w.weight1)
                + ArmWeight(keepBone, w.boneIndex2, w.weight2) + ArmWeight(keepBone, w.boneIndex3, w.weight3);
            float totalWeight = w.weight0 + w.weight1 + w.weight2 + w.weight3;
            if (dom >= 0 && dom < keepBone.Length && keepBone[dom] && totalWeight > 0f && armWeight >= 0.5f * totalWeight)
            { keepVert[i] = true; kept++; }
        }
        if (kept < 32) { Debug.LogError("ARMS: only " + kept + " vertices are skinned to arm bones; refusing to write an arms mesh"); return; }

        // New bone list and index remap.
        var newIndex = new int[bones.Length];
        for (int i = 0; i < newIndex.Length; i++) newIndex[i] = -1;
        var newBones = new List<Transform>();
        var newBind = new List<Matrix4x4>();
        for (int i = 0; i < bones.Length; i++)
        {
            if (!keepBone[i]) continue;
            newIndex[i] = newBones.Count;
            newBones.Add(bones[i]);
            newBind.Add(bindposes[i]);
        }

        // Vertex remap.
        var map = new int[srcMesh.vertexCount];
        for (int i = 0; i < map.Length; i++) map[i] = -1;
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var newWeights = new List<BoneWeight>();
        for (int i = 0; i < srcMesh.vertexCount; i++)
        {
            if (!keepVert[i]) continue;
            map[i] = verts.Count;
            verts.Add(srcMesh.vertices[i]);
            normals.Add(srcMesh.normals.Length > i ? srcMesh.normals[i] : Vector3.up);
            uvs.Add(srcMesh.uv.Length > i ? srcMesh.uv[i] : Vector2.zero);

            BoneWeight w = weights[i];
            BoneWeight nw = new BoneWeight();
            // Compact the influences when shoulder/spine weights were discarded, then restore
            // unit weight. An unnormalised boundary vertex can otherwise distort during pose.
            int slot = 0;
            AddWeight(ref nw, ref slot, w.boneIndex0, w.weight0, newIndex);
            AddWeight(ref nw, ref slot, w.boneIndex1, w.weight1, newIndex);
            AddWeight(ref nw, ref slot, w.boneIndex2, w.weight2, newIndex);
            AddWeight(ref nw, ref slot, w.boneIndex3, w.weight3, newIndex);
            float sum = nw.weight0 + nw.weight1 + nw.weight2 + nw.weight3;
            // A SILENT NaN IN A MESH COSTS A DAY LATER. A kept vertex always carries some arm weight, so sum is
            // above zero today - but if the keep condition is ever loosened, an unguarded divide turns the vertex
            // into NaN and the skin is corrupted with nothing in the log. Zero-sum vertices fall back to the first
            // surviving bone at full weight, which is a visible pose, not a silent hole.
            if (sum > 1e-6f) { nw.weight0 /= sum; nw.weight1 /= sum; nw.weight2 /= sum; nw.weight3 /= sum; }
            else { nw.weight0 = 1f; }
            newWeights.Add(nw);
        }

        // Triangles, submesh by submesh: a triangle is kept only when all three of its vertices are.
        var newMesh = new Mesh();
        newMesh.name = "GasMaskArms";
        var subs = new List<int[]>();
        for (int s = 0; s < srcMesh.subMeshCount; s++)
        {
            var tri = srcMesh.GetTriangles(s);
            var keepTri = new List<int>();
            for (int t = 0; t + 2 < tri.Length; t += 3)
            {
                int a = map[tri[t]], b = map[tri[t + 1]], c = map[tri[t + 2]];
                if (a < 0 || b < 0 || c < 0) continue;
                keepTri.Add(a); keepTri.Add(b); keepTri.Add(c);
            }
            subs.Add(keepTri.ToArray());
        }
        newMesh.SetVertices(verts);
        newMesh.SetNormals(normals);
        newMesh.SetUVs(0, uvs);
        newMesh.boneWeights = newWeights.ToArray();
        newMesh.bindposes = newBind.ToArray();
        newMesh.subMeshCount = subs.Count;
        for (int s = 0; s < subs.Count; s++) newMesh.SetTriangles(subs[s], s, true);
        newMesh.RecalculateBounds();

        Directory.CreateDirectory("Assets/Resources/FPArms");
        string meshPath = "Assets/Resources/FPArms/GasMaskArms_mesh.asset";
        AssetDatabase.DeleteAsset(meshPath);
        AssetDatabase.CreateAsset(newMesh, meshPath);

        // THE PREFAB HAS TO CARRY THE SKELETON, NOT JUST THE MESH.
        // The first version built a bare GameObject with a SkinnedMeshRenderer whose bone list pointed at
        // transforms in the SOURCE MODEL. Nothing instantiated those transforms, so the instantiated arms had no
        // skeleton and no Animator at all - the rig logged "viewmodel mesh ... arms only True" and returned on
        // the next line, and the frame had no weapon in it. So the instance of the model is what becomes the
        // prefab: its own skeleton, its own Animator, and the cut mesh in place of the full body mesh.
        var inst = PrefabUtility.InstantiatePrefab(root) as GameObject;
        if (inst == null) inst = Object.Instantiate(root);
        var instSmr = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (instSmr == null) { Debug.LogError("ARMS: the instance of " + src + " has no SkinnedMeshRenderer"); return; }

        // the instance's bone list is the same order as the asset's, so the kept indices are the same indices
        var instBones = instSmr.bones;
        var keptBones = new List<Transform>();
        for (int i = 0; i < newIndex.Length; i++) if (newIndex[i] >= 0 && i < instBones.Length) keptBones.Add(instBones[i]);

        // ONE PLAIN CLOTH MATERIAL. The character ships no textures at all - no image is embedded in the file and
        // none sits beside it - so its three material slots have nothing to draw and the arms came out white.
        // This is one matte colour for the sleeves and body, not a pattern: dark olive-grey, no gloss, so it reads
        // as fabric rather than as skin. If the colour is wrong it is one value in one place.
        var cloth = ClothMaterial();
        var mats = new Material[Mathf.Max(1, subs.Count)];
        for (int i = 0; i < mats.Length; i++) mats[i] = cloth;

        // AN ANIMATOR HAS TO EXIST EVEN WHEN THE IMPORT DID NOT MAKE ONE. The rig resolves bones through an
        // Animator; with none it logs "the viewmodel mesh has no Animator" and returns, and the frame has no
        // weapon in it. The import settings now ask for humanoid, which brings its own, and this is the floor
        // under that: an Animator with no avatar still gives the rig a hierarchy to find bones by name in.
        if (inst.GetComponentInChildren<Animator>(true) == null) inst.AddComponent<Animator>();

        instSmr.sharedMesh = newMesh;
        instSmr.bones = keptBones.ToArray();
        instSmr.rootBone = keptBones.Count > 0 ? keptBones[0].root : null;
        instSmr.sharedMaterials = mats;
        instSmr.updateWhenOffscreen = true;

        // everything that is not the arms is pointless in a first-person mesh: the body geometry is already gone
        // from the cut mesh, so the other renderers on the instance would draw nothing or draw the whole body.
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            if (r != null && r != instSmr) r.enabled = false;

        AssetDatabase.DeleteAsset(outPrefab);
        var saved = PrefabUtility.SaveAsPrefabAsset(inst, outPrefab);
        Object.DestroyImmediate(inst);

        // CONSOLE AS WELL AS Debug.Log. The workflow greps the step output for lines it recognises, and a
        // Debug.Log only lands in Unity's own log file - which is why the ARMS: line never appeared in a run
        // and the numbers it was meant to report could not be checked.
        System.Console.WriteLine("ARMS: cut " + kept + " of " + srcMesh.vertexCount + " vertices onto " + newBones.Count
                  + " arm bones (" + armBones + " found), " + (subs.Count) + " submeshes -> " + outPrefab
                  + (saved != null ? " (saved)" : " (SAVE FAILED)")
                  + ", prefab carries the skeleton (" + keptBones.Count + " bone transforms) and an Animator ("
                  + (saved != null && saved.GetComponentInChildren<Animator>(true) != null) + ")");
    }

    static float ArmWeight(bool[] arm, int boneIndex, float weight)
    {
        return boneIndex >= 0 && boneIndex < arm.Length && arm[boneIndex] ? weight : 0f;
    }

    static void AddWeight(ref BoneWeight nw, ref int slot, int boneIndex, float weight, int[] remap)
    {
        if (boneIndex < 0 || boneIndex >= remap.Length || remap[boneIndex] < 0 || weight <= 0f) return;
        switch (slot++)
        {
            case 0: nw.boneIndex0 = remap[boneIndex]; nw.weight0 = weight; break;
            case 1: nw.boneIndex1 = remap[boneIndex]; nw.weight1 = weight; break;
            case 2: nw.boneIndex2 = remap[boneIndex]; nw.weight2 = weight; break;
            default: nw.boneIndex3 = remap[boneIndex]; nw.weight3 = weight; break;
        }
    }

    // WHY THERE IS NO SKINNED MESH RENDERER. The split has twice reported the model has none, and the only honest
    // way to find out whether the renderer is a plain MeshRenderer, on an inactive branch, or absent altogether is
    // to print the object it loaded: every node, every component type, and whether the mesh carries skin weights.
    static void Describe(string src, GameObject root)
    {
        var sb = new System.Text.StringBuilder();
        var imp = AssetImporter.GetAtPath(src) as ModelImporter;
        sb.AppendLine("ARMS: no SkinnedMeshRenderer in " + src);
        sb.AppendLine("ARMS: loaded \"" + root.name + "\" (id " + root.GetInstanceID() + ", active " + root.activeInHierarchy + ")");
        sb.AppendLine("ARMS: importer " + (imp == null ? "none" : "animationType=" + imp.animationType + " importAnimation=" + imp.importAnimation
                      + " importBlendShapes=" + imp.importBlendShapes
                      + " meshCompression=" + imp.meshCompression + " optimizeMesh=" + imp.optimizeMeshPolygons));
        var assets = AssetDatabase.LoadAllAssetsAtPath(src);
        sb.AppendLine("ARMS: assets at that path " + assets.Length + ": " + Names(assets));
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            var comps = t.GetComponents<Component>();
            var names = new System.Text.StringBuilder();
            foreach (var c in comps) names.Append(c == null ? "<missing>" : c.GetType().Name).Append(' ');
            string extra = "";
            var mf = t.GetComponent<MeshFilter>();
            var mr = t.GetComponent<MeshRenderer>();
            var sk = t.GetComponent<SkinnedMeshRenderer>();
            if (sk != null && sk.sharedMesh != null)
                extra = " skinnedMesh=\"" + sk.sharedMesh.name + "\" verts=" + sk.sharedMesh.vertexCount
                      + " bones=" + (sk.bones == null ? 0 : sk.bones.Length);
            else if (mf != null && mf.sharedMesh != null)
                extra = " mesh=\"" + mf.sharedMesh.name + "\" verts=" + mf.sharedMesh.vertexCount
                      + " boneWeights=" + mf.sharedMesh.boneWeights.Length
                      + " bindposes=" + mf.sharedMesh.bindposes.Length + (mr != null ? " renderer=MeshRenderer" : " renderer=none");
            sb.AppendLine("ARMS:  node \"" + NodePath(t) + "\" active=" + t.gameObject.activeSelf
                          + " components [" + names.ToString().Trim() + "]" + extra);
        }
        var msg = sb.ToString().TrimEnd();
        Debug.LogError(msg);
        System.Console.WriteLine(msg);
    }

    static string Names(Object[] a)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var o in a) { if (o == null) continue; if (sb.Length > 0) sb.Append(", "); sb.Append(o.GetType().Name + ":" + o.name); }
        return sb.ToString();
    }

    static string NodePath(Transform t)
    {
        var parts = new System.Collections.Generic.List<string>();
        for (var c = t; c != null; c = c.parent) parts.Add(c.name);
        var sb = new System.Text.StringBuilder();
        for (int i = parts.Count - 1; i >= 0; i--) { sb.Append(parts[i]); if (i > 0) sb.Append('/'); }
        return sb.ToString();
    }

    // THE COLOUR HE PICKED THE CHARACTER FOR. One flat matte value, no texture, no camo: the file has no image to
    // show, and inventing a pattern would be a look nobody asked for. Dark olive-grey, glossiness near zero.
    static readonly Color ClothColor = new Color(0.23f, 0.24f, 0.19f);
    const string ClothPath = "Assets/Resources/FPArms/Cloth.mat";

    static Material ClothMaterial()
    {
        var sh = Shader.Find("Standard");
        var m = AssetDatabase.LoadAssetAtPath<Material>(ClothPath);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, ClothPath); }
        m.shader = sh;
        m.color = ClothColor;
        m.SetFloat("_Glossiness", 0.06f);
        m.SetFloat("_Metallic", 0f);
        m.SetColor("_EmissionColor", Color.black);
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        var msg = "ARMS: cloth material " + ClothPath + " colour " + ClothColor.ToString("F2")
                + " glossiness 0.06 metallic 0 (one colour, matte, no texture)";
        Debug.Log(msg);
        System.Console.WriteLine(msg);
        return m;
    }
}
