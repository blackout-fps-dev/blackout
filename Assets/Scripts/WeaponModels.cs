using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

// THE WEAPON MODELS ARE NOT IN THE BUILD AS ASSETS. They are .glb files in StreamingAssets/Weapons, loaded
// on first use with glTFast and dropped again when more than a few are resident, because the pack is large
// and the APK is already 142 MB: 14 guns at the tiers the manifest names are 27.5 MB of files, and none of
// that is in memory until a weapon is actually held or carried.
//
// WHY STREAMINGASSETS AND NOT RESOURCES. A file in Resources ships in the APK as an imported asset and is
// available by name, but every one of them is also imported by the build, which costs build time and memory
// budget. StreamingAssets files are shipped as they are and read on demand, which is what a model that is
// only sometimes needed wants.
//
// WHY UnityWebRequest AND NOT File.ReadAllBytes. On Android, StreamingAssets is inside the APK: the path is a
// jar:file:// URL and File.IO cannot read it. UnityWebRequest can, on every platform, so the bytes come
// through it and are handed to glTFast.
//
// THE CACHE IS BOUNDED, BUT NEVER UNDER A GUN THAT IS STILL IN SOMEONE'S HAND. Resident is how many weapon
// models are kept once nobody holds them; the least recently used unheld one is destroyed, and its
// GltfImport disposed, when a new one arrives. A model that has live copies (Spawn adds a reference, the
// copy's destruction removes it) is skipped: disposing a GltfImport destroys the meshes and textures its
// copies still draw with, which showed up as invisible or pink enemy rifles. The old code evicted by age only.
// A failed load is not retried for FailBackoff seconds, so a missing file costs one attempt, not one per frame.
public static class WeaponModels
{
    public const int Resident = 4;
    public const float FailBackoff = 30f;

    class Entry { public GameObject prefab; public GLTFast.GltfImport gltf; public int refs; }

    static readonly Dictionary<string, Entry> cache = new Dictionary<string, Entry>();
    static readonly HashSet<string> loading = new HashSet<string>();
    static readonly List<string> lru = new List<string>();
    static readonly Dictionary<string, float> failedUntil = new Dictionary<string, float>();

    // sits on every spawned copy and gives its reference back when the copy is destroyed
    class Holder : MonoBehaviour
    {
        public string id;
        void OnDestroy() { Release(id); }
    }

    static void Release(string id)
    {
        Entry e;
        if (id != null && cache.TryGetValue(id, out e) && e.refs > 0) { e.refs--; if (e.refs == 0) Evict(); }
    }

    // fired when a model finishes loading, so the game can rebuild the weapon if it is the one in hand
    public static Action<string> Loaded;
    public static string LastError = "-";

    public static bool Ready(string id) { return id != null && cache.ContainsKey(id); }
    public static bool Busy(string id) { return id != null && loading.Contains(id); }

    public static GameObject Get(string id)
    {
        if (id == null) return null;
        Entry e;
        if (!cache.TryGetValue(id, out e)) return null;
        Touch(id);
        return e.prefab;
    }

    // ask for a model now; returns false when it is not resident yet and a load has been started
    public static bool Ensure(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (cache.ContainsKey(id)) { Touch(id); return true; }
        float until;
        if (failedUntil.TryGetValue(id, out until) && Time.realtimeSinceStartup < until) return false;
        if (!loading.Contains(id)) Load(id);
        return false;
    }

    static void Touch(string id)
    {
        lru.Remove(id);
        lru.Add(id);
        Evict();
    }

    static void Evict()
    {
        while (lru.Count > Resident)
        {
            // the oldest model that nobody holds; if every one is held the cache simply stays larger
            int vi = -1;
            for (int i = 0; i < lru.Count; i++)
            {
                Entry held;
                if (!cache.TryGetValue(lru[i], out held) || held.refs == 0) { vi = i; break; }
            }
            if (vi < 0) return;
            string victim = lru[vi];
            lru.RemoveAt(vi);
            Entry e;
            if (!cache.TryGetValue(victim, out e)) continue;
            cache.Remove(victim);
            if (e.prefab != null) UnityEngine.Object.Destroy(e.prefab);
            if (e.gltf != null) { try { e.gltf.Dispose(); } catch (Exception) { } }
            Debug.Log("WEAPONMODEL: unloaded " + victim + " (cache now " + cache.Count + ")");
        }
    }

