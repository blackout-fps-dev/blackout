using UnityEngine;

// One answer to "was there a tap on this rectangle", read from both places a tap can arrive.
//
// The phone that shipped the frozen menu kept drawing every frame and no row ever fired, so the
// front end no longer waits for a release and no longer depends on IMGUI alone: a press is the
// click, and the Input Manager is asked the same question in the same frame in case the event
// never comes at all.
//
// Four rules this file exists to obey, each one a bug that was in the first cut of it:
//   1) OnGUI runs once per EVENT in a frame (Layout, Repaint, and one pass per MouseDown/MouseUp),
//      so Event.current can never be cached "once per frame". The first call in a frame is always
//      Layout, whose event type is neither down nor up: a frame-scoped guard there reads nothing
//      and reports 0/0 forever, on a healthy device as much as a broken one.
//   2) Event.current.mousePosition is measured from the top-left. Input.mousePosition and
//      Touch.position are measured from the bottom-left. They are converted at capture, into the
//      same UI space ToUi() returns, so the hit test never sees two conventions.
//   3) A press is claimed by the pass that acts on it. Claiming per frame let the Layout pass take
//      the press and the pass that does the work find it gone, so the claim follows the press.
//   4) A tap on a phone produces a simulated mouse down as well as a touch, so the counters are
//      kept per source and never summed: one tap is one touch and one mouse, not one tap.
//
// The counters are drawn on the menu while this is being chased. It is the only reading we get
// from a phone we cannot attach to, so they are published once per frame into a string that is
// rebuilt only when a number changes.
public partial class FpsGame
{
    // ---------------------------------------------------------------- state
    bool tapDownFrame, tapUpFrame, tapHeld;

    // always UI space: the same space ToUi() returns, top-left origin, safe area applied
    Vector2 tapDownPos, tapUpPos;

    int tapDownStamp = -1;
    int tapUpStamp = -1;
    int tapPressId;
    int tapClaim = -1;
    int tapEventFrame = -1;   // the last frame in which IMGUI delivered a press or a lift

    // ---------------------------------------------------------- diagnostics
    int imguiDown, imguiUp;
    int mouseDown, mouseUp;
    int touchDown, touchUp, touchFrames;
    int probeKey = -1;

    public static string ProbeTap = "-";
    // read by BlackoutProbe, which is a plain IMGUI control and asks the same question
    public static int ProbeInputDown, ProbeInputUp;

    // ============================================================ input half
    // Called once per frame from Update, before anything looks at the frame.
    void PollTapInput()
    {
        // the UI space the coordinates are converted into is the safe area's, so it is refreshed
        // here as well as in OnGUI: Update runs before OnGUI, and the first frame has no value yet
        UpdateSafeArea();

        tapDownFrame = false;
        tapUpFrame = false;

#if ENABLE_LEGACY_INPUT_MANAGER
        // every finger, not just the first: an older finger can be sitting on index 0 while the
        // new tap arrives on index 1
        int n = Input.touchCount;
        touchFrames = n;
        bool held = false;
        for (int i = 0; i < n; i++)
        {
            Touch t = Input.GetTouch(i);
            if (t.phase == TouchPhase.Began)
            {
                touchDown++;
                SetTapDown(ScreenToUi(t.position));
                held = true;
            }
            else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                touchUp++;
                SetTapUp(ScreenToUi(t.position));
            }
            else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
            {
                held = true;
            }
        }

        // the mouse, which on a phone is generated from the touch itself: it gets its own counter
        if (Input.GetMouseButtonDown(0)) { mouseDown++; SetTapDown(ScreenToUi(Input.mousePosition)); }
        if (Input.GetMouseButtonUp(0)) { mouseUp++; SetTapUp(ScreenToUi(Input.mousePosition)); }
        if (Input.GetMouseButton(0)) held = true;

