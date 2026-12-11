using UnityEngine;

// The 30 second intro he wrote and approved: the city going dark, one red signal, a soldier walking
// toward it, two shadows crossing in the dark with a shot from far away, and the line that opens the
// game. It runs inside the engine on the real map, not as a video, so it costs one build and can be
// changed without touching anything else. Skippable from the third second.
//
// It is deliberately small: a camera on rails over the level that is already built, one soldier from
// the same model the enemies use, one signal light, and the overlay. If any part of it fails the
// screen falls through to the start screen instead of holding the player in a broken intro.
public partial class FpsGame
{
    const float IntroLen = 30f;

    // ---- the opening orbit --------------------------------------------------
    // Mohammed's friend sent an orbit camera as a MonoBehaviour with inspector fields. This is the same
    // motion in our terms: no component to hang on a camera, no fields to fill, just constants and a
    // function. The camera goes round a focus point at a fixed height for a set number of turns over a
    // set length, and looks at the focus the whole way. The length is a parameter and the intro passes
    // its own 30 seconds in, which is the number in the todo, not the eight the friend's script
    // defaulted to.
    //
    // Nothing here locks the player: the intro already runs in its own state, where the game does not
    // read the move or fire input, and EndIntro hands the screen to the start screen the way it always
    // did. A second ownership system is what the friend's script needed because it could be dropped on
    // any scene; we do not.
    const float OrbitTurns = 0.35f;    // revolutions over the whole length
    const float OrbitStart = 0.55f;    // radians: where on the circle the opening shot begins
    const float OrbitEye = 1.2f;       // the lowest the camera is allowed to get to the focus

    float introT;
    bool introStarted, introDone;
    Transform introSoldier, introAim;
    Human introHuman;
    GameObject introSignal;
    Light introSignalLight;
    Vector3 introStart, introSignalPos, introWalkFrom, introWalkTo;
    AudioClip introShot, introBoom;
    AudioClip[] introVoice;
    int introBeat = -1;
    bool[] introSaid = new bool[3];
    bool introShotDone, introBoomDone;

