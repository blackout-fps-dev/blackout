using UnityEngine;

// ONE DEFINITION PER WEAPON.
//
// The game used to describe a weapon in eight parallel arrays in FpsGame: the stats table, the draw time,
// whether it takes two hands, the right hand offset, the right hand rotation, the left hand offset, the grip
// point, the model length, the sight rise, the sight ahead, and the starting ammo. Every one of them was
// indexed by the same number and none of them said so, so adding a weapon meant editing eight lists and
// getting the order right eight times. That is the thing this file replaces: one WeaponDef per weapon, with
// every number that belongs to it, and the old arrays are now built from this table so nothing that reads
// them has to change.
//
// WHY A TABLE IN CODE AND NOT AN ASSET. A ScriptableObject or a .mat-style asset is referenced by GUID, and
// this repo does not commit .meta files, so a GUID written here would point at nothing on the build machine -
// the same reason the viewmodel's material cannot carry its texture. A JSON file in Resources would load at
// runtime, which turns a typo into a silent wrong weapon instead of a compile error, and there is no editor
// in this loop to catch it. So: a static table, checked by the compiler, and the Arsenal manifest adds
// entries to it.
//
// WHAT IS NOT HERE YET: modelKey is empty for every weapon, because every weapon's mesh is still built in
// code by BuildWeaponModel(). The pack's models fill it in, and BuildWeaponModel() gains one branch: if
// modelKey is not empty, load the model instead of building one.
// The shape FpsGame has always indexed by. It is a class, not a struct, because ApplyAttachments() mutates
// the table in place (magazine and grip attachments scale these numbers) and the enemies read the same table.
public class Wpn { public string name; public int mag, reserveMax; public float cd, dmg, reloadTime, spreadBase, kick; public bool auto; }

public class WeaponDef
{
    // identity
    public string id;             // stable key: what the manifest, the loot table and the save file name
    public string name;           // what the HUD says
    public int slot;              // the class the rest of the code indexes by (W_RIFLE, W_PISTOL, ...)
    public string modelKey;       // Resources path of the model, "" while the mesh is built in code
    public string soundClass;     // which recorded set this weapon fires with

    // the magazine, what he starts with, and the trigger. The starting rounds are NOT the magazine: the
    // pistol has always started with 12 in the gun and a magazine of 8, and the rifle with 120 spare
    // against a reserve of 150. Those are the numbers the game shipped with, so they stay their own field.
    public int mag, reserveMax, startMag, startReserve;
    public float cd;              // seconds between rounds
    public float dmg;
    public float reloadTime;      // the measured length of the reload clip, which the timer drives
    public float spreadBase;
    public float kick;
    public bool auto;

    // the hands and the pose
    public float drawTime;        // how long the weapon takes to come up
    public bool twoHanded;
    public Vector3 grip;          // where the weapon sits in the hand, before FitGun measures the model
    public Vector3 handR, handRRot, handL;   // where each hand closes, in weapon space
    public float len;             // the model's real length, for FitGun
    public float sightRise, sightAhead;      // where the sight sits above and ahead of the grip
}

