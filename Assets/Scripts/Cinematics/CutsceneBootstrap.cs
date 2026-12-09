using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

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
            BuildUI(player);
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

        static void BuildUI(CutscenePlayer player)
        {
            GameObject canvasGo = new GameObject("CutsceneCanvas", typeof(RectTransform));
            Object.DontDestroyOnLoad(canvasGo);

            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            player.barTop = MakeBar(canvasGo.transform, true);
            player.barBottom = MakeBar(canvasGo.transform, false);
            player.skipButton = MakeSkipButton(canvasGo.transform);

            player.barTop.gameObject.SetActive(false);
            player.barBottom.gameObject.SetActive(false);
            player.skipButton.SetActive(false);
        }

        static RectTransform MakeBar(Transform parent, bool top)
        {
            GameObject go = new GameObject(top ? "CinemaBarTop" : "CinemaBarBottom", typeof(RectTransform));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 110f);

            Image image = go.AddComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;
            return rt;
        }

        static GameObject MakeSkipButton(Transform parent)
        {
            GameObject go = new GameObject("CinemaSkip", typeof(RectTransform));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 130f);
            rt.sizeDelta = new Vector2(200f, 76f);

            Image image = go.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0.55f);

            Button button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(CutscenePlayer.Skip);

            GameObject labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            RectTransform lrt = labelGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;

            Text label = labelGo.AddComponent<Text>();
            label.font = BuiltinFont();
            label.text = "\u2715";   // replace with the project's Arabic "تخطي" label and font
            label.fontSize = 36;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;

            return go;
        }

        static Font BuiltinFont()
        {
            Font font = null;
            try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch (System.Exception) { }
            if (font == null)
            {
                try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
                catch (System.Exception) { }
            }
            return font;
        }
    }
}