    void IntroTick(float dt)
    {
        if (introDone) return;
        if (!introStarted) StartIntro();
        introT += dt;
        float t = introT;

        // beats: 0-9 the city and the signal, 9-17 the man walking, 17-24 the shot in the dark,
        // 24-30 the name card
        int b = t < 9f ? 0 : t < 17f ? 1 : t < 24f ? 2 : 3;
        if (b != introBeat) introBeat = b;
        // the shot and the low boom are on the clock, not on a beat edge: the second voice line is
        // eight seconds long and has to be finished before the shot lands
        if (!introShotDone && t >= 21.5f) { introShotDone = true; PlayFx(introShot, 0.85f); Debug.Log("INTRO: distant shot at " + t.ToString("0.0") + "s"); }
        if (!introBoomDone && t >= 24.3f) { introBoomDone = true; PlayFx(introBoom, 0.6f); }

        // the radio lines, when a voice recording is in the build; the subtitle is drawn either way
        for (int i = 0; i < 3; i++)
        {
            float at = i == 0 ? 2.2f : i == 1 ? 13.0f : 24.8f;
            if (!introSaid[i] && t >= at)
            {
                introSaid[i] = true;
                if (introVoice != null && introVoice[i] != null && sVoice != null)
                {
                    sVoice.PlayOneShot(introVoice[i], 1f);
                    Debug.Log("INTRO: voice " + (i + 1) + " played");
                }
            }
        }

        // the soldier walks the last stretch toward the signal and stops short of it
        if (introHuman != null)
        {
            float k = Mathf.Clamp01((t - 5f) / 15f);
            Vector3 p = Vector3.Lerp(introWalkFrom, introWalkTo, k);
            if (introSoldier != null) introSoldier.position = new Vector3(p.x, introWalkFrom.y, p.z);
            try
            {
                introHuman.SetBase(t < 21.3f ? Human.A.Walk : Human.A.Idle);
                introHuman.Tick(dt);
            }
            catch { }
        }

        if (introSignalLight != null)
        {
            // a slow red pulse, faster as the intro tightens
            float rate = b == 0 ? 0.55f : b == 1 ? 0.85f : 1.35f;
            float pulse = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * rate * 3.14159f));
            introSignalLight.intensity = 1.2f + 2.6f * pulse;
        }

        CameraBeat(t, b);

        if (t >= IntroLen) EndIntro();
    }

    void StartIntro()
    {
        introStarted = true;
        introT = 0f;
        introBeat = -1;
        CapView(false);

        introShot = Resources.Load<AudioClip>("Audio/gun_rifle_far");
        introBoom = Resources.Load<AudioClip>("Audio/explosion2");
        introVoice = new AudioClip[3];
        for (int i = 0; i < 3; i++) introVoice[i] = Resources.Load<AudioClip>("Audio/vo_intro" + (i + 1));
        int have = 0;
        for (int i = 0; i < 3; i++) if (introVoice[i] != null) have++;
        Debug.Log("INTRO: voice lines present=" + have + " of 3");

        Vector3 start = Level.PlayerStart;
        float yaw0 = Level.PlayerYaw;
        Vector3 fwd = Quaternion.Euler(0f, yaw0, 0f) * Vector3.forward;
        Vector3 right = Quaternion.Euler(0f, yaw0, 0f) * Vector3.right;

        // the floor under the player's start, so nothing floats or sinks
        float gy = start.y;
        RaycastHit hit;
        if (Physics.Raycast(start + Vector3.up * 3f, Vector3.down, out hit, 25f, ~0, QueryTriggerInteraction.Ignore)) gy = hit.point.y;
        introStart = new Vector3(start.x, gy, start.z);

        introSignalPos = introStart + fwd * 15f + right * 1.5f;
        RaycastHit sh;
        if (Physics.Raycast(introSignalPos + Vector3.up * 4f, Vector3.down, out sh, 25f, ~0, QueryTriggerInteraction.Ignore))
            introSignalPos = new Vector3(introSignalPos.x, sh.point.y + 2.2f, introSignalPos.z);
        else introSignalPos = new Vector3(introSignalPos.x, introStart.y + 2.2f, introSignalPos.z);

        introWalkFrom = introStart + fwd * 5.5f - right * 2.2f;
        introWalkTo = introSignalPos - fwd * 3.2f - right * 0.6f;
        introWalkFrom.y = introStart.y;
        introWalkTo.y = introStart.y;

        // the signal: a small red lamp, the only light in the frame
        try
        {
            introSignal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            introSignal.name = "IntroSignal";
            var sc = introSignal.GetComponent<Collider>(); if (sc != null) Destroy(sc);
            introSignal.transform.position = introSignalPos;
            introSignal.transform.localScale = Vector3.one * 0.26f;
            var sr = introSignal.GetComponent<Renderer>();
            if (sr != null)
            {
                var m = new Material(Shader.Find("Standard"));
                m.color = new Color(0.55f, 0.03f, 0.03f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(1f, 0.10f, 0.08f) * 3.2f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                sr.sharedMaterial = m;
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var lg = new GameObject("IntroSignalLight");
            lg.transform.position = introSignalPos + Vector3.up * 0.15f;
            introSignalLight = lg.AddComponent<Light>();
            introSignalLight.type = LightType.Point;
            introSignalLight.color = new Color(1f, 0.12f, 0.09f);
            introSignalLight.range = 9f;
            introSignalLight.intensity = 2.4f;
        }
        catch (System.Exception e) { Debug.LogWarning("INTRO: signal failed " + e.Message); }

        // the man walking toward it, from the same model and the same dress code as the enemies
        try
        {
            var go = new GameObject("IntroSoldier");
            go.transform.position = introWalkFrom;
            Vector3 d = introWalkTo - introWalkFrom; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            introSoldier = go.transform;
            // the man in the intro is the player's own soldier, so he wears the model picked on the
            // customization screen, not the default one
            introHuman = Human.Create(introSoldier, matSkin, matSkin, matDark, LookUniform, null, LookBody);
            if (introHuman != null)
            {
                // the boxes only ever went on the old geared soldier: Adam's card carries its own kit
                // now, and a box backpack on the Quantum body is the box he called out on sight
                if (LookGeared) Human.Dress(introHuman.visual, LookUniform);
                introHuman.SetBase(Human.A.Walk);
                introHuman.speedBlend = true;
                introHuman.blendSpeed = Human.WalkSpeed;
            }
        }
        catch (System.Exception e) { Debug.LogWarning("INTRO: soldier failed " + e.Message); }

        Debug.Log("INTRO: started at " + introStart.ToString("F1") + " signal at " + introSignalPos.ToString("F1")
            + " soldier=" + (introHuman != null));
    }

    // Each beat names the subject and how far round it the camera sits; the angle itself is one
    // continuous sweep over the whole intro, so a beat change moves the subject and never jumps the
    // camera to the other side of the circle.
    void CameraBeat(float t, int b)
    {
        Vector3 focus;
        float radius, height;
        if (b == 0)
        {
            // wide over the start, the city and the one light still on
            focus = introSignalPos + Vector3.up * 0.4f;
            radius = Mathf.Lerp(8.5f, 6.2f, Mathf.Clamp01(t / 9f));
            height = 3.4f;
        }
        else if (b == 1)
        {
            // closer, beside the walking man, the signal ahead of him
            Vector3 sp = introSoldier != null ? introSoldier.position : introWalkFrom;
            focus = sp + Vector3.up * 1.05f;
            radius = 4.4f;
            height = 1.5f;
        }
        else if (b == 2)
        {
            // the signal alone while the shot lands somewhere behind the camera
            focus = introSignalPos;
            radius = Mathf.Lerp(4.6f, 3.6f, Mathf.Clamp01((t - 17f) / 7f));
            height = 1.5f;
        }
        else return;
        OrbitCam(t, IntroLen, focus, radius, height);
    }

    // A point on a circle around the focus at a fixed height, looking at it. The length, the turns and
    // the circle are all arguments, so the same function serves this intro and any later shot that
    // wants to go round something.
    void OrbitCam(float t, float len, Vector3 focus, float radius, float height, float turns = OrbitTurns)
    {
        float k = len > 0.01f ? Mathf.Clamp01(t / len) : 1f;
        float angle = OrbitStart + k * turns * Mathf.PI * 2f;
        Vector3 pos = focus + new Vector3(Mathf.Sin(angle) * radius, Mathf.Max(OrbitEye, height), Mathf.Cos(angle) * radius);
        // a street map has walls: an eight metre circle puts the camera inside one, so the arm is
        // shortened to the first thing it hits and the subject stays framed
        Vector3 arm = pos - focus;
        RaycastHit hit;
        if (Physics.SphereCast(focus, 0.35f, arm.normalized, out hit, arm.magnitude, ~0, QueryTriggerInteraction.Ignore))
            pos = focus + arm.normalized * Mathf.Max(OrbitEye, hit.distance - 0.20f);
        Vector3 d2 = focus - pos;
        float yaw = Mathf.Atan2(d2.x, d2.z) * Mathf.Rad2Deg;
        float pitch = Mathf.Atan2(d2.y, new Vector2(d2.x, d2.z).magnitude) * Mathf.Rad2Deg;
        CapPose(pos, yaw, pitch, 0f);
    }

    // The intro is a one-shot in normal play, but the settings screen can replay it and the capture
    // pass parks it on any second, so it has to be able to start again from nothing.
    public void ResetIntro()
    {
        introDone = false;
        introStarted = false;
        introT = 0f;
        introBeat = -1;
        introShotDone = false;
        introBoomDone = false;
        for (int i = 0; i < introSaid.Length; i++) introSaid[i] = false;
    }

    public void CapEndIntro() { try { EndIntro(); } catch { } }

    void EndIntro()
    {
        if (introDone) return;
        introDone = true;
        PlayerPrefs.SetInt("bl_intro_seen", 1);
        PlayerPrefs.Save();
        if (introSignal != null) Destroy(introSignal);
        if (introSignalLight != null) Destroy(introSignalLight.gameObject);
        if (introSoldier != null) Destroy(introSoldier.gameObject);
        introSignal = null; introSignalLight = null; introSoldier = null; introHuman = null;
        CapView(false);
        SetState(St.Title);
        Debug.Log("INTRO: finished at " + introT.ToString("0.0") + "s, start screen");
    }

    // ---------------------------------------------------------------- drawing
    void DrawIntro()
    {
        float W = Screen.width, H = Screen.height;
        float t = introT;

        // the frame the game opens on is black, and the picture comes up out of it
        float black = Mathf.Clamp01(1f - t / 2.2f);
        if (black > 0f) Fill(ScreenRect(), new Color(0f, 0f, 0f, black));

        // letterbox: the agreed look is cinematic, so the top and bottom bars slide in
        float bar = H * 0.095f * Mathf.Clamp01(t / 0.9f);
        Fill(new Rect(0, 0, W, bar), Color.black);
        Fill(new Rect(0, H - bar, W, bar), Color.black);

        // a thin red rule and the unit mark, top left, so the intro belongs to the same game
        if (t > 1.2f)
        {
            float a = Mathf.Clamp01((t - 1.2f) / 0.8f);
            Txt(new Rect(W * 0.045f, bar + H * 0.02f, W * 0.4f, H * 0.045f), Loc.T("intro.unit"), sSmall, FS(0.022f),
                new Color(1f, 1f, 1f, 0.55f * a), TextAnchor.MiddleLeft);
        }

        // subtitles: the radio lines, timed to the beats
        string line = null;
        float la = 0f;
        if (t >= 2.2f && t < 8.8f) { line = Loc.T("intro.l1"); la = Mathf.Min(Mathf.Clamp01((t - 2.2f) / 0.4f), Mathf.Clamp01((8.8f - t) / 0.4f)); }
        else if (t >= 13.0f && t < 21.3f) { line = Loc.T("intro.l2"); la = Mathf.Min(Mathf.Clamp01((t - 13.0f) / 0.4f), Mathf.Clamp01((21.3f - t) / 0.4f)); }
        else if (t >= 24.8f && t < 27.2f) { line = Loc.T("intro.l3"); la = Mathf.Min(Mathf.Clamp01((t - 24.8f) / 0.4f), Mathf.Clamp01((27.2f - t) / 0.4f)); }
        if (line != null)
        {
            float bh = H * 0.105f;
            Fill(new Rect(0, H - bar - bh, W, bh), new Color(0f, 0f, 0f, 0.55f * la));
            Fill(new Rect(W * 0.5f - W * 0.02f, H - bar - bh, W * 0.04f, Mathf.Max(2f, H * 0.004f)), new Color(CRedHot.r, CRedHot.g, CRedHot.b, la));
            Txt(new Rect(W * 0.08f, H - bar - bh, W * 0.84f, bh), line, sMid, FS(0.038f), new Color(1f, 1f, 1f, la), TextAnchor.MiddleCenter);
        }

        // the name card: the mark, a glitch pass, then the unit line under it
        if (t >= 24f)
        {
            float k = Mathf.Clamp01((t - 24f) / 1.2f);
            Fill(ScreenRect(), new Color(0f, 0f, 0f, k));
            float lh = H * 0.22f;
            Logo(W * 0.5f - lh * 1.5f, H * 0.40f, lh);
            // glitch: a few torn bars of the wordmark, gone after the first second
            if (t < 25.6f)
            {
                int n = Random.Range(2, 6);
                for (int i = 0; i < n; i++)
                {
                    float gy2 = H * 0.40f + Random.value * lh * 0.62f;
                    float gw = Random.Range(W * 0.06f, W * 0.30f);
                    Fill(new Rect(W * 0.5f - lh * 1.5f + Random.Range(0f, lh * 1.4f), gy2, gw, Mathf.Max(2f, H * 0.006f)),
                        new Color(CRedHot.r, CRedHot.g, CRedHot.b, Random.Range(0.25f, 0.7f)));
                }
            }
            float a2 = Mathf.Clamp01((t - 25.0f) / 1.0f);
            Txt(new Rect(0, H * 0.585f, W, H * 0.06f), Loc.T("intro.unit"), sSmall, FS(0.026f),
                new Color(1f, 1f, 1f, 0.7f * a2), TextAnchor.MiddleCenter);
            Txt(new Rect(0, H * 0.645f, W, H * 0.06f), Loc.T("intro.tag"), sSmall, FS(0.021f),
                new Color(1f, 1f, 1f, 0.45f * a2), TextAnchor.MiddleCenter);
        }

        // the way out, from the third second, as agreed
        if (t >= 3f)
        {
            float bw = W * 0.135f, bh2 = H * 0.070f;
            if (ParaBtn(new Rect(W - bw - W * 0.035f, bar + H * 0.018f, bw, bh2), Loc.T("intro.skip"), false, false))
            {
                Debug.Log("INTRO: skipped at " + t.ToString("0.0") + "s");
                EndIntro();
                return;
            }
            float p = Mathf.Clamp01(t / IntroLen);
            Fill(new Rect(W - bw - W * 0.035f, bar + H * 0.018f + bh2 + 4f, bw * p, Mathf.Max(2f, H * 0.0035f)), CRedHot);
        }
        if (Input.GetKeyDown(KeyCode.Escape)) EndIntro();
    }
}