    static async void Load(string id)
    {
        loading.Add(id);
        string path = Application.streamingAssetsPath + "/Weapons/" + id + ".glb";
        string uri = path.Contains("://") ? path : "file://" + path;
        try
        {
            using (var req = UnityWebRequest.Get(uri))
            {
                var op = req.SendWebRequest();
                while (!op.isDone) await Task.Yield();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    LastError = id + ": " + req.result + " " + req.error;
                    failedUntil[id] = Time.realtimeSinceStartup + FailBackoff;
                    Debug.LogWarning("WEAPONMODEL: " + LastError + " (" + uri + ")");
                    return;
                }
                // A SUCCESSFUL REQUEST CAN STILL HAND BACK NOTHING. A jar entry that reads back empty comes
                // through as Success with no data, and Load(null) throws ArgumentNullException: that is the
                // crash he saw, with 'Parameter name: data'. Nothing here may throw: a weapon whose model
                // will not load is a weapon drawn with the built mesh.
                byte[] bytes = req.downloadHandler != null ? req.downloadHandler.data : null;
                if (bytes == null || bytes.Length == 0)
                {
                    LastError = id + ": the file read back " + (bytes == null ? "null" : "0 bytes");
                    failedUntil[id] = Time.realtimeSinceStartup + FailBackoff;
                    Debug.LogWarning("WEAPONMODEL: " + LastError + " (" + uri + ")");
                    return;
                }
                var gltf = new GLTFast.GltfImport();
                bool ok = await gltf.Load(bytes);
                if (!ok)
                {
                    LastError = id + ": gltf import failed";
                    failedUntil[id] = Time.realtimeSinceStartup + FailBackoff;
                    Debug.LogWarning("WEAPONMODEL: " + LastError);
                    gltf.Dispose();
                    return;
                }
                var go = new GameObject("WeaponModel_" + id);
                go.SetActive(false);
                bool made = await gltf.InstantiateMainSceneAsync(go.transform);
                if (!made)
                {
                    LastError = id + ": scene instantiate failed";
                    failedUntil[id] = Time.realtimeSinceStartup + FailBackoff;
                    Debug.LogWarning("WEAPONMODEL: " + LastError);
                    UnityEngine.Object.Destroy(go);
                    gltf.Dispose();
                    return;
                }
                cache[id] = new Entry { prefab = go, gltf = gltf };
                Touch(id);
                Debug.Log("WEAPONMODEL: loaded " + id + " " + (bytes.Length / 1024) + " KB, cache " + cache.Count);
                if (Loaded != null) { try { Loaded(id); } catch (Exception e) { Debug.LogWarning("WEAPONMODEL: Loaded handler threw " + e.Message); } }
            }
        }
        catch (Exception e)
        {
            LastError = id + ": " + e.Message;
            failedUntil[id] = Time.realtimeSinceStartup + FailBackoff;
            Debug.LogWarning("WEAPONMODEL: " + LastError);
        }
        finally { loading.Remove(id); }
    }

    // a model is a template: every holder instantiates its own copy, so the meshes and textures are shared
    // and the cost is per weapon type, not per enemy carrying one
    public static GameObject Spawn(string id, Transform parent)
    {
        Entry held;
        if (id == null || !cache.TryGetValue(id, out held)) return null;
        // AN ENTRY WITH NO PREFAB IS NOT A MODEL. Evict disposes a GltfImport and can leave its entry behind
        // for a frame, and Instantiate on a null original throws ArgumentNullException out of this method and
        // up through BuildPlayer, which is a BOOT ERROR instead of a weapon drawn with the built mesh. The
        // entry is dropped here and the caller falls back the way it does for a model that has not loaded.
        if (held == null || held.prefab == null)
        {
            cache.Remove(id);
            failedUntil[id] = Time.realtimeSinceStartup + FailBackoff;
            LastError = id + ": the cache held no prefab";
            Debug.LogWarning("WEAPONMODEL: " + LastError);
            return null;
        }
        // THE REFERENCE IS TAKEN BEFORE TOUCH. Touch runs Evict, and Evict picks the oldest entry with no
        // references; taking the reference afterwards leaves a window where this very model still reads
        // as unheld and can be disposed between the Instantiate and the refs++, which puts the copy on
        // meshes that no longer exist. The window is narrow and it is exactly the failure this commit is
        // about, so it is closed rather than argued about.
        held.refs++;
        Touch(id);
        var go = UnityEngine.Object.Instantiate(held.prefab, parent, false);
        go.name = "GunModel";
        go.AddComponent<Holder>().id = id;
        go.SetActive(true);
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
        return go;
    }

    // the pack names its own attachment points, so the muzzle and the support hand come from the model
    // instead of from a guess at the bounding box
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

    static int HeldCount()
    {
        int n = 0;
        foreach (var kv in cache) if (kv.Value.refs > 0) n++;
        return n;
    }

    public static string Report
    {
        get { return "models " + cache.Count + "/" + Resident + " held " + HeldCount() + (loading.Count > 0 ? ", loading " + loading.Count : "") + (LastError != "-" ? ", last error " + LastError : ""); }
    }
}
