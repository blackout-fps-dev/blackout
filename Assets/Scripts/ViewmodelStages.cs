using System.Collections.Generic;
using System.Text;
using UnityEngine;

// WHICH WRITER MOVES THE PAIR. The same build drew correctly on the capture camera and wrong in the game,
// and every measurement so far was taken at one moment, which cannot tell an Animator from a script. This
// samples the pair at three points of every frame - after the Update scripts, right after the Animator has
// evaluated, and at the end of LateUpdate - and records the first phase in which anything changes. That
// phase names the writer: phase 2 is the Animator, phase 3 is a LateUpdate script, phase 1 is an Update
// script or a builder that ran before the first sample.
//
// It measures two things separately, because they mean different things: the transforms themselves, and
// the renderer bounds. If the transforms move the parts really moved. If only the bounds move, the object
// on screen is where it was and the fault is in culling or in the bounds themselves.
public class ViewmodelStages : MonoBehaviour
{
    sealed class Rec { public Transform t; public string path; public Vector3 p, s; public Quaternion r; }

    public Transform target;
    public int reportFrame = 120;

    readonly List<Rec> recs = new List<Rec>();
    Renderer[] rends;
    int startFrame, reported;
    int firstDriftFrame = -1, firstDriftPhase = -1, firstBoundsFrame = -1, firstBoundsPhase = -1;
    Vector3 lastCloud, lastBounds;
    bool inited;

    static readonly string[] PhaseName = { "build", "after Update scripts", "right after the Animator", "end of LateUpdate" };

    public static ViewmodelStages Attach(Transform target, int reportFrame)
    {
        if (target == null) return null;
        var p = target.gameObject.AddComponent<ViewmodelStages>();
        p.target = target;
        p.reportFrame = reportFrame;
        p.Init();
        return p;
    }

    void Init()
    {
        if (inited || target == null) return;
        inited = true;
        startFrame = Time.frameCount;
        foreach (var t in target.GetComponentsInChildren<Transform>(true))
            recs.Add(new Rec { t = t, path = PathOf(t), p = t.localPosition, s = t.localScale, r = t.localRotation });
        rends = target.GetComponentsInChildren<Renderer>(true);
        lastCloud = CloudSize();
        lastBounds = RendererSize();
        Debug.Log("SHOTS: stages baseline transforms " + recs.Count + " renderers " + rends.Length
                  + " cloud " + F(lastCloud) + " bounds " + F(lastBounds));
        gameObject.AddComponent<StagesAfterUpdate>().o = this;
        gameObject.AddComponent<StagesAfterAnimator>().o = this;
        gameObject.AddComponent<StagesEndOfLate>().o = this;
    }

    public void Sample(int phase)
    {
        if (!inited || target == null) return;
        int frame = Time.frameCount - startFrame;
        Vector3 cloud = CloudSize(), rb = RendererSize();
        bool boundsChanged = (rb - lastBounds).sqrMagnitude > 1e-6f;
        bool cloudChanged = (cloud - lastCloud).sqrMagnitude > 1e-6f;
        int drift = CountDrift(out string worst, out float wd);
        if (drift > 0 && firstDriftFrame < 0)
        {
            firstDriftFrame = frame; firstDriftPhase = phase;
            Debug.Log("SHOTS: stages FIRST DRIFT frame " + frame + " phase " + phase + " (" + PhaseName[phase]
                      + ") drifted " + drift + " worst " + worst + " d " + wd.ToString("F3")
                      + " cloud " + F(cloud) + " bounds " + F(rb));
        }
        else if (drift == 0 && boundsChanged && firstBoundsFrame < 0)
        {
            firstBoundsFrame = frame; firstBoundsPhase = phase;
            Debug.Log("SHOTS: stages FIRST BOUNDS frame " + frame + " phase " + phase + " (" + PhaseName[phase]
                      + ") bounds " + F(rb) + " cloud " + F(cloud));
        }
        else if ((cloudChanged || boundsChanged) && frame < 400)
            Debug.Log("SHOTS: stages move frame " + frame + " phase " + phase + " drifted " + drift
                      + " cloud " + F(cloud) + " bounds " + F(rb));
        lastCloud = cloud; lastBounds = rb;
        if (reported == 0 && frame >= reportFrame && phase == 3) { reported = 1; Report(frame, drift); }
    }

    int CountDrift(out string worst, out float worstDist)
    {
        int n = 0; worst = "-"; worstDist = 0f;
        foreach (var r in recs)
        {
            if (r.t == null) { n++; continue; }
            float d = Vector3.Distance(r.t.localPosition, r.p);
            bool moved = d > 0.002f
                || Vector3.Distance(r.t.localScale, r.s) > 0.01f
                || Quaternion.Angle(r.t.localRotation, r.r) > 0.5f;
            if (moved) { n++; if (d >= worstDist) { worstDist = d; worst = r.path; } }
        }
        return n;
    }

