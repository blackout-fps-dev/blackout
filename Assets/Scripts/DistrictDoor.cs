using System.Collections.Generic;
using UnityEngine;

// A hinged door in the district.
//
// The leaf hangs under a pivot at the hinge, so the swing is one rotation of the pivot and the
// collider travels with the leaf. The player opens it with the button the HUD puts up when they are
// close to it and looking at it (E on a keyboard). The brief asks for a real door: an interaction
// distance, a button, and a sound on the swing.
//
// The squad opens it by walking into it, because a shut door the AI cannot open turns a shop into a
// place the player hides in forever. It shuts itself again once the player is well past it and
// nothing is standing in the opening, so a street of doors does not slowly become a street of holes.
public class DistrictDoor : MonoBehaviour
{
    public float openAngle = -96f;     // signed, so the builder decides which way it swings
    public float reach = 3.4f;         // how close the player has to be for the button to appear
    public float swingSeconds = 0.45f;

    // every door in the map, so the HUD can ask which one the player is standing at
    static readonly List<DistrictDoor> all = new List<DistrictDoor>();
    public static int Count { get { return all.Count; } }
    public static void Clear() { all.Clear(); }
    // the live doors, for the squad: the AI polls this at its own think tick for the nearest door within
    // 8 m and asks IsOpen, instead of sphere-casting for door colliders every frame
    public static List<DistrictDoor> All { get { return all; } }

    // The leaf's own layer. Path lines ignore it (FpsGame.PathMask), so a shut door is something a man
    // paths to and opens by walking into it, not a wall he cannot route around. Sight and rounds still
    // stop at the leaf, because NavMask - the mask the AI sees and shoots through - keeps this layer.
    public const int DoorLayer = 9;

    float closedYaw;
    float t;                  // 0 shut, 1 wide open
    bool open;                // where the leaf is heading
    bool bodyNear;
    float nextScan;
    Camera cam;

    void OnEnable() { if (!all.Contains(this)) all.Add(this); }
    void OnDisable() { all.Remove(this); }
    void Start()
    {
        closedYaw = transform.localEulerAngles.y;
        // the leaf, and only the leaf: the pivot stays where it is so nothing else moves layer
        for (int i = 0; i < transform.childCount; i++)
        {
            var ch = transform.GetChild(i);
            if (ch.GetComponent<Collider>() != null) ch.gameObject.layer = DoorLayer;
        }
        // the leaf can be shot off its hinge: it comes down, lands on the floor and stays there. From
        // that moment the door is not a door any more - no button, no swing - because OnBreakableDestroyed
        // disables this component before the leaf falls.
        for (int i = 0; i < transform.childCount; i++)
        {
            var leaf = transform.GetChild(i);
            if (leaf.GetComponent<Collider>() == null) continue;
            Blackout.Destruction.BlackoutDemolition.Make(leaf.gameObject, 120f, Blackout.Destruction.BreakStyle.Topple);
            break;
        }
    }

    void OnBreakableDestroyed() { enabled = false; }

    public bool IsOpen { get { return open; } }

    // The door the player is standing at and looking at, or null. Roughly in front is enough: the
    // pivot sits at the hinge, so even a door the player faces squarely is 0.9 m off their nose.
    public static DistrictDoor Focus(Vector3 eye, Vector3 fwd)
    {
        DistrictDoor best = null; float bd = 1e9f;
        for (int i = 0; i < all.Count; i++)
        {
            var d = all[i];
            if (d == null) continue;
            Vector3 v = d.transform.position - eye;
            if (Mathf.Abs(v.y) > 2.2f) continue;              // a door on the floor above is not this one
            v.y = 0f;
            float dist = v.magnitude;
            if (dist > d.reach) continue;
            if (dist > 0.4f && Vector3.Dot(fwd, v / dist) < 0.35f) continue;
            if (dist < bd) { bd = dist; best = d; }
        }
        return best;
    }

    public void Toggle() { if (open) Close(); else Open(); }

    public void Open()
    {
        if (open) return;
        open = true;
        Cue(0, 0.85f);
    }

    public void Close()
    {
        if (!open) return;
        open = false;
        Cue(1, 0.7f);
    }

    // The door cues ship in Resources/Audio and Sfx already owns them, so the sound goes through the
    // one audio path and follows the effects slider. Sfx plays in two dimensions, which would make a
    // door across the map as loud as the one in front of you, so only the near ones are played.
    void Cue(int kind, float v)
    {
        if (Sfx.I == null) return;
        if (cam == null) cam = Camera.main;
        if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > 400f) return;
        Sfx.I.Door(kind, v);
    }

    void Update()
    {
        // the squad walks in; the player presses the button
        if (!open && BodyNear()) { open = true; Cue(0, 0.8f); }

        if (open && !bodyNear)
        {
            if (cam == null) cam = Camera.main;
            if (cam != null)
            {
                Vector3 p = cam.transform.position - transform.position;
                p.y *= 0.4f;                                  // a door a floor away is not "past" it
                float far = reach * 1.9f;
                if (p.sqrMagnitude > far * far) { open = false; Cue(1, 0.65f); }
            }
        }

        float before = t;
        t = Mathf.MoveTowards(t, open ? 1f : 0f, Time.deltaTime / Mathf.Max(0.1f, swingSeconds));
        if (t != before)
        {
            var e = transform.localEulerAngles;
            e.y = closedYaw + openAngle * t;
            transform.localEulerAngles = e;
        }
    }

    // One scan every half second per door, not one per door per frame.
    bool BodyNear()
    {
        if (Time.time < nextScan) return bodyNear;
        nextScan = Time.time + 0.5f;
        bodyNear = false;
        var hits = Physics.OverlapSphere(transform.position, reach, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i];
            if (c == null) continue;
            if (c.gameObject.name.StartsWith("Enemy")) { bodyNear = true; break; }
            var p = c.transform.parent;
            if (p != null && p.name.StartsWith("Enemy")) { bodyNear = true; break; }
        }
        return bodyNear;
    }
}
