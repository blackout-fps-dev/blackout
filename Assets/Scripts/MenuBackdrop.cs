using UnityEngine;
using UnityEngine.Video;
using System;

// The intro clip plays behind every menu, exactly as the approved art asks: moving picture instead
// of a still, with a blur over it.
//
// The blur is free. The clip is rendered into a 320x180 texture and that texture is stretched over
// the whole screen, so the graphics card's own bilinear filter does the blurring and there is no
// full-screen gaussian anywhere in the frame. On top of that a plain dark wash keeps the menu text
// readable, and the whole thing stops the moment a match starts, which is what keeps the frame rate
// in the game untouched.
public class MenuBackdrop : MonoBehaviour
{
    const int RTW = 320, RTH = 180;
    // seconds into the clip where its own wordmark starts; the backdrop never plays past it
    const float BackdropEnd = 4.8f;

    static MenuBackdrop inst;
    VideoPlayer vp;
    RenderTexture rt;
    bool ready;
    bool wantOn;
    // a seek flushes the decoder and is not free, and vp.time keeps reading past the mark until it
    // lands: one seek per loop is held here instead of being asked for again on the next frame
    bool seeking;
    // when the clip first appeared, so it comes up under the menu instead of snapping on a second
    // after the screen did
    float shownAt = -1f;

    // OFF by his request: the clip behind the menus is gone. With this false nothing in this file runs
    // at all - no render texture, no VideoPlayer, no coroutine, no clip copy - and every menu draws the
    // flat dim background instead. It stays a switch rather than a deletion so the clip can come back
    // without rebuilding the plumbing, and because the decoder is the one thing in the menu that has
    // ever hung on the phone.
    public const bool Enabled = false;

    // The panel's switch, for the next run: with this set the backdrop is not created, not played and
    // not drawn, and B3Back falls back to the flat dim background. That is the binary test above, but
    // from the phone, on the run that is already installed, without a new build.
    public static bool ForcedOff;

    // the truth for the panel and the log: enabled in the build, allowed by the switch, and actually
    // holding a prepared decoder and a texture
    public static bool Live
    {
        get { return Enabled && !ForcedOff && inst != null && inst.ready && inst.rt != null; }
    }

    public static void SetForcedOff(bool off)
    {
        ForcedOff = off;
        if (off && inst != null)
        {
            inst.wantOn = false;
            // Pause only on a prepared player: stopping one that is still opening is the call that can
            // hang inside MediaCodec on Android, and this is the switch used when things are wrong
            if (inst.vp != null && inst.vp.isPrepared) { try { inst.vp.Pause(); } catch (Exception) { } }
        }
        BlackoutDiag.FileNote("PANEL menubg " + (off ? "forced off" : "allowed"));
    }

    public static void Ensure(Transform parent)
    {
        if (!Enabled || ForcedOff) return;
        // one decoder at a time: the launch intro plays the same clip on its own VideoPlayer, and on a
        // phone a second hardware decoder opened while the first is alive can wait for ever inside
        // MediaCodec. This waits for the intro's player to be destroyed first.
        if (FpsGame.LaunchVideoAlive) return;
        if (inst != null) return;
        var go = new GameObject("MenuBackdrop");
        if (parent != null) go.transform.SetParent(parent, false);
        inst = go.AddComponent<MenuBackdrop>();
    }

    void Awake()
    {
        inst = this;
        // ARGB32, not RGB565: five bits a channel, stretched by the bilinear filter, put green and red
        // fringes round every bright edge of the blurred backdrop. The texture is 320x180, so the wider
        // format costs nothing anyone can measure.
        rt = new RenderTexture(RTW, RTH, 0, RenderTextureFormat.ARGB32);
        rt.filterMode = FilterMode.Bilinear;
        rt.wrapMode = TextureWrapMode.Clamp;
        rt.Create();

        vp = gameObject.AddComponent<VideoPlayer>();
        vp.playOnAwake = false;
        vp.isLooping = true;
        vp.waitForFirstFrame = false;
        vp.skipOnDrop = true;
        vp.renderMode = VideoRenderMode.RenderTexture;
        vp.targetTexture = rt;
        vp.audioOutputMode = VideoAudioOutputMode.None;
        vp.errorReceived += (p, msg) => { Debug.LogWarning("MENUBG: video error " + msg); ready = false; };
        vp.seekCompleted += p => seeking = false;
        // The clip is no longer a Resources asset: it sits in StreamingAssets and is read from the copy on
        // the device, the same copy the launch intro plays.
        StartCoroutine(FpsGame.ClipToDevice(FpsGame.LaunchClipFile, path =>
        {
            // Release() can destroy this object while the copy is still running: the callback must
            // not touch a player that is gone
            if (this == null || vp == null) return;
            if (string.IsNullOrEmpty(path))
            {
                Debug.LogWarning("MENUBG: no intro clip on the device, the menus fall back to the dimmed game view");
                enabled = false;
                return;
            }
            vp.source = VideoSource.Url;
            vp.url = path;
            // Prepare, not Play. Opening the decoder and allocating its buffers is the part that can
            // stall the main thread, so it is done here while the boot screen is up, and Play - which
            // only starts the clock - waits for the first menu that actually wants the picture.
            float tPlay = BlackoutDiag.NowMs;
            vp.prepareCompleted += p =>
            {
                ready = true;
                BlackoutDiag.Span("menubg_prepare", BlackoutDiag.NowMs - tPlay);
                shownAt = -1f;
                string len = p.frameRate > 0.01f ? (p.frameCount / p.frameRate).ToString("F1") : "?";
                Debug.Log("MENUBG: intro behind the menus at " + RTW + "x" + RTH + " stretched to the screen, the stretch is the blur, " + len + "s loop");
            };
            vp.Prepare();
            BlackoutDiag.Span("menubg_prepare_call", BlackoutDiag.NowMs - tPlay);
        }));
    }

