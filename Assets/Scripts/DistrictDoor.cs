using UnityEngine;

// A hinged door in the district.
//
// It swings open when the player is close enough to reach it and closes again when they walk away.
// No key press: the phone has no spare button, the touch HUD has no room for a fourth action, and a
// doorway you have to find a button for is a doorway the player bounces off. The leaf hangs under a
// pivot placed at the hinge, so the swing is one rotation of the pivot and the collider travels with
// the leaf. The door blocks the opening while it is shut.
//
// It also opens for an enemy standing in it. A shut door the squad cannot open turns a shop into a
// place the player can hide in forever, which is not what the interiors are for.
public class DistrictDoor : MonoBehaviour
{
    public float openAngle = -96f;     // signed, so the builder decides which way it swings
    public float reach = 3.4f;         // how close the player has to be for it to open
    public float swingSeconds = 0.45f;

    float closedYaw;
    float t;
    float nextScan;
    bool bodyNear;

    void Start()
    {
        closedYaw = transform.localEulerAngles.y;
    }

    void Update()
    {
        float want = 0f;
        var cam = Camera.main;
        if (cam != null)
        {
            Vector3 d = cam.transform.position - transform.position;
            d.y *= 0.4f;                                  // a door on the floor above is not "near"
            if (d.sqrMagnitude < reach * reach) want = 1f;
        }
        if (want < 0.5f && BodyNear()) want = 1f;

        t = Mathf.MoveTowards(t, want, Time.deltaTime / Mathf.Max(0.1f, swingSeconds));
        var e = transform.localEulerAngles;
        e.y = closedYaw + openAngle * t;
        transform.localEulerAngles = e;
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
