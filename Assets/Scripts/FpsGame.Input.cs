using UnityEngine;

// One answer to "was there a tap on this rectangle", read from both places a tap can arrive.
//
// The phone that shipped the frozen menu kept drawing every frame - the backdrop clip was still
// moving - and no row ever fired. The screens that act on a touch the moment it lands worked, and
// every control that waited for the release never did, which points at the release half of the
// IMGUI mouse event not arriving from a touch on this device. So the front end no longer waits for
// it and no longer depends on IMGUI alone: a press is the click, and the Input Manager is asked the
// same question in the same frame in case the event never comes at all.
//
// The counters are drawn on the menu while this is being chased: IMGUI d/u next to INPUT d/u says
// which half is missing, and it is the only reading we get from a phone we cannot attach to.
public partial class FpsGame
{
    bool tapDownFrame, tapUpFrame, tapHeld;
    Vector2 tapDownPos, tapUpPos;
    int tapStamp = -1, tapClaim = -1;
    int imguiDown, imguiUp, inputDown, inputUp, touchSeen;

    // what the on-screen probe reads: the two sources side by side, so a screenshot says which half
    // of the tap is missing on the phone
    public static int ProbeInputDown, ProbeInputUp;

    void PollTap()
    {
        if (tapStamp == Time.frameCount) return;
        tapStamp = Time.frameCount;
        tapDownFrame = tapUpFrame = false;

        var e = Event.current;
        if (e != null)
        {
            if (e.type == EventType.MouseDown) { tapDownFrame = true; tapDownPos = e.mousePosition; imguiDown++; }
            else if (e.type == EventType.MouseUp) { tapUpFrame = true; tapUpPos = e.mousePosition; imguiUp++; }
        }
        if (Input.GetMouseButtonDown(0)) { tapDownFrame = true; tapDownPos = Input.mousePosition; inputDown++; }
        if (Input.GetMouseButtonUp(0)) { tapUpFrame = true; tapUpPos = Input.mousePosition; inputUp++; }
        int n = Input.touchCount;
        if (n > 0)
        {
            touchSeen++;
            var t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Began) { tapDownFrame = true; tapDownPos = t.position; inputDown++; }
            else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) { tapUpFrame = true; tapUpPos = t.position; inputUp++; }
        }
        tapHeld = n > 0 || Input.GetMouseButton(0);
        ProbeInputDown = inputDown;
        ProbeInputUp = inputUp;
    }

    // true once per frame, for the first rectangle that contains the press: a tap can never press
    // two rows, and a control drawn on two passes of the same frame cannot fire twice.
    bool TapDownIn(Rect r)
    {
        if (!tapDownFrame || tapClaim == Time.frameCount) return false;
        if (!r.Contains(ToUi(tapDownPos))) return false;
        tapClaim = Time.frameCount;
        return true;
    }

    // the whole screen is the button: the start screen and the splash use this
    bool TapAnywhere()
    {
        if (!tapDownFrame || tapClaim == Time.frameCount) return false;
        tapClaim = Time.frameCount;
        return true;
    }

    bool TapReleased { get { return tapUpFrame; } }

    // where the finger or the mouse is right now, whichever one is driving the screen
    Vector2 PointerPos
    {
        get
        {
            if (Input.touchCount > 0) return Input.GetTouch(0).position;
            return Input.mousePosition;
        }
    }

    void DrawTapDiag()
    {
        string s = "IMGUI " + imguiDown + "/" + imguiUp + "   INPUT " + inputDown + "/" + inputUp
                 + "   TOUCH " + touchSeen + "   HELD " + (tapHeld ? 1 : 0);
        Txt(new Rect(Screen.width * 0.02f, Screen.height * 0.955f, Screen.width * 0.96f, Screen.height * 0.03f),
            s, sSmall, FS(0.016f), new Color(1f, 0.85f, 0.2f, 0.75f), TextAnchor.MiddleLeft);
    }
}
