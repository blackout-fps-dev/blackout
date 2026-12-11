using System.Collections.Generic;
using UnityEngine;

// Sampled sound kit for every cue the game plays by itself: hits, footsteps, bullet impacts by
// surface, brass on the ground, interface clicks, the ambience beds and the health cues.
// Every file lives in Assets/Resources/Audio and is credited in ASSETS_AUDIO.md.
public class Sfx : MonoBehaviour
{
    public static Sfx I;

    AudioSource a, b, c, bedW, bedR, bedC, bedS;   // a: one shots, b: heartbeat, c: ear ring, the bed* ones: ambience
    AudioClip hitBody, hitHead, hitKill, hitKnife, pain, gasp, pickup, reward, streak, reloadC, emptyC, distant;
    AudioClip[] stepHard, stepTile, stepMetal;
    AudioClip[] stepAsphalt, stepDirt, stepSand, stepGravel, stepWood;
    AudioClip[] hitFlesh, hitArmor, ricC, whizzC, glassC, metalHitC, woodBreakC, bodyFallC, breathC;
    AudioClip[] hurtC, deathC, armorC, bodyC, breathC2, whizzC2;   // the Voice set: the player's own takes
    AudioClip[] grenBounce, grenBoom, ric, casing;
    AudioClip grenThrow, impactHard, impactMetal, impactWood, impactDirt, gibs, jumpC, fallC, distantFire;
    AudioClip uiClick, uiBack, uiHover, windBed, roomBed;
    AudioClip[] casingAsphalt, casingMetal, casingWood, doorOpen, doorClose, doorKnock, doorBreak;
    AudioClip[] magOutLong, boltPull, chargeHandle, weaponSwitch, weaponReady, gearC;
    AudioClip cityBed, humBed, battleBed, seaBed;
    AudioClip heartBeat, ring;
    float heartT, ambT, ringT;
    bool heartAlt;
    int lastHard = -1, lastTile = -1, lastMetal = -1;
    bool indoor;

    float Vol { get { return Mathf.Clamp01(FpsSettings.master) * Mathf.Clamp01(FpsSettings.fx); } }

    public static Sfx Ensure(GameObject go)
    {
        if (I != null) return I;
        var s = go.GetComponent<Sfx>(); if (s == null) s = go.AddComponent<Sfx>();
        return s;
    }

