using System.Collections;
using System.IO;
using UnityEngine;

// Photographs of the front end, taken inside the play mode the capture pass already opens. The game's
// own screenshots render the camera into a texture, which cannot show the interface: the interface is
// drawn after every camera has finished. So these come from the screen itself, at the end of a frame.
//
// Each frame leaves as chunked base64 in the job log, the same route the gameplay stills use, and the
// brightness of the frame is logged next to it: a frame that came back black says so in the log
// instead of looking like a screenshot that was taken.
public static class FrontendShots
{
    public static IEnumerator Run(FpsGame game)
    {
        Debug.Log("FRONT: ui capture starting, screen " + Screen.width + "x" + Screen.height);
        string[] names = { "ui_0_start", "ui_1_menu", "ui_2_settings", "ui_3_customize" };
        for (int i = 0; i < names.Length; i++)
        {
            try { game.CapFront(i); } catch (System.Exception e) { Debug.LogWarning("FRONT: screen " + i + " " + e.Message); }
            // the preview soldier and the backdrop both need a few frames to exist
            for (int f = 0; f < (i == 3 ? 40 : 20); f++) yield return null;
            yield return Grab(names[i]);
        }

        // one frame from the middle of the intro, the beat with the man walking toward the signal
        try { game.CapIntroAt(12f); } catch (System.Exception e) { Debug.LogWarning("FRONT: intro park " + e.Message); }
        for (int f = 0; f < 20; f++) yield return null;
        yield return Grab("ui_4_intro");
        // put the intro's soldier and signal light away again: the gameplay stills come after this
        try { game.CapEndIntro(); } catch { }

        Debug.Log("FRONT: ui capture done");
    }

    static IEnumerator Grab(string name)
    {
        yield return new WaitForEndOfFrame();
        Texture2D tex = null;
        try { tex = ScreenCapture.CaptureScreenshotAsTexture(); }
        catch (System.Exception e) { Debug.LogWarning("FRONT: screenshot " + name + " failed: " + e.Message); yield break; }
        if (tex == null) { Debug.LogWarning("FRONT: screenshot " + name + " came back null"); yield break; }
        try
        {
            // what the frame actually contains, so a black one is obvious in the log
            var px = tex.GetPixels32();
            long sum = 0; int n = 0;
            for (int i = 0; i < px.Length; i += 61) { sum += px[i].r + px[i].g + px[i].b; n++; }
            double avg = n > 0 ? sum / (double)n / 3.0 : 0.0;
            Debug.Log("FRONT: shot " + name + " " + tex.width + "x" + tex.height + " brightness=" + avg.ToString("0.0"));
            byte[] jpg = tex.EncodeToJPG(88);
            string b = System.Convert.ToBase64String(jpg);
            const int step = 900;
            int parts = (b.Length + step - 1) / step;
            for (int i = 0; i < parts; i++)
            {
                int len = Mathf.Min(step, b.Length - i * step);
                Debug.Log("SHOTB64 " + name + " " + (i + 1) + "/" + parts + " " + b.Substring(i * step, len));
            }
            try { Directory.CreateDirectory("Shots"); File.WriteAllBytes("Shots/" + name + ".png", tex.EncodeToPNG()); } catch { }
        }
        catch (System.Exception e) { Debug.LogWarning("FRONT: encode " + name + " failed: " + e.Message); }
        Object.DestroyImmediate(tex);
    }
}
