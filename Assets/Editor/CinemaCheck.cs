// The boot says whether the cutscene files match the class, but only inside the game's log. This asks the
// same question from the editor, file by file, so a mismatch is named with its file instead of showing up
// as one parse error somewhere in a boot. It also imports the hands model first, so a capture job can get
// both out of one launch.
using UnityEditor;
using UnityEngine;

public static class CinemaCheck
{
    public static void Run()
    {
        try { BlackoutHandsSetup.Run(); } catch (System.Exception e) { Debug.LogWarning("CINEMACHECK: hands " + e.Message); }

        var assets = Resources.LoadAll<TextAsset>("Cinematics");
        int ok = 0, bad = 0;
        for (int i = 0; i < assets.Length; i++)
        {
            var a = assets[i];
            if (a == null) continue;
            string t = a.text;
            if (string.IsNullOrEmpty(t) || t.TrimStart().Length == 0 || t.TrimStart()[0] != '{')
            {
                Debug.Log("CINEMACHECK " + a.name + ": not a JSON object (" + (t == null ? "null" : t.Length + " chars") + ")");
                continue;
            }
            try
            {
                var d = JsonUtility.FromJson<Blackout.Cinematics.CutsceneData>(t);
                if (d == null || string.IsNullOrEmpty(d.scene) || string.IsNullOrEmpty(d.id))
                {
                    Debug.Log("CINEMACHECK " + a.name + ": parsed but no scene/id (scene='" + (d == null ? "null" : d.scene)
                              + "' id='" + (d == null ? "null" : d.id) + "')");
                }
                else
                {
                    ok++;
                    Debug.Log("CINEMACHECK " + a.name + ": ok id=" + d.id + " scene=" + d.scene
                              + " shots=" + (d.shots == null ? 0 : d.shots.Length)
                              + " moments=" + (d.moments == null ? 0 : d.moments.Length)
                              + " anchors=" + (d.anchors == null ? 0 : d.anchors.Length));
                }
            }
            catch (System.Exception e)
            {
                bad++;
                Debug.LogWarning("CINEMACHECK " + a.name + ": DOES NOT MATCH CutsceneData - " + e.Message
                                 + " (first 120: " + (t.Length > 120 ? t.Substring(0, 120) : t) + ")");
            }
        }
        Debug.Log("CINEMACHECK done: " + assets.Length + " assets, " + ok + " cutscenes, " + bad + " mismatched");
    }
}
