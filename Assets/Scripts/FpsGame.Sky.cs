using UnityEngine;

// SKY: one number, the time of day, drives the light the scene is lit with.
//
// TimeOfDay = 1 is the daylight he asked for, and at 1 nothing in this file runs: every value the
// day path sets stays exactly as BuildLighting and ApplyEnhance set it, so switching this on cannot
// change the look of the map as it is today. Below 1 the same scene walks back through the
// afternoon, a low sun and then night, off one set of keys, instead of a second lighting rig with
// its own numbers to keep in step.
//
// The float is off by default. Nothing calls it until something switches it on, so this is a
// capability, not a change to the match.
public partial class FpsGame
{
    // THE PRESET OWNS THE SKY. Mohammed's decision: BlackoutAtmosphere is the only writer of
    // RenderSettings, so the sun, the ambient, the fog and the skybox tint come from one preset per
    // map and never from these keys. The keys stay in the file, compiled and readable, and this one
    // flag is what keeps them out of the build's behaviour - flip it to false and the old hour comes
    // back with nothing else changed.
    public const bool PresetSky = true;

    // 1 = day. Below that the sun drops, the ambient goes cold and the haze thickens.
    public static float TimeOfDay = 1f;
    // the float: the light walks from day towards dusk over a round. Off, so today's look is today's.
    public static bool TimeFloat = false;
    public static float TimeFloatMinutes = 12f;
    // where the float stops: below this it is night and there is nothing left to walk towards
    public const float TimeFloatFloor = 0.2f;

    Light sunLight;      // the one directional light BuildLighting makes
    Light flashLight;    // a spot on the camera, built the first time it is needed
    bool flashOn;
    float skyRefresh;

    // the keys. Seven points, day at the end, night at the start.
    static readonly float[] SkyT = { 0f, 0.15f, 0.30f, 0.50f, 0.72f, 0.88f, 1f };
    static readonly Color[] SkySun =
    {
        new Color(0.50f, 0.55f, 0.68f), new Color(0.86f, 0.56f, 0.42f), new Color(1.00f, 0.72f, 0.50f),
        new Color(1.00f, 0.86f, 0.74f), new Color(1.00f, 0.92f, 0.84f), new Color(1.00f, 0.93f, 0.86f),
        new Color(1.00f, 0.93f, 0.86f)
    };
    static readonly float[] SkySunInt = { 0.42f, 0.58f, 0.82f, 0.98f, 1.08f, 1.12f, 1.12f };
    static readonly float[] SkySunShadow = { 0.85f, 0.80f, 0.76f, 0.73f, 0.72f, 0.72f, 0.72f };
    static readonly float[] SkySunEl = { 52f, 12f, 18f, 34f, 52f, 56f, 58f };
    static readonly float[] SkySunAz = { -35f, -25f, -5f, 14f, 26f, 30f, 32f };
    static readonly Color[] SkyAmbSky =
    {
        new Color(0.13f, 0.115f, 0.14f), new Color(0.31f, 0.27f, 0.29f), new Color(0.47f, 0.40f, 0.38f),
        new Color(0.60f, 0.54f, 0.53f), new Color(0.67f, 0.62f, 0.62f), new Color(0.70f, 0.64f, 0.64f),
        new Color(0.72f, 0.65f, 0.65f)
    };
    static readonly Color[] SkyAmbEq =
    {
        new Color(0.14f, 0.10f, 0.10f), new Color(0.29f, 0.23f, 0.21f), new Color(0.44f, 0.37f, 0.33f),
        new Color(0.56f, 0.50f, 0.48f), new Color(0.63f, 0.57f, 0.55f), new Color(0.66f, 0.60f, 0.57f),
        new Color(0.67f, 0.61f, 0.59f)
    };
    static readonly Color[] SkyAmbGnd =
    {
        new Color(0.11f, 0.06f, 0.06f), new Color(0.19f, 0.14f, 0.11f), new Color(0.28f, 0.21f, 0.18f),
        new Color(0.35f, 0.28f, 0.24f), new Color(0.39f, 0.31f, 0.28f), new Color(0.40f, 0.33f, 0.29f),
        new Color(0.41f, 0.34f, 0.30f)
    };
    static readonly Color[] SkyFog =
    {
        new Color(0.075f, 0.048f, 0.050f), new Color(0.22f, 0.16f, 0.16f), new Color(0.34f, 0.27f, 0.25f),
        new Color(0.42f, 0.36f, 0.34f), new Color(0.45f, 0.39f, 0.38f), new Color(0.46f, 0.40f, 0.39f),
        new Color(0.46f, 0.40f, 0.39f)
    };
    static readonly float[] SkyFogStart = { 35f, 45f, 55f, 62f, 68f, 70f, 70f };
    static readonly float[] SkyFogEnd = { 115f, 130f, 140f, 145f, 147f, 148f, 148f };
    static readonly Color[] SkyTint =
    {
        new Color(0.30f, 0.34f, 0.46f), new Color(0.48f, 0.44f, 0.50f), new Color(0.58f, 0.52f, 0.54f),
        new Color(0.52f, 0.56f, 0.64f), new Color(0.52f, 0.60f, 0.72f), new Color(0.52f, 0.60f, 0.72f),
        new Color(0.52f, 0.60f, 0.72f)
    };
    // the top of the day used to clip the sky and every lit face to white; the ambient terms below
    // carry the shaded interiors instead, which is where the market was a black hole
    static readonly float[] SkyExposure = { 0.50f, 0.66f, 0.78f, 0.88f, 0.92f, 0.94f, 0.94f };
    static readonly Color[] SkyCamBg =
    {
        new Color(0.05f, 0.05f, 0.07f), new Color(0.12f, 0.10f, 0.11f), new Color(0.20f, 0.17f, 0.17f),
        new Color(0.30f, 0.30f, 0.33f), new Color(0.38f, 0.40f, 0.44f), new Color(0.40f, 0.42f, 0.46f),
        new Color(0.40f, 0.42f, 0.46f)
    };

