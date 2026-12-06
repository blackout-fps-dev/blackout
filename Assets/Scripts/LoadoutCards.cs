using UnityEngine;

// The loadout screen shows the real weapon, not a picture of it. Each card is a small off-screen
// studio: the game's own model, one key light, one rim light, rendered once into a texture on the
// transparent background and then composited inside the glass card. That is why the gun in the card
// keeps its own colours and materials instead of being a drawing.
//
// The renders happen once, on the first frame the loadout screen is open, and only while the phone
// is in a menu, so the match pays nothing for them.
public static class LoadoutCards
{
    const int W = 512, H = 320;
    const int Layer = 31;

    static RenderTexture[] rts;
    static Camera cam;
    static Transform stage;

    public static bool Ready { get { return rts != null; } }

    public static Texture Tex(int i)
    {
        if (rts == null || i < 0 || i >= rts.Length) return null;
        return rts[i];
    }

    public static void Build()
    {
        if (rts != null) return;
        var go = new GameObject("LoadoutStudio");
        Object.DontDestroyOnLoad(go);
        go.layer = Layer;
        stage = go.transform;
        stage.position = new Vector3(0f, -6000f, 0f);

        var camGo = new GameObject("LoadoutCam");
        camGo.transform.SetParent(stage, false);
        camGo.transform.localPosition = new Vector3(0.06f, 0.10f, -1.05f);
        camGo.transform.localRotation = Quaternion.Euler(6f, -26f, 0f);
        cam = camGo.AddComponent<Camera>();
        cam.enabled = false;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.cullingMask = 1 << Layer;
        cam.fieldOfView = 34f;
        cam.nearClipPlane = 0.04f;
        cam.farClipPlane = 12f;
        cam.allowHDR = false;
        cam.allowMSAA = true;

        // Point lights, not directional: a directional light is global and would relight the level from
        // here. These sit a few metres from the stage with a short range, so the match sees nothing.
        Key(new Vector3(0.75f, 0.65f, -0.55f), new Color(1f, 0.94f, 0.90f), 2.6f);
        Key(new Vector3(-0.70f, 0.05f, -0.45f), new Color(0.95f, 0.28f, 0.22f), 1.8f);
        Key(new Vector3(0.10f, 0.95f, 0.85f), new Color(0.42f, 0.55f, 0.85f), 1.6f);

        rts = new RenderTexture[FpsGame.GunModel.Length];
        for (int i = 0; i < rts.Length; i++)
        {
            rts[i] = new RenderTexture(W, H, 16, RenderTextureFormat.ARGB32);
            rts[i].antiAliasing = 2;
            rts[i].filterMode = FilterMode.Bilinear;
            rts[i].Create();
        }
        for (int i = 0; i < rts.Length; i++) Render(i);
        Debug.Log("LOADOUTCARDS: " + rts.Length + " weapon renders at " + W + "x" + H);
    }

    static void Key(Vector3 at, Color c, float intensity)
    {
        var g = new GameObject("StudioLight");
        g.layer = Layer;
        g.transform.SetParent(stage, false);
        g.transform.localPosition = at;
        var l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = 4.5f;
        l.shadows = LightShadows.None;
    }

    static void Render(int i)
    {
        string model = i == 4 ? "Knife" : FpsGame.GunModel[i];
        var pf = Resources.Load<GameObject>("Models/Guns/" + model);
        if (pf == null) { Debug.LogWarning("LOADOUTCARDS: model missing " + model); return; }

        var holder = new GameObject("Card_" + model);
        holder.layer = Layer;
        holder.transform.SetParent(stage, false);
        holder.transform.localPosition = new Vector3(0f, 0f, 0.22f);
        holder.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);

        var g = Object.Instantiate(pf);
        g.name = "GunModel";
        foreach (var c in g.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        float len = i == 4 ? 0.34f : FpsGame.GunLen[i];
        Models.FitGun(g, holder.transform, len, new Vector3(0f, 0f, 0.10f));

        var mat = Resources.Load<Material>("Models/Guns/" + model + "_Mat");
        if (mat != null)
            foreach (var r in g.GetComponentsInChildren<Renderer>())
            {
                var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int k = 0; k < arr.Length; k++) arr[k] = mat;
                r.sharedMaterials = arr;
            }
        if (model == "Makarov")
            foreach (var r in g.GetComponentsInChildren<Renderer>())
                if (r.gameObject.name.ToLower().Contains("magazine")) r.enabled = false;

        foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layer;

        // a fixed fill so the weapon reads on the card even though the level itself is a dark street
        var fill = new GameObject("StudioFill");
        fill.layer = Layer;
        fill.transform.SetParent(stage, false);
        var fl = fill.AddComponent<Light>();
        fl.type = LightType.Point;
        fl.color = new Color(0.65f, 0.70f, 0.82f);
        fl.intensity = 1.1f;
        fl.range = 4f;
        fl.shadows = LightShadows.None;
        fill.transform.localPosition = new Vector3(0.1f, -0.35f, -0.7f);

        holder.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
        cam.targetTexture = rts[i];
        cam.Render();
        cam.targetTexture = null;
        Object.Destroy(holder);
    }
}
