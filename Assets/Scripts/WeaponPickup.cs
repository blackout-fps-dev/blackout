using System.Collections.Generic;
using UnityEngine;

// A BOX IN THE STREET THAT GIVES HIM SOMETHING. The smallest version that is still a feature: a lit crate that
// turns slowly, and when the player walks into it he gets either a weapon from the table or ammunition for the
// one in his hands, one line on the HUD says what it was, and the box is gone.
//
// It is deliberately not an inventory: no screen, no rarity, no persistence between matches, no key to press.
// The weapon it gives goes into the primary slot, which is the slot a man changes in the field; the sidearm is
// the TT-33 package with its own rig and is left alone, and the knife is not loot.
//
// Placement uses the map's own spawn anchors rather than new hand-placed points, so a box lands on ground the
// map already guarantees is walkable, dropped onto the floor by a ray from above.
public class WeaponPickup : MonoBehaviour
{
    public static FpsGame Owner;
    static readonly List<WeaponPickup> live = new List<WeaponPickup>();
    static Material boxMat;

    public string weaponId = "";     // "" means ammunition only
    public int ammo = 30;
    float spin;
    float baseY;
    int anchor;

    public static int Count { get { return live.Count; } }

    // which guns may come out of a box: everything that goes in a man's hands as a primary, never the sidearm
    // and never the knife
    static int NextGun(int i)
    {
        for (int k = 0; k < WeaponCatalog.Count; k++)
        {
            int idx = (i + k) % WeaponCatalog.Count;
            var d = WeaponCatalog.All[idx];
            if (d.slot == 1 || d.slot == 4) continue;
            return idx;
        }
        return -1;
    }

    public static int SpawnAll(Transform parent, int count, int startAnchor)
    {
        var anchors = Level.Spawns;
        if (anchors == null || anchors.Count == 0) return 0;
        int made = 0;
        for (int i = 0; i < count; i++)
        {
            int a = (startAnchor + i * 3) % anchors.Count;
            Vector3 p = anchors[a];
            // a step to the side of the anchor, so a box is not on the spawn point itself
            p += new Vector3(i % 2 == 0 ? 1.4f : -1.4f, 0f, i % 2 == 0 ? 0.9f : -0.9f);
            RaycastHit hit;
            if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out hit, 8f, ~0, QueryTriggerInteraction.Ignore))
                p = hit.point;
            p.y += 0.35f;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "WeaponPickup";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);            // the reach test is a distance, not a trigger volume
            go.transform.SetParent(parent, false);
            go.transform.position = p;
            go.transform.localScale = new Vector3(0.42f, 0.28f, 0.42f);
            var r = go.GetComponent<Renderer>();
            if (boxMat == null)
            {
                var sh = Shader.Find("Standard");
                boxMat = new Material(sh != null ? sh : Shader.Find("Unlit/Texture"));
                boxMat.name = "PickupBox";
                boxMat.color = new Color(0.95f, 0.72f, 0.32f);
                if (boxMat.HasProperty("_EmissionColor")) { boxMat.EnableKeyword("_EMISSION"); boxMat.SetColor("_EmissionColor", new Color(0.9f, 0.6f, 0.2f) * 1.6f); }
            }
            if (r != null) { r.sharedMaterial = boxMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            var pk = go.AddComponent<WeaponPickup>();
            pk.anchor = a;
            // every third box is ammunition; the rest carry a gun, cycling the table so the street offers
            // something other than what he is holding
            int gi = NextGun(startAnchor + i);
            if (i % 3 == 2 || gi < 0) { pk.weaponId = ""; pk.ammo = 30; }
            else { pk.weaponId = WeaponCatalog.All[gi].id; pk.ammo = Mathf.RoundToInt(WeaponCatalog.All[gi].mag * 2f); }
            pk.baseY = p.y;
            live.Add(pk);
            made++;
        }
        Debug.Log("PICKUP: " + made + " boxes placed");
        return made;
    }

    void Update()
    {
        spin += Time.deltaTime * 40f;
        transform.localRotation = Quaternion.Euler(0f, spin, 0f);
        transform.position = new Vector3(transform.position.x, baseY + Mathf.Sin(spin * 0.05f) * 0.04f, transform.position.z);
        if (Owner == null || Owner.PlayerEye == null) return;
        if ((Owner.PlayerEye.position - transform.position).sqrMagnitude < 1.2f * 1.2f)
        {
            Owner.GrantPickup(weaponId, ammo);
            live.Remove(this);
            Destroy(gameObject);
        }
    }

    void OnDestroy() { live.Remove(this); }
}