public static class WeaponCatalog
{
    // THE LIST. Order is the slot order the rest of the game indexes by, so a new weapon is appended and
    // never inserted: every array below is built from this one, in this order.
    public static readonly WeaponDef[] All =
    {
        new WeaponDef {
            id = "ak74m", name = "RIFLE", slot = 0, modelKey = "", soundClass = "rifle",
            mag = 30, reserveMax = 150, cd = 0.085f, dmg = 34f, reloadTime = 3.3f, spreadBase = 0.5f, kick = 0.55f, auto = true, startMag = 30, startReserve = 120,
            drawTime = 0.55f, twoHanded = true,
            grip = new Vector3(0f, -0.105f, 0.10f), handR = new Vector3(0.056f, -0.030f, 0.020f),
            handRRot = new Vector3(16f, 32f, -6f), handL = new Vector3(-0.046f, -0.016f, 0f),
            len = 1.00f, sightRise = 0.085f, sightAhead = 0.26f,
            // the mesh is the one the hands rig carries, so modelKey stays empty
        },
        new WeaponDef {
            id = "tt33", name = "PISTOL", slot = 1, modelKey = "", soundClass = "pistol",
            // 4.667 s is the measured length of the package's Reload_Full clip, and the clip is driven off
            // this timer: at 3.3 s the animation played 41% fast and lost its last frames.
            mag = 8, reserveMax = 32, cd = 0.20f, dmg = 30f, reloadTime = 4.667f, spreadBase = 0.35f, kick = 0.9f, auto = false, startMag = 12, startReserve = 48,
            drawTime = 0.30f, twoHanded = true,
            grip = new Vector3(0f, -0.100f, 0.13f), handR = new Vector3(0.048f, -0.024f, 0.018f),
            handRRot = new Vector3(12f, 28f, -4f), handL = new Vector3(-0.048f, -0.044f, 0.020f),
            len = 0.40f, sightRise = 0.062f, sightAhead = 0.20f,
        },
        new WeaponDef {
            id = "suomi", name = "SMG", slot = 2, modelKey = "", soundClass = "smg",
            mag = 32, reserveMax = 160, cd = 0.065f, dmg = 22f, reloadTime = 1.8f, spreadBase = 0.7f, kick = 0.38f, auto = true, startMag = 32, startReserve = 128,
            drawTime = 0.48f, twoHanded = true,
            grip = new Vector3(0f, -0.100f, 0.12f), handR = new Vector3(0.052f, -0.026f, 0.016f),
            handRRot = new Vector3(14f, 30f, -6f), handL = new Vector3(-0.046f, -0.012f, 0f),
            len = 0.82f, sightRise = 0.070f, sightAhead = 0.22f,
        },
        new WeaponDef {
            id = "shotgun", name = "SHOTGUN", slot = 3, modelKey = "", soundClass = "shotgun",
            mag = 6, reserveMax = 36, cd = 0.85f, dmg = 15f, reloadTime = 2.6f, spreadBase = 1.0f, kick = 2.2f, auto = false, startMag = 6, startReserve = 30,
            drawTime = 0.72f, twoHanded = true,
            grip = new Vector3(0f, -0.105f, 0.10f), handR = new Vector3(0.052f, -0.026f, 0.022f),
            handRRot = new Vector3(14f, 30f, -8f), handL = new Vector3(-0.046f, -0.014f, 0f),
            len = 1.08f, sightRise = 0.078f, sightAhead = 0.24f,
        },
        new WeaponDef {
            id = "knife", name = "KNIFE", slot = 4, modelKey = "", soundClass = "knife",
            // the knife's handle runs along the blade, so the fist turns 90 degrees to close around it
            mag = 1, reserveMax = 0, cd = 0.62f, dmg = 150f, reloadTime = 0f, spreadBase = 0f, kick = 0.35f, auto = false, startMag = 1, startReserve = 0,
            drawTime = 0.28f, twoHanded = false,
            grip = new Vector3(0f, -0.090f, 0.03f), handR = new Vector3(0.030f, 0.006f, 0.000f),
            handRRot = new Vector3(90f, -8f, -10f), handL = Vector3.zero,
            len = 0f, sightRise = 0.040f, sightAhead = 0.18f,
        },
        new WeaponDef {
            id = "sniper", name = "SNIPER", slot = 5, modelKey = "", soundClass = "sniper",
            mag = 5, reserveMax = 30, cd = 1.15f, dmg = 110f, reloadTime = 2.8f, spreadBase = 0.08f, kick = 2.6f, auto = false, startMag = 5, startReserve = 30,
            drawTime = 0.78f, twoHanded = true,
            grip = new Vector3(0f, -0.105f, 0.10f), handR = new Vector3(0.052f, -0.026f, 0.022f),
            handRRot = new Vector3(14f, 30f, -6f), handL = new Vector3(-0.046f, -0.014f, 0f),
            len = 1.28f, sightRise = 0.105f, sightAhead = 0.30f,
        },
        new WeaponDef {
            id = "lmg", name = "LMG", slot = 6, modelKey = "", soundClass = "lmg",
            mag = 75, reserveMax = 225, cd = 0.075f, dmg = 30f, reloadTime = 3.4f, spreadBase = 0.85f, kick = 0.72f, auto = true, startMag = 75, startReserve = 225,
            drawTime = 0.68f, twoHanded = true,
            grip = new Vector3(0f, -0.105f, 0.10f), handR = new Vector3(0.052f, -0.026f, 0.018f),
            handRRot = new Vector3(14f, 30f, -6f), handL = new Vector3(-0.046f, -0.014f, 0f),
            len = 1.06f, sightRise = 0.072f, sightAhead = 0.22f,
        },
    };

    public static int Count { get { return All.Length; } }

    public static WeaponDef ById(string id)
    {
        for (int i = 0; i < All.Length; i++) if (All[i].id == id) return All[i];
        return null;
    }

    public static WeaponDef BySlot(int slot)
    {
        for (int i = 0; i < All.Length; i++) if (All[i].slot == slot) return All[i];
        return null;
    }

    // ---- the arrays FpsGame used to hold, built from the table above so nothing that reads them changes ----

    public static Wpn[] WpnTable()
    {
        var a = new Wpn[All.Length];
        for (int i = 0; i < All.Length; i++)
        {
            var d = All[i];
            a[i] = new Wpn { name = d.name, mag = d.mag, reserveMax = d.reserveMax, cd = d.cd, dmg = d.dmg,
                             reloadTime = d.reloadTime, spreadBase = d.spreadBase, kick = d.kick, auto = d.auto };
        }
        return a;
    }

    public static float[] DrawTimes() { var a = new float[All.Length]; for (int i = 0; i < All.Length; i++) a[i] = All[i].drawTime; return a; }
    public static bool[] TwoHanded() { var a = new bool[All.Length]; for (int i = 0; i < All.Length; i++) a[i] = All[i].twoHanded; return a; }
    public static Vector3[] Grips() { var a = new Vector3[All.Length]; for (int i = 0; i < All.Length; i++) a[i] = All[i].grip; return a; }
    public static Vector3[] HandRightAt() { var a = new Vector3[All.Length]; for (int i = 0; i < All.Length; i++) a[i] = All[i].handR; return a; }
    public static Vector3[] HandRightRot() { var a = new Vector3[All.Length]; for (int i = 0; i < All.Length; i++) a[i] = All[i].handRRot; return a; }
    public static Vector3[] HandLeftAt() { var a = new Vector3[All.Length]; for (int i = 0; i < All.Length; i++) a[i] = All[i].handL; return a; }
    public static float[] Lens() { var a = new float[All.Length]; for (int i = 0; i < All.Length; i++) a[i] = All[i].len; return a; }
    public static float[] SightRise() { var a = new float[All.Length]; for (int i = 0; i < All.Length; i++) a[i] = All[i].sightRise; return a; }
    public static float[] SightAhead() { var a = new float[All.Length]; for (int i = 0; i < All.Length; i++) a[i] = All[i].sightAhead; return a; }
    public static int[] Ammo() { var a = new int[All.Length]; for (int i = 0; i < All.Length; i++) a[i] = All[i].startMag; return a; }
    public static int[] Reserve() { var a = new int[All.Length]; for (int i = 0; i < All.Length; i++) a[i] = All[i].startReserve; return a; }
}