    void Awake()
    {
        I = this;
        a = gameObject.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = 0f;
        // one shot per beat now, not a looping clip: the beat is a recording and its rate is the cadence
        b = gameObject.AddComponent<AudioSource>(); b.playOnAwake = false; b.spatialBlend = 0f; b.loop = false;
        c = gameObject.AddComponent<AudioSource>(); c.playOnAwake = false; c.spatialBlend = 0f;
        hitBody = L("hit_body"); hitHead = L("hit_head"); hitKill = L("hit_kill"); hitKnife = L("hit_knife");
        pain = L("pain"); gasp = L("gasp"); pickup = L("pickup"); reward = L("reward"); streak = L("streak");
        reloadC = L("reload"); emptyC = L("empty"); distant = L("distant");
        // three sets of footsteps: steel plate, station concrete, and six takes of street stone
        stepTile = new AudioClip[3]; stepMetal = new AudioClip[3];
        for (int i = 0; i < 3; i++) { stepTile[i] = L("step_tile" + (i + 1)); stepMetal[i] = L("step_metal" + (i + 1)); }
        stepHard = new AudioClip[6];
        for (int i = 0; i < 6; i++)
        {
            var h = R("step_hard" + (i + 1));
            stepHard[i] = h != null ? h : stepTile[i % 3];
        }
        // seven surfaces, three real footfalls each: asphalt, dirt, sand, gravel, tile, metal, wood
        // asphalt gets a fourth take: the street is the surface the player spends the whole match on,
        // and three takes start to repeat themselves inside a few strides. Step() already picks by
        // arr.Length, so a longer array needs nothing else changed.
        stepAsphalt = new AudioClip[4]; stepDirt = new AudioClip[3]; stepSand = new AudioClip[3];
        stepGravel = new AudioClip[3]; stepWood = new AudioClip[3];
        for (int i = 0; i < 3; i++)
        {
            stepAsphalt[i] = L("step_asphalt" + (i + 1));
            stepDirt[i] = L("step_dirt" + (i + 1));
            stepSand[i] = L("step_sand" + (i + 1));
            stepGravel[i] = L("step_gravel" + (i + 1));
            stepWood[i] = L("step_wood" + (i + 1));
        }
        var fsStep = L("fs_step_asphalt");
        if (fsStep != null) stepAsphalt[3] = fsStep;
        // bullet hits, a body hitting the ground, tired breathing, ricochets, the round passing
        // close by, and glass / metal / wood coming apart
        hitFlesh = new AudioClip[3]; hitArmor = new AudioClip[3]; ricC = new AudioClip[3];
        whizzC = new AudioClip[3]; glassC = new AudioClip[3]; metalHitC = new AudioClip[3];
        woodBreakC = new AudioClip[3]; bodyFallC = new AudioClip[2]; breathC = new AudioClip[2];
        for (int i = 0; i < 3; i++)
        {
            hitFlesh[i] = L("impact_flesh" + (i + 1));
            hitArmor[i] = L("impact_armor" + (i + 1));
            ricC[i] = L("ricochet" + (i + 1));
            whizzC[i] = L("whizz" + (i + 1));
            glassC[i] = L("glass_break" + (i + 1));
            metalHitC[i] = L("metal_hit" + (i + 1));
            woodBreakC[i] = L("wood_break" + (i + 1));
        }
        for (int i = 0; i < 2; i++) { bodyFallC[i] = L("body_fall" + (i + 1)); breathC[i] = L("breath_hard" + (i + 1)); }
        // The Voice set, in Audio/Voice: eight takes of the player's own grunt, three long death
        // groans, his breathing, the round landing on his vest and his body hitting the floor. Each
        // take falls back to the kit above when it is missing, so a partial install still plays.
        hurtC = new AudioClip[8]; deathC = new AudioClip[3];
        armorC = new AudioClip[3]; bodyC = new AudioClip[2];
        breathC2 = new AudioClip[2]; whizzC2 = new AudioClip[3];
        for (int i = 0; i < 8; i++) hurtC[i] = L("hurt" + (i + 1));
        for (int i = 0; i < 3; i++) deathC[i] = L("death" + (i + 1));
        for (int i = 0; i < 3; i++) { var v = L("armor" + (i + 1)); armorC[i] = v != null ? v : hitArmor[i]; }
        for (int i = 0; i < 2; i++) { var v = L("bodyfall" + (i + 1)); bodyC[i] = v != null ? v : bodyFallC[i]; }
        for (int i = 0; i < 2; i++) { var v = L("breath" + (i + 1)); breathC2[i] = v != null ? v : breathC[i]; }
        for (int i = 0; i < 3; i++) { var v = L("whizz" + (i + 1)); whizzC2[i] = v != null ? v : whizzC[i]; }
        grenBounce = new AudioClip[2]; ric = new AudioClip[2];
        for (int i = 0; i < 2; i++) { grenBounce[i] = L("gren_bounce" + (i + 1)); ric[i] = L("ric" + (i + 1)); }
        // four grenade takes now. The pool is only as long as the files that are actually in the build,
        // so a take that has not landed yet cannot turn a grenade into silence.
        var gb = new List<AudioClip>();
        for (int i = 1; i <= 4; i++) { var g = L("gren_boom" + i); if (g != null) gb.Add(g); }
        grenBoom = gb.ToArray();
        casing = new AudioClip[3];
        for (int i = 0; i < 3; i++) casing[i] = L("casing" + (i + 1));
        casingAsphalt = new AudioClip[3]; casingMetal = new AudioClip[3]; casingWood = new AudioClip[3];
        for (int i = 0; i < 3; i++)
        {
            casingAsphalt[i] = L("casing_asphalt" + (i + 1));
            casingMetal[i] = L("casing_metal" + (i + 1));
            casingWood[i] = L("casing_wood" + (i + 1));
        }
        doorOpen = new AudioClip[2]; doorClose = new AudioClip[2]; doorKnock = new AudioClip[2]; doorBreak = new AudioClip[2];
        for (int i = 0; i < 2; i++)
        {
            doorOpen[i] = L("door_open" + (i + 1)); doorClose[i] = L("door_close" + (i + 1));
            doorKnock[i] = L("door_knock" + (i + 1)); doorBreak[i] = L("door_break" + (i + 1));
        }
        magOutLong = new AudioClip[2]; boltPull = new AudioClip[2]; chargeHandle = new AudioClip[2];
        weaponSwitch = new AudioClip[3]; weaponReady = new AudioClip[2]; gearC = new AudioClip[3];
        for (int i = 0; i < 2; i++)
        {
            magOutLong[i] = L("magout_long" + (i + 1)); boltPull[i] = L("bolt_pull" + (i + 1));
            chargeHandle[i] = L("charge_handle" + (i + 1)); weaponReady[i] = L("weapon_ready" + (i + 1));
        }
        for (int i = 0; i < 3; i++) { weaponSwitch[i] = L("weapon_switch" + (i + 1)); gearC[i] = L("gear" + (i + 1)); }
        cityBed = R("amb_city"); humBed = R("amb_hum"); battleBed = R("amb_battle"); seaBed = R("amb_sea");
        grenThrow = L("gren_throw"); impactHard = L("impact_hard"); gibs = L("gibs");
        impactMetal = L("impact_metal"); impactWood = L("impact_wood"); impactDirt = L("impact_dirt");
        jumpC = L("jump1"); fallC = L("fall1"); distantFire = L("distant_fire");
        uiClick = L("ui_click"); uiBack = L("ui_back"); uiHover = L("ui_hover");
        windBed = R("amb_wind"); roomBed = R("amb_room");
        bedW = gameObject.AddComponent<AudioSource>(); bedW.playOnAwake = false; bedW.spatialBlend = 0f; bedW.loop = true;
        bedR = gameObject.AddComponent<AudioSource>(); bedR.playOnAwake = false; bedR.spatialBlend = 0f; bedR.loop = true;
        // the street used to be wind and a distant firefight only, which left the long gaps between
        // shots sounding empty. The city bed is the layer that fills them: traffic and a far crowd,
        // held low enough to sit under the wind instead of competing with it.
        bedC = gameObject.AddComponent<AudioSource>(); bedC.playOnAwake = false; bedC.spatialBlend = 0f; bedC.loop = true;
        // the sea is the layer under both of them: the district is a port street, and the surf is what
        // makes the gaps between gunshots a place rather than silence
        bedS = gameObject.AddComponent<AudioSource>(); bedS.playOnAwake = false; bedS.spatialBlend = 0f; bedS.loop = true;
        bedS.clip = seaBed; bedS.volume = 0f;
        if (seaBed != null) bedS.Play();
        bedW.clip = windBed; bedR.clip = roomBed; bedC.clip = cityBed;
        bedW.volume = 0f; bedR.volume = 0f; bedC.volume = 0f;
        if (windBed != null) bedW.Play();
        if (roomBed != null) bedR.Play();
        if (cityBed != null) bedC.Play();
        heartBeat = L("heart_beat"); ring = Ring();
        b.volume = 0f;
    }