    // the two samplers: one for a number, one for a colour, both on the same key times
    static float KeyF(float x, float[] v)
    {
        float[] t = SkyT;
        if (x <= t[0]) return v[0];
        for (int i = 1; i < t.Length; i++)
            if (x <= t[i])
            {
                float k = (x - t[i - 1]) / Mathf.Max(0.0001f, t[i] - t[i - 1]);
                return Mathf.Lerp(v[i - 1], v[i], k);
            }
        return v[v.Length - 1];
    }

    static Color KeyC(float x, Color[] v)
    {
        float[] t = SkyT;
        if (x <= t[0]) return v[0];
        for (int i = 1; i < t.Length; i++)
            if (x <= t[i])
            {
                float k = (x - t[i - 1]) / Mathf.Max(0.0001f, t[i] - t[i - 1]);
                return Color.Lerp(v[i - 1], v[i], k);
            }
        return v[v.Length - 1];
    }

    // Everything the light is made of, from the one number. At 1 it does nothing at all.
    void ApplySky()
    {
        // the preset writes the sky now: see PresetSky above
        if (PresetSky) return;
        float t = Mathf.Clamp01(TimeOfDay);
        if (t >= 0.999f) return;
        if (sunLight != null)
        {
            sunLight.color = KeyC(t, SkySun);
            sunLight.intensity = KeyF(t, SkySunInt);
            sunLight.shadowStrength = KeyF(t, SkySunShadow);
            sunLight.transform.rotation = Quaternion.Euler(KeyF(t, SkySunEl), KeyF(t, SkySunAz), 0f);
        }
        RenderSettings.ambientSkyColor = KeyC(t, SkyAmbSky);
        RenderSettings.ambientEquatorColor = KeyC(t, SkyAmbEq);
        RenderSettings.ambientGroundColor = KeyC(t, SkyAmbGnd);
        RenderSettings.fogColor = KeyC(t, SkyFog);
        RenderSettings.fogStartDistance = KeyF(t, SkyFogStart);
        RenderSettings.fogEndDistance = KeyF(t, SkyFogEnd);
        // the sky the enhance path builds is a procedural one, so its tint and exposure are the two
        // numbers that decide what colour the sky is at that hour
        var sky = RenderSettings.skybox;
        if (sky != null)
        {
            if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", KeyC(t, SkyTint));
            if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", KeyF(t, SkyExposure));
        }
        var c = cam != null ? cam.GetComponent<Camera>() : null;
        if (c != null && c.clearFlags == CameraClearFlags.SolidColor) c.backgroundColor = KeyC(t, SkyCamBg);
        skyRefresh = 0f;
    }

