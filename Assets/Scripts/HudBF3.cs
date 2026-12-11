using System.Collections.Generic;
using UnityEngine;

// The three pieces of a Battlefield-style HUD the game was missing: a kill feed that names both men,
// blips on the minimap for the squad and for anyone who has shown himself, and a deploy screen
// instead of an automatic respawn.
//
// All of it lives in one file so it can land on a moving branch: the game calls into it from five
// one-line places (the three kill sites, the death tick, and the HUD's draw), and nothing else moves.
public partial class FpsGame
{
    // ---------------------------------------------------------------- kill feed
    // One row per kill: who, whom, and how it ended. Rows age on the clock rather than being ticked
    // from the update loop, so a paused match does not lose them and nothing has to call in.
    class FeedRow { public string killer, victim; public bool head, mine; public float born; }
    static readonly List<FeedRow> feed = new List<FeedRow>();
    const float FeedLife = 6.5f;
    const int FeedMax = 5;

    // A soldier carries no name of his own in the game data, and a feed reading "مترو أسقط شارع" tells
    // nobody anything. The name comes from his place in the squad, so it is the same man every time
    // he appears, and no field has to be added to the AI to carry it.
    static readonly string[] FoeNames = {
        "سيف", "عمر", "زياد", "طارق", "حسن", "مراد", "فارس", "نبيل", "شادي", "رامي", "خالد", "ياسر"
    };

    string FoeName(Enemy e)
    {
        if (e == null) return FoeNames[0];
        int i = enemies.IndexOf(e);
        return FoeNames[Mathf.Abs(i < 0 ? 0 : i) % FoeNames.Length];
    }

    // The player's name is the character he picked on the character screen. The id is the one that
    // screen writes, so the feed and the menu agree without either knowing about the other.
    static string PlayerTag()
    {
        switch (PlayerPrefs.GetString("bl_char", ""))
        {
            case "karim": return "كريم";
            case "salma": return "سلمى";
            case "adam": return "آدم";
            case "ghorab": return "الغراب";
            case "abusaleem": return "أبو سليم";
            default: return "أنت";
        }
    }

    // mine: the player landed it, so the row carries his colour and his name.
    void FeedAdd(string killer, string victim, bool head, bool mine)
    {
        if (string.IsNullOrEmpty(killer) || string.IsNullOrEmpty(victim)) return;
        feed.Add(new FeedRow { killer = killer, victim = victim, head = head, mine = mine, born = Time.time });
        if (feed.Count > FeedMax) feed.RemoveAt(0);
    }

    // The feed sits under the pause and map buttons on the right, newest at the top, and each row
    // slides in from the right and fades out at the end of its life.
    void DrawKillFeed(float W, float H)
    {
        HStyles(); var HT = HudTheme.Cur;
        float rw = W * 0.400f, rh = H * 0.050f, gap = H * 0.009f;
        float x = W * 0.972f - rw, y0 = H * 0.135f;
        int shown = 0;
        for (int i = feed.Count - 1; i >= 0; i--)
        {
            var r = feed[i];
            float age = Time.time - r.born;
            if (age < 0f || age > FeedLife) continue;
            float a = Mathf.Clamp01((FeedLife - age) / 0.9f);
            float slide = Mathf.Clamp01(age / 0.14f);
            var box = new Rect(x + (1f - slide) * W * 0.035f, y0 + shown * (rh + gap), rw, rh);
            shown++;
            HPanel(box, new Color(HT.panel.r, HT.panel.g, HT.panel.b, HT.panel.a * a), 6f);
            // the bar down the right edge is the whole colour code: the player's kill, a headshot, or
            // a fight that had nothing to do with him
            var bar = r.mine ? (r.head ? HT.accent2 : HT.accent) : new Color(HT.ink.r, HT.ink.g, HT.ink.b, 0.55f);
            float bw = Mathf.Max(2f, W * 0.0035f);
            Fill(new Rect(box.xMax - bw, box.y, bw, box.height), new Color(bar.r, bar.g, bar.b, a));
            float pad = box.width * 0.022f;
            // the sentence reads right to left, so the man who did the killing stands on the right and
            // the man who went down on the left, each against its own edge of the row
            Txt(new Rect(box.x + box.width * 0.52f, box.y, box.width * 0.44f - pad, box.height), r.killer, hSmall, FS(0.026f),
                new Color(HT.ink.r, HT.ink.g, HT.ink.b, a), TextAnchor.MiddleRight);
            Fill(new Rect(box.x + box.width * 0.50f, box.y + box.height * 0.30f, Mathf.Max(1f, W * 0.0012f), box.height * 0.40f),
                new Color(1f, 1f, 1f, a * 0.30f));
            Txt(new Rect(box.x + pad, box.y, box.width * 0.44f, box.height), r.victim, hSmall, FS(0.026f),
                new Color(HT.ink.r, HT.ink.g, HT.ink.b, a * 0.72f), TextAnchor.MiddleLeft);
        }
    }