    // The pack ships its cues at the root of Audio, while the cues that were already in the project
    // live in Audio/Sfx. One loader looks in both, root first so a new take replaces an old one of the
    // same name, and a cue is never silent just because it sits in the other folder.
    static AudioClip L(string n)
    {
        var c = Resources.Load<AudioClip>("Audio/" + n);
        if (c == null) c = Resources.Load<AudioClip>("Audio/Sfx/" + n);
        if (c == null) c = Resources.Load<AudioClip>("Audio/Voice/" + n);   // the takes added for the player's own voice
        return c;
    }
    static AudioClip R(string n) { return Resources.Load<AudioClip>("Audio/" + n); }

    void Shot(AudioClip c, float v, float pitch)
    {
        if (c == null || a == null) return;
        a.pitch = pitch; a.PlayOneShot(c, Mathf.Clamp01(v) * Vol);
    }

    static int Pick(int n, int last)
    {
        int i = Random.Range(0, n);
        if (n > 1 && i == last) i = (i + 1) % n;
        return i;
    }

    // kind: 0 rifle, 1 headshot, 2 knife, 3 explosive
    public void Hit(int kind, bool lethal)
    {
        float p = Random.Range(0.96f, 1.05f);
        if (lethal) { Shot(hitKill, 0.9f, 1f); if (kind == 1) Shot(reward, 0.35f, 1.15f); BodyFall(); }
        if (kind == 0 && hitFlesh != null && hitFlesh[0] != null) Shot(hitFlesh[Pick(3, -1)], 0.4f, p);
        else if (kind == 1) Shot(hitHead, 0.85f, p);
        else if (kind == 2) Shot(hitKnife, 0.8f, p);
        else Shot(hitBody, 0.75f, p);
    }

