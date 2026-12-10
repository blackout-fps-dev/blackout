// BLACKOUT - editor: split a mesh into pre-fractured pieces (triangle clustering, no mesh cutting).
// Each piece keeps the UVs, so the pieces look like the original surface.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Blackout.Destruction.EditorTools
{
    public static class BlackoutFractureTool
    {
        [MenuItem("Blackout/Destruction/Fracture Selected Mesh Into 6 Pieces")]
        public static void FractureSix() { Fracture(6); }

        [MenuItem("Blackout/Destruction/Fracture Selected Mesh Into 10 Pieces")]
        public static void FractureTen() { Fracture(10); }

        static void Fracture(int pieces)
        {
            var go = Selection.activeGameObject;
            if (go == null) { Debug.LogWarning("[Blackout] select a GameObject with a MeshFilter first"); return; }
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) { Debug.LogWarning("[Blackout] the selection has no MeshFilter/mesh"); return; }

            string abs = EditorUtility.SaveFolderPanel("Save fracture pieces", "Assets/Blackout/Destruction/Fractured", go.name + "_FR");
            if (string.IsNullOrEmpty(abs)) return;
            if (!abs.StartsWith(Application.dataPath))
            {
                Debug.LogError("[Blackout] save inside the project Assets folder");
                return;
            }
            string rel = "Assets" + abs.Substring(Application.dataPath.Length);
            Directory.CreateDirectory(abs);

            var root = Build(go, mf.sharedMesh, pieces, rel);
            if (root == null) return;

            string prefabPath = rel + "/" + go.name + "_FR.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
            Debug.Log("[Blackout] fracture prefab written: " + prefabPath + " (" + pieces + " pieces). " +
                      "Assign it to BlackoutFracture.fragmentPrefab on the prop.");
        }

        static GameObject Build(GameObject source, Mesh srcMesh, int pieces, string relFolder)
        {
            var verts = srcMesh.vertices;
            var tris = srcMesh.triangles;
            var uv = srcMesh.uv;
            int triCount = tris.Length / 3;
            if (triCount < pieces) { Debug.LogError("[Blackout] mesh has fewer triangles than pieces"); return null; }

            var rng = new System.Random(source.name.GetHashCode());
            var seeds = new Vector3[pieces];
            for (int i = 0; i < pieces; i++)
            {
                int t = rng.Next(0, triCount);
                // the jitter comes off the same generator: taking it from Unity's global Random made a
                // run that was meant to be repeatable come out different every time
                seeds[i] = Centroid(verts, tris, t) + new Vector3(
                    (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.04f;
            }

            var buckets = new List<int>[pieces];
            for (int i = 0; i < pieces; i++) buckets[i] = new List<int>();

            for (int t = 0; t < triCount; t++)
            {
                Vector3 c = Centroid(verts, tris, t);
                int best = 0;
                float bestD = float.MaxValue;
                for (int s = 0; s < pieces; s++)
                {
                    float d = (c - seeds[s]).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = s; }
                }
                buckets[best].Add(t);
            }

            // A seed that landed on top of another one leaves its bucket empty, and an empty bucket is a
            // piece that never appears: the prop breaks into fewer shards than it asked for and nothing
            // says why. Each empty bucket takes one triangle off the fullest.
            int repaired = 0;
            for (int p = 0; p < pieces; p++)
            {
                if (buckets[p].Count > 0) continue;
                int big = 0;
                for (int q = 1; q < pieces; q++) if (buckets[q].Count > buckets[big].Count) big = q;
                if (buckets[big].Count < 2) break;   // nothing left to take without emptying another
                int last = buckets[big].Count - 1;
                buckets[p].Add(buckets[big][last]);
                buckets[big].RemoveAt(last);
                repaired++;
            }

            var root = new GameObject(source.name + "_FR");
            var rootRenderer = source.GetComponent<MeshRenderer>();
            Material fallback = rootRenderer != null ? rootRenderer.sharedMaterial : null;
            string baseName = Sanitize(source.name);
            int made = 0;

            for (int p = 0; p < pieces; p++)
            {
                if (buckets[p].Count == 0) continue;
                made++;

                var map = new Dictionary<int, int>();
                var nv = new List<Vector3>();
                var nuv = new List<Vector2>();
                var nt = new List<int>();

                foreach (int t in buckets[p])
                {
                    for (int k = 0; k < 3; k++)
                    {
                        int vi = tris[t * 3 + k];
                        int ni;
                        if (!map.TryGetValue(vi, out ni))
                        {
                            ni = nv.Count;
                            map[vi] = ni;
                            nv.Add(verts[vi]);
                            if (uv != null && uv.Length == verts.Length) nuv.Add(uv[vi]);
                            else nuv.Add(Vector2.zero);
                        }
                        nt.Add(ni);
                    }
                }

                Vector3 pivot = Vector3.zero;
                for (int i = 0; i < nv.Count; i++) pivot += nv[i];
                pivot /= nv.Count;

                for (int i = 0; i < nv.Count; i++) nv[i] -= pivot;

                var mesh = new Mesh();
                mesh.name = baseName + "_piece" + p;
                mesh.SetVertices(nv);
                mesh.SetUVs(0, nuv);
                mesh.SetTriangles(nt, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                mesh.Optimize();

                string meshPath = relFolder + "/" + baseName + "_piece" + p + ".asset";
                AssetDatabase.CreateAsset(mesh, meshPath);

                var piece = new GameObject("piece" + p);
                piece.transform.SetParent(root.transform, false);
                piece.transform.localPosition = pivot;
                piece.transform.localRotation = Quaternion.identity;
                piece.transform.localScale = Vector3.one;
                piece.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = piece.AddComponent<MeshRenderer>();
                if (fallback != null) r.sharedMaterial = fallback;
            }

            Debug.Log("[Blackout] " + source.name + " broke into " + made + " of " + pieces + " pieces"
                      + (repaired > 0 ? " (" + repaired + " empty bucket(s) refilled)" : "") + " from " + triCount + " triangles");
            return root;
        }

        static Vector3 Centroid(Vector3[] v, int[] tris, int t)
        {
            return (v[tris[t * 3]] + v[tris[t * 3 + 1]] + v[tris[t * 3 + 2]]) / 3f;
        }

        static string Sanitize(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }
    }
}