    Vector3 CloudSize()
    {
        bool any = false; Bounds b = new Bounds();
        foreach (var r in recs)
        {
            if (r.t == null) continue;
            Vector3 lp = target.InverseTransformPoint(r.t.position);
            if (!any) { b = new Bounds(lp, Vector3.zero); any = true; } else b.Encapsulate(lp);
        }
        return b.size;
    }

    Vector3 RendererSize()
    {
        bool any = false; Bounds b = new Bounds();
        foreach (var rd in rends)
        {
            if (rd == null || !rd.enabled || !rd.gameObject.activeInHierarchy) continue;
            Bounds wb = rd.bounds; Vector3 c = wb.center, e = wb.extents;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                Vector3 lp = target.InverseTransformPoint(corner);
                if (!any) { b = new Bounds(lp, Vector3.zero); any = true; } else b.Encapsulate(lp);
            }
        }
        return b.size;
    }

    void Report(int frame, int drift)
    {
        var sb = new StringBuilder();
        sb.Append("SHOTS: stages REPORT frame ").Append(frame).Append(" drifted ").Append(drift).Append("/").Append(recs.Count)
          .Append(" cloud ").Append(F(lastCloud)).Append(" bounds ").Append(F(lastBounds));
        Debug.Log(sb.ToString());
        var list = new List<KeyValuePair<float, Rec>>();
        foreach (var r in recs)
        {
            if (r.t == null) { list.Add(new KeyValuePair<float, Rec>(float.MaxValue, r)); continue; }
            float d = Vector3.Distance(r.t.localPosition, r.p) + Mathf.Abs(r.t.localScale.x - r.s.x);
            if (d > 0.002f) list.Add(new KeyValuePair<float, Rec>(d, r));
        }
        list.Sort((a, b) => b.Key.CompareTo(a.Key));
        for (int i = 0; i < Mathf.Min(15, list.Count); i++)
        {
            var r = list[i].Value;
            if (r.t == null) { Debug.Log("SHOTS: stages   DESTROYED " + r.path); continue; }
            Debug.Log("SHOTS: stages   " + r.path + " pos " + F(r.p) + " -> " + F(r.t.localPosition)
                      + " scale " + F(r.s) + " -> " + F(r.t.localScale)
                      + " rotMoved " + Quaternion.Angle(r.r, r.t.localRotation).ToString("F1"));
        }
        foreach (var a in target.GetComponentsInChildren<Animator>(true))
        {
            string clips = "";
            if (a.isActiveAndEnabled && a.runtimeAnimatorController != null)
                for (int l = 0; l < a.layerCount; l++)
                    foreach (var ci in a.GetCurrentAnimatorClipInfo(l))
                        if (ci.clip != null) clips += ci.clip.name + "(" + ci.weight.ToString("F2") + ") ";
            Debug.Log("SHOTS: stages   ANIMATOR " + PathOf(a.transform) + " enabled " + a.enabled
                      + " active " + a.gameObject.activeInHierarchy
                      + " ctrl " + (a.runtimeAnimatorController != null ? a.runtimeAnimatorController.name : "none")
                      + " clips " + clips);
        }
        for (Transform t = target; t != null; t = t.parent)
            Debug.Log("SHOTS: stages   ANCESTOR " + t.name + " localScale " + F(t.localScale) + " lossy " + F(t.lossyScale));
        if (firstDriftFrame >= 0)
            Debug.Log("SHOTS: stages VERDICT transforms moved first at frame " + firstDriftFrame + " phase "
                      + firstDriftPhase + " = " + PhaseName[firstDriftPhase]);
        else if (firstBoundsFrame >= 0)
            Debug.Log("SHOTS: stages VERDICT bounds only, first at frame " + firstBoundsFrame + " phase "
                      + firstBoundsPhase + " = " + PhaseName[firstBoundsPhase]);
        else
            Debug.Log("SHOTS: stages VERDICT nothing under the weapon moved");
    }

    static string F(Vector3 v) { return "(" + v.x.ToString("F3") + "," + v.y.ToString("F3") + "," + v.z.ToString("F3") + ")"; }

    string PathOf(Transform t)
    {
        if (t == target) return target.name;
        var sb = new StringBuilder(t.name);
        for (Transform p = t.parent; p != null && p != target; p = p.parent) sb.Insert(0, p.name + "/");
        return target.name + "/" + sb;
    }
}

[DefaultExecutionOrder(32000)]
public class StagesAfterUpdate : MonoBehaviour { public ViewmodelStages o; void Update() { if (o != null) o.Sample(1); } }

[DefaultExecutionOrder(-32000)]
public class StagesAfterAnimator : MonoBehaviour { public ViewmodelStages o; void LateUpdate() { if (o != null) o.Sample(2); } }

[DefaultExecutionOrder(32000)]
public class StagesEndOfLate : MonoBehaviour { public ViewmodelStages o; void LateUpdate() { if (o != null) o.Sample(3); } }
