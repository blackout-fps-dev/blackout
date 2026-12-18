using UnityEngine;

// ONE OWNER FOR THE VIEWMODEL. Two rigs have coexisted in this game: the fallback arms rig was attached
// on top of whichever pair the build had already chosen, and the frame showed two pairs of hands and a
// rifle that belonged to neither. Every branch that builds a viewmodel decided what to build, and nothing
// decided what may be DRAWN, so the rule lives here instead of in a comment beside each branch.
//
// Exactly one root is the viewmodel. Every other known rig root is switched off, and the check runs for
// the first four seconds of play, because FPArmsRig and the hands rig build in their own Start, which
// runs after the code that chooses the owner. A frame that ever holds two of them says so as an error in
// the log, with the names, so the next person reads it instead of finding it in a picture.
public class ViewmodelOwner : MonoBehaviour
{
    public Transform Owner;
    public string OwnerName = "none";
    public Transform Player;

    Transform[] roots = new Transform[0];
    int checkedFrames;
    int reported;

    public void Take(Transform owner, string ownerName, Transform[] candidates, Transform player)
    {
        Owner = owner;
        OwnerName = ownerName;
        roots = candidates ?? new Transform[0];
        Player = player;
        Enforce();
    }

    void LateUpdate()
    {
        if (Owner == null) return;
        // the first four seconds: late rigs build in Start, and a single check at build time would miss
        // exactly the case this exists for
        if (checkedFrames++ < 240) Enforce();
        // THE BODY ARMS GO WHEN THE BODY EXISTS, NOT WHEN THIS WAS WRITTEN. The player body builds in its
        // own Start, so the one attempt made while the viewmodel was chosen came back with "no body visual
        // found" and the arms of the body stayed in the frame - two lit forearms with no hands, floating in
        // front of the camera, which is what the picture showed. A handful of retries over the first four
        // seconds catches the body whichever order it builds in, and it stops as soon as one works.
        if (!armsCollapsed && Player != null && attempts < 8 && checkedFrames == retryAt[attempts])
        {
            attempts++;
            int n = PlayerBody.CollapseArmsNow(Player, Owner);
            if (n > 0)
            {
                armsCollapsed = true;
                Debug.Log("VIEWMODEL: body arms collapsed into the shoulders, " + n + " on attempt " + attempts);
            }
        }
    }

    bool armsCollapsed;
    int attempts;
    static readonly int[] retryAt = { 2, 8, 20, 45, 90, 150, 210, 300 };

    public void Enforce()
    {
        if (Owner == null) return;
        string extra = "";
        int extraCount = 0;
        for (int i = 0; i < roots.Length; i++)
        {
            Transform t = roots[i];
            if (t == null || t == Owner) continue;
            var skins = t.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int on = 0;
            foreach (var r in skins) if (r != null && r.enabled) on++;
            if (on == 0 && !t.gameObject.activeSelf) continue;
            extra += t.name + "(" + on + " skinned on) ";
            extraCount++;
            if (t.gameObject.activeSelf) t.gameObject.SetActive(false);
        }
        if (extraCount > 0 && reported < 3)
        {
            reported++;
            Debug.LogError("VIEWMODEL: more than one rig was live. The owner is " + OwnerName
                           + " and these were switched off: " + extra);
        }
    }

    // the assertion, callable from anywhere that wants to know the answer right now
    public bool OneRigOnly()
    {
        int live = 0;
        string names = "";
        for (int i = 0; i < roots.Length; i++)
        {
            Transform t = roots[i];
            if (t == null || !t.gameObject.activeSelf) continue;
            int on = 0;
            foreach (var r in t.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r != null && r.enabled) on++;
            if (on > 0) { live++; names += t.name + " "; }
        }
        if (live > 1) Debug.LogError("VIEWMODEL ASSERT: " + live + " rigs are live at once: " + names);
        return live <= 1;
    }
}