    public void Reward(float v) { Shot(reward, v, 1f); }
    public void Streak() { Shot(streak, 0.55f, 1f); }
    public void Pickup() { Shot(pickup, 0.7f, Random.Range(0.97f, 1.04f)); }
    public void Reload() { Shot(reloadC, 0.6f, 1f); }

    // Six takes from Freesound, credited in Resources/SFX_CREDITS.txt and on the credits screen: a
    // rifle shot, a machine gun shot, an explosion, a bullet passing the ear, footsteps on asphalt and
    // a pistol reload. Three of them are CC BY, so the credit is part of using them, not a courtesy.
    AudioClip fsRifle, fsSmg, fsFlyby, fsStepAsphalt, fsPistolReload;
    bool fsTried;
    void LoadFs()
    {
        if (fsTried) return;
        fsTried = true;
        fsRifle = L("fs_gun_rifle"); fsSmg = L("fs_gun_smg");
        fsFlyby = L("fs_bullet_flyby"); fsStepAsphalt = L("fs_step_asphalt"); fsPistolReload = L("fs_pistol_reload");
        int n = 0;
        if (fsRifle != null) n++; if (fsSmg != null) n++;
        if (fsFlyby != null) n++; if (fsStepAsphalt != null) n++; if (fsPistolReload != null) n++;
        Debug.Log("SFX: freesound takes present=" + n + " of 6");
    }
    // the rifle and the SMG use the new takes when they are in the build; every other weapon keeps
    // the sound it already had
    public AudioClip FsGun(int w)
    {
        LoadFs();
        return w == 0 ? fsRifle : w == 2 ? fsSmg : null;
    }
    public void PlayRaw(AudioClip c, float v) { if (c != null) Shot(c, v, Random.Range(0.97f, 1.03f)); }
    public void FsPistolReload() { LoadFs(); Shot(fsPistolReload, 0.7f, 1f); }
    public void FsStep() { LoadFs(); Shot(fsStepAsphalt, 0.32f, Random.Range(0.94f, 1.08f)); }

    // The TT-33 package's own five sounds, played on the cues its timings.csv names. Kept apart from
    // the shared reload set above so the rifle's cues are not recoloured by the pistol's.
    AudioClip tt33Fire, tt33MagOut, tt33MagIn, tt33SlideBack, tt33SlideFwd;
    public void Tt33(string cue)
    {
        if (tt33Fire == null) { tt33Fire = L("tt33_fire"); tt33MagOut = L("tt33_mag_out"); tt33MagIn = L("tt33_mag_in"); tt33SlideBack = L("tt33_slide_back"); tt33SlideFwd = L("tt33_slide_forward"); }
        if (cue == "fire") Shot(tt33Fire, 0.85f, Random.Range(0.97f, 1.03f));
        else if (cue == "mag_out") Shot(tt33MagOut, 0.70f, 1f);
        else if (cue == "mag_in") Shot(tt33MagIn, 0.72f, 1f);
        else if (cue == "slide_back") Shot(tt33SlideBack, 0.65f, 1f);
        else if (cue == "slide_forward") Shot(tt33SlideFwd, 0.70f, 1f);
    }
    public void Dry() { Shot(emptyC, 0.6f, 1f); }

