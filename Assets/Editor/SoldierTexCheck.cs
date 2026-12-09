using UnityEditor;
using UnityEngine;

// The soldier's maps are embedded in the fbx, and the importer extracts them into a .fbm folder the
// first time it sees the file. A cloud build starts with an empty Library, so that extraction runs
// there too, but nothing in the build log says whether it worked: a soldier that lost his maps looks
// exactly like a soldier who never had any, and the only symptom is a face with no eyes on it.
//
// This reads the result back and puts it in the log where it can be read from the build output.
public static class SoldierTexCheck
{
    const string Model = "Assets/Resources/Models/Soldier/swat_guy_clean.fbx";

    [MenuItem("FPS/Check soldier textures")]
    public static void Run()
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        if (go == null) { Debug.LogWarning("SOLDIERTEX: no model at " + Model); return; }

        int maps = 0, mats = 0;
        var sb = new System.Text.StringBuilder();
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;
                mats++;
                var tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") as Texture2D : null;
                if (tex != null) maps++;
                sb.Append(" [").Append(m.name).Append('/').Append(m.shader != null ? m.shader.name : "no shader").Append(':')
                  .Append(tex != null ? tex.name + " " + tex.width + "x" + tex.height : "no-map").Append(']');
            }
        }
        if (maps == 0)
            Debug.LogWarning("SOLDIERTEX: " + mats + " material(s), no diffuse map on any of them: the soldier will render flat" + sb.ToString());
        else
            Debug.Log("SOLDIERTEX: " + mats + " material(s), " + maps + " with a diffuse map" + sb.ToString());
    }
}
