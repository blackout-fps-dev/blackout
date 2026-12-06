using UnityEngine;

// Points, the skins they buy, and what the player already owns.
//
// Everything lives in PlayerPrefs, so a total survives closing the game: a kill is 100, a headshot
// kill is 150, and the kills of a life pay out again when the player goes down. Nothing is locked
// behind points except the look of the weapon and the squad uniform - every weapon stays available,
// because taking away a gun someone is already using is not a reward.
public static class Progress
{
    public struct Skin { public string name; public int cost; public Color gun; public Color cloth; }

    public static readonly Skin[] Skins = {
        new Skin { name = "STANDARD", cost = 0,     gun = new Color(1.00f, 1.00f, 1.00f), cloth = new Color(1.00f, 1.00f, 1.00f) },
        new Skin { name = "DESERT",   cost = 500,  gun = new Color(0.72f, 0.60f, 0.38f), cloth = new Color(0.66f, 0.56f, 0.36f) },
        new Skin { name = "ARCTIC",   cost = 1000,  gun = new Color(0.86f, 0.90f, 0.94f), cloth = new Color(0.80f, 0.85f, 0.90f) },
        new Skin { name = "WOODLAND", cost = 2000,  gun = new Color(0.34f, 0.42f, 0.26f), cloth = new Color(0.30f, 0.38f, 0.24f) },
        new Skin { name = "CRIMSON",  cost = 3500,  gun = new Color(0.62f, 0.12f, 0.14f), cloth = new Color(0.46f, 0.10f, 0.12f) },
        new Skin { name = "GOLD",     cost = 5000, gun = new Color(0.88f, 0.70f, 0.28f), cloth = new Color(0.60f, 0.48f, 0.20f) } };

    public const int KillPoints = 100, HeadPoints = 50, RoundPerKill = 40;

    public static int points, kills, headshots, rounds, equipped;

    public static void Load()
    {
        points = PlayerPrefs.GetInt("xp_points", 0);
        kills = PlayerPrefs.GetInt("xp_kills", 0);
        headshots = PlayerPrefs.GetInt("xp_heads", 0);
        rounds = PlayerPrefs.GetInt("xp_rounds", 0);
        equipped = Mathf.Clamp(PlayerPrefs.GetInt("skin_eq", 0), 0, Skins.Length - 1);
        if (!Owned(equipped)) equipped = 0;
    }

    // Points are marked dirty instead of written on every kill: a synchronous write to storage in
    // the middle of a firefight is a hitch on a phone. Tick() writes them a few seconds later, and
    // leaving the app, pausing or the end of a match writes them immediately.
    static bool dirty; static float lastSave;

    public static void Mark() { dirty = true; }

    public static void Flush()
    {
        if (!dirty) return;
        dirty = false; lastSave = Time.unscaledTime;
        Save();
    }

    public static void Tick()
    {
        if (dirty && Time.unscaledTime - lastSave > 4f) Flush();
    }

    public static void Save()
    {
        PlayerPrefs.SetInt("xp_points", points);
        PlayerPrefs.SetInt("xp_kills", kills);
        PlayerPrefs.SetInt("xp_heads", headshots);
        PlayerPrefs.SetInt("xp_rounds", rounds);
        PlayerPrefs.SetInt("skin_eq", equipped);
        PlayerPrefs.Save();
    }

    public static bool Owned(int i)
    {
        if (i < 0 || i >= Skins.Length) return false;
        if (i == 0) return true;
        return PlayerPrefs.GetInt("skin_own_" + i, 0) == 1;
    }

    public static bool Buy(int i)
    {
        if (i < 0 || i >= Skins.Length || Owned(i)) return false;
        if (points < Skins[i].cost) return false;
        points -= Skins[i].cost;
        PlayerPrefs.SetInt("skin_own_" + i, 1);
        Mark();
        return true;
    }

    public static void Equip(int i)
    {
        if (!Owned(i)) return;
        equipped = i;
        Mark();
    }

    public static void AddKill(bool head)
    {
        kills++;
        if (head) headshots++;
        points += KillPoints + (head ? HeadPoints : 0);
        Mark();
    }

    // a life that ends still pays for the kills in it, so a good round is never worth nothing
    public static void EndRound(int roundKills)
    {
        rounds++;
        if (roundKills > 0) points += roundKills * RoundPerKill;
        Mark();
    }

    public static Color GunTint() { return Skins[Mathf.Clamp(equipped, 0, Skins.Length - 1)].gun; }
    public static Color ClothTint() { return Skins[Mathf.Clamp(equipped, 0, Skins.Length - 1)].cloth; }
    public static bool Plain { get { return equipped <= 0; } }
}