        // a finger that has ended is not holding anything
        tapHeld = held;
#endif
        PublishProbe();
    }

    // =========================================================== imgui half
    // Called as the first line of OnGUI, on every pass, with no frame guard.
    //
    // It deliberately does NOT call e.Use(): Use() turns Event.current.type into Used for
    // everything drawn later in the same pass, which would blind BlackoutProbe and kill the two
    // drag paths that still read MouseDown/MouseDrag directly (the character turn, the look
    // swatches). Nothing in this tree calls Use() before a control reads the event, so there is
    // nothing to protect against.
    void PollTapEvent()
    {
        Event e = Event.current;
        if (e == null) return;

        if (e.type == EventType.MouseDown && e.button == 0)
        {
            imguiDown++;
            tapEventFrame = Time.frameCount;
            SetTapDown(e.mousePosition);        // already top-left pixels: no flip
        }
        else if (e.type == EventType.MouseUp && e.button == 0)
        {
            imguiUp++;
            tapEventFrame = Time.frameCount;
            SetTapUp(e.mousePosition);
        }
    }

    // ---------------------------------------------------------------- latch
    // the first source to report a press in a frame wins, so one tap cannot be two presses with
    // two different coordinate conventions
    void SetTapDown(Vector2 uiPos)
    {
        if (tapDownFrame) return;
        tapDownFrame = true;
        tapDownPos = uiPos;
        tapDownStamp = Time.frameCount;
        tapPressId++;
    }

    void SetTapUp(Vector2 uiPos)
    {
        if (tapUpFrame) return;
        tapUpFrame = true;
        tapUpPos = uiPos;
        tapUpStamp = Time.frameCount;
    }

    // ---------------------------------------------------------------- tests
    // true once per press, for the first rectangle that contains it.
    // Never answers during Layout: that pass draws nothing and does no work, and letting it claim
    // the press is exactly how a working control stops working.
    bool TapDownIn(Rect r)
    {
        if (!tapDownFrame) return false;
        if (tapClaim == tapPressId) return false;
        if (Event.current != null && Event.current.type == EventType.Layout) return false;
        // a press that IMGUI delivered acts in the pass it was delivered in, where nothing is being
        // rendered and an exception in the action cannot blank the frame. Repaint is the fallback for
        // a tap that only the Input Manager saw.
        if (Event.current != null && Event.current.type == EventType.Repaint && tapEventFrame == Time.frameCount) return false;
        if (!r.Contains(tapDownPos)) return false;
        tapClaim = tapPressId;
        return true;
    }

    // the whole screen is the button: the start screen and the splash use this
    bool TapAnywhere()
    {
        if (!tapDownFrame) return false;
        if (tapClaim == tapPressId) return false;
        if (Event.current != null && Event.current.type == EventType.Layout) return false;
        if (Event.current != null && Event.current.type == EventType.Repaint && tapEventFrame == Time.frameCount) return false;
        tapClaim = tapPressId;
        return true;
    }

    bool TapReleased { get { return tapUpFrame; } }
    bool TapReleasedIn(Rect r) { return tapUpFrame && r.Contains(tapUpPos); }

    // ---------------------------------------------------------- coordinates
    // Input.mousePosition / Touch.position come from the bottom-left; Event.current.mousePosition
    // from the top-left. Both end up in the space ToUi() returns.
    Vector2 ScreenToUi(Vector2 screenPos)
    {
        return ToUi(new Vector2(screenPos.x, Screen.height - screenPos.y));
    }

    // where the finger or the mouse is right now, in UI space, for a slider being dragged
    Vector2 PointerPosUi
    {
        get
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            int n = Input.touchCount;
            for (int i = 0; i < n; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began || t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
                    return ScreenToUi(t.position);
            }
            return ScreenToUi(Input.mousePosition);
#else
            return tapDownPos;
#endif
        }
    }

    // ---------------------------------------------------------------- probe
    // built once per frame, and only when a number moved: a string per frame is a garbage
    // collection per second on a phone
    void PublishProbe()
    {
        ProbeInputDown = touchDown;
        ProbeInputUp = touchUp;
        int key = imguiDown * 1000003 ^ imguiUp * 10007 ^ mouseDown * 101 ^ mouseUp * 7 ^ touchDown * 31 ^ touchUp * 3 ^ (tapHeld ? 1 : 0);
        if (key == probeKey) return;
        probeKey = key;
        ProbeTap = "IMGUI " + imguiDown + "/" + imguiUp
                 + "   MOUSE " + mouseDown + "/" + mouseUp
                 + "   TOUCH " + touchDown + "/" + touchUp + " (" + touchFrames + ")"
                 + "   HELD " + (tapHeld ? 1 : 0);
    }

    public static void ResetProbe()
    {
        ProbeTap = "-";
    }

    static readonly Color TapDiagColor = new Color(1f, 0.85f, 0.2f, 0.75f);

    void DrawTapDiag()
    {
        Txt(new Rect(Screen.width * 0.02f, Screen.height * 0.955f, Screen.width * 0.96f, Screen.height * 0.03f),
            ProbeTap, sSmall, FS(0.016f), TapDiagColor, TextAnchor.MiddleLeft);
    }
}