    // The lamp: a spot on the camera, built the first time it is asked for. No shadows on it, because
    // a second shadow casting light on a phone is the most expensive thing in the frame and the
    // flashlight is a light for finding the room, not a second sun.
    void TickFlash()
    {
        if (flashLight == null)
        {
            if (cam == null) return;
            var go = new GameObject("Flashlight");
            go.transform.SetParent(cam, false);
            go.transform.localPosition = new Vector3(0.09f, -0.07f, 0.06f);
            go.transform.localRotation = Quaternion.identity;
            flashLight = go.AddComponent<Light>();
            flashLight.type = LightType.Spot;
            flashLight.range = 26f;
            flashLight.spotAngle = 58f;
            flashLight.intensity = 2.2f;
            flashLight.color = new Color(1f, 0.96f, 0.86f);
            flashLight.shadows = LightShadows.None;
            flashLight.renderMode = LightRenderMode.ForcePixel;
            flashLight.enabled = false;
            Debug.Log("FLASH: built on the camera, off");
        }
        if (Input.GetKeyDown(KeyCode.F)) { flashOn = !flashOn; Debug.Log("FLASH: " + (flashOn ? "on" : "off") + " at time " + TimeOfDay.ToString("F2")); }
        // it only exists below dusk: in daylight a torch on the lens is a white smear, not a light
        bool want = flashOn && TimeOfDay < 0.6f;
        if (flashLight.enabled != want) flashLight.enabled = want;
    }

    void TickSky(float dt)
    {
        if (TimeFloat && TimeOfDay > TimeFloatFloor)
        {
            float span = Mathf.Max(30f, TimeFloatMinutes * 60f);
            // the walk covers the range from 1 down to the floor over one span
            TimeOfDay = Mathf.Max(TimeFloatFloor, TimeOfDay - dt * (1f - TimeFloatFloor) / span);
            skyRefresh -= dt;
            if (skyRefresh <= 0f) { ApplySky(); skyRefresh = 0.5f; }
        }
        TickFlash();
        // THE NIGHT LIFT, APPLIED AFTER EVERYTHING ELSE HAS HAD ITS SAY. The atmosphere preset is the last
        // writer of the ambient and the sun, so raising the numbers in BuildLighting changed nothing at all -
        // run 175 came back pixel for pixel identical to run 174, which is how this was found rather than
        // guessed. This runs on the fifth frame, after the preset has applied, multiplies whatever is
        // actually in RenderSettings, and happens once.
        if (!nightLiftDone && Time.frameCount > 4)
        {
            nightLiftDone = true;
            RenderSettings.ambientSkyColor *= NightLift;
            RenderSettings.ambientEquatorColor *= NightLift;
            RenderSettings.ambientGroundColor *= NightLift;
            if (sunLight != null) sunLight.intensity *= NightLift;
            Debug.Log("SHOTS: night lift " + NightLift.ToString("F2") + " applied after the preset, sky ambient now "
                      + RenderSettings.ambientSkyColor.ToString("F3") + " sun "
                      + (sunLight != null ? sunLight.intensity.ToString("F2") : "none"));
        }
    }

    // one number, applied once, after the preset: 1 leaves the frame exactly as it was
    public static float NightLift = 2.0f;
    bool nightLiftDone;

    // For a menu row or a cinematic: set the hour outright. With the preset owning the sky this moves
    // a number nothing reads, so it says so once instead of looking like it worked.
    public static void SetTimeOfDay(float t)
    {
        TimeOfDay = Mathf.Clamp01(t);
        if (PresetSky && !hourIgnoredLogged)
        {
            hourIgnoredLogged = true;
            Debug.Log("SKY: the hour was set to " + TimeOfDay.ToString("F2") + " but the atmosphere preset owns the sky, so the keys are not applied");
        }
    }
    static bool hourIgnoredLogged;
}