    // ---------------------------------------------------------------- minimap blips
    // The map is north up, so a blip is the man's ground position and nothing else. A rival only shows
    // himself when he has done something to be seen: fired, been hit, or come close enough that the
    // fight is happening around him.
    static bool Revealed(Enemy e, Vector3 pp)
    {
        if (e == null || e.t == null) return false;
        if (Time.time - e.firedAt < 3f) return true;
        if (e.flash > 0f) return true;
        return (e.t.position - pp).sqrMagnitude < 18f * 18f;
    }

    void MiniMapBlips(Rect r)
    {
        if (cc == null) return;
        var p = cc.transform.position;
        Texture2D tex; float bx0, bz0, bx1, bz1;
        if (mmFloorCount > 1)
        {
            int fl = Mathf.Clamp(MapKit.FloorAt(p.y), 0, mmFloorCount - 1);
            tex = mmFloorTex[fl];
            if (tex == null) return;
            bx0 = mmFa[fl]; bz0 = mmFc[fl]; bx1 = mmFb[fl]; bz1 = mmFd[fl];
        }
        else
        {
            tex = (p.y < -1.2f && mmUnder != null) ? mmUnder : mmAbove;
            if (tex == null) return;
            bx0 = mmX0; bz0 = mmZ0; bx1 = mmX1; bz1 = mmZ1;
        }
        float mw = Mathf.Max(1f, bx1 - bx0), mh = Mathf.Max(1f, bz1 - bz0);
        float sc = Mathf.Min(r.width / mw, r.height / mh);
        float dw = mw * sc, dh = mh * sc;
        var dst = new Rect(r.x + (r.width - dw) * 0.5f, r.y + (r.height - dh) * 0.5f, dw, dh);
        float dot = Mathf.Max(3f, r.width * 0.030f);
        var mate = new Color(0.42f, 0.80f, 1f, 0.95f);
        var foe = new Color(1f, 0.30f, 0.24f, 0.95f);
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e == null || e.t == null || e.hp <= 0f || !e.t.gameObject.activeSelf) continue;
            // a man on another floor is not where the picture says he is
            if (Mathf.Abs(e.t.position.y - p.y) > 3.5f) continue;
            bool ally = e.team == TeamPlayer;
            if (!ally && !Revealed(e, p)) continue;
            float px = dst.x + Mathf.Clamp01((e.t.position.x - bx0) / mw) * dst.width;
            float py = dst.y + (1f - Mathf.Clamp01((e.t.position.z - bz0) / mh)) * dst.height;
            Fill(new Rect(px - dot * 0.5f, py - dot * 0.5f, dot, dot), ally ? mate : foe);
        }
    }

    // ---------------------------------------------------------------- deploy screen
    // Death used to hand the match back after two and a half seconds wherever the map said he
    // started. Now it opens the map with the spawn points on it and a clock: pick one and go, or let
    // the clock pick the nearest one for you.
    const float DeployLimit = 10f;
    static int deployPick = -1;

    Vector3 SpawnPoint(int i)
    {
        var l = Level.Spawns;
        if (l == null || l.Count == 0) return Level.PlayerStart;
        return l[Mathf.Clamp(i, 0, l.Count - 1)];
    }

    int NearestSpawn(Vector3 from)
    {
        var l = Level.Spawns;
        if (l == null || l.Count == 0) return -1;
        int best = 0; float bd = 1e9f;
        for (int i = 0; i < l.Count; i++)
        {
            float d = (l[i] - from).sqrMagnitude;
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    // Respawn() is the match's own reset and is left alone: it puts him on the map's start, and then
    // this moves him to the point he picked. One teleport more than needed, and nothing duplicated.
    void DeployNow(int i)
    {
        var p = SpawnPoint(i);
        Respawn();
        cc.enabled = false; cc.transform.position = p; cc.enabled = true;
        Vector3 d = Vector3.zero - p; d.y = 0f;
        if (d.sqrMagnitude > 0.01f) yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;   // face into the map
        pitch = 0; velY = 0;
        deployPick = -1;
    }

    void DrawDeploy()
    {
        float W = Screen.width, H = Screen.height;
        if (deployPick < 0) deployPick = NearestSpawn(cc.transform.position);
        Dim(0.90f);
        Txt(new Rect(0, H * 0.040f, W, H * 0.09f), Loc.T("hud.deploy.title"), sBig, FS(0.068f), Ink, TextAnchor.MiddleCenter);
        int left = Mathf.Max(0, Mathf.CeilToInt(DeployLimit - deadT));
        Txt(new Rect(0, H * 0.128f, W, H * 0.05f), Loc.F("hud.deploy.timer", left), sMid, FS(0.028f), Accent, TextAnchor.MiddleCenter);

        // the whole map, drawn from the same rects the map screen draws
        float ph = H * 0.580f, pw = W * 0.660f, top = H * 0.200f;
        var rr = new Rect((W - pw) * 0.5f, top, pw, ph);
        RBox(rr, new Color(0.03f, 0.04f, 0.06f, 1f), 12);
        var rects = Level.Map;
        float ax0 = -40f, ax1 = 40f, az0 = -40f, az1 = 40f;
        if (rects != null && rects.Count > 0) Extent(rects, out ax0, out ax1, out az0, out az1);
        var c = new Vector2((ax0 + ax1) * 0.5f, (az0 + az1) * 0.5f);
        float xr = Mathf.Max(1f, ax1 - ax0), zr = Mathf.Max(1f, az1 - az0);
        float s = Mathf.Min((ph - FS(0.05f)) / zr, (pw - FS(0.05f)) / xr);
        var mid = new Vector2(rr.x + rr.width * 0.5f, rr.y + rr.height * 0.5f + FS(0.01f));
        GUI.BeginGroup(rr);
        GUI.BeginGroup(new Rect(rr.width * 0.5f, rr.height * 0.5f + FS(0.01f), 1f, 1f));
        DrawMapLayer(false, c, s, false);
        GUI.EndGroup();
        GUI.EndGroup();

        // the spawn points, the one he has chosen ringed
        var l = Level.Spawns;
        int n = l == null ? 0 : Mathf.Min(l.Count, 8);
        float dot = Mathf.Max(10f, H * 0.020f);
        for (int i = 0; i < n; i++)
        {
            var sp = l[i];
            float px = mid.x + (sp.x - c.x) * s;
            float py = mid.y - (sp.z - c.y) * s;
            bool on = i == deployPick;
            if (on) Fill(new Rect(px - dot * 1.05f, py - dot * 1.05f, dot * 2.1f, dot * 2.1f), new Color(Accent.r, Accent.g, Accent.b, 0.35f));
            Fill(new Rect(px - dot * 0.5f, py - dot * 0.5f, dot, dot), on ? Accent : new Color(0.85f, 0.88f, 0.95f, 0.85f));
            var hit = new Rect(px - dot * 1.6f, py - dot * 1.6f, dot * 3.2f, dot * 3.2f);
            if (Event.current.type == EventType.MouseDown && hit.Contains(ToUi(Event.current.mousePosition)))
            { deployPick = i; PlayUi(); Event.current.Use(); }
        }
        if (n == 0)
            Txt(new Rect(rr.x, rr.yMax - H * 0.05f, rr.width, H * 0.04f), Loc.T("hud.deploy.pick"), sSmall, FS(0.020f), new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleCenter);

        if (ParaBtn(new Rect(W * 0.5f - W * 0.115f, H * 0.815f, W * 0.230f, H * 0.104f), Loc.T("hud.deploy.go"), true, false))
        { PlayUi(); DeployNow(deployPick); }
    }
}