    public void GrenadeThrow() { Shot(grenThrow, 0.6f, Random.Range(0.96f, 1.04f)); }
    public void GrenadeBounce() { Shot(grenBounce[Pick(grenBounce.Length, -1)], 0.45f, Random.Range(0.9f, 1.12f)); }
    public void GrenadeBoom()
    {
        // No freesound branch. It used to take six blasts in ten away from the real takes and play one of
        // the six old Freesound takes instead, so swapping gren_boom alone would have left most grenades
        // sounding like the old set.
        if (grenBoom == null || grenBoom.Length == 0) return;
        Shot(grenBoom[Pick(grenBoom.Length, -1)], 1.0f, Random.Range(0.94f, 1.06f));
    }
    public void Ricochet()
    {
        var r = (ricC != null && ricC.Length > 0 && ricC[0] != null) ? ricC : ric;
        if (r != null && r.Length > 0) Shot(r[Pick(r.Length, -1)], 0.34f, Random.Range(0.9f, 1.12f));
    }

    // 0 concrete, 1 metal, 2 wood, 3 dirt: the surface the bullet hit picks the cue
    public void Impact(int surface)
    {
        AudioClip c = surface == 1 ? impactMetal : surface == 2 ? impactWood : surface == 3 ? impactDirt : impactHard;
        if (c == null) c = impactHard;
        Shot(c, surface == 3 ? 0.5f : 0.62f, Random.Range(0.92f, 1.08f));
    }
    public void ImpactHard() { Impact(0); }

    // brass leaving the ejection port and landing on the ground
    public void Casing() { if (casing != null && casing.Length > 0) Shot(casing[Pick(casing.Length, -1)], 0.34f, Random.Range(0.9f, 1.16f)); }

    // 0 asphalt, 1 metal, 2 wood: brass landing on whatever is under the player
    public void Casing(int surface)
    {
        var arr = surface == 1 ? casingMetal : surface == 2 ? casingWood : casingAsphalt;
        if (arr == null || arr.Length == 0 || arr[0] == null) { Casing(); return; }
        Shot(arr[Pick(arr.Length, -1)], 0.34f, Random.Range(0.9f, 1.16f));
    }

    // 0 open, 1 close, 2 knock, 3 break
    public void Door(int kind, float v)
    {
        var arr = kind == 1 ? doorClose : kind == 2 ? doorKnock : kind == 3 ? doorBreak : doorOpen;
        if (arr == null || arr.Length == 0 || arr[0] == null) return;
        Shot(arr[Pick(arr.Length, -1)], v, Random.Range(0.93f, 1.07f));
    }

    // 0 magazine out, 1 magazine in, 2 bolt, 3 charging handle: the long reload foley
    public void ReloadStage(int stage)
    {
        if (stage == 0) { var x = magOutLong; if (x != null && x[0] != null) Shot(x[Pick(x.Length, -1)], 0.6f, Random.Range(0.96f, 1.05f)); return; }
        if (stage == 1) { Shot(L("magin"), 0.6f, Random.Range(0.95f, 1.06f)); return; }
        if (stage == 2) { var x = boltPull; if (x != null && x[0] != null) Shot(x[Pick(x.Length, -1)], 0.6f, Random.Range(0.96f, 1.05f)); return; }
        var y = chargeHandle; if (y != null && y[0] != null) Shot(y[Pick(y.Length, -1)], 0.6f, Random.Range(0.96f, 1.05f));
    }