    // Called every frame from the game loop: playback only runs while a menu is on screen.
    public static void Show(bool on)
    {
        if (inst == null || inst.vp == null || !inst.ready) return;
        if (ForcedOff) on = false;
        if (on == inst.wantOn) return;
        inst.wantOn = on;
        if (on) { float tPlay = BlackoutDiag.NowMs; inst.vp.Play(); BlackoutDiag.Span("menubg_show_play", BlackoutDiag.NowMs - tPlay); }
        else inst.vp.Pause();
    }

    // Give the decoder back. A paused VideoPlayer still owns its hardware decoder and its render
    // texture; while the match runs nothing draws the backdrop, so holding either buys nothing and
    // costs one of the few decoder instances the phone has. Ensure() builds it again the next time a
    // menu wants the picture.
    public static void Release()
    {
        if (inst == null) return;
        var go = inst.gameObject;
        inst.ready = false;
        inst.wantOn = false;
        // Stop only on a player that is actually running or prepared: calling it on a decoder that is
        // still opening is the case that can hang on Android, and the object is destroyed either way
        if (inst.vp != null)
        {
            if (inst.ready || inst.vp.isPrepared) { try { inst.vp.Stop(); } catch (Exception) { } }
            Destroy(inst.vp); inst.vp = null;
        }
        if (inst.rt != null) { inst.rt.Release(); Destroy(inst.rt); inst.rt = null; }
        inst = null;
        Destroy(go);
        BlackoutDiag.StepLog("menubg released");
    }

    // The front end draws the same clip inside its own canvas, so it needs the texture itself.
    public static Texture Frame { get { return inst != null && inst.ready ? inst.rt : null; } }

    // The backdrop the design was actually drawn against, and the reason removing the clip changes
    // nothing about the layout: it is a still. rooftop.jpg with the front end's own recipe baked into
    // it - blurred at 18 at 1600 wide, mixed 30% with #3A6078, brightness +12%, saturation +25%, a soft
    // halo over the middle 70% at 41%, and a bottom shade to #04080C from 45% of the height down.
    // Baked rather than computed on the phone: a still does not need a per-frame gaussian, and the menu
    // is the one place that cannot pay for one.
    static Texture still;
    public static Texture Still
    {
        get
        {
            if (still == null) still = Resources.Load<Texture2D>("Blackout/TitleStudy/menu_backdrop");
            return still;
        }
    }

    // Draws the clip and a dark wash over it. Returns false when there is no clip, so the caller can
    // fall back to what it did before.
    public static bool Draw(Rect r, float dim)
    {
        if (ForcedOff) return false;
        if (inst == null || !inst.ready || inst.rt == null) return false;
        // every thirtieth frame, so the log says whether the backdrop is drawn after the match started
        if (Time.frameCount % 30 == 0)
            Debug.Log("MENUBG DRAW f=" + Time.frameCount + " play=" + BlackoutDiag.PlayFrame + " want=" + inst.wantOn);
        BlackoutDiag.StepLog("menubg draw enter");
        // the first draw of a render texture the video has just started writing to is the other place
        // this can stall, so it is timed apart from the rest of the frame
        float tSpan = BlackoutDiag.NowMs;
        // The clip ends on its own BLACKOUT title card. Behind a screen that already draws the
        // wordmark that card reads as the logo drawn twice, so the backdrop loops before it starts.
        // The player can also be gone between two draw passes, and its clock throws once it is.
        try
        {
            if (inst.vp != null && !inst.seeking && inst.vp.time > BackdropEnd)
            {
                inst.seeking = true;
                float tSeek = BlackoutDiag.NowMs;
                inst.vp.time = 0.1f;
                BlackoutDiag.Span("menubg_seek", BlackoutDiag.NowMs - tSeek);
            }
        }
        catch (Exception) { }
        // GUI.color is global state: it is put back in a finally, because a throw between the two
        // draws would otherwise leave the whole interface tinted black for the rest of the run
        var o = GUI.color;
        try
        {
            if (inst.shownAt < 0f) inst.shownAt = Time.unscaledTime;
            float fade = Mathf.Clamp01((Time.unscaledTime - inst.shownAt) / 0.45f);
            // alphaBlend true: with it false the texture is drawn opaque and GUI.color's alpha is ignored,
            // so the fade never happened and the wash over it was the only thing that could dim the frame
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(r, inst.rt, ScaleMode.StretchToFill, true);
            GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(0.42f + dim * 0.50f));
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true);
        }
        finally { GUI.color = o; }
        BlackoutDiag.Span("menubg_draw", BlackoutDiag.NowMs - tSpan);
        return true;
    }
}
