using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Blackout.Cinematics
{
    /// Installs the cutscene rig by itself, so no scene has to be edited by hand:
    /// a persistent ~CutsceneRig object, two black bars, and the skip button.
    /// It also starts the opening cutscene the first time its scene loads.
    public static class CutsceneBootstrap
    {
        static readonly Dictionary<string, string> sceneToCutscene = new Dictionary<string, string>();
        static bool scanned;
        static bool hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (!hooked)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                hooked = true;
            }
            EnsureRig();
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        public static void EnsureRig()
        {
            if (CutscenePlayer.Instance != null) return;

            GameObject rig = new GameObject("~CutsceneRig");
            Object.DontDestroyOnLoad(rig);
            CutscenePlayer player = rig.AddComponent<CutscenePlayer>();
        }

        /// Plays the opening cutscene of the given scene once. Called automatically on scene load.
        public static bool PlayForScene(string sceneName)
        {
            Scan();
            string id;
            if (!sceneToCutscene.TryGetValue(sceneName, out id)) return false;
            if (id.StartsWith("epilogue")) return false;

            CutsceneData data = CutscenePlayer.Load(id);
            if (data == null) return false;
            if (!string.IsNullOrEmpty(data.seenKey) && PlayerPrefs.GetInt(data.seenKey, 0) == 1) return false;

            return CutscenePlayer.Play(id);
        }

        /// Clears every "seen" flag so the next build can show the cutscenes again while testing.
        public static void ForgetAll()
        {
            Scan();
            foreach (KeyValuePair<string, string> pair in sceneToCutscene)
            {
                CutsceneData data = CutscenePlayer.Load(pair.Value);
                if (data != null && !string.IsNullOrEmpty(data.seenKey)) PlayerPrefs.DeleteKey(data.seenKey);
            }
            PlayerPrefs.DeleteKey("cs_seen_mode_hay");
            PlayerPrefs.DeleteKey("cs_seen_epilogue");
            // the ending cinematics keep their own flags, one per chapter plus one per epilogue ending
            for (int i = 1; i <= 6; i++) PlayerPrefs.DeleteKey("cs_seen_ch" + i + "_ending");
            PlayerPrefs.DeleteKey("cs_seen_epilogue_end_A");
            PlayerPrefs.DeleteKey("cs_seen_epilogue_end_B");
            PlayerPrefs.DeleteKey("cs_seen_epilogue_end_C");
            PlayerPrefs.Save();
            Debug.Log("[CINEMA] seen flags cleared");
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureRig();
            PlayForScene(scene.name);
        }

        static void Scan()
        {
            if (scanned) return;
            scanned = true;

            // ONE BAD FILE USED TO EMPTY THE WHOLE LIST. FromJson threw out of this loop, the exception went
            // up through PlayForScene and the scene load, and because "scanned" was already set the scan never
            // ran again: the log showed a parse error and nothing else, no cutscene ever played, and the count
            // line never printed at all. A file that is not a cutscene is now skipped with one line naming it,
            // and the scan always finishes and always says what it loaded.
            TextAsset[] assets = Resources.LoadAll<TextAsset>("Cinematics");
            int bad = 0, notCutscene = 0;
            var ids = new List<string>();
            for (int i = 0; i < assets.Length; i++)
            {
                TextAsset asset = assets[i];
                if (asset == null) continue;
                string text = asset.text;
                if (string.IsNullOrEmpty(text) || text.TrimStart().Length == 0 || text.TrimStart()[0] != '{')
                {
                    // the folder also holds the audio and voice manifests and the docs, and they are not
                    // cutscenes: an empty or non-object file is not an error, it is simply not one of these
                    notCutscene++;
                    Debug.Log("[CINEMA] skipped " + asset.name + ": not a cutscene object");
                    continue;
                }
                CutsceneData data = null;
                try
                {
                    data = JsonUtility.FromJson<CutsceneData>(text);
                }
                catch (System.Exception e)
                {
                    bad++;
                    Debug.LogWarning("[CINEMA] " + asset.name + " does not match CutsceneData: " + e.Message
                                     + " (first 80 characters: " + (text.Length > 80 ? text.Substring(0, 80) : text) + ")");
                    continue;
                }
                if (data == null || string.IsNullOrEmpty(data.scene) || string.IsNullOrEmpty(data.id))
                {
                    notCutscene++;
                    Debug.Log("[CINEMA] skipped " + asset.name + ": no scene or no id");
                    continue;
                }
                if (!sceneToCutscene.ContainsKey(data.scene)) sceneToCutscene.Add(data.scene, data.id);
                ids.Add(data.id);
            }
            Debug.Log("[CINEMA] cutscenes found: " + sceneToCutscene.Count + " (" + string.Join(",", ids.ToArray()) + ")"
                      + (bad > 0 ? " - " + bad + " file(s) did not match the class, named above" : "")
                      + (notCutscene > 0 ? ", " + notCutscene + " not a cutscene" : ""));
        }
    }
}
