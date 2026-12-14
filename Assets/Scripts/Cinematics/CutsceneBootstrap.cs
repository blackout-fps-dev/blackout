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

            TextAsset[] assets = Resources.LoadAll<TextAsset>("Cinematics");
            for (int i = 0; i < assets.Length; i++)
            {
                TextAsset asset = assets[i];
                if (asset == null) continue;
                CutsceneData data = JsonUtility.FromJson<CutsceneData>(asset.text);
                if (data == null || string.IsNullOrEmpty(data.scene)) continue;
                if (!sceneToCutscene.ContainsKey(data.scene)) sceneToCutscene.Add(data.scene, data.id);
            }
            Debug.Log("[CINEMA] cutscenes found: " + sceneToCutscene.Count);
        }
    }
}