    // The same foley, routed by weapon. No new recordings: a pistol has a slide, a shotgun has a
    // pump, a sniper has a bolt and the magazine-fed guns have a magazine, so the difference is which
    // of the existing takes plays, how loud and how high it sits.
    //   0 RIFLE, 1 PISTOL, 2 SMG, 3 SHOTGUN, 4 KNIFE, 5 SNIPER, 6 LMG
    public void ReloadStage(int stage, int weapon)
    {
        if (weapon == 3)
        {
            // no magazine to change: the pump is the whole reload, softer while the shells go in
            var p = chargeHandle;
            if (p != null && p[0] != null) Shot(p[Pick(p.Length, -1)], stage <= 1 ? 0.34f : 0.6f, Random.Range(0.86f, 0.93f));
            return;
        }
        if (weapon == 1)
        {
            // pistol: magazine out, magazine in, then the slide going home
            if (stage == 0) { var x = magOutLong; if (x != null && x[0] != null) Shot(x[Pick(x.Length, -1)], 0.5f, Random.Range(1.05f, 1.12f)); return; }
            if (stage == 1) { Shot(L("magin"), 0.5f, Random.Range(1.04f, 1.12f)); return; }
            var sl = chargeHandle;
            if (sl != null && sl[0] != null) Shot(sl[Pick(sl.Length, -1)], 0.55f, Random.Range(1.10f, 1.18f));
            return;
        }
        if (weapon == 5 && stage >= 2)
        {
            // sniper: a bolt, not a charging handle
            var b = boltPull;
            if (b != null && b[0] != null) Shot(b[Pick(b.Length, -1)], 0.6f, Random.Range(0.98f, 1.04f));
            return;
        }
        ReloadStage(stage);
    }

    public void WeaponSwitch() { if (weaponSwitch != null && weaponSwitch[0] != null) Shot(weaponSwitch[Pick(weaponSwitch.Length, -1)], 0.5f, Random.Range(0.95f, 1.07f)); }
    public void WeaponReady() { if (weaponReady != null && weaponReady[0] != null) Shot(weaponReady[Pick(weaponReady.Length, -1)], 0.5f, Random.Range(0.96f, 1.05f)); }
    public void Gear() { if (gearC != null && gearC[0] != null) Shot(gearC[Pick(gearC.Length, -1)], 0.35f, Random.Range(0.92f, 1.1f)); }

    // 0 wind (street), 1 room tone (indoor), 2 city, 3 electric hum, 4 distant battle
    public void SetBed(int which)
    {
        AudioClip c = which == 1 ? roomBed : which == 2 ? cityBed : which == 3 ? humBed : which == 4 ? battleBed : windBed;
        if (c == null) return;
        if (which == 1) { bedR.clip = c; if (!bedR.isPlaying) bedR.Play(); }
        else { bedW.clip = c; if (!bedW.isPlaying) bedW.Play(); }
    }

    // interface: real clicks instead of generated tones
    // the caller asks first and keeps its own tone when this is false: a pack that names a cue it
    // does not ship should cost a sound, not every click in the interface
    public bool HasClick { get { return uiClick != null; } }
    public void Click() { Shot(uiClick, 0.85f, 1f); }
    public void Back() { Shot(uiBack != null ? uiBack : uiClick, 0.8f, 1f); }
    public void Hover() { Shot(uiHover != null ? uiHover : uiClick, 0.5f, 1f); }

    public void Gibs() { Shot(gibs, 0.6f, Random.Range(0.95f, 1.05f)); }
    public void Jump() { Shot(jumpC, 0.45f, Random.Range(0.96f, 1.05f)); }
    public void Land() { Shot(fallC, 0.5f, Random.Range(0.94f, 1.06f)); }

    // The player's own grunt. Eight takes when the Voice set is installed, so a firefight does not
    // sound like one man saying the same syllable over and over, and the pitch drops as he does.
    public void Pain(float health)
    {
        float p = Random.Range(0.93f, 1.06f) * Mathf.Lerp(0.90f, 1.02f, Mathf.Clamp01(health / 100f));
        if (hurtC != null && hurtC[0] != null) Shot(hurtC[Pick(hurtC.Length, -1)], 0.85f, p);
        else Shot(health < 30f ? gasp : pain, 0.75f, p);
    }

    // The long one, once, when the player goes down and before his body reaches the floor.
    public void DeathGroan()
    {
        if (deathC != null && deathC[0] != null) Shot(deathC[Pick(deathC.Length, -1)], 0.9f, Random.Range(0.95f, 1.04f));
        else Pain(0f);
    }

    // the map tells us whether the player is under the street, so the bed can change with it
    // One line of state and the bed follows it: wind outside, room tone under a roof. FpsGame already
    // calls this with every footstep, so the bed changes the first time the player walks through a
    // doorway, and only when the answer actually flips.
    public void SetIndoor(bool under)
    {
        if (indoor == under) return;
        indoor = under;
        SetBed(under ? 1 : 0);
    }
    // read by FpsGame: under a roof the weapon plays its room-tail take
    public bool Indoors { get { return indoor; } }

    // surface: 0 asphalt, 1 dirt, 2 sand, 3 gravel, 4 tile, 5 metal, 6 wood
    public void Step(int surface, float v)
    {
        AudioClip[] arr = surface == 1 ? stepDirt : surface == 2 ? stepSand : surface == 3 ? stepGravel
                        : surface == 4 ? stepTile : surface == 5 ? stepMetal : surface == 6 ? stepWood : stepAsphalt;
        if (arr == null || arr.Length == 0 || arr[0] == null) { Step(surface == 5, v); return; }
        int i = Random.Range(0, arr.Length);
        if (surface == 5) { if (i == lastMetal) i = (i + 1) % arr.Length; lastMetal = i; }
        else if (surface == 4) { if (i == lastTile) i = (i + 1) % arr.Length; lastTile = i; }
        else { if (i == lastHard) i = (i + 1) % arr.Length; lastHard = i; }
        Shot(arr[i], v, Random.Range(0.93f, 1.07f));
    }
    public void Whizz()
    {
        LoadFs();
        if (fsFlyby != null && Random.value < 0.5f) { Shot(fsFlyby, 0.62f, Random.Range(0.95f, 1.08f)); return; }
        var v = whizzC2 != null && whizzC2[0] != null ? whizzC2 : whizzC;
        if (v != null && v[0] != null) Shot(v[Pick(v.Length, -1)], 0.62f, Random.Range(0.95f, 1.08f));
    }
    public void BodyFall() { var v = bodyC != null && bodyC[0] != null ? bodyC : bodyFallC; if (v != null && v[0] != null) Shot(v[Pick(v.Length, -1)], 0.8f, Random.Range(0.94f, 1.05f)); }
    public void HitArmor() { var v = armorC != null && armorC[0] != null ? armorC : hitArmor; if (v != null && v[0] != null) Shot(v[Pick(v.Length, -1)], 0.85f, Random.Range(0.95f, 1.06f)); }
    public void GlassBreak() { if (glassC != null && glassC[0] != null) Shot(glassC[Pick(3, -1)], 0.7f, Random.Range(0.93f, 1.07f)); }
    public void MetalHit() { if (metalHitC != null && metalHitC[0] != null) Shot(metalHitC[Pick(3, -1)], 0.6f, Random.Range(0.92f, 1.08f)); }
    public void WoodBreak() { if (woodBreakC != null && woodBreakC[0] != null) Shot(woodBreakC[Pick(3, -1)], 0.65f, Random.Range(0.93f, 1.07f)); }
    public void Breath() { var v = breathC2 != null && breathC2[0] != null ? breathC2 : breathC; if (v != null && v[0] != null) Shot(v[Pick(v.Length, -1)], 0.42f, Random.Range(0.97f, 1.03f)); }
    public void Step(bool metal, float v)
    {
        float p = Random.Range(0.93f, 1.07f);
        if (metal && stepMetal.Length > 0) { lastMetal = Pick(stepMetal.Length, lastMetal); Shot(stepMetal[lastMetal], v, p); return; }
        if (!metal && stepHard.Length > 0) { lastHard = Pick(stepHard.Length, lastHard); Shot(stepHard[lastHard], v, p); return; }
        if (stepTile.Length > 0) { lastTile = Pick(stepTile.Length, lastTile); Shot(stepTile[lastTile], v, p); }
    }

    // a grenade close enough to hurt also leaves the ears ringing
    public void Blast(Vector3 at, Vector3 from, float dist)
    {
        if (dist > 16f) return;
        ringT = 3.2f;
        b.volume = 0f;
        heartT = 0f;
    }

    // health 0..1: the heart speeds up as it drops, and the breathing picks up with it.
    // THE BEAT IS A RECORDING NOW. It used to be two 52 Hz sine thumps generated here, and 52 Hz is
    // below what a phone speaker can reproduce, so he never once heard it in the game. The recording
    // is one lub-dub cycle (0.477 s) played as a one-shot on a cadence, and the cadence is the rate:
    // 62 bpm at half health, 105 bpm at a tenth, nothing above half. 105 bpm is 0.571 s between
    // beats, so the clip always finishes before the next one starts.
    public void Vitals(float health, bool alive)
    {
        float dt = Time.deltaTime;
        if (!alive) { b.volume = 0f; heartT = 0f; return; }
        if (ringT > 0f) { ringT -= dt; b.volume = 0f; return; }
        float h = Mathf.Clamp01(health);
        float bpm = h >= 0.5f ? 62f : Mathf.Lerp(105f, 62f, Mathf.InverseLerp(0.1f, 0.5f, h));
        float want = 60f / bpm;                                            // seconds per beat
        float vol = h >= 0.5f ? 0f : Mathf.Lerp(0.32f, 0.20f, Mathf.InverseLerp(0.1f, 0.5f, h));
        // above half health the beat fades out over a second and a half instead of cutting, and the
        // fade needs no timer of its own: the source volume is the ramp, and because each beat is a
        // one-shot at volume 1 the last one finishes at whatever level the source had - no click
        b.volume = Mathf.MoveTowards(b.volume, vol * Vol, (Vol / 1.5f) * dt);
        if (vol <= 0f && b.volume <= 0.001f) { heartT = 0f; return; }
        heartT -= dt;
        if (heartT > 0f) return;
        heartT = want;
        if (heartBeat != null) b.PlayOneShot(heartBeat, 1f);
        // the gasp lands on every second beat, not every beat: at 105 bpm it machine-guns otherwise
        heartAlt = !heartAlt;
        if (heartAlt) Shot(h < 0.25f ? gasp : pain, 0.22f, Random.Range(0.95f, 1.05f));
    }

    // far away firefight so the street never sounds empty
    public void Ambience()
    {
        if (distantFire != null) distant = distantFire;
        if (distant == null || a == null) return;
        ambT -= Time.deltaTime;
        if (ambT > 0f) return;
        ambT = Random.Range(4.5f, 11f);
        Shot(distant, Random.Range(0.05f, 0.14f), Random.Range(0.7f, 0.95f));
    }

    void Update()
    {
        if (ringT > 0f)
        {
            if (c != null && !c.isPlaying && ring != null) { c.pitch = 1f; c.PlayOneShot(ring, 0.5f * Vol); }
            ringT -= Time.deltaTime;
        }
        // the bed follows the player: wind on the street, a room tone under it
        float dt = Time.unscaledDeltaTime;
        if (bedW != null) bedW.volume = Mathf.MoveTowards(bedW.volume, (indoor ? 0f : 0.15f) * Vol, dt * 0.4f);
        if (bedR != null) bedR.volume = Mathf.MoveTowards(bedR.volume, (indoor ? 0.26f : 0f) * Vol, dt * 0.4f);
        if (bedC != null) bedC.volume = Mathf.MoveTowards(bedC.volume, (indoor ? 0.06f : 0.11f) * Vol, dt * 0.3f);
        if (bedS != null) bedS.volume = Mathf.MoveTowards(bedS.volume, (indoor ? 0.02f : 0.13f) * Vol, dt * 0.25f);
    }

    // 3.7 kHz tone that fades out over three seconds
    static AudioClip Ring()
    {
        int n = (int)(44100 * 3.4f); var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / 44100f, fade = Mathf.Pow(1f - t / 3.4f, 1.6f);
            d[i] = (Mathf.Sin(2f * Mathf.PI * 3700f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 3840f * t) * 0.4f) * fade * 0.5f;
        }
        var c = AudioClip.Create("ring", n, 1, 44100, false); c.SetData(d, 0); return c;
    }
}
