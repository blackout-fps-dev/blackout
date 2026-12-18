using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Video;

// First-person shooter skeleton. Everything is built from code at startup so the
// scene only needs this one component. Touch controls for a phone:
//   left side  : move stick
//   right side : drag to look
//   buttons    : FIRE, JUMP, RELOAD
// partial: the front end (Frontend.cs) and the intro (IntroSeq.cs) are separate files that extend this
// class. Taking another line's FpsGame.cs wholesale dropped this keyword and the two state values below,
// which left the front end unable to compile at all.
public partial class FpsGame : MonoBehaviour
{
    // Dev overlays are off in a player-facing build: the version banner, the fps counter and the
    // "this phone holds about N fps" advisory were all drawing over the game. Flip this to see them.
    public static bool DevHud = false;
    public const string Version = "FPS v6 squads+grenades+destruction | metro reference prototype | NOT FOR DISTRIBUTION";

    // ---- player ----
    CharacterController cc;
    Transform cam, camRig, weapon, muzzle;
    Tt33Rig tt33;   // the pistol's own view model and arms, built the first time the pistol is drawn
    Light muzzleLight; PostFX post;
    // the unified grip rig: when the CC-BY hands model loads it becomes the viewmodel, and the capture
    // pass drives it one grip and one size at a time so a single build answers those questions
    // the same reason the rig has its own: a HANDS line that only reaches Debug.Log never reaches us
    static void HLog(string s) { Debug.Log(s); BlackoutDiag.FileNote(s); }

    // a full path down from the scene root, so a renderer left on is named rather than guessed at
    static string TPath(Transform t)
    {
        if (t == null) return "-";
        var s2 = t.name;
        while (t.parent != null) { t = t.parent; s2 = t.name + "/" + s2; }
        return s2;
    }
    HandsRig handsRig; FPArmsRig fpArms; PackViewmodel packVm; AcrViewmodel acrVm; int handsGripOverride = -1; bool rigInUse, handsStateLogged; int rigLogSig = -1;
    Renderer[] wpnRend; bool modelRifleOn;
    float yaw, pitch, velY, recoil, recoilVis, flashT, fireCd, reloadT;
    // the jump arc lives in one place: how high the jump goes, and how hard gravity pulls.
    // launch speed is derived from the two, so raising gravity makes the jump snappier without
    // making it shorter. 1.07 m is the arc we already shipped (6.2 m/s against 18 m/s2).
    // the jump height is a feel value now: the switch in the settings moves it with everything else
    static float JumpHeight { get { return FeelConfig.JumpHeight; } }
    const float Gravity = FeelConfig.Gravity;
    int ammo = 30, mag = 30, reserve = 120;
    float health = 100f, hurtT, damageCd;
    // how hard the last hit was (0..1) and how long its flash was set to last, so the screen effect
    // can be as strong as the hit and fade over its own length instead of one fixed value
    float hurtAmt, hurtDur;
    // which way the last hit came from, for the direction indicator: 0 is straight ahead, +90 is right
    float hitDirDeg, hitDirT, regenDelay;
    float whizzT;   // last time a round cracked past the player, so a burst does not stack into a buzz
    // grenade throw: 0 means no throw in progress, otherwise counts down through the wind-up
    float throwT; const float ThrowDur = 0.62f; Vector3 throwFrom; bool throwPin;
    int kills;
    bool dead; float deadT;

    // ---- touch ----
    int moveFinger = -1, lookFinger = -1;
    Vector2 moveOrigin, moveVec, lookLast;
    bool fireHeld, jumpPressed, reloadPressed;

    // ---- enemies ----
    enum AIState { Advance, Cover, Flank, Suppress, Retreat, Grenade, Alert, Escort }
    class Enemy { public Animator anim; public float maxHp = 100f; public float firedAt = -99f; public float footFix = 0.7f; public Transform t; public float hp; public float cd; public Renderer[] rs; public float flash; public Vector3 home; public bool indoor; public bool alert; public float repath, shootCd = 1.5f; public int target = -1; public float gy; public float gunT; public float stepAcc; public Human h; public CapsuleCollider col; public SphereCollider hcol; public float deadT; public Vector3 lastPos; public int team; public AudioSource src; public float voiceCd; public int allySlot = -1; public float engagedAt; public float suppT;
        // the commander's order budget, per man: a man who keeps doing the same thing must not keep
        // saying it, and these three carry the two transitions an order is raised on
        public float orderT; public bool wasMove, wasFar;
        // the wedge hangs off this anchor, and it only moves when the player has gone somewhere
        public Vector3 followAnchor; public float followYaw;
        // the last enemy this man called out, so one enemy is called once and not every frame
        public Enemy contactOn;
        // the street police: an ally with a post. He stands there until a shot is fired close enough
        // to hear, runs at it, and goes back when the street is quiet again.
        public bool police; public Vector3 postPos; public float policeCalm;
        // THE SQUAD'S LOADOUT. Which weapon is in his hands, what is in each of them, when the one in
        // his hands is ready, and the grenades he carries. Enemies leave all of this alone: their
        // weapon comes from their class, and they never choose.
        public int aw, awPrimary, nades; public float awDraw, awReload; public int[] awMag, awRes;
        // which pack model is on his gun right now, so a model that arrives later can replace it once
        public string gunModelFor;
        public float woundT;
        // how long he has held an open sight line on the player, so he looks before he shoots
        public float openT;
        public bool downed, dragging, squadGone; public float downT, reviveProg;
        // A MAN WAITING IN A FLAT. post is the spot inside the room he holds, postFace the doorway he
        // watches, and the flags are the whole of his state: engaged means the flat is a fight now,
        // out means he has been pushed out of it and belongs to the street machine again.
        public Vector3 post, postFace; public bool guardEngaged, indoorOut; public int doorSeen; public float guardSayT, guardPoll;
        // when a round last landed on him, so the flat guard wakes when he is shot at in his room
        public float shotAtT = -99f;
        public float cur; public AIState st; public float stT, think, nadeCd, lastSeen; public Vector3 cover, lastKnown; public int flankSide; public int cls; public float spd = 3.4f; public string role = "RIFLEMAN"; public bool snap; public int navTo = -1;
        // perception: how sure he is that somebody is out there, where the last sound came from and
        // how loud it was. aware is the one number the rest of the AI reads: 0 is nothing at all, 1
        // is looking straight at you. hips and baseVisY are for putting the model on the floor.
        public float aware; public Vector3 hearPos; public float hearT = -99f, hearLoud; public Transform hips; public float baseVisY; public float footDelta;
        // a man who walks to a noise and finds nothing there sweeps the ground around it before
        // he gives up: where he is sweeping to, and how many sweeps he has spent
        public Vector3 sweepTo; public int sweep;
        // when he last told his mates where the player is, so the same pair of eyes does not
        // re-broadcast the same body every frame
        public float sharedT;
        // how long he is still reacting to a mate going down in front of him
        public float rageT;
        // the round that just landed on him: how long he is still rocking from it, which way it
        // pushed him in his own space, and how far he leans and twists
        public float flinchT = 99f, flinchDur = 0.28f, flinchPitch, flinchRoll; public Vector3 flinchLocal;
        // the beat between seeing you and pulling the trigger. Without it a squad that spots you at
        // the same moment puts six rounds in you on the same frame, which reads as a machine.
        public float react;
        // fire discipline: a magazine, a burst counter, the pause between bursts and the reload. A
        // soldier who never reloads and never stops firing is the machine gun he can hear coming.
        public int mag, burst; public float reloadT, burstGap;
        // how long he has been waiting for his turn on the trigger while a mate fires
        public float holdFire;
        // capture only: pin one of the seven soldier clips on him so a frame can say which clip is
        // which pose instead of guessing at it
        public int holdClip = -1; public float holdSetT;
        // cover: what made him look for it, and the step sideways round its edge to shoot from
        public bool wantCover; public Vector3 hitFrom, peek;
        // three kinds of soldier stand on the same field: a normal man, a fast one who carries
        // less and comes at you, and an armoured one who soaks a burst and keeps walking. kind is
        // what he is, cls is what he is holding.
        public int kind; public float dmgTake = 1f;
        // TEMPERAMENT: 0 is a pusher, 1 is careful. It is picked at spawn and never changes, so the
        // squad has two characters in it for the whole round instead of one mood for everybody.
        public int temper;
        // where his head is pointed, which is not always where his body is
        public Vector3 lookAt;
        // the fit is measured twice: once at spawn, which is the model as it was loaded, and once a
        // third of a second in, which is the model as the clip leaves it. The two are not the same.
        public float poseAge; public bool poseFixed; public float bindHip, bindHead;
        // straight-line blocked: the direction he slides along the wall with and how long it stays
        // valid, so he does not re-probe and twitch between two sides every frame
        public Vector3 steer; public float steerT; public float stuckT;
        // a base of fire that stands still is a target. He fires from A, walks to B while his mate
        // moves, and fires again from there, so the man covering you is a man you can see moving.
        public Vector3 supA, supB; public bool supToB;
        // buddy pair: who he is paired with in his squad, and whether he is the one with the
        // trigger this couple of seconds or the one who runs while his partner fires
        public int pair; public bool pairShooter; public bool hunted;
        // which half of his pair he is, fixed at spawn. The pair number and this never change; only
        // which of the two holds the trigger does.
        public int pairIdx;
        // has he already put a round at the player since he last lost him: the first one is a warning
        public bool engaged;
        // the beat at the edge of cover: he stands still, aims, and only then fires
        public float aimT; public bool aimed;
        // perception is time sliced: canSee is what the last slice saw, and senseT is when the next
        // slice runs. A squad of twelve then costs a couple of rays a frame instead of twelve.
        public bool canSee; public float senseT; public Vector3 senseTp;
        // how long until he next checks whether he is crossing open ground
        public float coverT;
        // DEPLOYMENT: whether he is on the field at all, when he is allowed to come on, and which
        // slot of the roster he is. A man who is off the field is waiting in the reserve, not dead.
        public bool deployed; public float deployAt; public int slot; }
    readonly List<Enemy> enemies = new List<Enemy>();
    // how often the straight line to a goal was blocked, how often a side worked instead, and the
    // side angles that are tried. Numbers in the build log instead of "they look frozen".
    static int aiBlocked, aiSteer, aiStepLog;
    static readonly float[] SteerAngles = { 45f, -45f, 90f, -90f };
    const int TeamPlayer = 0, TeamRival = 1;   // 0 = metro squad (player's side), 1 = street squad
    // Two teams, one field, and the player is a member of team 0: a round from a man's own side does
    // nothing while this is off. One switch, because a squad that shoots itself is a bug and a squad
    // that does not is a rule, and the difference should not be buried in three separate hit paths.
    public static readonly bool FriendlyFire = false;
    // He asked for the yard in daylight and for the soldiers to stop talking. Both are one switch so
    // either can be put back without hunting through the file.
    public static readonly bool DayLight = true;
    const bool SquadVoiceOn = true;
    // how many soldiers a side has. This is the single most expensive thing on a phone, so it is
    // what the quality preset scales: 3 a side on the lowest, 6 on ultra. Set from FpsSettings.preset
    // before the squad is spawned.
    static int PerTeam = 4;
    static int EnemyCount { get { return PerTeam * 2; } }
    // ---------------------------------------------------------------- deployment
    // Mohammed: "الموديلات بتترسبن كلهم مرة واحدة انا عايزها زي باتل فيلد". Everything here is about
    // not putting a whole squad on the field in one frame. A side keeps part of its roster in reserve,
    // men come on one at a time with a gap between them, they pick a spot that is not in the player's
    // face and not on top of a mate, and a man who dies leaves the field and waits his turn instead of
    // counting down his own timer to the same moment as everybody else.
    // The whole squad stands on the field: his words, «خلي الأعداء اعدادها زي باتل فيلد و واقعيه». No
    // reserve, no queue filling a slot - every man of the side is out there from the first seconds, and
    // the deploy code below only decides where a man comes back after he dies. It follows the preset
    // instead of being a number of its own, so four a side at the normal preset and seven on ultra.
    static int DeployCap { get { return Mathf.Max(1, PerTeam); } }
    const float DeployGap = 0.75f;      // seconds between two men of the same side coming on
    const float DeployFirst = 0.45f;    // the first man of a match, so the field is not empty at frame 0
    const float DeadLinger = 3.0f;      // how long the body stays where it fell before he leaves the field
    const float ReinforceBeat = 1.8f;   // a kill leaves a gap before that side puts the next man on
    const float ReinforceDelay = 4.5f;  // the earliest a dead man can be back
    const float ReinforceJitter = 3.5f; // and how much later than that he actually is
    // when each side is next allowed to put a man on, and when its last man arrived, so a group that
    // arrives after a quiet gap counts as a new wave instead of more of the last one
    readonly float[] teamDeployT = new float[2], teamLastIn = new float[2];
    // Where each side's last man actually came on, so the next one does not walk out of the same place.
    // Consecutive arrivals used to reuse one anchor: the candidate index stepped by four, and with a pool
    // of four that is the same anchor twelve times over, which is why men kept appearing in one spot.
    readonly int[] lastAnchor = new int[2] { -1, -1 };
    readonly Vector3[] lastDeployPos = new Vector3[2];
    static int SquadFor(int preset)
    {
        // HIS DECISION, Dec 13: a stable thirty with six men who think beats twenty that do not and a
        // game that stutters. The field is two teams of this plus the police, so three a side is eight
        // men and two a side is six. It goes up only when the frame rate holds, which is a measurement,
        // not a hope: the PERF lines carry the men count next to the frame rate.
        if (preset <= 1) return 2;   // six on the field
        return 3;                    // eight on the field
    }
    readonly int[] teamKills = new int[2];
    readonly int[] teamDown = new int[2];      // men lost since the squad last reformed
    readonly float[] regroupT = new float[2];  // when the survivors are allowed to push again
    // buddy pairs: when the two roles in a pair swap, and which way round they are now
    readonly float[] pairSwapT = new float[2];
    readonly bool[] pairFlip = new bool[2];
    static int pairLogs;
    readonly float[] squadNext = new float[2];
    readonly AIState[] squadOrder = new AIState[2];
    readonly float[] squadWave = new float[2];
    AudioClip[] voicePain, voiceShout, voiceDeath;

    // ---- fx ----
    class Tracer { public LineRenderer lr; public float life; }
    // A flat billboard carrying the radial glow texture: muzzle flash, impact spark, smoke.
    // Nothing round ever flies through the air, so a shot cannot fill the screen with spheres.
    class Glow { public Transform t; public Material m; public float life, max, s0, s1; public Color c; }
    readonly List<Tracer> tracers = new List<Tracer>();
    readonly List<Glow> glows = new List<Glow>();
    Transform flashQuad;
    Transform handR, handL; Light vmLight;
    // the sketchfab pair carries its own materials and was lit correctly in the capture pass, so the fill
    // light that exists for the old weapon is not created when that pair owns the frame
    bool skVmOwnsFrame;
    // The on-screen size he was promised stays constant. Measured in pixels off the camera projection at
    // three moments - at the hip, down the sights, and halfway through a reload - and printed on the
    // overlay, because "it still grows" is a number and this is where it gets written down.
    Vector2 pxHip, pxAds, pxMid;
    bool pxHipOk, pxAdsOk, pxMidOk;
    float pxAxisHip = -1f, pxAxisAds = -1f, pxAxisMid = -1f;
    int pxLogSig;

    // ---- first person arms
    // CC0 WRAD arms: a real rigged pair of arms with finger bones, posed every frame by a two bone
    // IK so the hands sit ON the weapon instead of being primitives parked beside it. The primitive
    // gloves below stay in the file as the fallback if the model is ever missing from the build.
    Transform armRoot, armClavR, armBicepR, armForeR, armWristR, armClavL, armBicepL, armForeL, armWristL;
    readonly List<Transform> fingersR = new List<Transform>(), fingersL = new List<Transform>();
    readonly List<Quaternion> fingerRestR = new List<Quaternion>(), fingerRestL = new List<Quaternion>();
    bool armsReady;
    // tunables: where each shoulder sits in camera space, where each elbow is pushed, how big the
    // arms are, how hard the fingers curl and which way the palm faces on each hand
    Vector3 armBicepCamR = new Vector3(0.13f, -0.22f, 0.06f), armBicepCamL = new Vector3(-0.11f, -0.24f, 0.28f);
    Vector3 armPoleCamR = new Vector3(0.46f, -0.62f, -0.24f), armPoleCamL = new Vector3(-0.46f, -0.58f, -0.20f);
    Vector3 armWristOffR = new Vector3(0.015f, -0.010f, -0.045f), armWristOffL = new Vector3(-0.010f, -0.020f, -0.035f);
    Vector3 armHandEulR = Vector3.zero, armHandEulL = Vector3.zero;
    float armScale = 1f, armCurl = 1f, armCurlSignR = 1f, armCurlSignL = -1f;
    bool armRaw;
    // the CC0 template arms: a finished first person viewmodel with its own idle animation, parked in
    // front of the camera at a fixed offset instead of being solved with IK every frame
    bool armsAnim;
    Animator armsAnimator; string armsState = "idle"; float armsT, shootLen = 0.35f, reloadLen = 1.2f;
    Vector3 armAnimPos = new Vector3(0.02f, -0.18f, 0.42f), armAnimEul = Vector3.zero;
    float armAnimScale = 1f;
    bool armHandAuthored;
    Vector3 armBaseScale = Vector3.one;
    int armCurlAxis;

    Material matGrey, matDark, matCrate, matRed, matSkin, matGun, matFx, matTracer, matSmoke;
    Texture2D texGlow; Mesh quadMesh;
    Texture2D white;
    string error;
    float fpsSmooth = 60f;
    bool ptOn; float ptT, ptSum, ptMin; int ptN;
    GUIStyle sBig, sMid, sSmall;

    // The boot used to be one synchronous call: from the first frame until the level, the lighting,
    // the navigation and the squad were all built, nothing repainted. On his phone that is 5.7 seconds
    // of a frozen logo screen with a bar that never moves, which is what he timed. It is an iterator
    // now, one frame between stages, so the screen keeps drawing and names the stage it is on. The
    // try/catch has to live out here: C# refuses yield inside a try that has a catch.
    IEnumerator Start()
    {
        LockLandscape();
        ShowBootScreen();
        yield return null; yield return null;
        // the loading screen and the state now agree: the probe used to read Title while the loading
        // screen was on the screen, because Title was the default and nothing had set it yet
        state = St.Splash;
        Debug.Log("VERSION: " + Application.version + "  build " + FrontVersion);
        var it = BootSteps();
        while (true)
        {
            bool more;
            try { more = it.MoveNext(); }
            catch (Exception e) { error = e.ToString(); Debug.LogError("FPSBOOT: " + e); break; }
            if (!more) break;
            yield return it.Current;
        }
        booting = false;
        if (loadScreen != null) { loadScreen.Hide(); loadScreen = null; }
        Debug.Log("BOOT: finished at " + Time.realtimeSinceStartup.ToString("F1") + "s");
    }

    // A fullscreen game should own the screen: the clock, the battery and the gesture bar were drawn
    // over the menu. IMMERSIVE_STICKY hides them and brings them back on a swipe from the edge, which
    // is what every phone game does. Every call is wrapped: a device that refuses this still starts.
    void Immersive()
    {
        try { Screen.fullScreen = true; } catch (Exception e) { Debug.LogWarning("FULLSCREEN: " + e.Message); }
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var window = activity.Call<AndroidJavaObject>("getWindow"))
            using (var decor = window.Call<AndroidJavaObject>("getDecorView"))
            {
                // LAYOUT_STABLE | LAYOUT_HIDE_NAVIGATION | LAYOUT_FULLSCREEN | HIDE_NAVIGATION |
                // FULLSCREEN | IMMERSIVE_STICKY
                decor.Call("setSystemUiVisibility", 0x100 | 0x200 | 0x400 | 0x2 | 0x4 | 0x1000);
            }
            Debug.Log("FULLSCREEN: immersive sticky requested");
        }
        catch (Exception e) { Debug.LogWarning("FULLSCREEN: " + e.Message); }
#endif
    }

    void OnApplicationFocus(bool hasFocus) { PauseAudio(!hasFocus); if (hasFocus && !booting) Immersive(); }

    // ---------------------------------------------------------------- boot
    bool booting = true;
    string bootStage = "";
    // The boot screen's own numbers. The indicator fills by the named stage the boot is on, not by a
    // clock: thirteen stages, so a cube that stops filling is a stage that stopped, and the word
    // LOADING carries no number because there is none to carry.
    const int BootStages = 13;
    int bootStageN;
    LoadingScreen loadScreen;

    void BootStage(string s, int n)
    {
        bootStage = s;
        bootStageN = n;
        if (loadScreen != null) loadScreen.SetProgress((n - 1f) / BootStages);
    }

    // The screen is built before the first frame that could draw anything, so the five seconds of
    // stages are a screen with a name on it instead of a black rectangle with a bar on it.
    void ShowBootScreen()
    {
        try
        {
            loadScreen = LoadingScreen.Show(ModeWord(), BootMapName(), "BUILD " + FrontVersion, BootTip(), null);
            loadScreen.transform.SetParent(transform, false);
        }
        catch (Exception ex) { BlackoutDiag.Record("boot screen", ex); loadScreen = null; }
    }

    // the language is only known after the settings are read, and the screen is built before that
    void RefreshBootWords()
    {
        if (loadScreen == null) return;
        try { loadScreen.SetWords(ModeWord(), BootMapName(), "BUILD " + FrontVersion, BootTip()); }
        catch (Exception ex) { BlackoutDiag.Record("boot screen words", ex); }
    }

    static string ModeWord()
    {
        return matchMode == Mode.District ? "DISTRICT" : matchMode == Mode.Online ? "ONLINE" : "CAMPAIGN";
    }

    static bool MapInRange { get { return Level.Index >= 0 && Level.Index < Maps.Count; } }
    static string BootMapName()
    {
        try { return MapInRange ? MapName(Level.Index) : Level.Name; } catch (Exception) { return ""; }
    }
    static string BootTip()
    {
        try { return MapInRange ? MapTagline(Level.Index) : ""; } catch (Exception) { return ""; }
    }

    // THE SCREEN HAS TO BE LANDSCAPE BEFORE ANYTHING IS DRAWN ON IT. The apk's manifest already asks
    // for landscape and the phone still presented the game in portrait, so the request is repeated on
    // the first frame and the auto-rotate flags are pinned with it. The old call sat three frames into
    // the boot, after the loading screen had already been laid out at the wrong size, and it never
    // touched the flags: a device that rotates on its own can put a landscape request back.
    static void LockLandscape()
    {
        try
        {
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Debug.Log("SCREEN: " + Screen.width + "x" + Screen.height + " orientation " + Screen.orientation
                      + " safe " + Screen.safeArea.width + "x" + Screen.safeArea.height);
        }
        catch (Exception e) { Debug.LogWarning("SCREEN: orientation lock failed: " + e.Message); }
    }

    IEnumerator BootSteps()
    {
        Screen.orientation = ScreenOrientation.LandscapeLeft;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Immersive();
        // the step log and its watchdog come up before anything else, so the first thing that can stop
        // is already being written down
        BlackoutDiag.LoadPrevRun();
        BlackoutDiag.StartWatchdog();
        StartCoroutine(EndOfFrameBeat());
        BlackoutDiag.TraceOn(25f);
        BlackoutDiag.StepLog("boot enter");
        // The clip behind the menus is no longer started here. It runs on its own VideoPlayer, the
        // launch intro runs on another, and both read the same file: the second decoder opened while
        // the first is alive is what can wait for ever inside MediaCodec on a phone. MenuBackdrop now
        // creates its player from the frame loop, and only once the intro's player is destroyed.

        BootStage("SETTINGS", 1); yield return null;
        FpsSettings.Load(); LoadAtt(); Progress.Load(); FpsSettings.Apply(); Input.multiTouchEnabled = true;
        StartPerfCounters();
        RefreshBootWords();
        white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply();

        BootStage("MATERIALS", 2); yield return null;
        Bk.Load();               // the wordmark and the loading art: loaded in the first menu frame otherwise
        // The weapon models were loaded on the frame the match started, with their textures, and that
        // frame is one he can see. Asking for the same assets here means the later Resources.Load finds
        // them in memory and only the Instantiate is left on the frame that starts the match.
        BootStage("GUNS", 3);
        PreloadGuns();
        yield return null;
        matGrey = LoadMat("Grey", new Color(0.55f, 0.56f, 0.58f), 0.1f);
        matDark = LoadMat("Dark", new Color(0.22f, 0.23f, 0.25f), 0.1f);
        matCrate = LoadMat("Crate", new Color(0.62f, 0.47f, 0.30f), 0.05f);
        matRed = LoadMat("Red", new Color(0.40f, 0.025f, 0.03f), 0.12f);
        matSkin = LoadMat("Skin", new Color(0.85f, 0.70f, 0.58f), 0.1f);
        matGun = LoadMat("Gun", new Color(0.10f, 0.10f, 0.11f), 0.6f);
        matFx = LoadMat("Fx", new Color(1f, 0.85f, 0.4f), 0f);
        matBrick = LoadMat("BrickDebris", new Color(0.52f, 0.26f, 0.19f), 0.05f);
        matGren = LoadMat("Grenade", new Color(0.20f, 0.26f, 0.17f), 0.35f);
        texGlow = GlowTexture();
        quadMesh = Quad();
        matTracer = FxMat("Shaders/Fx", new Color(1f, 0.86f, 0.52f, 0.95f), true);
        matSmoke = FxMat("Shaders/Smoke", new Color(0.52f, 0.50f, 0.47f, 0.55f), false);

        // Every variant of every shader in the build, compiled while the boot screen is up. The first
        // frame that draws a material otherwise pays for it, and that frame is one he can see.
        BootStage("SHADERS", 4); yield return null;
        {
            float tWarm = BlackoutDiag.NowMs;
            try { Shader.WarmupAllShaders(); }
            catch (Exception ex) { BlackoutDiag.Record("WarmupAllShaders", ex); }
            float warmMs = BlackoutDiag.NowMs - tWarm;
            BlackoutDiag.Span("shaders_warm", warmMs);
            BlackoutDiag.StepLog("shaders warmed " + Mathf.RoundToInt(warmMs) + "ms");
        }
        yield return null;

        BootStage("LIGHTING", 5); yield return null;
        BuildLighting();
        BootStage("BUILDING THE CITY", 6); yield return null;
        batchBefore = DrawCalls;
        BatchShell(Level.Build());
        // The warm at the top of this method ran before the map existed, so every material the map
        // creates was still unknown to it and the first frame that drew them paid for their variants.
        // That frame is the press on Play, and on a phone the bill was seconds. Warmed again here,
        // behind the boot screen, where a pause is a loading screen and not a frozen game.
        BootStage("CITY SHADERS", 7); yield return null;
        {
            float tW = BlackoutDiag.NowMs;
            try { Shader.WarmupAllShaders(); } catch (Exception ex) { BlackoutDiag.Record("WarmupAllShaders city", ex); }
            float msW = BlackoutDiag.NowMs - tW;
            BlackoutDiag.Span("shaders_warm_city", msW);
            BlackoutDiag.StepLog("city shaders warmed " + Mathf.RoundToInt(msW) + "ms");
        }
        yield return null;
        // and the city's own sources: the map registered them while it was built, this turns them on
        BootStage("SOUND SOURCES", 8); yield return null;
        Ambience.Build();
        // SceneMusic is parked, not deleted: BlackoutMusic owns the music now, one clip for the whole
        // game. The per-place beds are still in Assets/Scripts/SceneMusic.cs if they are ever wanted
        // back; nothing builds it or ticks it, so it cannot play beside the theme.
        // SceneMusic.Build(this);
        // the police radio bed: silent until takes land, and silent whenever the street it is heard on
        // does not match what the takes say
        RadioChatter.Build();
        // does the yard actually have a floor collider everywhere a soldier can stand? A miss here is a
        // hole in the level, and it is the one thing that would leave a soldier with no floor to find.
        Physics.SyncTransforms();
        {
            int miss = 0, wpn = 0;
            foreach (var w in Level.Waypoints)
            {
                wpn++;
                RaycastHit hh;
                if (!Physics.Raycast(w + Vector3.up * 3f, Vector3.down, out hh, 10f, ~0, QueryTriggerInteraction.Ignore)) miss++;
            }
            Debug.Log("YARD collider audit: " + wpn + " waypoints, " + miss + " with no floor under them");
        }
        BootStage("NAVIGATION", 9); yield return null;
        BuildNav();
        BootStage("BREAKABLES", 10); yield return null;
        BuildBreakables();
        BootStage("THE SOLDIER", 11); yield return null;
        BuildPlayer();
        yaw = Level.PlayerYaw;
        BootStage("AUDIO", 12); yield return null;
        BuildAudio();
        ApplyRedLights();
        BootStage("SQUAD", 13); yield return null;
        SetState(St.Splash);
        PerTeam = SquadFor(FpsSettings.preset);
        Debug.Log("SQUAD: preset=" + FpsSettings.preset + " perTeam=" + PerTeam + " police=" + PoliceCount + " on the field=" + (AllyCount + PerTeam));
        for (int i = 0; i < AllyCount + PerTeam; i++) SpawnEnemy(i);
        Debug.Log("SQUAD: squad=" + PerTeam + " police=" + PoliceCount + " allies=" + AllyCount + " rivals=" + PerTeam);
        DrawCensus();
        // two of the player's side are the street police. They are not a new body: they are allies
        // whose post is fixed, so the squad, the spawn and the fight are all untouched.
        for (int i = 0, marked = 0; i < enemies.Count && marked < PoliceCount; i++)
        {
            var pe = enemies[i];
            if (pe == null || pe.team != TeamPlayer || pe.allySlot < PerTeam) continue;
            pe.police = true; pe.postPos = pe.home; marked++;
            Debug.Log("POLICE: " + pe.t.name + " holds a post at " + pe.postPos.ToString("F1"));
        }
        // diagnostic for the phone log: the floor under every spawn point, so a level whose spawn
        // heights do not match its own geometry shows up without having to see the screen
        foreach (var se in enemies)
        {
            RaycastHit sh;
            bool sok = Physics.Raycast(se.home + Vector3.up * 1.2f, Vector3.down, out sh, 3.5f, NavMask, QueryTriggerInteraction.Ignore);
            Debug.Log("SPAWN " + se.t.name + " team=" + se.team + " y=" + se.home.y.ToString("0.00") + " floor=" + (sok ? sh.point.y.ToString("0.00") : "none"));
        }
        // the story director comes up with the world: it restores its own stage if the save has one
        StoryBoot();
        // A chapter transition reloads the scene onto the next chapter's map. This boot is that
        // reload, so it drops straight back into play instead of the splash screen.
        if (Campaign.Resume >= 0)
        {
            Debug.Log("CAMPAIGN: resuming on " + Level.Name + " chapter " + (Campaign.Resume + 1));
            matchMode = Mode.Campaign;
            Ready = true;
            FrontPlay();
        }
        else
        {
            // no start screen here: it is set after the clip and the splash, so the title appears once
            // instead of before the intro and again after it
            Ready = true;
            // STRAIGHT INTO THE MATCH. His instruction for this build: no menu, no start screen, no map
            // select, so a test takes seconds instead of a click-through. The intro clip, the splash and
            // the menu are all skipped and the same line the play button uses is called directly. The
            // pause menu still opens on Escape and holds the settings screen, so the log button stays
            // reachable; this only decides where the boot lands.
            if (QuickBoot)
            {
                Debug.Log("QUICKBOOT: no menu, straight into the match on " + Level.Name);
                FrontPlay();
                yield break;   // an iterator ends with yield break, not return
            }
            // one entrance from the title scene: the clip and the splash are the title's job now, so
            // this boot goes straight to the menu instead of playing a second start screen
            if (BlackoutTitleScreen.ConsumeEntrance()) SetState(St.Menu);
            else LaunchIntroBegin();
        }
    }

    // ---------------------------------------------------------------- launch intro
    // The five second clip plays once on every launch, before the start screen. It lives in
    // Assets/StreamingAssets, not in Resources, and the player reads it from a plain file: Unity never
    // imports it as a video asset, so the importer that read the mp4 as "Error while reading movie" and
    // left an empty asset behind (builds 71 and 72) has nothing to read and nothing to fail. The clip is
    // WebM (VP8); there is no mp4 anywhere in the tree.
    //
    // On Android StreamingAssets lives inside the apk and the video player cannot open a jar: path, so
    // the clip is copied once into persistentDataPath and played from there. If anything in that chain
    // fails the intro gives up and the splash comes up, instead of holding the player on a black screen.
    //
    // The theme carries the sound, so the clip is muted; that also means the MUSIC slider moves it.
    const bool LaunchIntroUsesTheme = true;
    public const string LaunchClipFile = "intro.webm";
    const float LaunchClipFallbackLen = 5.2f;   // used until the player reports the real length
    const float LaunchClipGiveUp = 12f;         // no first frame by now: go to the splash
    VideoPlayer vpLaunch;
    RenderTexture rtLaunch;
    // true while the launch intro's own VideoPlayer exists. The menu backdrop waits for this to go
    // false before it opens a second decoder on the same file: phones have a hard limit on hardware
    // decoder instances, and the second one can wait forever inside MediaCodec.
    public static bool LaunchVideoAlive;
    float launchT0 = -1f;
    bool launchPlaying, launchAborted;
    // LaunchIntroEnd releases the clip, the texture and the decoder. It is reached from the draw pass,
    // and OnGUI runs more than one pass per frame, so the second call is refused here instead of
    // leaning on the state change that follows it.
    bool launchEnded;
    // frames drawn since the match started, -1 before it ever did: the first three are traced
    int playFrames = -1;
    int playTraceLines;

    // One line per thing the first match frames do. Capped, because a stuck picture keeps Update
    // running: without the cap this writes hundreds of lines a second to a file on the main thread
    // while the thing it is measuring is already in trouble.
    void PlayTrace(string what)
    {
        if (playFrames < 0 || playFrames >= 3 || playTraceLines >= 240) return;
        playTraceLines++;
        BlackoutDiag.StepLog("playf" + playFrames + " " + what);
    }

    void LaunchIntroBegin()
    {
        launchAborted = false;
        launchEnded = false;
        // from here until LaunchIntroEnd the intro owns the decoder: the menu backdrop waits
        LaunchVideoAlive = true;
        StartCoroutine(LaunchIntroLoad());
    }

    // One path for the clip on the device: the launch intro and the menu backdrop both read it here, so
    // there is one copy, one place to look in the log, and one failure story.
    public static IEnumerator ClipToDevice(string file, Action<string> done)
    {
        string dst = Path.Combine(Application.persistentDataPath, file);
        if (File.Exists(dst) && new FileInfo(dst).Length > 0L) { done(dst); yield break; }
        string src = Path.Combine(Application.streamingAssetsPath, file);
        string url = src.Contains("://") ? src : "file://" + src;
        using (var req = UnityWebRequest.Get(url))
        {
            req.downloadHandler = new DownloadHandlerBuffer();
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("CLIP: could not read " + src + " (" + req.error + ")");
                done(null);
                yield break;
            }
            byte[] bytes = req.downloadHandler.data;
            // The write used to happen on this frame. On a phone that is a multi megabyte file and the
            // main thread stops dead while it lands: the menu is on screen and the picture does not
            // change for seconds. The bytes go to a worker thread and this waits without blocking.
            bool wrote = false; string werr = null;
            var th = new System.Threading.Thread(() =>
            {
                try { File.WriteAllBytes(dst, bytes); }
                catch (Exception e) { werr = e.Message; }
                wrote = true;
            });
            th.IsBackground = true;
            th.Start();
            while (!wrote) yield return null;
            if (werr != null) Debug.LogWarning("CLIP: copy failed " + werr);
            else Debug.Log("CLIP: copied " + file + " to " + dst + " " + bytes.Length + " bytes");
        }
        done(File.Exists(dst) ? dst : null);
    }

    IEnumerator LaunchIntroLoad()
    {
        string path = null;
        yield return ClipToDevice(LaunchClipFile, p => path = p);
        if (launchAborted) { LaunchVideoAlive = false; yield break; }
        if (string.IsNullOrEmpty(path))
        {
            Debug.Log("LAUNCH: no intro clip on the device, going to the splash");
            LaunchIntroEnd();
            yield break;
        }
        LaunchIntroStart(path);
    }

    void LaunchIntroStart(string path)
    {
        rtLaunch = new RenderTexture(1344, 768, 0, RenderTextureFormat.ARGB32);
        vpLaunch = gameObject.AddComponent<VideoPlayer>();
        vpLaunch.playOnAwake = false;
        vpLaunch.isLooping = false;
        vpLaunch.waitForFirstFrame = true;
        vpLaunch.skipOnDrop = true;
        vpLaunch.timeReference = VideoTimeReference.Freerun;   // the clip keeps its own clock, never the game's
        vpLaunch.source = VideoSource.Url;
        vpLaunch.url = path;
        vpLaunch.renderMode = VideoRenderMode.RenderTexture;
        vpLaunch.targetTexture = rtLaunch;
        vpLaunch.audioOutputMode = LaunchIntroUsesTheme ? VideoAudioOutputMode.None : VideoAudioOutputMode.Direct;
        vpLaunch.errorReceived += (vp, msg) => { Debug.LogWarning("LAUNCH: video error " + msg); launchAborted = true; };
        vpLaunch.prepareCompleted += vp =>
        {
            launchPlaying = true;
            Debug.Log("LAUNCH: first frame ready " + (vp.texture != null ? vp.texture.width + "x" + vp.texture.height : "no texture")
                      + " len=" + LaunchClipLength().ToString("0.00") + "s");
        };
        float tPrep = BlackoutDiag.NowMs;
        vpLaunch.Prepare();
        BlackoutDiag.Span("launch_prepare", BlackoutDiag.NowMs - tPrep);
        launchT0 = Time.unscaledTime;
        launchEnded = false;
        SetState(St.IntroVideo);
        Debug.Log("LAUNCH: intro from " + path + " theme=" + LaunchIntroUsesTheme);
    }

    float LaunchClipLength()
    {
        if (vpLaunch != null && vpLaunch.frameRate > 0.01f && vpLaunch.frameCount > 0)
            return (float)(vpLaunch.frameCount / vpLaunch.frameRate);
        return LaunchClipFallbackLen;
    }

    void LaunchIntroEnd()
    {
        if (launchEnded) return;  // OnGUI runs several passes a frame, and this releases a decoder
        launchEnded = true;
        splashT0 = -1f;          // the splash that follows the clip gets its own second and a half
        launchAborted = true;
        if (vpLaunch != null) { vpLaunch.Stop(); Destroy(vpLaunch); vpLaunch = null; }
        LaunchVideoAlive = false;
        if (rtLaunch != null) { rtLaunch.Release(); Destroy(rtLaunch); rtLaunch = null; }
        launchPlaying = false;
        launchT0 = -1f;
        SetState(St.Splash);
    }

    void DrawLaunchIntro()
    {
        float W = Screen.width, H = Screen.height;
        Fill(ScreenRect(), Color.black);
        if (rtLaunch != null)
        {
            float ar = rtLaunch.width / (float)rtLaunch.height;
            float dw = W, dh = W / ar;
            if (dh < H) { dh = H; dw = H * ar; }
            GUI.DrawTexture(new Rect((W - dw) * 0.5f, (H - dh) * 0.5f, dw, dh), rtLaunch, ScaleMode.StretchToFill, false);
        }
        float el = launchT0 > 0f ? Time.unscaledTime - launchT0 : 0f;
        bool over = el >= LaunchClipLength() + 0.2f;
        if (!over && launchPlaying && vpLaunch != null && !vpLaunch.isPlaying && el > 1f) over = true;
        if (!over && !launchPlaying && el > LaunchClipGiveUp)
        {
            Debug.Log("LAUNCH: no first frame in " + el.ToString("0.0") + "s, going to the splash");
            over = true;
        }
        bool skip = el > 0.6f && Event.current.type == EventType.MouseDown;
        if (over || skip) LaunchIntroEnd();
    }

    // ---- capture hooks: used only by the editor screenshot pass (Assets/Editor/ShotCapture.cs)
    public static bool Ready;
    // Capture only: drive the player with scripted input instead of a finger on the glass, so a
    // recorded clip shows the real movement code, bob and recoil rather than a camera on rails.
    bool capInput; bool capForward; float capAds; bool capFire; int capWpnPose = -1;
    // CAPTURE ONLY: the four candidate framings of the viewmodel.
    // THE RIG HOLDS THE RIFLE, SO THE FRAMING IS DECIDED ON THE RIG. While the weapon is mounted the
    // weapon's own transform is never written by this file (see gameWeaponMounted), which is why four
    // different capWpnPose values produced four identical frames in run 49976058007: the switch was
    // moving a transform nothing was using. These four move the rig itself - further from the eye,
    // lower, and to the right - and two of them also draw it smaller. -1 puts the shipped framing back.
    public void CapWeaponPose(int v)
    {
        capWpnPose = v;
        // THE VIEWMODEL IN THIS BUILD IS THE ACR PAIR. handsRig is null here - it is only built when the
        // pack is absent - so the two earlier attempts moved a rig that does not exist, which is why four
        // poses photographed the same frame three runs running. The ACR pair's place in the lens is what
        // has to move: further from the eye, lower, and out to the right.
        if (acrVm != null)
        {
            // THE AXES LOG SAID THE RIG'S OWN UP IS THE BARREL: euler (0.6, 89.8, 4.5) against the camera's
            // forward gives right 175.5, up 85.5, fwd 89.8 - so the long axis of the model is its local up,
            // which is why the rifle stands on end in the middle of the screen. Two candidates pitch it flat,
            // one each way, because the log cannot say which end is the muzzle; the frames will.
            // THE ROTATION IS SETTLED BY THE FILE, NOT BY A SWEEP: the barrel is the model's local +Y (the
            // silencer is the far +Y end), so the mount is a pitch of +90 and the four candidates now move
            // the pair in the lens instead of turning it. What is left to choose is where a rifle sits in
            // the frame: the stock far enough from the eye that the receiver is not in his face, and the
            // whole thing down and to the right, which is where a Battlefield weapon sits.
            // THE MOUNT IS RIGHT AND THE AXIS IS NOT. Run 104 printed the residual it was built to print -
            // barrel world (0.000, 0.000, 1.000) against the lens forward, 0.0 deg, up 0.0 deg - so the
            // rig's local +Y really does point down the view now. The frame still shows the rifle side-on
            // with the muzzle at the left edge, which means the barrel is NOT the model's +Y once Unity has
            // imported it: the visible long axis is the rig's X, and the model's up survived the import as
            // -Z, because the sights sit on top and the magazine hangs below. So the mount needs one more
            // turn about the lens's up axis, and the only thing left unknown is which way: the muzzle could
            // be +X or -X. Two candidates each way, and a placement pair, so one run answers both.
            Vector3[] extra = {
                Vector3.zero,
                Vector3.zero,
                Vector3.zero,
                Vector3.zero,
            };
            // WHAT THE LAST RUN TAUGHT: with the yaw at 90 the pitch only lays the rifle sideways across the
            // frame - -90 put the barrel along the camera's right, +90 along its left, and the yaw is what
            // turned it away from the view. The composite Unity builds from Euler(x, y, z) applies the yaw
            // last, so the candidates now keep the pitch that lays the barrel flat and sweep the yaw, which is
            // the one degree of freedom that can point the barrel away from the eye.
            // THE YAW SWEEP ANSWERED THE QUESTION. At (-90, 0, 0) the rifle is side-on across the frame, at
            // (-90, 90, 0) we are looking at its butt: the yaw of 90 in the shipped mount is right, and the
            // barrel really does run away from the eye. What is wrong is the pitch - the barrel climbs, so
            // from behind it reads as a rifle standing upright - and where it sits. So these keep the yaw and
            // sweep the pitch, with one candidate that also pushes the pair down and to the right.
            // Unity builds Euler(x, y, z) as yaw applied last, so (90, 90, 0) is the pitch of 90 followed by
            // a quarter turn about the lens's up, and (90, -90, 0) is the same turn the other way. One of
            // them lays the barrel down the view; the other points it at the camera.
            // SETTLED BY MEASUREMENT IN RUN 108: (90, 90, 0) puts the drawn barrel at angle 0.0 to the camera
            // forward and 28 per cent of the frame width; the shipped (90, 0, 0) was 90.0 and 74 per cent, and
            // (90, -90, 0) was 180.0, the muzzle at the camera. All four candidates now carry the right turn
            // and move only the placement.
            Vector3[] rot = {
                new Vector3(90f, 90f, 0f),
                new Vector3(90f, 90f, 0f),
                new Vector3(90f, 90f, 0f),
                new Vector3(90f, 90f, 0f),
            };
            // where the pair's middle sits in the lens's own space: x right, y up, z forward. The first two
            // keep the shipped point, the last two pull the rifle in and out so the stock distance reads.
            Vector3[] hip = {
                new Vector3(0.06f, -0.18f, 0.55f),
                new Vector3(0.10f, -0.20f, 0.60f),
                new Vector3(0.13f, -0.23f, 0.65f),
                new Vector3(0.16f, -0.26f, 0.70f),
            };
            // the euler pitch rolls the rifle about its own barrel once the yaw is on, so the muzzle is
            // lowered here instead, by a world pitch about the camera's right axis
            // THE SIGN IS SETTLED: +12 is the one that lowered the muzzle, -12 and -24 stood it up more.
            // So the sweep continues upward from the winner, with one candidate that also moves the pair
            // down and to the right, which is where a Battlefield weapon sits.
            float[] pitch = { 0f, 0f, 0f, 0f };
            int k = v < 0 ? 0 : Mathf.Clamp(v, 0, 3);
            acrVm.CapExtra = extra[k];
            acrVm.CapAkmEuler(rot[k]);
            acrVm.CapAkmPitch(pitch[k]);
            acrVm.SetAkmPlacement(hip[k], hip[k]);
            // the last two candidates also drop the upper arms, so one run shows the control-driven hands on
            // the full mesh and the trimmed fallback beside it
            if (k >= 2) acrVm.TrimAkmArms();
            acrVm.AkmDiagNow();
            Debug.Log("SHOTS: wpose v" + k + " rot " + rot[k].ToString("F0") + " hip " + hip[k].ToString("F3"));
            if (k == 0) CapDrawDump();
            return;
        }
        if (handsRig == null) return;
        // the shipped framing first: the rear sight 40 cm from the eye, rig at half size. Each candidate
        // moves the sight further out and down the right of the frame and draws the rig smaller, which is
        // the two things he is complaining about - too close, too big.
        float[] sc = { 0.50f, 0.44f, 0.38f, 0.42f };
        Vector3[] hp = {
            new Vector3(0.09f, -0.06f, 0.40f),
            new Vector3(0.13f, -0.09f, 0.52f),
            new Vector3(0.16f, -0.11f, 0.62f),
            new Vector3(0.12f, -0.10f, 0.55f),
        };
        int i = v < 0 ? 0 : Mathf.Clamp(v, 0, 3);
        handsRig.CapFrame(hp[i], sc[i]);
        Debug.Log("SHOTS: wpose v" + i + " hip " + hp[i].ToString("F2") + " scale " + sc[i].ToString("F2"));
    }
    // CAPTURE ONLY, AND PRINTED WITH THE SHOTS PREFIX SO IT REACHES THE PUBLIC CONSOLE: what is actually
    // on screen, biggest first. Four framing runs went by moving things that turned out not to be in the
    // picture, so the next one names the object that fills the frame instead of leaving it to inference.
    public void CapDrawDump()
    {
        try
        {
            var c = cam != null ? cam.GetComponent<Camera>() : null;
            if (c == null) { Debug.Log("SHOTS: draw dump has no camera"); return; }
            // UnityEngine.Object, not Object: this file imports System, so a bare Object is ambiguous
            // between UnityEngine.Object and object - the exact error that failed run 49985848585.
            var all = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            var hits = new List<Renderer>();
            foreach (var r in all)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Vector3 vp = c.WorldToViewportPoint(r.bounds.center);
                if (vp.z <= 0.05f || vp.x < -0.2f || vp.x > 1.2f || vp.y < -0.2f || vp.y > 1.2f) continue;
                hits.Add(r);
            }
            hits.Sort((a, b) => SizeScore(b, c).CompareTo(SizeScore(a, c)));
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < hits.Count && i < 6; i++)
            {
                var r = hits[i];
                Vector3 p = c.transform.InverseTransformPoint(r.bounds.center);
                sb.Append(r.name).Append(" L").Append(r.gameObject.layer)
                  .Append(" s").Append(r.transform.lossyScale.x.ToString("F2"))
                  .Append(" z").Append(p.z.ToString("F2"))
                  .Append(" sz").Append(r.bounds.size.magnitude.ToString("F2")).Append(" | ");
            }
            Debug.Log("SHOTS: draw " + hits.Count + " on screen :: " + sb.ToString());
            if (acrVm != null && acrVm.Root != null)
            {
                var vmr = acrVm.Root.GetComponentsInChildren<Renderer>(true);
                int on = 0;
                foreach (var r in vmr) if (r != null && r.enabled) on++;
                Debug.Log("SHOTS: acr ready " + acrVm.Ready + " root " + acrVm.Root.name
                          + " scale " + acrVm.Root.lossyScale.x.ToString("F3")
                          + " z " + c.transform.InverseTransformPoint(acrVm.Root.position).z.ToString("F2")
                          + " renderers " + on + "/" + vmr.Length
                          + " vmcam " + (acrVm.VmCamera != null ? ("on=" + acrVm.VmCamera.enabled + " mask=" + acrVm.VmCamera.cullingMask + " fov=" + acrVm.VmCamera.fieldOfView.ToString("F1")) : "none"));
            }
            else Debug.Log("SHOTS: acr missing " + (acrVm == null ? "null" : "no root"));
        }
        catch (System.Exception e) { Debug.Log("SHOTS: draw dump failed " + e.GetType().Name + " " + e.Message); }
    }

    static float SizeScore(Renderer r, Camera c)
    {
        Vector3 p = c.WorldToViewportPoint(r.bounds.center);
        return r.bounds.size.magnitude / Mathf.Max(0.05f, p.z);
    }

    public void CapInput(bool on, bool forward, float ads, bool fire) { capInput = on; capForward = forward; capAds = ads; capFire = fire; }

    // A WET STREET, WHICH IS WHAT TURNS A NIGHT SCENE FROM SHAPES INTO A PLACE. Two things do it and they
    // are one change because neither reads without the other: the ground goes glossy, so every lamp lands
    // on the road as a stretched highlight, and rain falls through the frame so the gloss has a cause.
    // It is called by the capture, not by the map: the map does not carry weather yet, and pretending it
    // does would be a lie in a frame that is meant to be what the game looks like.
    public int CapWetNight()
    {
        int roads = 0;
        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r == null || r.sharedMaterial == null) continue;
            string mn = r.sharedMaterial.name.ToLower();
            bool isRoad = mn.Contains("asphalt") || mn.Contains("road") || mn.Contains("street")
                          || mn.Contains("tarmac") || mn.Contains("ground");
            if (!isRoad) continue;
            var m = new Material(r.sharedMaterial);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.82f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.82f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.25f);
            if (m.HasProperty("_Color")) { var c = m.GetColor("_Color"); m.SetColor("_Color", c * 0.55f); }
            r.sharedMaterial = m;
            roads++;
        }
        if (rainGo == null)
        {
            rainGo = new GameObject("Rain");
            rainGo.transform.SetParent(cam != null ? cam.transform : transform, false);
            rainGo.transform.localPosition = new Vector3(0f, 9f, 0f);
            var ps = rainGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 1.4f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.maxParticles = 6000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 4200f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(26f, 0.2f, 26f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.y = new ParticleSystem.MinMaxCurve(-13f, -17f);
            var r = rainGo.GetComponent<ParticleSystemRenderer>();
            // THE RAIN HAS TO BE DRAWN WITH A SHADER THAT IS ALWAYS IN THE BUILD. Particles/Standard Unlit is
            // a built-in shader that a stripped player can lose, and a material with no shader draws nothing
            // at all - which is exactly what run 177 showed: the system running, the log saying so, and not
            // one streak in six seconds. Sprites/Default is in every build and takes vertex colour.
            Shader rainShader = Shader.Find("Sprites/Default");
            if (rainShader == null) rainShader = Shader.Find("Unlit/Transparent");
            if (rainShader == null) rainShader = Shader.Find("Sprites/Default");
            var mat = new Material(rainShader);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.85f, 0.88f, 0.95f, 0.75f));
            r.sharedMaterial = mat;
            r.trailMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 14f;
            r.velocityScale = 0.12f;
            r.sortingFudge = 0f;
            Debug.Log("SHOTS: rain shader " + (rainShader != null ? rainShader.name : "NONE FOUND")
                      + " material " + (r.sharedMaterial != null ? r.sharedMaterial.name : "none"));
        }
        Debug.Log("SHOTS: wet night, roads " + roads + " made glossy, rain on");
        return roads;
    }
    GameObject rainGo;
    public void CapLook(float yawDeg, float pitchDeg) { yaw = yawDeg; pitch = pitchDeg; }
    bool capGren;
    public void CapGrenade() { capGren = true; }
    // Capture only: force a reload so a frame can be taken partway through it. A match starts with a
    // full magazine, and a full magazine cannot be reloaded, so a few rounds come out first.
    public void CapReload()
    {
        if (reloadT > 0f) return;
        if (ammo >= mag) ammo = Mathf.Max(0, mag - 6);
        if (reserve <= 0) reserve = 30;
        StartReload();
    }
    // Capture only: the nearest car to the camera, so a clip can frame one before blowing it up.
    public Vector3 CapNearestCar(float maxDist)
    {
        Transform best = null; float bd = maxDist;
        var all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            var t2 = all[i];
            if (t2 == null || !t2.name.StartsWith("Car_") || burntCars.Contains(t2)) continue;
            float d = Vector3.Distance(t2.position, cam != null ? cam.position : t2.position);
            if (d < bd) { bd = d; best = t2; }
        }
        return best != null ? best.position : Vector3.zero;
    }
    // The capture needs a car to blow up wherever it happens to be standing. Rather than depend on
    // the map having one within reach, drop a real car model in front of the camera and use that.
    public bool CapSpawnCar()
    {
        try
        {
            if (cam == null) return false;
            Vector3 fwd = cam.transform.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 p = cam.transform.position + fwd * 9f;
            var go = Models.Car("Taxi", new Vector3(p.x, 0f, p.z), cam.transform.eulerAngles.y + 90f,
                new Color(0.52f, 0.11f, 0.09f), 4.3f, null);
            if (go == null) { Debug.Log("SHOTS: car spawn failed, no model"); return false; }
            Debug.Log("SHOTS: spawned a car at " + go.transform.position.ToString("F1"));
            return true;
        }
        catch (System.Exception e) { Debug.LogWarning("SHOTS: car spawn failed " + e.Message); return false; }
    }

    public bool CapBoomNearestCar(float maxDist)
    {
        Transform best = null; float bd = maxDist;
        var all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            var t2 = all[i];
            if (t2 == null || !t2.name.StartsWith("Car_") || burntCars.Contains(t2)) continue;
            float d = Vector3.Distance(t2.position, cam != null ? cam.position : t2.position);
            if (d < bd) { bd = d; best = t2; }
        }
        if (best == null) return false;
        CarBoom(best);
        return true;
    }
    public Transform CapCam { get { return cam; } }
    // the two hands that hold the weapon in the viewmodel. The body's own arms are solved onto these,
    // so the man under the camera holds the same grip the player sees.
    public Transform HandRWorld { get { return handR; } }
    public Transform HandLWorld { get { return handL; } }
    // Capture only: where the player really is in the level that really loaded. The rig used to read
    // a map class's static start, which is the metro's, nineteen metres outside the street map, so
    // every wide frame was shot from outside the level: sky, one building face, no ground.
    public Vector3 CapPlayerPos { get { return cc != null ? cc.transform.position : transform.position; } }
    public float CapYaw { get { return yaw; } }
    public void CapPlay() { StartGame(); }
    // Capture only: what the body you play is doing and what it costs in the frame, so the capture log
    // carries the number instead of an estimate.
    public string CapBodyReport()
    {
        return "cut=" + (PlayerBody.CutOk ? "ok" : "fallback")
             + " ms=" + PerfOverlay.Ms.ToString("F2")
             + " fps=" + PerfOverlay.Fps.ToString("F0")
             + " tris=" + PerfOverlay.Triangles
             + " demolition[" + Blackout.Destruction.BlackoutDemolition.Report() + "]";
    }
    public void CapPose(Vector3 pos, float yawDeg, float pitchDeg, float ads)
    {
        if (cc != null) { cc.enabled = false; cc.transform.position = pos; cc.enabled = true; }
        yaw = yawDeg; pitch = pitchDeg; adsTarget = ads; adsT = ads; recoil = 0f; recoilVis = 0f; drawT = 0f;
    }
    public void CapWeapon(int w)
    {
        if (w < 0 || w >= wpns.Length || w == curW) return;
        curW = w; mag = wpns[w].mag; ammo = mag; reserve = resW[w]; drawT = 0f;
        drawTotal = w < DrawTime.Length ? DrawTime[w] : 0.5f;
        BuildWeaponModel(w);
    }

    // ---- capture only: the graphics toggles. One build can then show the same camera with the
    // enhancement off and on, and time both, instead of comparing two builds and guessing.
    public static bool EnhanceOn = true;
    public void CapEnhance(bool on) { EnhanceOn = on; ApplyEnhance(); }
    public void CapView(bool on)
    {
        // the rifle, the imported arms and the primitive gloves are three separate objects under the
        // camera, so hiding one of them leaves the others in a portrait that is meant to be clean.
        // The grip rig is a fourth: when it is up the old arms and gloves stay down whatever is asked.
        bool rig = handsRig != null && handsRig.Ready;
        if (armRoot != null) armRoot.gameObject.SetActive(on && !rig);
        if (weapon != null) weapon.gameObject.SetActive(on);
        if (handR != null) handR.gameObject.SetActive(on && !rig);
        if (handL != null) handL.gameObject.SetActive(on && !rig);
    }
    void ApplyEnhance()
    {
        var c = cam != null ? cam.GetComponent<Camera>() : null;
        // the capture switch and the A/B switch are two different things: a capture with the stack
        // off still wants the sky and the fog, it just does not want the post pass
        bool fx = EnhanceOn && (!NightFX.Active || NightFX.EffectiveOn);
        if (fx)
        {
            // shadows that reach the far side of the yard: a soldier standing in the open with a
            // shadow under him reads as standing on the ground, which is the whole point. How far they
            // reach is the quality level's call, not this line's.
            FpsSettings.ApplySceneShadows(NightFX.Active && NightFX.Tier >= 2 ? FpsSettings.MoodNight : FpsSettings.MoodDay);
            var sh = Shader.Find("Skybox/Procedural");
            if (sh != null)
            {
                var sky = new Material(sh);
                sky.SetFloat("_SunSize", 0.035f);
                sky.SetFloat("_SunSizeConvergence", 5f);
                sky.SetFloat("_AtmosphereThickness", 1.05f);
                sky.SetColor("_SkyTint", new Color(0.52f, 0.60f, 0.72f));
                sky.SetColor("_GroundColor", new Color(0.42f, 0.36f, 0.30f));
                sky.SetFloat("_Exposure", 1.15f);
                RenderSettings.skybox = sky;
            }
            // the haze takes the colour of the sky it sits under, so the far wall fades into it
            RenderSettings.fogColor = new Color(0.60f, 0.62f, 0.66f);
            RenderSettings.fogStartDistance = 90f;
            RenderSettings.fogEndDistance = 190f;
            if (c != null) c.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            if (post != null)
            {
                post.grade = true; post.bloom = 1;
                post.contrast = 1.10f; post.saturation = 1.08f; post.tint = 0.05f; post.vignette = 0.55f;
            }
        }
        else
        {
            FpsSettings.ApplySceneShadows(FpsSettings.MoodPlain);
            RenderSettings.skybox = null;
            RenderSettings.fogColor = new Color(0.46f, 0.40f, 0.39f);
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 148f;
            if (c != null) c.clearFlags = CameraClearFlags.SolidColor;
            if (post != null) { post.grade = false; post.bloom = 0; post.vignette = 0f; }
        }
        // the hour, applied after the enhance path so the sky it just built is the sky that is tinted
        ApplySky();
        // AND THEN THE PRESET, WHICH IS THE ONLY WRITER FROM HERE ON. It has to be applied after this
        // path, not at load: the atmosphere boots after the scene loads and before Start, and this is
        // Start, so a preset applied at load would be overwritten by the lighting the map just built.
        // The map keeps its say over day or night - it declares the preset, it does not tune it.
        if (Blackout.Atmosphere.BlackoutAtmosphere.Enabled && Blackout.Atmosphere.BlackoutAtmosphere.Instance != null)
            Blackout.Atmosphere.BlackoutAtmosphere.Instance.Apply(DayLight
                ? Blackout.Atmosphere.Sky.Day : Blackout.Atmosphere.Sky.Night);
        Debug.Log("ENHANCE " + (EnhanceOn ? "on" : "off") + " fx=" + fx
            + " stack=" + (NightFX.Active ? (NightFX.EffectiveOn ? "on tier " + NightFX.Tier : "off") : "n/a")
            + " shadowDist=" + QualitySettings.shadowDistance.ToString("F0")
            + " shadowRes=" + QualitySettings.shadowResolution + " cascades=" + QualitySettings.shadowCascades
            + " sky=" + (RenderSettings.skybox != null) + " grade=" + (post != null && post.grade)
            + " bloom=" + (post != null ? post.bloom : -1));
    }
    // WHERE THE FRAME'S DRAW CALLS COME FROM, counted instead of guessed. He saw 320 in an empty test
    // room with boxes in it, which means the map is not the cost: this counts every enabled renderer,
    // how many of those cast a shadow (each one is drawn twice), how many belong to the soldiers, and
    // what the interface drew on the same frame.
    void DrawCensus()
    {
        try
        {
            int men = 0, menR = 0;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null || e.t == null) continue;
                men++;
                menR += e.t.GetComponentsInChildren<Renderer>(true).Length;
            }
            var all = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            int on = 0, shadow = 0;
            for (int i = 0; i < all.Length; i++)
            {
                var r = all[i];
                if (r == null || !r.enabled) continue;
                on++;
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) shadow++;
            }
            string line = "DRAWS: renderers enabled=" + on + " shadowCasters=" + shadow
                        + " (each caster is drawn twice: once for the eye, once for the light)"
                        + " soldiers=" + men + " men/" + menR + " renderers"
                        + " gui=" + GuiDrawsLast + " drawcalls=" + DrawCalls;
            Debug.Log(line);
            try { BlackoutDiag.FileNote(line); } catch (Exception) { }
        }
        catch (Exception ex) { Debug.LogWarning("DRAWS: census failed " + ex.Message); }
    }

    public Vector3 CapEnemy(int i) { return (i >= 0 && i < enemies.Count) ? enemies[i].t.position : Vector3.zero; }

    // how many men are still on their feet, which is the number the frame rate is measured against:
    // a crowd is the most expensive thing on a phone and "with a crowd" has to mean a count
    public int MenAlive
    {
        get
        {
            int n = 0;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e != null && e.hp > 0f) n++;
            }
            return n;
        }
    }
    // Capture only: is the soldier's playable graph actually moving the skeleton? The pose number is
    // a sum of every bone's local euler, so two samples a few frames apart either differ or they do
    // not, and the clip mask says which of the seven clips the build actually found.
    public float CapAnimPose()
    {
        if (enemies.Count == 0 || enemies[0].h == null) return -1f;
        var b = enemies[0].h.visual.GetComponentsInChildren<Transform>();
        float s = 0f;
        for (int i = 0; i < b.Length; i++) { var e = b[i].localEulerAngles; s += e.x + e.y * 1.3f + e.z * 1.7f; }
        return s;
    }
    public string CapAnimInfo()
    {
        if (enemies.Count == 0) return "no enemies";
        var h = enemies[0].h;
        if (h == null) return "enemy without a Human";
        return "soldier=" + h.soldierMode + " ok=" + h.ok + " clips=" + Human.CapClips();
    }
    // Capture only: the numbers behind "he is sunk" and "he cannot see me", as text in the build
    // log, so a build answers the question instead of a guess.
    public string CapEnemyReport()
    {
        var sb = new System.Text.StringBuilder();
        var worst = new float[4]; var worstWho = new string[4];
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e == null || e.t == null) continue;
            float gy; string what; bool ok = GroundY(e.t.position, out gy, out what);
            float sole = e.h != null ? e.h.sole : 0f;
            float foot = 999f, toe = 999f;
            if (e.h != null)
            {
                if (e.h.footL != null) foot = e.h.footL.position.y;
                if (e.h.footR != null) foot = Mathf.Min(foot, e.h.footR.position.y);
                if (e.h.toeL != null) toe = e.h.toeL.position.y;
                if (e.h.toeR != null) toe = Mathf.Min(toe, e.h.toeR.position.y);
            }
            float gap = ok ? (Mathf.Min(foot, toe) - (gy + sole)) : 999f;
            sb.Append("SOLDIER EN E" + i + " " + e.role + " " + KindName(e.kind) + " hp" + e.hp.ToString("0") + " spd" + e.spd.ToString("0.0") + " team" + e.team +
                      " rootY " + e.t.position.y.ToString("0.000") +
                      " floor " + (ok ? gy.ToString("0.000") : "MISS") +
                      " foot " + foot.ToString("0.000") +
                      " toe " + toe.ToString("0.000") +
                      " gap " + gap.ToString("0.000") +
                      (ok ? "" : " raw" + FloorProbe(e.t.position)) +
                      " scale " + (e.h != null && e.h.visual != null ? e.h.visual.lossyScale.y.ToString("0.000") : "-") +
                      " aware " + e.aware.ToString("0.00") + " alert " + (e.alert ? 1 : 0) +
                      " st " + e.st + " hp " + e.hp.ToString("0") + "\n");
            if (ok && e.cls >= 0 && e.cls < 4 && Mathf.Abs(gap) > Mathf.Abs(worst[e.cls])) { worst[e.cls] = gap; worstWho[e.cls] = e.role; }
        }
        for (int c = 0; c < 4; c++) sb.Append("SOLDIER GAP role " + (worstWho[c] ?? "none") + " worst " + worst[c].ToString("0.000") + "\n");
        return sb.ToString();
    }
    public string CapPerception()
    {
        int seen = 0, alert = 0, fired = 0;
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e == null || e.hp <= 0f) continue;
            if (e.lastSeen < 0.25f) seen++;
            if (e.alert) alert++;
            if (Time.time - e.firedAt < 3f) fired++;
        }
        var stc = new int[8];
        for (int i = 0; i < enemies.Count; i++) { var e2 = enemies[i]; if (e2 != null && e2.hp > 0f) stc[(int)e2.st]++; }
        float pfy; string pfw; bool pfok = GroundY(cc != null ? cc.transform.position : Vector3.zero, out pfy, out pfw);
        string praw = cc != null ? " playerRaw" + FloorProbe(cc.transform.position) : "";
        string pfl = cc != null ? " playerRootY=" + cc.transform.position.y.ToString("0.000") + " playerFloor=" + (pfok ? pfy.ToString("0.000") : "MISS") + "(" + pfw + ")" : "";
        return "SOLDIER PERCEPTION seen=" + seen + " alert=" + alert + " fired3s=" + fired +
               " states adv" + stc[0] + " cov" + stc[1] + " flk" + stc[2] + " sup" + stc[3] + " ret" + stc[4] + " gre" + stc[5] + " ale" + stc[6] +
               " playerHealth=" + health.ToString("0") + " dead=" + dead + pfl + praw;
    }
    // ---- capture only: the fight, staged. Four moments, each one a still with its numbers in the
    // log next to it - a man who hears something behind him and turns to look, the same man opening
    // fire, a man breaking for cover after he is hit, and a man watching his neighbour go down. The
    // moment is set up by the game itself, so it is the same in every build.
    int capRival = -1, capMate = -1;
    string stageWhy = "";
    // capture only: while a staged moment is being taken, every soldier except the one in the frame
    // stands still. Otherwise the rest of the battle keeps firing, and the noise of it turns the man
    // who is supposed to be hearing one sound towards somebody else's gunfight.
    bool capSolo; int capSoloIdx = -1;
    public void CapStageEnd() { capSolo = false; capSoloIdx = -1; }
    // Capture only: pin clip i of the seven on the staged man and hold him still, so one frame per
    // clip shows what that clip actually is on this rig. The log names it beside the frame.
    public string CapClipStrip(int i)
    {
        if (capRival < 0 || capRival >= enemies.Count) return "SOLDIER CLIP " + i + " no staged man";
        var e = enemies[capRival];
        if (e.h == null) return "SOLDIER CLIP " + i + " no human";
        int a = Mathf.Clamp(i, 0, 6);
        e.holdClip = a; e.holdSetT = Time.time;
        e.aware = 1f; e.alert = true; e.lastSeen = 0f; e.lastKnown = cc != null ? cc.transform.position : e.lastKnown;
        return "SOLDIER CLIP " + a + " " + ((Human.A)a) + " on " + e.t.name + " d " + (cc != null ? Vector3.Distance(cc.transform.position, e.t.position).ToString("0.0") : "?");
    }
    public void CapClipReset()
    {
        for (int i = 0; i < enemies.Count; i++) enemies[i].holdClip = -1;
    }
    public string CapStage(int which)
    {
        if (cc == null) return "SOLDIER STAGE " + which + " no player";
        health = 100f;
        capRival = -1; capMate = -1;
        // an ordinary rifleman, not the armoured one: the frame is meant to show the common case
        for (int pass = 0; pass < 2 && capRival < 0; pass++)
            for (int i = 0; i < enemies.Count; i++)
            {
                var e0 = enemies[i];
                if (e0 == null || e0.team != TeamRival || e0.hp <= 0f) continue;
                if (pass == 0 && e0.kind == 2) continue;
                capRival = i; break;
            }
        if (capRival < 0) return "SOLDIER STAGE " + which + " no rival alive";
        var e = enemies[capRival];
        capSolo = which >= 0 && which <= 3; capSoloIdx = capSolo ? capRival : -1;
        if (which >= 4) { capSolo = true; capSoloIdx = -1; }
        // The staged frames are laid out from the man outwards, not from wherever the player happened
        // to spawn: on one run he spawned with his back against a wall and every moment was staged
        // through it. The camera goes where there is standing room and a clear line to him, and the
        // player is moved there and turned to face him, so fwd is the line to the man.
        bool camOk = true;
        if (which >= 0 && which <= 3) camOk = PlaceStagedCam(e);
        Vector3 pp = cc.transform.position;
        Vector3 fwd = e.t.position - pp; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();
        float faceYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        var right = new Vector3(fwd.z, 0f, -fwd.x);
        if (!camOk) return "SOLDIER STAGE " + which + " no clear camera on " + e.t.name;
        switch (which)
        {
            case 0:
            {
                // he has heard the noise behind him. He turns to look, and only then does he see you.
                if (!StagePlace(e, pp, fwd, 6.5f, 85f, out stageWhy)) return "SOLDIER STAGE 0 no clear spot to stand in";
                e.aware = 0.75f; e.alert = true; e.lastKnown = pp; e.lastSeen = 99f;
                e.st = AIState.Alert; e.stT = 0f; e.think = 0.15f; e.react = 0.45f;
                e.mag = MagFor(e.cls); e.burst = BurstFor(e.cls); e.shootCd = 1.4f; e.reloadT = 0f;
                LookAtPlayer(pp, e.t.position);
                return "SOLDIER STAGE 0 heard " + pp.ToString("F1") + " " + stageWhy + " facing " + e.t.eulerAngles.y.ToString("0");
            }
            case 1:
            {
                if (!StagePlace(e, pp, fwd, 6.5f, 30f, out stageWhy)) return "SOLDIER STAGE 1 no clear spot to stand in";
                e.aware = 1f; e.alert = true; e.lastKnown = pp; e.lastSeen = 0f;
                e.st = AIState.Advance; e.stT = 0f; e.think = 0.15f;
                e.react = 0.15f; e.mag = MagFor(e.cls); e.burst = BurstFor(e.cls);
                e.shootCd = 0.05f; e.burstGap = 0f; e.reloadT = 0f;
                LookAtPlayer(pp, e.t.position);
                return "SOLDIER STAGE 1 " + stageWhy + " d " + Vector3.Distance(pp, e.t.position).ToString("0.0");
            }
            case 2:
            {
                if (!StagePlace(e, pp, fwd, 6.5f, 0f, out stageWhy)) return "SOLDIER STAGE 2 no clear spot to stand in";
                e.aware = 1f; e.alert = true; e.lastSeen = 0f; e.lastKnown = pp;
                e.st = AIState.Advance; e.stT = 0f; e.think = 0.1f; e.hp = Mathf.Max(e.hp, 80f);
                LookAtPlayer(pp, e.t.position);
                HitBot(e, 18f, e.t.position + Vector3.up * 1.2f, fwd, null);
                e.wantCover = true;                              // the frame is about the reaction
                return "SOLDIER STAGE 2 " + stageWhy + " hit for 18, hp " + e.hp.ToString("0") + " wantCover=" + (e.wantCover ? 1 : 0);
            }
            case 4:
            case 5:
            {
                int team = which == 4 ? TeamPlayer : TeamRival;
                Enemy anchor = null;
                for (int i = 0; i < enemies.Count; i++)
                {
                    var m = enemies[i];
                    if (m != null && m.team == team && m.hp > 0f && m.t != null) { anchor = m; break; }
                }
                if (anchor == null) return "SOLDIER STAGE " + which + " no man of team" + team + " to line up";
                // the row is anchored on the man and his own floor, not on the player: after the metro
                // run the player can be standing two metres underground and nothing lines up
                Vector3 baseP = anchor.t.position;
                Vector3 dir = anchor.t.forward; dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                dir.Normalize();
                // the eye, not the root: CapPose moves the player root and the camera sits 1.62 m
                // above it, so the row was being photographed from three metres up and looking up
                var eye = baseP + dir * 6.5f + Vector3.up * 1.35f;
                var camPos = eye - Vector3.up * 1.62f;
                var side = new Vector3(dir.z, 0f, -dir.x);
                int k = 0, put = 0;
                for (int i = 0; i < enemies.Count; i++)
                {
                    var m = enemies[i];
                    if (m == null || m.team != team || m.hp <= 0f) continue;
                    var p = baseP + side * ((k - 2.5f) * 1.7f);
                    float gy; string what;
                    k++;
                    if (!GroundY(p, out gy, out what)) gy = baseP.y;
                    if (Mathf.Abs(gy - baseP.y) > 0.7f) continue;
                    p.y = gy;
                    PlaceEnemy(m, p, Mathf.Atan2(camPos.x - p.x, camPos.z - p.z) * Mathf.Rad2Deg);
                    m.st = AIState.Advance; m.aware = 0f; m.alert = false; m.think = 99f;
                    put++;
                }
                CapPose(camPos, Mathf.Atan2(baseP.x - camPos.x, baseP.z - camPos.z) * Mathf.Rad2Deg,
                        Mathf.Atan2(eye.y - (baseP.y + 0.9f), 6.5f) * Mathf.Rad2Deg, 0f);
                return "SOLDIER STAGE " + which + " lineup team" + team + " men=" + put + " at " + baseP.ToString("F1") + " cam " + camPos.ToString("F1");
            }
            case 3:
            {
                if (!StagePlace(e, pp, fwd, 7f, 0f, out stageWhy)) return "SOLDIER STAGE 3 no clear spot to stand in";
                e.aware = 1f; e.alert = true; e.lastSeen = 0f; e.lastKnown = pp;
                e.st = AIState.Advance; e.stT = 0f; e.think = 0.1f; e.hp = Mathf.Max(e.hp, 100f);
                for (int i = 0; i < enemies.Count; i++)
                {
                    var m = enemies[i];
                    if (m == null || m == e || m.team != TeamRival || m.hp <= 0f) continue;
                    capMate = i; break;
                }
                if (capMate < 0) return "SOLDIER STAGE 3 no mate to lose";
                var mm = enemies[capMate];
                PlaceEnemy(mm, e.t.position + right * 1.9f, e.t.eulerAngles.y);
                mm.aware = 1f; mm.alert = true; mm.lastSeen = 0f; mm.lastKnown = pp;
                HitBot(mm, 999f, mm.t.position + Vector3.up * 1.2f, fwd, null);
                LookAtPlayer(pp, e.t.position);
                return "SOLDIER STAGE 3 " + stageWhy + " mate down at " + mm.t.position.ToString("F1") + " survivor " + e.t.name + " hp " + e.hp.ToString("0");
            }
        }
        return "SOLDIER STAGE " + which + " unknown";
    }
    // capture only: a camera on the chosen man, in a place from which he can actually be photographed
    bool PlaceStagedCam(Enemy man)
    {
        if (man == null || man.t == null) return false;
        Vector3 mp = man.t.position;
        float[] ds = { 6.5f, 5.5f, 7.5f, 4.5f, 8.5f };
        for (int i = 0; i < ds.Length; i++)
            for (int a = 0; a < 16; a++)
            {
                var dir = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward;
                var cand = mp + dir * ds[i];
                float gy; string w;
                bool floored = GroundY(cand, out gy, out w);
                if (floored && Mathf.Abs(gy - mp.y) > 0.7f) continue;
                cand.y = floored ? gy : mp.y;
                var eye = cand + Vector3.up * 1.62f;
                if (Physics.CheckSphere(eye, 0.45f, NavMask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Linecast(eye, mp + Vector3.up * 1.15f, NavMask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Linecast(cand + Vector3.up * 0.3f, mp + Vector3.up * 0.3f, NavMask, QueryTriggerInteraction.Ignore)) continue;
                CapPose(cand, Mathf.Atan2(mp.x - cand.x, mp.z - cand.z) * Mathf.Rad2Deg,
                        Mathf.Atan2(eye.y - (mp.y + 1.0f), ds[i]) * Mathf.Rad2Deg, 0f);
                Debug.Log("SOLDIER CAM " + man.t.name + " at " + cand.ToString("F1") + " d " + ds[i].ToString("0.0") + " ang " + (a * 22.5f).ToString("0"));
                return true;
            }
        return false;
    }
    bool StagePlace(Enemy e, Vector3 pp, Vector3 fwd, float dist, float faceOff, out string why)
    {
        why = "";
        var eye = pp + Vector3.up * 1.62f;
        float[] offs = { 0f, 18f, -18f, 36f, -36f, 55f, -55f, 75f, -75f, 95f, -95f, 130f, -130f, 180f };
        float[] ds = { dist, dist * 0.85f, dist * 1.15f };
        for (int k = 0; k < ds.Length; k++)
            for (int i = 0; i < offs.Length; i++)
            {
                var dir = Quaternion.Euler(0f, offs[i], 0f) * fwd;
                var p = pp + dir * ds[k];
                float gy; string what;
                bool floored = GroundY(p, out gy, out what);
                if (!floored) gy = pp.y;                          // same street, no collider to ask
                if (Mathf.Abs(gy - pp.y) > 0.7f) continue;        // a roof or a ledge, not the road
                p.y = gy;
                var from = pp + dir * 1.3f + Vector3.up * 1.62f;
                if (Physics.Linecast(from, p + Vector3.up * 1.2f, NavMask, QueryTriggerInteraction.Ignore)) continue;
                float yaw = Mathf.Atan2(pp.x - p.x, pp.z - p.z) * Mathf.Rad2Deg + faceOff;
                PlaceEnemy(e, p, yaw);
                why = "spot " + p.ToString("F1") + " off " + offs[i].ToString("0") + " d " + ds[k].ToString("0.0") + " floor " + gy.ToString("0.000") + " on " + what;
                return true;
            }
        return false;
    }
    void LookAtPlayer(Vector3 pp, Vector3 from)
    {
        // the camera yaw is the yaw of the direction it looks along, which is from the player to the
        // man, not from the man to the player: the staged frames came out facing a wall 180 degrees
        // away from the soldier they were supposed to show
        float y = Mathf.Atan2(from.x - pp.x, from.z - pp.z) * Mathf.Rad2Deg;
        float dz = Mathf.Max(0.6f, new Vector2(from.x - pp.x, from.z - pp.z).magnitude);
        // pitch is positive downwards in this rig, and CapPose moves the root while the eye sits
        // 1.62 m above it. With the sign the other way every staged frame looked at the sky.
        CapPose(pp, y, Mathf.Atan2((pp.y + 1.62f) - (from.y + 1.0f), dz) * Mathf.Rad2Deg, 0f);
    }
    public string CapStageInfo(int which)
    {
        var e = (capRival >= 0 && capRival < enemies.Count) ? enemies[capRival] : null;
        if (e == null || e.t == null) return "STAGE " + which + " gone";
        Vector3 pp = cc != null ? cc.transform.position : e.t.position;
        var toP = pp - e.t.position; toP.y = 0f;
        float ang = toP.sqrMagnitude > 0.01f ? Vector3.Angle(e.t.forward, toP) : 0f;
        float gy; string what; bool ok = GroundY(e.t.position, out gy, out what);
        float foot = 999f;
        if (e.h != null) { if (e.h.footL != null) foot = e.h.footL.position.y; if (e.h.footR != null) foot = Mathf.Min(foot, e.h.footR.position.y); }
        string s = "STAGE " + which + " " + e.role + " st=" + e.st + " aware=" + e.aware.ToString("0.00") +
                   " react=" + e.react.ToString("0.00") + " shootCd=" + e.shootCd.ToString("0.00") +
                   " burstGap=" + e.burstGap.ToString("0.00") + " reloadT=" + e.reloadT.ToString("0.00") +
                   " sees=" + (Sees(e, e.t.position + Vector3.up * 1.5f, pp + Vector3.up * 1.15f, cc != null ? cc.transform : null, 62f, 78f) ? 1 : 0) +
                   " stT=" + e.stT.ToString("0.0") + " burst=" + e.burst +
                   " alert=" + (e.alert ? 1 : 0) + " toPlayer=" + ang.ToString("0") + "deg d=" + toP.magnitude.ToString("0.0") +
                   " firedAgo=" + (Time.time - e.firedAt).ToString("0.00") + " mag=" + e.mag + " hp=" + e.hp.ToString("0") +
                   " hip=" + (e.hips != null ? (e.hips.position.y - e.t.position.y).ToString("0.00") : "-") +
                   " head=" + (e.h != null && e.h.headBone != null ? (e.h.headBone.position.y - e.t.position.y).ToString("0.00") : "-") +
                   " cover=" + (e.cover == Vector3.zero ? "none" : Vector3.Distance(e.t.position, e.cover).ToString("0.0")) +
                   " rootY=" + e.t.position.y.ToString("0.000") + " floor=" + (ok ? gy.ToString("0.000") : "MISS") +
                   " foot=" + foot.ToString("0.000") + " gap=" + (ok && e.h != null ? (foot - (gy + e.h.sole)).ToString("0.000") : "MISS");
        if (which == 3 && capMate >= 0 && capMate < enemies.Count)
        {
            var mm = enemies[capMate];
            float mgy; string mw; bool mok = GroundY(mm.t.position, out mgy, out mw);
            float mfoot = 999f;
            if (mm.h != null) { if (mm.h.footL != null) mfoot = mm.h.footL.position.y; if (mm.h.footR != null) mfoot = Mathf.Min(mfoot, mm.h.footR.position.y); }
            s += " | mate hp=" + mm.hp.ToString("0") + " rootY=" + mm.t.position.y.ToString("0.000") + " floor=" + (mok ? mgy.ToString("0.000") : "MISS") +
                 " foot=" + mfoot.ToString("0.000") + " gap=" + (mok && mm.h != null ? (mfoot - (mgy + mm.h.sole)).ToString("0.000") : "MISS");
        }
        return s;
    }
    public string CapBoots(int idx)
    {
        if (enemies == null || idx < 0 || idx >= enemies.Count) return "BOOTS no soldier " + idx;
        var e = enemies[idx];
        if (e == null || e.t == null) return "BOOTS no soldier " + idx;
        var p = e.t.position;
        var f = e.t.forward; f.y = 0f;
        if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
        f.Normalize();
        var eye = p + f * 2.4f + Vector3.up * 0.55f;
        var camPos = eye - Vector3.up * 1.62f;
        CapPose(camPos, Mathf.Atan2(p.x - camPos.x, p.z - camPos.z) * Mathf.Rad2Deg,
                Mathf.Atan2(eye.y - (p.y + 0.10f), 2.4f) * Mathf.Rad2Deg, 0f);
        float toe = 999f;
        if (e.h != null)
        {
            if (e.h.toeL != null) toe = e.h.toeL.position.y;
            if (e.h.toeR != null) toe = Mathf.Min(toe, e.h.toeR.position.y);
        }
        float gy; string what; bool ok = GroundY(p, out gy, out what);
        float hip = e.hips != null ? e.hips.position.y - p.y : -1f;
        float head = e.h != null && e.h.headBone != null ? e.h.headBone.position.y - p.y : -1f;
        return "SOLDIER BOOTS " + e.t.name + " " + KindName(e.kind) + " hipAboveRoot=" + hip.ToString("0.000") +
               " headAboveRoot=" + head.ToString("0.000") + " (standing is about hip 0.85 head 1.35, kneeling hip 0.45 head 1.05)" +
               " rootY=" + p.y.ToString("0.000") +
               " toeY=" + toe.ToString("0.000") + " floor=" + (ok ? gy.ToString("0.000") : "MISS") +
               "(" + what + ") gapToeToFloor=" + (ok ? (toe - gy).ToString("0.000") : "MISS") +
               " camY=" + camPos.y.ToString("0.000") + " playerRootY=" + (cc != null ? cc.transform.position.y.ToString("0.000") : "-");
    }
    public float CapStageAngle()
    {
        var e = (capRival >= 0 && capRival < enemies.Count) ? enemies[capRival] : null;
        if (e == null || e.t == null || cc == null) return 999f;
        var toP = cc.transform.position - e.t.position; toP.y = 0f;
        return toP.sqrMagnitude > 0.01f ? Vector3.Angle(e.t.forward, toP) : 999f;
    }
    public bool CapFiredWindow(float a, float b)
    {
        var e = (capRival >= 0 && capRival < enemies.Count) ? enemies[capRival] : null;
        if (e == null) return false;
        float t = Time.time - e.firedAt;
        return t >= a && t <= b;
    }
    void PlaceEnemy(Enemy e, Vector3 p, float yawDeg)
    {
        float gy; string what;
        if (GroundY(p, out gy, out what)) p.y = gy;
        if (e.col != null) e.col.enabled = false;
        e.t.position = p;
        e.t.rotation = Quaternion.Euler(0f, yawDeg, 0f);
        if (e.col != null) e.col.enabled = true;
        e.navTo = -1; e.repath = 0f; e.lastPos = p; e.stT = 0f;
    }
    public int CapRival()
    {
        for (int i = 0; i < enemies.Count; i++) if (enemies[i] != null && enemies[i].team == TeamRival && enemies[i].hp > 0f) return i;
        return -1;
    }
    // stand the player in front of soldier i, looking at him, so a frame can show whether the boots
    // are on the road and whether the soldier noticed
    public bool CapFaceEnemy(int i, float dist)
    {
        if (cc == null || i < 0 || i >= enemies.Count) return false;
        var e = enemies[i]; if (e == null || e.t == null) return false;
        var f = e.t.forward; f.y = 0f;
        if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
        f.Normalize();
        var p = e.t.position + f * dist;
        float gy; string what;
        if (GroundY(p, out gy, out what)) p.y = gy;
        CapPose(p, Mathf.Atan2(-f.x, -f.z) * Mathf.Rad2Deg, -6f, 0f);
        return true;
    }
    public Vector3 CapMid()
    {
        if (enemies.Count == 0) return Vector3.zero;
        Vector3 a = enemies[0].t.position, b = enemies[enemies.Count - 1].t.position;
        return (a + b) * 0.5f;
    }

    static Shader FindShader()
    {
        var s = Shader.Find("Standard");
        if (!s) s = Shader.Find("Legacy Shaders/Diffuse");
        if (!s) s = Shader.Find("Sprites/Default");
        return s;
    }

    // Materials saved by the build script live in Resources so their shader is
    // packed into the player. If one is missing, make it from whatever shader exists.
    Material LoadMat(string name, Color c, float gloss)
    {
        var m = Resources.Load<Material>("FpsMats/" + name);
        if (m == null)
        {
            m = new Material(FindShader());
            m.color = c;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
        }
        return m;
    }

    // A soft white dot on black, used by every flash, spark and smoke quad.
    Texture2D GlowTexture()
    {
        int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d); a *= a;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply();
        return t;
    }

    Mesh Quad()
    {
        var m = new Mesh(); m.name = "Quad";
        m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateBounds();
        return m;
    }

    Material FxMat(string path, Color c, bool additive)
    {
        Shader sh = null;
        // Smoke goes through a built-in particle shader first. The custom smoke shader is the nicer
        // look, but on his phone it compiled to the magenta placeholder, and a built-in shader is
        // guaranteed to exist in a built-in pipeline build.
        if (!additive)
        {
            sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (sh == null) sh = Shader.Find("Particles/Alpha Blended");
        }
        if (sh == null) sh = Resources.Load<Shader>(path);
        if (sh == null) sh = Shader.Find(additive ? "Hidden/BlackoutFx" : "Hidden/BlackoutSmoke");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        if (sh == null) return null;
        var m = new Material(sh);
        m.SetTexture("_MainTex", texGlow);
        m.color = c;
        m.renderQueue = 3100;
        return m;
    }

    // One flat billboard. It fades and grows over `life` seconds and goes back to its pool. A
    // firefight spawns dozens of these a second, and if each one allocated a GameObject and a
    // material the collector would run in the middle of the fight, which is exactly when the frame
    // drops were felt.
    readonly List<Glow> glowPool = new List<Glow>(), smokePool = new List<Glow>();
    Glow GlowFor(bool smoke)
    {
        var pool = smoke ? smokePool : glowPool;
        for (int i = 0; i < pool.Count; i++) if (pool[i].life <= 0f) return pool[i];
        if (pool.Count >= 48)
        {
            // every slot is busy: take the oldest one back, and drop it from the live list so it is
            // not faded twice
            var g0 = pool[0];
            glows.Remove(g0);
            return g0;
        }
        var go = new GameObject(smoke ? "Smoke" : "Glow");
        var mf = go.AddComponent<MeshFilter>(); mf.sharedMesh = quadMesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        var baseMat = smoke ? matSmoke : matTracer;
        Material m = baseMat != null ? new Material(baseMat) : null;
        if (m != null) { m.SetTexture("_MainTex", texGlow); mr.sharedMaterial = m; }
        go.SetActive(false);
        var g = new Glow { t = go.transform, m = m, life = 0f };
        pool.Add(g);
        return g;
    }
    void SpawnGlow(Vector3 p, float s0, float s1, float life, Color c, bool smoke)
    {
        var g = GlowFor(smoke);
        if (g == null || g.t == null) return;
        g.t.gameObject.SetActive(true);
        g.t.position = p;
        g.t.rotation = Quaternion.LookRotation(cam != null ? -cam.forward : Vector3.back);
        g.t.localScale = Vector3.one * s0;
        g.life = life; g.max = life; g.s0 = s0; g.s1 = s1; g.c = c;
        if (g.m != null) g.m.color = c;
        glows.Add(g);
    }

    // Muzzle flash: three crossed quads on the muzzle plus the light, both gone in 45 ms.
    void BuildFlash()
    {
        var holder = new GameObject("Flash").transform; holder.SetParent(muzzle, false);
        holder.localPosition = new Vector3(0f, 0f, 0.02f);
        for (int i = 0; i < 3; i++)
        {
            var q = new GameObject("FlashQuad").transform; q.SetParent(holder, false);
            q.localRotation = Quaternion.Euler(0f, 0f, i * 30f);
            q.localScale = new Vector3(0.17f, 0.17f, 1f);
            var mf = q.gameObject.AddComponent<MeshFilter>(); mf.sharedMesh = quadMesh;
            var mr = q.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = matTracer;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        flashQuad = holder;
        holder.gameObject.SetActive(false);
    }

    void MuzzleFlash()
    {
        if (Look.MuzzleLight && muzzleLight != null) muzzleLight.intensity = 7f;
        flashT = 0.045f;
        if (flashQuad != null)
        {
            flashQuad.gameObject.SetActive(true);
            flashQuad.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            flashQuad.localScale = Vector3.one * UnityEngine.Random.Range(0.85f, 1.25f);
        }
    }


    // The lamps the maps build, and the viewmodel fill light, lean the same way as the sky, but only
    // just: a lamp keeps very nearly its own colour, so a warm lamp still looks warm and the room it
    // lights does not turn monochrome.
    void ApplyRedLights()
    {
        var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        int n = 0;
        for (int i = 0; i < lights.Length; i++)
        {
            var l = lights[i];
            if (l == null || l.type == LightType.Directional) continue;
            var c = l.color;
            l.color = new Color(Mathf.Lerp(c.r, 1f, 0.10f), c.g * 0.95f, c.b * 0.91f);
            n++;
        }
        Debug.Log("LIGHT: red rig applied, " + n + " point lights tinted");
    }

    // THE RIG TEST'S LIGHTING, WORD FOR WORD. Flat ambient at the rig test's own colour, one warm
    // sun at 48/-35, no skybox, no fog, and the camera cleared to the rig test's grey. This runs only
    // on the rig test map; the district's own lighting below is untouched.
    void BuildRigTestLighting()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.5f);
        RenderSettings.skybox = null;
        RenderSettings.fog = false;
        var sunGo = new GameObject("RigSun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.15f;
        sun.color = new Color(1f, 0.96f, 0.9f);
        sun.shadowStrength = 0.72f;
        sunGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        var c = camComp != null ? camComp : (cam != null ? camComp = cam.GetComponent<Camera>() : Camera.main);
        if (c != null) { c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.16f, 0.18f, 0.21f); }
        Debug.Log("RIGENV: rig test environment applied, skybox off, flat ambient 0.42/0.44/0.50, sun 1.15 at 48/-35, fog off, clear solid");
    }

    void BuildLighting()
    {
        if (Level.Index == Level.RigTestEnv) { BuildRigTestLighting(); return; }
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        var sunGo = new GameObject(DayLight ? "Sun" : "Moon");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        if (DayLight)
        {
            // Daylight, at his request: he could not pick the squad out of the yard at night and said
            // the light might be the reason. Bright sky ambient, one warm sun, light haze instead of
            // black fog. It is also the cheaper path: the yard's lamp lights are off in daylight, so
            // the phone shades with one directional light and the ambient only.
            RenderSettings.skybox = null;
            // a light red lean, at his request and then narrowed at his word ("a small proportion"): the
            // sky ambient, the ground bounce and the haze carry a little red and the sun is barely warmed.
            // The whole point is a cast you feel on the scene, not a red filter over it - skin and the
            // uniforms have to keep their own colour, so the green and blue channels only come down a
            // little and nothing is boosted to compensate
            RenderSettings.ambientSkyColor = new Color(0.64f, 0.58f, 0.58f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.50f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.33f, 0.27f, 0.24f);
            // the haze is its own colour, clearly darker and warmer than the sky behind it, and it
            // finishes inside the far clip plane. A fog the colour of the sky is not haze, it is an
            // eraser: the ground and the sky became the same pale grey and the street read as empty
            RenderSettings.fogColor = new Color(0.46f, 0.40f, 0.39f);
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 148f;
            FpsSettings.ApplySceneShadows(FpsSettings.MoodDay);
            sun.color = new Color(1f, 0.93f, 0.86f);
            sun.intensity = 1.12f;
            sun.shadowStrength = 0.72f;
            sunGo.transform.rotation = Quaternion.Euler(58f, 32f, 0f);
        }
        else
        {
            var skyMat = Resources.Load<Material>("FpsMats/Sky");
            if (skyMat != null) { RenderSettings.skybox = skyMat; }
            // The game wears the menu's palette: a near-black night, a cold sky above and a warm red
            // bounce from the ground, so the shadows carry the same crimson the interface does.
            // A NIGHT THAT CAN BE SEEN. The old numbers put the ambient at a tenth of white and the sun at
            // 0.46, which is dark enough that every surface facing away from the sun came out at 7 per cent
            // grey - a black shape against whatever was behind it. The palette is the same; the level it is
            // played at is not. One change, so the next frame says whether this was the fault.
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.21f, 0.26f);
            RenderSettings.ambientEquatorColor = new Color(0.23f, 0.17f, 0.17f);
            RenderSettings.ambientGroundColor = new Color(0.17f, 0.10f, 0.096f);
            RenderSettings.fogColor = new Color(0.075f, 0.048f, 0.050f);
            RenderSettings.fogStartDistance = 35f;
            RenderSettings.fogEndDistance = 115f;
            sun.color = new Color(0.50f, 0.55f, 0.68f);
            sun.intensity = 0.92f;
            sun.shadowStrength = 0.85f;
            sunGo.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        sun.shadows = LightShadows.Soft;
        // the one directional light, kept: the time of day moves this light rather than making another
        sunLight = sun;
        // pixel light count belongs to the quality preset (FpsSettings), which runs before this and
        // would otherwise be overwritten here, pinning every phone to eight lights.
    }

    GameObject Box(string n, Vector3 pos, Vector3 size, Material m, bool collide = true)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = n;
        g.transform.position = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = m;
        if (!collide) { var c = g.GetComponent<Collider>(); if (c) Destroy(c); }
        return g;
    }

    void BuildLevel()
    {
        const float S = 50f, H = 5f;
        Box("Floor", new Vector3(0, -0.5f, 0), new Vector3(S * 2, 1, S * 2), matGrey);
        // outer walls
        Box("WallN", new Vector3(0, H / 2, S), new Vector3(S * 2, H, 1), matDark);
        Box("WallS", new Vector3(0, H / 2, -S), new Vector3(S * 2, H, 1), matDark);
        Box("WallE", new Vector3(S, H / 2, 0), new Vector3(1, H, S * 2), matDark);
        Box("WallW", new Vector3(-S, H / 2, 0), new Vector3(1, H, S * 2), matDark);

        // central two-level block with ramps
        Box("Plat1", new Vector3(0, 0.75f, 0), new Vector3(16, 1.5f, 16), matDark);
        Box("Plat2", new Vector3(0, 2.25f, 0), new Vector3(8, 1.5f, 8), matGrey);
        var r1 = Box("Ramp1", new Vector3(0, 0.7f, -13f), new Vector3(6, 0.4f, 12f), matCrate);
        r1.transform.rotation = Quaternion.Euler(-7.2f, 0, 0);
        var r2 = Box("Ramp2", new Vector3(11f, 1.5f, 0), new Vector3(10f, 0.4f, 5), matCrate);
        r2.transform.rotation = Quaternion.Euler(0, 0, 8.5f);
        Box("Step1", new Vector3(-9.5f, 0.375f, 0), new Vector3(3, 0.75f, 5), matGrey);
        Box("Step2", new Vector3(-8f, 0.75f, 0), new Vector3(3, 1.5f, 5), matGrey);

        // cover: crates and pillars on a fixed seed so every run is the same level
        var rng = new System.Random(7);
        for (int i = 0; i < 26; i++)
        {
            float x = (float)(rng.NextDouble() * 80 - 40);
            float z = (float)(rng.NextDouble() * 80 - 40);
            if (Mathf.Abs(x) < 15 && Mathf.Abs(z) < 15) { x += Mathf.Sign(x == 0 ? 1 : x) * 18; }
            float sz = 1.2f + (float)rng.NextDouble() * 1.6f;
            var b = Box("Crate" + i, new Vector3(x, sz / 2, z), new Vector3(sz, sz, sz), matCrate);
            b.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 90, 0);
        }
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 2 / 8;
            Box("Pillar" + i, new Vector3(Mathf.Cos(a) * 30, 2.5f, Mathf.Sin(a) * 30), new Vector3(1.6f, 5, 1.6f), matDark);
        }
        // long low walls make lanes
        Box("Lane1", new Vector3(-24, 0.8f, 18), new Vector3(14, 1.6f, 0.8f), matGrey);
        Box("Lane2", new Vector3(24, 0.8f, -18), new Vector3(14, 1.6f, 0.8f), matGrey);
        Box("Lane3", new Vector3(22, 0.8f, 24), new Vector3(0.8f, 1.6f, 12), matGrey);
        Box("Lane4", new Vector3(-22, 0.8f, -24), new Vector3(0.8f, 1.6f, 12), matGrey);
    }

    void BuildPlayer()
    {
        var go = new GameObject("Player");
        go.transform.position = Level.PlayerStart;
        cc = go.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0);
        cc.stepOffset = 0.45f; cc.slopeLimit = 50f; cc.skinWidth = 0.05f;
        // the man you play has a body of his own: it follows him, casts his shadow and shows when he
        // looks down. The viewmodel, the hands rig and the weapon pose are not involved.
        PlayerBody.Attach(go, this);

        camRig = new GameObject("CamRig").transform;
        camRig.SetParent(go.transform, false);
        camRig.localPosition = new Vector3(0, 1.62f, 0);

        var camGo = new GameObject("Camera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(camRig, false);
        var c = camGo.AddComponent<Camera>();
        c.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        c.backgroundColor = DayLight ? new Color(0.66f, 0.73f, 0.82f) : new Color(0.03f, 0.04f, 0.08f);
        c.fieldOfView = 65f;
        c.nearClipPlane = 0.05f;
        c.farClipPlane = 150f;
        // the man you play has a body under this camera and it is drawn: looking down shows his chest,
        // his legs and his boots instead of empty ground. His head is not on the mesh (PlayerBody cuts it
        // the same way it cuts the arms), so the camera at 1.62 m is not inside a closed head, and the
        // viewmodel, the hands rig and the weapon pose are untouched.
        c.cullingMask |= 1 << PlayerBody.BodyLayer;
        Debug.Log("CAM: body layer " + PlayerBody.BodyLayer + " is drawn by the fps camera, mask " + c.cullingMask);
        c.allowMSAA = true;
        // Wide range colour, driven by the quality preset: without it the bloom clips to white and
        // the tone map has nothing to roll off.
        c.allowHDR = FpsSettings.hdrOn;
        camGo.AddComponent<AudioListener>();
        cam = camGo.transform;
        WeaponLod.Focus = cam;
        camComp = camGo.GetComponent<Camera>();
        post = camGo.AddComponent<PostFX>();
        postRef = post;   // the panel's switch needs it while no player is on screen
        // the night stack: bloom, occlusion, tone map, grade, vignette, grain. It is attached here
        // because this game builds its camera in code, and it says in the log whether it came up.
        NightFX.Attach(camGo);
        // and the measured BF3 Operation Metro grade over it: the ambient, the fog, the moon, the lamps and
        // their emissive, and the post stack with the LUT. It owns the look, so the night volume is switched
        // off inside it rather than stacked on top.
        MetroGrade.Apply(camGo);
        Sfx.Ensure(gameObject);
        ApplyViewDist();
        ApplyPost();
        // what the frame is actually made of, once, at the only moment it can be said: every camera in
        // the scene and what it would draw, and which image effects are live. A second camera over the
        // game camera, an empty mask or a leftover target texture reads on the phone as a world that is
        // not there while the touch and the sound still work.
        DumpCameras();
        Debug.Log("GFX api=" + SystemInfo.graphicsDeviceType + " compute=" + SystemInfo.supportsComputeShaders
                  + " rp=" + (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
                  + " ppv2=" + NightFX.Active + " postfx=" + (post != null && post.enabled)
                  + " hdr=" + (camComp != null && camComp.allowHDR));
        try { BlackoutDiag.FileNote("GFX api=" + SystemInfo.graphicsDeviceType + " ppv2=" + NightFX.Active + " postfx=" + (post != null && post.enabled)); } catch (Exception) { }

        camGoRef = camGo;
        weapon = new GameObject("Weapon").transform;
        weapon.SetParent(cam, false);
        weapon.localPosition = new Vector3(0.22f, -0.22f, 0.45f);
        ApplyAttachments();
        BuildWeaponModel(0);
        // a model that finishes loading rebuilds the weapon only if it is the one in the hands
        WeaponModels.Loaded = id =>
        {
            if (weapon == null) return;
            if (curW >= 0 && curW < WeaponCatalog.Count && WeaponCatalog.All[curW].modelKey == id) BuildWeaponModel(curW);
            if (enemies != null)
                for (int i = 0; i < enemies.Count; i++)
                    if (enemies[i] != null && enemies[i].gunModelFor == id) { enemies[i].gunModelFor = null; FitEnemyGun(enemies[i]); }
        };
        // THE OLD VIEWMODEL IS NOT BUILT AT ALL ANY MORE. It is not hidden and not disabled: the template
        // arms are never created, so there is nothing left in the path that can draw them. The rig test
        // proved the ready-made model and its weapon render and animate on his phone, so that model is the
        // viewmodel and it is the only one.
        // the unified grip rig takes over the viewmodel when the CC-BY hands model is in the build
        // THE VIEWMODEL HE APPROVED IS THE ONE IN THE FRAME NOW. He pointed at the test build - the soldier's
        // own arms holding the ready-made AKM from the hand bone - and said that was the one that worked, with
        // only the shake and the animation wrong. So the old arms rig is not built at all, and this rig is
        // added to the camera instead. The three things the old path did are done here, so nothing from the
        // previous viewmodel is drawn behind it: the template arms go, the game's own weapon renderers go, and
        // the player body's arms are collapsed into the shoulders. Two pairs of arms in one frame is worse
        // than one bad pair, and that was the bug that took a week to find.
        handsRig = null;
        try
        {
            if (cam != null)
            {
                // THE PACK, WHEN THE BUILD HAS IT, IS THE VIEWMODEL AND OUR RIG IS NEVER BUILT. Its arms and
                // its weapon are one authored hierarchy with its own animators, so there is no grip to solve
                // and no pose to invent - the clips carry both. A build without the pack in Resources takes
                // the branch below and nothing changes.
                // THE ACR IS THE VIEWMODEL. It is tried first and the other two are only fallbacks, so a
                // build without the model in Resources behaves exactly as it did before.
                // THE SKETCHFAB PAIR IS THE VIEWMODEL WHEN THE BUILD HAS IT, AND THE OLD ONE IS NOT BUILT AT
                // ALL. Until this line the game never created SkFpsViewmodel - only the capture pass did -
                // so every normal frame, and every frame the story branch films, drew the old ACR path. The
                // pair is two CC-BY files, the arms and the AKM, and its build either succeeds and reports
                // its own numbers or fails and falls back, so a build without them behaves as before.
                SkFpsViewmodel skVm = null;
                if (Resources.Load<GameObject>("Sketchfab/AkmViewmodel/arms") != null
                    && Resources.Load<GameObject>("Sketchfab/AkmViewmodel/akm_rifle") != null)
                {
                    var vmCam = cam.GetComponent<Camera>();
                    skVm = cam.gameObject.GetComponent<SkFpsViewmodel>();
                    if (skVm == null) skVm = cam.gameObject.AddComponent<SkFpsViewmodel>();
                    bool skOk = false;
                    try { skOk = skVm.Build(vmCam); }
                    catch (System.Exception e) { HLog("SKVM: build threw " + e.Message); }
                    if (!skOk)
                    {
                        HLog("SKVM: build failed, the ACR is built instead: " + skVm.Report);
                        // plain Destroy: "Object" is ambiguous in this file, which is how run 141 failed to
                        // compile. The file's own style is Destroy(x) with no qualifier.
                        try { Destroy(skVm); } catch { }
                        skVm = null;
                    }
                    else
                    {
                        skVm.GameProbe = true;
                        HLog("SKVM: the sketchfab pair is the viewmodel, " + skVm.Report
                             + " | world fov " + (vmCam != null ? vmCam.fieldOfView.ToString("F0") : "none"));
                    }
                }
                var acrPrefab = skVm != null ? null : AcrViewmodel.LoadPrefab();
                var acrClips = acrPrefab != null ? AcrViewmodel.LoadClipsFromResources() : null;
                if (acrPrefab != null && acrClips != null && acrClips.Length > 0)
                {
                    AcrViewmodel.PendingClips = acrClips;
                    acrVm = cam.gameObject.GetComponent<AcrViewmodel>();
                    if (acrVm == null) acrVm = cam.gameObject.AddComponent<AcrViewmodel>();
                    if (!acrVm.BuildNow(cam.transform)) acrVm = null;
                    // THE APPROVED VIEWMODEL IS THE AKM RIG. One free CC-BY asset carries both arms, both
                    // hands and the AKM with its Idle, Reload and Shoot clips, so there is no grip to solve.
                    // The frames Mohamed approved came from this exact path; without this line the apk would
                    // still show the old rig that took a week to get wrong.
                    if (acrVm != null && AcrViewmodel.RigAvailable("Hands/AkmRig/akm"))
                    {
                        AcrViewmodel.PendingAkmClips = AcrViewmodel.LoadRigClips("Hands/AkmRig");
                        string rigNote = acrVm.UseAkmViewmodel("Hands/AkmRig/akm");
                        // THE MATERIAL HE PICKED. He was shown the pack's flat colours beside these and chose
                        // these, so the game wears them: generated steel, wood and cloth with a reflection
                        // cube, no download and no licence.
                        string matNote = acrVm.ApplyRigMaterials();
                        // THE WEAPON IS ALWAYS NARROWER THAN THE WORLD, by fifteen degrees at the hip and
                        // twenty five aimed. At the 70 the reference uses that is 55 and 45; the player's
                        // slider moves both together, so the pair never drifts apart.
                        acrVm.HipFov = Mathf.Clamp(FpsSettings.fov - 15f, 40f, 100f);
                        acrVm.AdsFov = Mathf.Clamp(FpsSettings.fov - 25f, 30f, 70f);
                        HLog("HANDS: rig " + rigNote + " | " + matNote + " | fov world " + FpsSettings.fov
                             + " gun " + acrVm.HipFov.ToString("F0") + "/" + acrVm.AdsFov.ToString("F0"));
                    }
                    // THE LINE THAT SETTLES IT: whether the ACR is the rig in the frame, how many renderers
                    // it has on, how many clips came off Resources, and where the aim sits.
                    HLog("HANDS: ACR " + (acrVm != null ? acrVm.Describe() : "BUILD FAILED, falling back"));
                    // the pair is on its own layer and drawn by its own camera, so the world camera must
                    // not draw it a second time through the street geometry
                    // THE LAYER STAYS ON THE WORLD CAMERA. The reference keeps it there, and the viewmodel
                    // camera clears depth and draws last, so the pair is drawn twice and the near copy is the
                    // one the player sees. If that ever shows through, this is the line to bring back.
                    var worldCam = cam.GetComponent<Camera>();
                    if (acrVm != null && worldCam != null && worldCam.cullingMask == 0) worldCam.cullingMask = ~0;
                }
                var packPrefab = acrVm != null ? null : PackViewmodel.LoadPrefab();
                if (packPrefab != null)
                {
                    packVm = cam.gameObject.GetComponent<PackViewmodel>();
                    if (packVm == null) packVm = cam.gameObject.AddComponent<PackViewmodel>();
                    if (!packVm.BuildNow(cam.transform)) packVm = null;
                }
                if (acrVm != null)
                {
                    if (armRoot != null) armRoot.gameObject.SetActive(false);
                    if (weapon != null)
                        foreach (var r in weapon.GetComponentsInChildren<Renderer>(true))
                            if (r != null) r.enabled = false;
                    gameWeaponHidden = true;
                    if (cc != null) PlayerBody.CollapseArmsNow(cc.transform, acrVm.transform);
                }
                else if (packVm != null)
                {
                    if (armRoot != null) armRoot.gameObject.SetActive(false);
                    if (weapon != null)
                        foreach (var r in weapon.GetComponentsInChildren<Renderer>(true))
                            if (r != null) r.enabled = false;
                    gameWeaponHidden = true;
                    if (cc != null) PlayerBody.CollapseArmsNow(cc.transform, packVm.transform);
                }
                else if (skVm == null)
                {
                    fpArms = cam.gameObject.GetComponent<FPArmsRig>();
                    if (fpArms == null) fpArms = cam.gameObject.AddComponent<FPArmsRig>();
                    if (fpArms != null)
                    {
                        fpArms.DriveFromGame = true;
                        // THE LAB ROOM IS NOT PART OF THE GAME. This rig builds a wall, a floor, a car, a door and
                        // two directional lights around itself when TestScene is on, and it is on by default: the
                        // lab was the burnt-out white surface on the right of the capture frames and it draws a
                        // pair of hands of its own, which is the glove that kept showing up in the middle of the
                        // picture. The game builds the world; the rig only builds the arms.
                        fpArms.TestScene = false;
                        if (armRoot != null) armRoot.gameObject.SetActive(false);
                        if (weapon != null)
                            foreach (var r in weapon.GetComponentsInChildren<Renderer>(true))
                                if (r != null) r.enabled = false;
                        gameWeaponHidden = true;
                        if (cc != null) PlayerBody.CollapseArmsNow(cc.transform, fpArms.transform);
                    }
                }
                else
                {
                    // THE SKETCHFAB PAIR IS THE ONLY VIEWMODEL IN THE FRAME. This branch used to fall through
                    // to the arms rig above whenever the ACR and the pack were absent - and the sketchfab
                    // pair is built on that same path, so the game attached a SECOND viewmodel on top of it
                    // and drew it with its own camera at 0.36 scale. Every number the pair reported was
                    // right and the picture was wrong, because the forearm in the picture belonged to the
                    // other rig. The pair is in the frame, so nothing else is built: the weapon of the game
                    // itself goes dark and the body arms collapse into the shoulders, exactly as the other
                    // three branches do, and no rig is attached.
                    if (armRoot != null) armRoot.gameObject.SetActive(false);
                    if (weapon != null)
                        foreach (var r in weapon.GetComponentsInChildren<Renderer>(true))
                            if (r != null) r.enabled = false;
                    gameWeaponHidden = true;
                    if (cc != null) PlayerBody.CollapseArmsNow(cc.transform, skVm.transform);
                    skVmOwnsFrame = true;
                    // THE GAME WEAPON OBJECT IS SWITCHED OFF WHOLE, NOT JUST ITS RENDERERS. It is rebuilt during
                    // play - "the game weapon renderers off again" is that rebuild - and every rebuild builds
                    // parts, a muzzle, a fill light and attachments under it. The pair does not need any of
                    // that, and while it stayed live the rifle of the pair came back from a frame with a box
                    // twice as wide as the one it was built with, which is something inside it moving rather
                    // than the root turning. Its transform is left intact, so the muzzle and the ammo path
                    // still read a position.
                    if (weapon != null) weapon.gameObject.SetActive(false);
                    HLog("SKVM: no second rig attached, the game weapon object is off and the body arms are collapsed");
                }

                // ONE OWNER, ENFORCED EVERY FRAME. Whatever the branches above built, exactly one of these
                // roots may draw. The others are switched off and the log says so, so two rigs can no longer
                // coexist by accident the way they did for a week.
                try
                {
                    var vo = cam.gameObject.GetComponent<ViewmodelOwner>();
                    if (vo == null) vo = cam.gameObject.AddComponent<ViewmodelOwner>();
                    Transform live = skVm != null ? skVm.transform
                        : acrVm != null ? acrVm.transform
                        : packVm != null ? packVm.transform
                        : fpArms != null ? fpArms.transform : null;
                    string liveName = skVm != null ? "the sketchfab pair"
                        : acrVm != null ? "the ACR pair"
                        : packVm != null ? "the pack pair"
                        : fpArms != null ? "FPArmsRig" : "none";
                    vo.Take(live, liveName, new Transform[]
                    {
                        skVm != null ? skVm.transform : null,
                        acrVm != null ? acrVm.transform : null,
                        packVm != null ? packVm.transform : null,
                        fpArms != null ? fpArms.transform : null,
                        handsRig != null ? handsRig.transform : null
                    }, cc != null ? cc.transform : null);
                    HLog("VIEWMODEL: owner " + liveName + " | one rig only " + vo.OneRigOnly());
                }
                catch (Exception e) { BlackoutDiag.Record("ViewmodelOwner", e); }
            }
        }
        catch (Exception e) { BlackoutDiag.Record("FPArmsRig", e); fpArms = null; }
        HLog("HANDS: viewmodel " + (acrVm != null ? "the ACR pair, ACR VM Cam, body arms collapsed"
            : packVm != null ? "the pack's own pair, P_LPSP_FP_CH, body arms collapsed"
            : fpArms != null ? "FPArmsRig attached, body arms collapsed"
            : "the sketchfab pair alone, no second rig"));
        // the viewmodel arms wear the chosen character's colour: the body under the camera is him, and
        // hands in somebody else's sleeve read as two people in one frame
        if (handsRig != null) handsRig.SetUniform(LookUniform);
        HLog("HANDS: attach " + (handsRig != null ? "ok" : "FAILED, old arms stay"));
        if (handsRig != null)
        {
            if (armRoot != null) armRoot.gameObject.SetActive(false);
            // THE SECOND RIFLE. The old viewmodel's arms were hidden and its weapon was not, and the ready-made
            // model carries its own rifle: both were drawn, and he saw two guns in one frame - "وفي سلاحين مش
            // سلاح". Every renderer under the old weapon is switched off, and the paths are logged so the next
            // log names what was left on if anything still is. The object itself stays, because the muzzle, the
            // attachments and the ammo path read its transform.
            int offArms = 0, offGun = 0;
            var paths = new System.Text.StringBuilder();
            if (armRoot != null)
                foreach (var r in armRoot.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled) continue;
                    r.enabled = false; offArms++;
                    if (paths.Length < 600) paths.Append(TPath(r.transform)).Append(' ');
                }
            // UNLESS THE RIG IS HOLDING IT. The socket rig takes the game's own weapon as the viewmodel and
            // aligns the hands to its grip and bore; hiding that weapon is what made his rifle disappear
            // entirely ("مبقاش في سلاح"). In that case the weapon stays on and the model's own rifle is the
            // one that goes, so exactly one rifle is drawn - the one in the hands.
            bool rigHoldsTheWeapon = handsRig.HoldingWeapon;
            // the model carries its own rifle, so the game's weapon stays hidden from here on, rebuilds included
            gameWeaponHidden = !rigHoldsTheWeapon;
            if (rigHoldsTheWeapon) handsRig.SetModelRifle(false);
            else if (weapon != null)
                foreach (var r in weapon.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled) continue;
                    r.enabled = false; offGun++;
                    if (paths.Length < 600) paths.Append(TPath(r.transform)).Append(' ');
                }
            // THE SECOND HAND. The rig test rig adds its own arms to a frame that already has a player body
            // under the camera, so his frame showed a hand that holds nothing. Every renderer on the player
            // that names itself arm, hand or sleeve is switched off - except anything under the rig itself,
            // because that subtree is the hand that DOES hold the weapon. The count and the paths are logged,
            // so if the extra hand is somewhere else the next log says this pass found nothing.
            int offBodyArms = 0;
            var bodyPaths = new System.Text.StringBuilder();
            var playerRoot = cc != null ? cc.transform : null;
            if (playerRoot != null)
                foreach (var r in playerRoot.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled) continue;
                    if (r.transform.IsChildOf(transform)) continue;          // the rig's own arms stay
                    if (handsRig != null && r.transform.IsChildOf(handsRig.transform)) continue;
                    string rn = r.name.ToLowerInvariant();
                    if (!(rn.Contains("arm") || rn.Contains("hand") || rn.Contains("sleeve"))) continue;
                    r.enabled = false; offBodyArms++;
                    if (bodyPaths.Length < 400) bodyPaths.Append(TPath(r.transform)).Append(' ');
                }
            HLog("HANDS: player body arm/hand renderers off " + offBodyArms + " [" + bodyPaths + "]");
            // AND THE BODY'S OWN ARMS GO, WHICH IS THE ACTUAL FIX. The renderer filter above found none of
            // them because the player's body is one skinned mesh with no "arm" in its name, and it keeps
            // its arms whenever the arm solver binds - so the body drew a pair of arms while the rig drew a
            // pair of its own in front of the same camera. The body's arm bones are collapsed into the
            // shoulder, the same way the head is already cut.
            if (HandsRig.RigTestMode && cc != null)
                PlayerBody.CollapseArmsNow(cc.transform, handsRig != null ? handsRig.transform : null);
            // THE HAND CENSUS. That pass found 0 on his build, so the second hand is not on the player body
            // and this filter is looking in the wrong place. This lists every renderer in the scene whose
            // name or mesh says arm, hand, sleeve or glove, with its full path, whether it is enabled, and
            // whether it hangs off the rig; and it counts the hand rigs and the player bodies alive. One
            // line in the log then names the hand instead of another build guessing at it.
            {
                var census = new System.Text.StringBuilder();
                int handRenders = 0;
                var allR = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
                for (int i = 0; i < allR.Length; i++)
                {
                    var r = allR[i];
                    if (r == null) continue;
                    string rn = r.name.ToLowerInvariant();
                    string mn = "";
                    var smr = r as SkinnedMeshRenderer;
                    if (smr != null && smr.sharedMesh != null) mn = smr.sharedMesh.name.ToLowerInvariant();
                    bool hit = rn.Contains("arm") || rn.Contains("hand") || rn.Contains("sleeve") || rn.Contains("glove")
                            || mn.Contains("arm") || mn.Contains("hand");
                    if (!hit) continue;
                    handRenders++;
                    if (census.Length < 900)
                        census.Append(TPath(r.transform)).Append(r.enabled ? " ON" : " off")
                              .Append(r.transform.IsChildOf(transform) ? "[rig] " : "").Append("| ");
                }
                int rigs = UnityEngine.Object.FindObjectsByType<HandsRig>(FindObjectsSortMode.None).Length;
                int bodies = UnityEngine.Object.FindObjectsByType<PlayerBody>(FindObjectsSortMode.None).Length;
                HLog("HANDS: hand census " + handRenders + " renderers, hand rigs " + rigs + ", player bodies " + bodies
                     + " [" + census + "]");
            }
            HLog("HANDS: rig is the viewmodel, old arms hidden, " + (rigHoldsTheWeapon
                 ? "the game's weapon stays on and the model's own rifle is off (the rig is holding it)"
                 : "old weapon renderers off " + offGun) + " (arms " + offArms + ") [" + paths + "]");
        }
        // THE BLOCKY WHITE GLOVES ARE GONE TOO. They were the fallback that drew a white hand when the
        // model did not load, and on his phone they were what he saw. A missing model now means no hands,
        // which is honest and visible, instead of a white hand that looks like a material bug.
    }

    Transform Part(Transform parent, Vector3 lp, Vector3 size)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var col = g.GetComponent<Collider>(); if (col) Destroy(col);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp; g.transform.localScale = size;
        var r = g.GetComponent<Renderer>(); r.sharedMaterial = matGun;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g.transform;
    }

    // ---------------------------------------------------------------- enemies
    static readonly Color[] MetroTint = { new Color(0.24f,0.30f,0.44f), new Color(0.27f,0.33f,0.47f), new Color(0.21f,0.27f,0.40f), new Color(0.30f,0.36f,0.50f) };
    static readonly Color[] StreetTint = { new Color(0.40f,0.34f,0.24f), new Color(0.44f,0.36f,0.22f), new Color(0.36f,0.30f,0.21f), new Color(0.46f,0.38f,0.26f) };
    static readonly List<Vector3> metroSpawns = new List<Vector3>(), streetSpawns = new List<Vector3>();
    // the anchors inside the flats. They are not in streetSpawns on purpose: the street pool is
    // filtered by distance from the player (35 m out for the other squad), and a flat is 5 to 20 m
    // away, so a flat anchor in that list could never be chosen for the men it exists for.
    static readonly List<Vector3> flatSpawns = new List<Vector3>();
    static void SplitSpawns()
    {
        if (flatSpawns.Count == 0) foreach (var s in Level.InteriorSpawns) flatSpawns.Add(s);
        if (metroSpawns.Count > 0) return;
        foreach (var s in Level.Spawns) (s.y < -1f ? metroSpawns : streetSpawns).Add(s);
        if (metroSpawns.Count == 0) metroSpawns.Add(Level.PlayerStart);
        if (streetSpawns.Count == 0) streetSpawns.Add(Level.PlayerStart + Vector3.up * 3.2f);
        // The authored spawn points are 46 to 120 m from where he starts, and the minimap only covers
        // 35 m, so the first thing a match showed him was an empty street and voices with nothing to
        // shoot at. These four points sit 14 to 18 m out on his own level, on the floor found by a
        // downward ray, so the squad is inside the minimap from the first second.
        var ps = Level.PlayerStart;
        var mine = ps.y < -1f ? metroSpawns : streetSpawns;
        for (int k = 0; k < 4; k++)
        {
            float ka = k * Mathf.PI * 0.5f + 0.55f;
            // walk the ring until the spot is clear: a spawn inside the bus or a container drew the
            // soldier from the waist up out of a wall, which reads the same as sunk in the ground
            var cand = ps + new Vector3(Mathf.Cos(ka) * 16f, 0f, Mathf.Sin(ka) * 16f);
            for (int t2 = 0; t2 < 10; t2++)
            {
                var c2 = ps + new Vector3(Mathf.Cos(ka + t2 * 0.628f) * 16f, 0f, Mathf.Sin(ka + t2 * 0.628f) * 16f);
                cand = c2;
                if (!Physics.CheckSphere(c2 + Vector3.up * 0.95f, 0.55f, ~0, QueryTriggerInteraction.Ignore)) break;
            }
            RaycastHit fh;
            if (Physics.Raycast(cand + Vector3.up * 4f, Vector3.down, out fh, 14f, ~0, QueryTriggerInteraction.Ignore)) cand.y = fh.point.y;
            else cand.y = ps.y;
            mine.Insert(0, cand);
            // one level: both squads start in the ring, or the player's own team would stand on him
            if (ps.y >= -1f && !Level.HasUnderground) metroSpawns.Insert(0, cand);
        }
    }
    static Vector3 SpawnPoint(int team, int i) { return SpawnPoint(team, i, Level.PlayerStart); }
    // The pool is measured from the point the men are coming back to, not from where the match started.
    // Built around PlayerStart it was thirty-five metres from the match's first frame and five from the
    // player ten minutes later, which is how a reinforcement arrived in his face: the distance filter
    // was right, it was measuring to the wrong place.
    static Vector3 SpawnPoint(int team, int i, Vector3 from)
    {
        SplitSpawns();
        var pool = SpawnPool(team, from);
        return SpawnPointAt(pool, team, i, i);
    }

    // The candidate anchors for a side, measured from the point the men are coming back to. Split out of
    // SpawnPoint so the deploy code can walk the anchors one by one instead of taking whatever index the
    // arithmetic lands on, and so it can tell which anchor a man actually used.
    static List<Vector3> SpawnPool(int team, Vector3 from)
    {
        Vector3 origin = from;
        var pool = new List<Vector3>();
        // The police stand in the street around the player, close enough to be part of the scene and
        // far enough that they are not standing on him. The other squad starts out of sight, at least
        // thirty-five metres out, so the first contact is a contact and not a spawn in the player's
        // face. Team 0 used to spawn underground with the metro, which is why nobody ever saw them.
        foreach (var s in streetSpawns)
        {
            float ds = Vector3.Distance(s, origin);
            if (team == TeamPlayer ? (ds >= 10f && ds <= 25f) : ds >= 35f) pool.Add(s);
        }
        if (pool.Count == 0)
        {
            // the map never gave us a ring that wide: nearest four escort the player, farthest four
            // are the other squad, so the two sides still start apart instead of on top of each other
            var all = new List<Vector3>(streetSpawns);
            if (all.Count == 0) all.Add(origin + Vector3.forward * 6f);
            all.Sort((x, y) => Vector3.Distance(x, origin).CompareTo(Vector3.Distance(y, origin)));
            int take = Mathf.Min(4, all.Count);
            pool = team == TeamPlayer ? all.GetRange(0, take) : all.GetRange(Mathf.Max(0, all.Count - take), take);
        }
        if (pool.Count == 0) pool.Add(origin + Vector3.forward * 6f);
        return pool;
    }

    // the anchors inside the flats, for the men whose home is one of them
    static List<Vector3> InteriorPool() { return new List<Vector3>(flatSpawns); }

    static bool IsInterior(Vector3 p)
    {
        for (int i = 0; i < flatSpawns.Count; i++) if (Vector3.Distance(flatSpawns[i], p) < 0.8f) return true;
        return false;
    }

    static List<Vector3> WithoutInterior(List<Vector3> pool)
    {
        var keep = new List<Vector3>();
        for (int i = 0; i < pool.Count; i++) if (!IsInterior(pool[i])) keep.Add(pool[i]);
        return keep.Count > 0 ? keep : pool;
    }

    // One spot on one anchor, with the ring offset that keeps two men from standing inside each other.
    // j drives the offset and nothing else, so the caller picks the anchor.
    static Vector3 SpawnPointAt(List<Vector3> pool, int team, int anchor, int j)
    {
        float a = (j * 2.39f) + (team == 0 ? 0.7f : 2.1f);
        var v = pool[((anchor % pool.Count) + pool.Count) % pool.Count];
        // a flat's corridor is 1.45 m wide: the 2.4 m ring the street anchors use would put the man
        // inside a wall, so an interior anchor gets a jitter small enough to stay in the room
        float r = IsInterior(v) ? 0.28f : 2.4f;
        return v + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
    }
    // The body every enemy is built from. Model 6 is SoldierB_Enemy: the same rig as the player, plain
    // dark shirt and jeans, no armour, no pouch, no holster, with its own light copy for distance.
    const int EnemyBody = 6;

    void SpawnEnemy(int i)
    {
        var e = new Enemy();
        e.team = i < AllyCount ? TeamPlayer : TeamRival;
        e.allySlot = e.team == TeamPlayer ? i : -1;
        var root = new GameObject("Enemy" + i).transform;
        charRoots.Add(root);
        e.home = SpawnPoint(e.team, i);
        root.position = e.home;
        // ONE ENEMY, THE LIGHT ONE. His decision, Dec 13: the same militia man for all of them, no
        // scout and no armoured variant, because every variant was another body, another set of
        // materials and another draw. kind 0 is the plain rifleman, and the tint below is one colour.
        int kind = 0;
        e.kind = kind;
        // the split is made per squad, not across the field, so each side has both characters in it
        int teamIdx = e.team == TeamPlayer ? i : i - AllyCount;
        e.temper = teamIdx < Mathf.RoundToInt(PerTeam * AggressiveShare) ? 0 : 1;
        e.spd = e.temper == 0 ? 3.7f : 3.05f;
        if (e.team == TeamPlayer) InitAllyLoadout(e);
        else InitEnemyLoadout(e);
        Human hm = null;
        try
        {
            // The enemy body: the player's rig in plain clothes, with its own light copy at distance, so
            // the two sides are told apart at a glance. A body that is asked for and is not in the build
            // falls back to the SWAT soldier by itself.
            hm = Human.Create(root, Resources.Load<Material>("FpsMats/CharBody"), Resources.Load<Material>("FpsMats/CharEyes"), Resources.Load<Material>("FpsMats/CharBrow"),
                // one colour for every man on a side: four tints across a squad is four material sets
                // and four times the state changes, for a difference nobody reads at range
                TeamTint(e.team, 0, kind),
                // one gun for the same reason: three weapon meshes across a squad is three sets of
                // materials and three more draws for no gameplay difference
                Resources.Load<GameObject>("Models/Guns/M4A1"),
                EnemyBody);
        }
        catch (System.Exception ex) { Debug.LogWarning("Human fallback: " + ex.Message); hm = null; }
        if (hm != null && hm.ok)
        {
            e.h = hm; hm.speedBlend = true;
            try { FitEnemyGun(e); } catch (System.Exception ex) { Debug.LogWarning("WEAPON: enemy gun " + ex.Message); }
            // A soldier the camera cannot see still has to move. With the Animator on CullCompletely the
            // skeleton freezes in its last pose while the body keeps sliding, so a man running in from the
            // far side of the yard arrives as a statue standing in the air. Twelve to fifteen of them is
            // not worth that trade: if frame time ever suffers, the answer is distance, not a frozen rig.
            { e.anim = hm.visual != null ? hm.visual.GetComponent<Animator>() : null; if (e.anim != null) e.anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms; }
            e.col = root.gameObject.AddComponent<CapsuleCollider>(); e.col.height = 1.8f; e.col.radius = 0.3f; e.col.center = new Vector3(0, 0.9f, 0);
            var hg = new GameObject("Head"); hg.transform.SetParent(root, false); hg.transform.localPosition = new Vector3(0, 1.68f, 0);
            e.hcol = hg.AddComponent<SphereCollider>(); e.hcol.radius = 0.14f; hm.head = hg.transform;
        }
        else
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(root, false);
            body.transform.localPosition = new Vector3(0, 0.9f, 0);
            body.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
            body.GetComponent<Renderer>().sharedMaterial = matRed;
            body.name = "Body";
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.transform.SetParent(root, false);
            head.transform.localPosition = new Vector3(0, 1.85f, 0);
            head.transform.localScale = Vector3.one * 0.38f;
            head.GetComponent<Renderer>().sharedMaterial = matSkin;
            head.name = "Head";
        }
        {
            float gy; string what; bool ok = GroundY(root.position, out gy, out what);
            Debug.Log("GROUNDSPAWN " + root.name + " team=" + e.team + " spawnY=" + root.position.y.ToString("0.000") +
                      " floor=" + (ok ? gy.ToString("0.000") : "MISS") + " on=" + what);
        }
        e.cls = i % 4;
        switch (e.cls)
        {
            case 0: e.role = "RIFLEMAN"; e.hp = 100f; e.spd = 3.4f; break;
            case 1: e.role = "SNIPER"; e.hp = 85f; e.spd = 2.9f; break;
            case 2: e.role = "HEAVY"; e.hp = 165f; e.spd = 2.6f; break;
            default: e.role = "BREACHER"; e.hp = 95f; e.spd = 4.5f; break;
        }
        // what the kind does to him on top of his weapon: the scout is a third lighter and half again
        // as fast, the armoured one has better than twice the health, takes 45% less from every round
        // and walks slower, so he reads as a man you have to keep shooting instead of one you drop
        if (kind == 1) { e.hp *= 0.65f; e.spd *= 1.5f; e.dmgTake = 1f; root.localScale = new Vector3(0.97f, 0.98f, 0.97f); }
        else if (kind == 2) { e.hp *= 2.3f; e.spd *= 0.75f; e.dmgTake = 0.55f; root.localScale = new Vector3(1.07f, 1.04f, 1.07f); }
        Debug.Log("SOLDIER KIND " + root.name + " " + KindName(kind) + " " + e.role + " hp=" + e.hp.ToString("0") +
                  " spd=" + e.spd.ToString("0.00") + " dmgTake=" + e.dmgTake.ToString("0.00") + " scale=" + root.localScale.y.ToString("0.00"));
        // the health this man was born with, kind multipliers included: every revive used to flatten him
        // back to a flat 100, so a heavy came back as an ordinary soldier
        e.maxHp = e.hp;
        e.t = root; e.gy = e.home.y; e.snap = true; e.repath = i * 0.13f; e.lastPos = root.position;
        e.mag = MagFor(e.cls); e.burst = BurstFor(e.cls); e.lookAt = e.home;
        e.src = root.gameObject.AddComponent<AudioSource>();
        e.src.playOnAwake = false; e.src.spatialBlend = 1f; e.src.minDistance = 2.5f; e.src.maxDistance = 65f;
        e.src.rolloffMode = AudioRolloffMode.Linear; e.src.volume = Mathf.Clamp01(FpsSettings.voice) * 0.85f; e.src.dopplerLevel = 0f;
        foreach (var tr in root.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = 8;
        // The light body the LOD group owns is left out of this list. Every flash, revive and detail
        // pass in this file walks e.rs and sets enabled on each renderer, and doing that to a LOD level
        // fights the group's own choice of level, which draws the same man twice.
        e.rs = System.Array.FindAll(root.GetComponentsInChildren<Renderer>(), r => !r.gameObject.name.StartsWith("LOD1_"));
        // his hips and his own two numbers for where his feet are, measured from the rig itself
        e.hips = DeepBone(root, "pelvis"); if (e.hips == null) e.hips = DeepBone(root, "Hips");
        FitEnemyModel(e);
        // the roster is built at once, the field is not: he goes on when the deployment queue says so
        e.slot = i;
        // PAIRS ARE FIXED HERE. They used to be renumbered from the live list every tick, so one man
        // dying shifted every pair after him and a man could swap from shooter to mover in the middle
        // of a bound. The pair is his for the round now; only the trigger swaps.
        e.pair = teamIdx / 2; e.pairIdx = teamIdx % 2;
        e.deployed = false;
        e.deployAt = Time.time + DeployFirst + i * DeployGap * 0.5f;
        root.gameObject.SetActive(false);
        enemies.Add(e);
    }

    static int MagFor(int cls) { return cls == 1 ? 5 : cls == 2 ? 75 : 30; }
    static int BurstFor(int cls) { return cls == 1 ? 1 : cls == 2 ? 12 : cls == 3 ? 5 : 4; }
    int actLogs, fireLogs; float fireLogT;
    // what the AI is actually doing, in the build log, every few seconds: without it "the soldiers
    // do nothing" is the only thing a play test can report.
    float aiReportT;
    // when each team last put a round down range, so a squad that can see the player cannot go quiet
    readonly float[] teamLastShot = new float[2];
    // per squad, two trigger slots: riflemen, then the base of fire. Held for a moment by whoever fires.
    readonly float[] fireToken = new float[4];

    // Repair, then wait. This used to place him on the field and switch him on, and every dead man ran
    // his own 8 second timer to get here, so a squad that went down together came back together in one
    // frame. Where he appears and when is the deployment queue's decision now.
    void ReviveEnemy(Enemy e)
    {
        // A MAN WITH NO TRANSFORM CANNOT BE REVIVED. The body is destroyed when a squad is rebuilt and the
        // roster can still hold the entry for a frame, and this method dereferenced e.t on its first line:
        // that is the repeating "ReviveEnemy: NullReferenceException" in the log. Nothing to revive is not
        // an error, so it returns.
        if (e == null || e.t == null) return;
        e.hp = e.maxHp; e.alert = false; e.deadT = 0; e.lastPos = e.t.position;
        Debug.Log("ENEMY revive " + (e.t != null ? e.t.name : "?") + " hp=" + e.hp.ToString("0") + " maxHp=" + e.maxHp.ToString("0"));
        e.gy = e.t.position.y; e.snap = true; e.navTo = -1; e.stepAcc = 0f;
        e.st = AIState.Advance; e.stT = 0f; e.think = 0f; e.nadeCd = UnityEngine.Random.Range(6f, 16f); e.lastSeen = 99f; e.cover = Vector3.zero; e.lastKnown = e.home; e.flankSide = UnityEngine.Random.value < 0.5f ? -1 : 1;
        if (e.awMag != null) RefillAllyLoadout(e);
        e.target = -1; e.shootCd = UnityEngine.Random.Range(0.6f, 1.6f); e.voiceCd = 0f;
        e.aware = 0f; e.hearT = -99f; e.hearLoud = 0f; e.react = 0f; e.canSee = false; e.senseT = 0f;
        e.mag = MagFor(e.cls); e.burst = BurstFor(e.cls); e.reloadT = 0f; e.burstGap = 0f;
        e.wantCover = false; e.peek = Vector3.zero; e.lookAt = e.t.position;
        e.post = Vector3.zero; e.postFace = Vector3.zero; e.guardEngaged = false; e.indoorOut = false;
        e.doorSeen = 0; e.guardSayT = 0f; e.guardPoll = 0f; e.shotAtT = -99f;
        if (e.rs != null) foreach (var r in e.rs) { if (r != null) r.enabled = true; }
        if (e.h != null) { e.h.Revive(); }
        if (e.col != null) e.col.enabled = true; if (e.hcol != null) e.hcol.enabled = true;
        // off the field, and due back no earlier than the reinforcement delay plus his own jitter, so
        // two men who died in the same burst do not come back in the same frame either
        e.deployed = false;
        e.t.gameObject.SetActive(false);
        e.deployAt = Time.time + ReinforceDelay + UnityEngine.Random.Range(0f, ReinforceJitter);
    }

    // Put one man on the field: the spot is chosen, the body is placed on that floor, and he is switched
    // on. Everything the old revive did about position lives here now.
    // how many of a team are the flat men. Counted over the roster and not over the field, so a man
    // who is dead and due back still holds his flat and the count does not promote somebody else into
    // it and then drop him out again.
    int IndoorMen(int team)
    {
        int n = 0;
        for (int i = 0; i < enemies.Count; i++) if (enemies[i] != null && enemies[i].team == team && enemies[i].indoor) n++;
        return n;
    }

    void Deploy(Enemy e)
    {
        SplitSpawns();   // the flat anchors have to exist before a man can be given one
        // A flat man stays a flat man, and while there are fewer of them than there are flats the next
        // man put on the field takes one: that is how every flat ends up with somebody waiting in it
        // instead of the whole squad standing in the street.
        if (!e.indoor && e.team != TeamPlayer && flatSpawns.Count > 0 && IndoorMen(e.team) < flatSpawns.Count)
            e.indoor = true;
        e.home = DeployPoint(e.team, e.slot, e.indoor);
        e.t.position = e.home;
        e.gy = e.home.y; e.snap = true; e.navTo = -1; e.stepAcc = 0f;
        e.lastPos = e.home; e.lastKnown = e.home; e.lookAt = e.home;
        e.st = AIState.Advance; e.stT = 0f; e.think = 0f; e.lastSeen = 99f; e.aware = 0f;
        e.canSee = false; e.senseT = 0f; e.react = 0f; e.alert = false; e.cover = Vector3.zero;
        e.target = -1; e.holdFire = 0f; e.aimT = 0f; e.aimed = false;
        e.t.gameObject.SetActive(true);
        e.deployed = true;
        float d = Vector3.Distance(e.t.position, cc != null ? cc.transform.position : Level.PlayerStart);
        Debug.Log("DEPLOY " + e.t.name + " team=" + e.team + " " + e.role + " at " + e.home.ToString("F1")
            + " " + d.ToString("0") + " m from the player, alive on his side " + Alive(e.team) + "/" + PerTeam
            + " cap " + DeployCap + ", wave " + WaveNumber + ", anchor " + lastAnchor[e.team]);
    }

    // Where a man comes on. Scattered rather than one point: twelve candidates from his side's own pool,
    // scored for far away, out of the player's line of sight and clear of the men already standing there,
    // plus a little noise so two deployments never pick the same spot.
    Vector3 DeployPoint(int team, int slot) { return DeployPoint(team, slot, false); }

    Vector3 DeployPoint(int team, int slot, bool indoor)
    {
        SplitSpawns();
        Vector3 origin = cc != null ? cc.transform.position : Level.PlayerStart;
        Vector3 eye = cam != null ? cam.position : origin + Vector3.up * 1.6f;
        Vector3 fwd = cam != null ? cam.forward : Vector3.forward; fwd.y = 0f; fwd.Normalize();
        var pool = SpawnPool(team, origin);
        if (flatSpawns.Count > 0)
        {
            if (indoor) pool = InteriorPool();
            else pool = WithoutInterior(pool);
        }
        int n = Mathf.Max(1, pool.Count);
        int prevAnchor = lastAnchor[team];
        Vector3 prevPos = lastDeployPos[team];
        int bestAnchor = ((slot % n) + n) % n;
        Vector3 best = SpawnPointAt(pool, team, bestAnchor, slot);
        float bestScore = -1e9f;
        // Every anchor in turn, not one anchor twelve times. The old index stepped by four and a pool of
        // four anchors therefore gave the same anchor for all twelve candidates, which is why men kept
        // coming back in the same place however the score came out.
        for (int k = 0; k < 12; k++)
        {
            int anchor = ((slot + k) % n + n) % n;
            Vector3 c = SpawnPointAt(pool, team, anchor, slot + k * 3 + k);
            float d = Vector3.Distance(c, origin);
            Vector3 to = c - origin; to.y = 0f;
            float facing = to.sqrMagnitude > 0.04f ? Vector3.Dot(to.normalized, fwd) : 1f;
            float nearest = 99f;
            for (int i = 0; i < enemies.Count; i++)
            {
                var o = enemies[i];
                if (o == null || !o.deployed || o.hp <= 0f) continue;
                nearest = Mathf.Min(nearest, Vector3.Distance(o.t.position, c));
            }
            // Can he see the spot? This was scored on the compass alone: a spot straight behind him was
            // rewarded and nothing ever asked whether a wall was in the way, so men came back in his blind
            // spot or in plain sight. The test is the same one the AI uses for its own vision - a linecast
            // from the eye to the chest on NavMask, the layers the game already shoots and sees through.
            bool seen = !Physics.Linecast(eye, c + Vector3.up * 1.2f, NavMask, QueryTriggerInteraction.Ignore);
            // far is good, in front of him is bad, standing on a mate is bad, and a spot he can see is
            // worse than all three together
            float score = Mathf.Min(d, 45f) * 0.40f - Mathf.Max(0f, facing) * 14f + Mathf.Min(nearest, 12f) * 0.70f
                        + UnityEngine.Random.Range(0f, 3.5f);
            if (seen) score -= 80f;
            if (d < 12f) score -= 70f;              // never inside his face
            // the same anchor, or within four metres of where this side's last man came on, is not the
            // next man's place: scored down hard rather than skipped, so a one-anchor map still answers
            if (n > 1 && anchor == prevAnchor) score -= 60f;
            if (prevPos.sqrMagnitude > 0f && Vector3.Distance(c, prevPos) < 4f) score -= 30f;
            if (score > bestScore) { bestScore = score; best = c; bestAnchor = anchor; }
        }
        lastAnchor[team] = bestAnchor;
        lastDeployPos[team] = best;
        return best;
    }

    // One man per side per gap, and only while that side is under its cap. This is the whole of the
    // staggering: no batch, no shared timer, one arrival at a time.
    void DeployTick(float dt)
    {
        if (enemies == null || enemies.Count == 0) return;
        int cap = DeployCap;
        for (int team = 0; team < 2; team++)
        {
            if (Time.time < teamDeployT[team]) continue;
            if (Alive(team) >= cap) continue;
            Enemy pick = null;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null || e.t == null || e.deployed || e.team != team) continue;
                if (e.hp <= 0f || e.deployAt > Time.time) continue;
                if (pick == null || e.deployAt < pick.deployAt) pick = e;
            }
            if (pick == null) continue;
            // a group that starts arriving after a quiet gap is a new wave, which is what the audio side
            // and the mission line read
            if (Time.time - teamLastIn[team] > 4f) { WaveNumber++; Debug.Log("DEPLOY wave " + WaveNumber + " team " + team + " begins"); }
            teamLastIn[team] = Time.time;
            teamDeployT[team] = Time.time + DeployGap * UnityEngine.Random.Range(0.8f, 1.4f);
            Deploy(pick);
        }
    }

    static Enemy EnemyFrom(Transform hit, List<Enemy> list)
    {
        var root = hit;
        while (root != null && !root.name.StartsWith("Enemy")) root = root.parent;
        if (root == null) return null;
        foreach (var e in list) if (e.t == root) return e;
        return null;
    }

    // ---------------------------------------------------------------- navigation
    List<Vector3> wp; List<int>[] adj; int[,] nxt; float[,] pd;
    static readonly int NavMask = ~((1 << 8) | (1 << 2));
    // the same mask without the door leaf. A door is something a man walks into and opens - DistrictDoor
    // does that for the squad already - so a shut door must not break the route out of a room. Sight and
    // rounds still use NavMask, so a closed door stops them.
    static readonly int PathMask = ~((1 << 8) | (1 << 2) | (1 << DistrictDoor.DoorLayer));
    float lastShotT = -99f;

    void BuildNav()
    {
        wp = Level.Waypoints;
        int n = wp.Count;
        adj = new List<int>[n]; for (int i = 0; i < n; i++) adj[i] = new List<int>();
        pd = new float[n, n]; nxt = new int[n, n];
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) { pd[i, j] = i == j ? 0 : 1e9f; nxt[i, j] = -1; }
        Vector3 up = Vector3.up * 0.9f;
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                float d = Vector3.Distance(wp[i], wp[j]);
                if (d > 26f) continue;
                if (Physics.Linecast(wp[i] + up, wp[j] + up, PathMask)) continue;
                adj[i].Add(j); adj[j].Add(i);
                pd[i, j] = pd[j, i] = d; nxt[i, j] = j; nxt[j, i] = i;
            }
        for (int k = 0; k < n; k++) for (int i = 0; i < n; i++) { if (pd[i, k] > 1e8f) continue; for (int j = 0; j < n; j++) { float v = pd[i, k] + pd[k, j]; if (v < pd[i, j]) { pd[i, j] = v; nxt[i, j] = nxt[i, k]; } } }
    }

    int NearestVisible(Vector3 p, Vector3 goalPos, int goalNode)
    {
        int best = -1; float bc = 1e9f; Vector3 eye = p + Vector3.up * 0.9f;
        for (int i = 0; i < wp.Count; i++)
        {
            float d = Vector3.Distance(p, wp[i]);
            if (d > 28f) continue;
            if (goalNode >= 0 && pd[i, goalNode] > 1e8f) continue;
            float c = d + (goalNode >= 0 ? pd[i, goalNode] : 0f);
            if (c >= bc) continue;
            if (Physics.Linecast(eye, wp[i] + Vector3.up * 0.9f, PathMask)) continue;
            bc = c; best = i;
        }
        return best;
    }

    int NearestNode(Vector3 p)
    {
        if (wp == null || wp.Count == 0) return -1;
        int best = -1; float bd = 1e9f;
        for (int i = 0; i < wp.Count; i++) { float d = (wp[i] - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
        return best;
    }

    // the first waypoint to walk to on the way to "to", or -1 when the graph has no route
    int PathStep(Vector3 from, Vector3 to)
    {
        if (wp == null || pd == null || wp.Count == 0) return -1;
        int gi = NearestNode(to);
        if (gi < 0) return -1;
        int si = NearestVisible(from, to, gi);
        if (si < 0 || si == gi) return -1;
        if (pd[si, gi] > 1e8f) return -1;
        int s = nxt[si, gi];
        return (s >= 0 && s < wp.Count) ? s : -1;
    }

    // Cover that is actually cover. The old version sampled random points around him and kept the
    // one with the clearest line to the threat, which is a firing position, not cover - and on this
    // map most of the samples had no floor to stand on, so it handed back his own position and he
    // "took cover" by standing still. This walks the navigation graph instead: a node close to him,
    // on his own level, that the threat cannot see into, and preferably one he can shoot from the
    // edge of.
    Vector3 FindCover(Vector3 from, Vector3 threat, float range) { return FindCover(from, threat, range, 0); }
    Vector3 FindCover(Vector3 from, Vector3 threat, float range, int pass)
    {
        if (wp == null || wp.Count == 0) return from;
        var eye = threat + Vector3.up * 1.5f;
        Vector3 best = from; float bestScore = -1e9f;
        for (int i = 0; i < wp.Count; i++)
        {
            var node = wp[i];
            float fromD = new Vector2(node.x - from.x, node.z - from.z).magnitude;
            if (fromD < 1.5f || fromD > range) continue;
            if (Mathf.Abs(node.y - from.y) > 1.2f) continue;
            var chest = node + Vector3.up * 1.15f;
            var to = chest - eye; float len = to.magnitude;
            if (len < 0.5f) continue;
            // hidden: something solid between the threat's eye and that spot. The cast starts a metre
            // out so it cannot stop on the threat's own body.
            bool hidden = Physics.Linecast(eye + to.normalized * 1.0f, chest, NavMask, QueryTriggerInteraction.Ignore);
            if (!hidden) continue;
            // a spot he can step out of and shoot from is worth more than a hole he cannot see out of
            bool peek = false;
            var side = Vector3.Cross(Vector3.up, threat - node); side.y = 0f;
            if (side.sqrMagnitude > 0.01f)
            {
                side.Normalize();
                for (int k = -1; k <= 1 && !peek; k += 2)
                {
                    var edge = node + side * (1.8f * k) + Vector3.up * 1.15f;
                    // a spot whose edge is inside a wall is not a spot he can shoot from: the peek
                    // used to be tested with a line that starts inside the geometry and passes
                    if (Physics.CheckSphere(edge, 0.28f, NavMask, QueryTriggerInteraction.Ignore)) continue;
                    var e2 = edge - eye;
                    if (!Physics.Linecast(eye + e2.normalized * 1.0f, edge, NavMask, QueryTriggerInteraction.Ignore)) peek = true;
                }
            }
            float threatD = Vector3.Distance(node, threat);
            float score = (peek ? 5f : 0f) - Mathf.Abs(threatD - 13f) * 0.25f - fromD * 0.12f + UnityEngine.Random.Range(0f, 1.2f);
            if (score > bestScore) { bestScore = score; best = node; }
        }
        // FINDING NOTHING IS AN ANSWER. He used to come back with his own position, which the caller
        // read as a cover point and then stood in the open on: one more reason a squad looked like it
        // had no idea what cover was. One wider search first, and only then his own feet.
        if (best == from && pass < 1) return FindCover(from, threat, range * 1.8f, pass + 1);
        return best;
    }

    static readonly RaycastHit[] gbuf = new RaycastHit[64];
    static readonly System.Collections.Generic.HashSet<Transform> charRoots = new System.Collections.Generic.HashSet<Transform>();
    static bool IsChar(Collider c)
    {
        if (c == null) return false;
        var t = c.transform;
        while (t != null) { if (charRoots.Contains(t)) return true; t = t.parent; }
        return false;
    }

    // The floor under a soldier, measured against the level's own colliders. Two things were wrong
    // before: the ray started inside his own capsule and could also stop on another soldier, and the
    // placement used the renderer bounds, whose local bounds are grown 1.8x downwards for animation
    // culling, so their lowest point sits well under his soles. That is why some soldiers floated and
    // others were half buried: the error was per character, not one global offset.
    // is there floor under this point, near enough to step onto it
    static bool HasFloor(Vector3 p, float fromY)
    {
        return Physics.Raycast(new Ray(new Vector3(p.x, fromY + 1.2f, p.z), Vector3.down), out _, 2.4f,
            NavMask, QueryTriggerInteraction.Ignore);
    }

    // The step ahead is a drop, so the walk turns along the edge instead of stopping dead at it. A
    // soldier who simply stops at the quay reads as frozen, which is the complaint this whole pass
    // is about, and one who walks off it ends up hanging over the water.
    bool EdgeTurn(Enemy e, Vector3 dir, float stepLen)
    {
        var probe = e.t.position + Vector3.up * 0.6f;
        foreach (float a in SteerAngles)
        {
            var alt = Quaternion.Euler(0f, a, 0f) * dir;
            var next = e.t.position + alt.normalized * stepLen;
            if (!HasFloor(next, e.t.position.y)) continue;
            if (Physics.Raycast(probe, alt, 0.7f, NavMask)) continue;
            e.steer = alt; e.steerT = 0.35f;
            if (aiStepLog < 60)
            {
                aiStepLog++;
                Debug.Log("SOLDIER EDGE " + e.t.name + " " + e.st + " drop ahead, turning " + a.ToString("0") + " deg");
            }
            return true;
        }
        if (aiStepLog < 60)
        {
            aiStepLog++;
            Debug.Log("SOLDIER EDGE " + e.t.name + " " + e.st + " drop ahead and no way round, holding");
        }
        return false;
    }

    bool GroundY(Vector3 p, out float y, out string what)
    {
        if (RayDown(p, NavMask, out y, out what)) return true;
        // five of twelve soldiers reported MISS under their boots in one build: whatever they stood
        // on was on a layer the navigation ray skips. A floor still has to be stood on, so the same
        // cast runs once on every layer before a man is allowed to float.
        if (RayDown(p, ~0, out y, out what)) { what = what + "*"; return true; }
        // The street in this level is a mesh with no collider under it: the probe under a soldier's
        // boots comes back with nothing at all over twenty-five metres. The navigation graph is built
        // on that same street, so its nearest node is the floor when physics has nothing to say.
        if (wp != null && wp.Count > 0)
        {
            float bd = 9f; bool found = false; float by = p.y;
            for (int i = 0; i < wp.Count; i++)
            {
                float dd = new Vector2(wp[i].x - p.x, wp[i].z - p.z).magnitude;
                if (dd > bd) continue;
                bd = dd; by = wp[i].y; found = true;
            }
            if (found) { y = by; what = "wp" + bd.ToString("0.0"); return true; }
        }
        y = p.y; return false;
    }
    // Capture only: when no floor is found, what the column under him actually contains.
    string FloorProbe(Vector3 p)
    {
        var hits = new RaycastHit[12];
        int n = Physics.RaycastNonAlloc(p + Vector3.up * 30f, Vector3.down, hits, 60f, ~0, QueryTriggerInteraction.Collide);
        var sb = new System.Text.StringBuilder("(" + n);
        for (int i = 0; i < n && i < 6; i++)
            sb.Append(" " + hits[i].collider.name + "/L" + hits[i].collider.gameObject.layer + "@" + hits[i].point.y.ToString("0.00") + "o" + new Vector2(hits[i].point.x - p.x, hits[i].point.z - p.z).magnitude.ToString("0.00"));
        return sb.Append(")").ToString();
    }
    bool RayDown(Vector3 p, int mask, out float y, out string what)
    {
        y = p.y; what = "none";
        // The cast starts a hand's width above his root, not three metres: a cast that starts high in
        // a street full of balconies spends its whole 32-hit budget on the floors above him and never
        // reaches the road, which is why five of twelve men reported no floor at all.
        // From thirty metres up: a cast that starts inside the level's ground box reports nothing at
        // all, and a man sunk a metre into that box would never be lifted out of it.
        int n = Physics.RaycastNonAlloc(p + Vector3.up * 30f, Vector3.down, gbuf, 60f, mask, QueryTriggerInteraction.Ignore);
        float near = float.MinValue, high = float.MinValue; bool anyNear = false, anyHigh = false;
        for (int i = 0; i < n; i++)
        {
            var h = gbuf[i];
            if (h.point.y > p.y + 1.5f) continue;      // a roof, or the level above him
            if (IsChar(h.collider)) continue;          // never stand on another soldier
            if (cc != null && h.collider == cc) continue;
            // the floor is what is under him, not the roof of the car parked beside him
            float off = new Vector2(h.point.x - p.x, h.point.z - p.z).magnitude;
            if (off > 0.5f) continue;
            if (Mathf.Abs(h.point.y - p.y) <= 0.35f && (!anyNear || h.point.y > near))
            { near = h.point.y; anyNear = true; what = h.collider.name + "/L" + h.collider.gameObject.layer + "/o" + off.ToString("0.00"); }
            if (!anyHigh || h.point.y > high) high = h.point.y;
            if (h.point.y > high - 1e-4f) { anyHigh = true; }
        }
        if (anyNear) { y = near; return true; }
        if (anyHigh) { y = high; what = "up" + (high - p.y).ToString("0.00"); return true; }
        what = "none/" + n; return false;
    }

    void Ground(Enemy e, float dt)
    {
        var p = e.t.position;
        float gy; string what;
        if (GroundY(p, out gy, out what))
        {
            // a spawn, a respawn or a step between levels is snapped, never eased, so he is never drawn
            // halfway into the floor while the height catches up
            if (e.snap || Mathf.Abs(gy - e.gy) > 1.2f) { e.gy = gy; e.snap = false; }
            else e.gy = Mathf.Lerp(e.gy, gy, Mathf.Clamp01(dt * 14f));
        }
        else if (e.snap) { e.gy = p.y; e.snap = false; }
        p.y = e.gy; e.t.position = p;
    }

    // Runs after the animation has evaluated, which is the only place this can be right: the clip moves
    // the skeleton, so the soles have to be measured from the bones of the current pose, not from a
    // measurement taken once at spawn.
    void FeetAlign(Enemy e, float dt)
    {
        if (e == null || e.h == null || e.h.visual == null || e.h.footL == null || e.h.footR == null) return;
        // A body on the ground has no planted foot to align: pushing the lowest foot bone to the road
        // lifts a corpse by whatever the fall left it at.
        if (e.h.dead) return;
        if (!e.poseFixed) { e.poseAge += dt; if (e.poseAge > 0.35f) PoseFit(e); }
        float low = Mathf.Min(e.h.footL.position.y, e.h.footR.position.y);
        if (e.h.toeL != null) low = Mathf.Min(low, e.h.toeL.position.y);
        if (e.h.toeR != null) low = Mathf.Min(low, e.h.toeR.position.y);
        // measured once in PoseFit: how far the drawn body hangs below the lowest foot bone
        low += e.footDelta;
        float d = (e.t.position.y + e.h.sole) - low;
        if (Mathf.Abs(d) < 0.002f) return;
        // a spawn or a level change lands at once; afterwards it tracks the pose, which is what keeps a
        // planted foot on the floor through the run cycle instead of hovering with the clip
        float k = Mathf.Abs(d) > 0.25f ? 1f : Mathf.Clamp01(dt * 25f);
        var lp = e.h.visual.localPosition;
        lp.y += d * k;
        e.h.visual.localPosition = lp;
    }

    // ---------------------------------------------------------------- perception
    // A soldier's eyes: a cone in front of him, a range that widens once he is already looking, and
    // a ray for the line. The ray is cast at the target and stopped by whatever stands in front of
    // it, but a hit on the target himself counts as seeing him - the old check cast to a point
    // inside the player's own capsule, so his capsule was always the first thing the ray met and no
    // enemy in the game could ever see the player at all.
    bool Sees(Enemy e, Vector3 eye, Vector3 aim, Transform target, float range, float halfAngleDeg)
    {
        var d = aim - eye;
        float len = d.magnitude;
        if (len > range || len < 0.05f) return false;
        var flat = aim - e.t.position; flat.y = 0f;
        if (flat.sqrMagnitude > 0.09f && Vector3.Dot(e.t.forward, flat.normalized) < Mathf.Cos(halfAngleDeg * Mathf.Deg2Rad)) return false;
        RaycastHit hit;
        if (!Physics.Raycast(eye, d / len, out hit, len, NavMask, QueryTriggerInteraction.Ignore)) return true;
        return target != null && SameActor(hit.collider, target);
    }

    // The player is three transforms on one body: the object the game moves, his CharacterController
    // and the capsule that takes his hits. A ray that lands on one of them and is compared against
    // another reads as "nothing there", which is how a squad stares through a man in the open.
    bool SeesFree(Vector3 eye, Vector3 aim, Enemy e, float range, float halfAngleDeg)
    {
        if (cc == null) return false;
        var d = aim - eye; float len = d.magnitude;
        if (len > range || len < 0.05f) return false;
        var flat = aim - e.t.position; flat.y = 0f;
        if (flat.sqrMagnitude > 0.09f && Vector3.Dot(e.t.forward, flat.normalized) < Mathf.Cos(halfAngleDeg * Mathf.Deg2Rad)) return false;
        RaycastHit hit;
        if (!Physics.Raycast(eye, d / len, out hit, len, ~0, QueryTriggerInteraction.Ignore)) return true;
        return SameActor(hit.collider, cc.transform);
    }

    static bool SameActor(Collider c, Transform target)
    {
        if (c == null || target == null) return false;
        var t = c.transform;
        if (t == target || t.IsChildOf(target)) return true;
        var r = RootOf(c);
        return r == target || r.IsChildOf(target) || target.IsChildOf(r);
    }

    static Transform RootOf(Collider c)
    {
        if (c == null) return null;
        var t = c.transform;
        while (t.parent != null) t = t.parent;
        return t;
    }

    static Transform DeepBone(Transform t, string token)
    {
        if (t.name.ToLower().Contains(token.ToLower())) return t;
        for (int i = 0; i < t.childCount; i++) { var r = DeepBone(t.GetChild(i), token); if (r != null) return r; }
        return null;
    }

    // The soldier is a sourced FBX: its pivot, its scale and the bounds the importer reports are its
    // own business, and those bounds are grown 1.8x downwards for animation culling, so measuring the
    // mesh put some soldiers a leg deep in the road and left others hovering above it. Measure the rig
    // instead - the span from his own sole bones to his head bone, and where those soles actually sit -
    // which is the same two numbers for any model anyone drops in later.
    // How tall the man actually is, and how far the drawn body hangs below his lowest foot bone.
    // Renderer.bounds is a culling box that grows downward and the bones only say where the skeleton
    // is, so the mesh itself is baked once and measured: that is the shape the player sees.
    bool BakeSpan(SkinnedMeshRenderer smr, out float lo, out float hi)
    {
        lo = 0f; hi = 0f;
        if (smr == null || smr.sharedMesh == null) return false;
        var m = new Mesh();
        try { smr.BakeMesh(m); }
        catch { UnityEngine.Object.DestroyImmediate(m); return false; }
        var v = m.vertices;
        if (v.Length == 0) { UnityEngine.Object.DestroyImmediate(m); return false; }
        var t = smr.transform;
        lo = float.MaxValue; hi = float.MinValue;
        for (int i = 0; i < v.Length; i++)
        {
            float y = t.TransformPoint(v[i]).y;
            if (y < lo) lo = y;
            if (y > hi) hi = y;
        }
        UnityEngine.Object.DestroyImmediate(m);
        return true;
    }

    // The lowest point of the body the player actually sees: every skinned renderer in the soldier is
    // baked, not just the first one, because the first one can be a helmet or a pouch and the lowest
    // drawn point is what has to sit on the road.
    float MeshLow(Transform visual)
    {
        if (visual == null) return float.MaxValue;
        float lo = float.MaxValue;
        foreach (var smr in visual.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            float a, b;
    // A DELIBERATE MAN PAUSES. Every mode change and every arrival costs a beat before he moves again,
    // which is what makes his movement read as decisions in sequence instead of a body being slid from
    // point to point. Never in a fight: in engage he moves at once.
    const float CompPause = 0.35f;
            if (BakeSpan(smr, out a, out b) && a < lo) lo = a;
        }
        return lo;
    }

    float LowestFootBone(Enemy e)
    {
        var h = e.h;
        float low = float.MaxValue;
        if (h.footL != null) low = Mathf.Min(low, h.footL.position.y);
        if (h.footR != null) low = Mathf.Min(low, h.footR.position.y);
        if (h.toeL != null) low = Mathf.Min(low, h.toeL.position.y);
        if (h.toeR != null) low = Mathf.Min(low, h.toeR.position.y);
        return low;
    }

    void FitEnemyModel(Enemy e)
    {
        var h = e.h;
        if (h == null || h.visual == null) return;
        if (h.footL == null || h.footR == null || h.headBone == null) { Debug.Log("SOLDIER FIT " + e.t.name + " no bones"); return; }
        h.sole = 0.06f;
        float lo, hi; bool baked = BakeSpan(h.visual.GetComponentInChildren<SkinnedMeshRenderer>(), out lo, out hi);
        float low = LowestFootBone(e);
        if (low < 1e6f) h.visual.localPosition = h.visual.localPosition + Vector3.up * ((e.t.position.y + h.sole) - low);
        e.baseVisY = h.visual.localPosition.y;
        e.bindHip = e.hips != null ? e.hips.position.y - e.t.position.y : -1f;
        e.bindHead = h.headBone.position.y - e.t.position.y;
        e.poseAge = 0f; e.poseFixed = false;
        Debug.Log("SOLDIER FIT " + e.t.name + " bind hip " + e.bindHip.ToString("0.000") + " head " + e.bindHead.ToString("0.000") +
                  " foot " + (low < 1e6f ? low.ToString("0.000") : "-") + " bakedSpan " + (baked ? (hi - lo).ToString("0.000") : "-") +
                  " scale " + h.visual.localScale.y.ToString("0.000") + " visY " + h.visual.localPosition.y.ToString("0.000") +
                  " root " + e.t.position.y.ToString("0.000"));
    }

    // The clips are retargeted from another rig and they carry position tracks, so the body that is
    // drawn is not the height of the model that was loaded: measured in the game the soldier stands
    // about 0.70 m tall with his hip 0.11 m off the root, a little over half a man, and that is what
    // reads as "half in the ground". So the fit is measured once on the posed skeleton, a third of a
    // second in, and every number goes into the log beside the frame it belongs to.
    void PoseFit(Enemy e)
    {
        e.poseFixed = true;
        var h = e.h;
        if (h == null || h.headBone == null || h.visual == null) return;
        float low = LowestFootBone(e);
        if (low > 1e6f) return;
        float span = h.headBone.position.y - low;
        float hip0 = e.hips != null ? e.hips.position.y - e.t.position.y : -1f;
        float head0 = h.headBone.position.y - e.t.position.y;
        // Nothing is scaled here any more. The model as loaded is already a man - bind pose head
        // 1.501 m and hip 0.914 m above the root - and the only thing that was shrinking him was the
        // renderer-bounds scale in Models.cs, which is gone. Scaling by the POSED span was worse than
        // useless: a folded pose measured 0.64 m and got multiplied up to 2.5, which turned a kneeling
        // soldier into a kneeling giant. The posed span is logged so a folded pose shows up as a
        // number instead of being read as a small man.
        float low2 = LowestFootBone(e);
        // The bones say where the skeleton is, but the body drawn is the skinned mesh, and once the
        // soldier is imported as a humanoid rig the two no longer line up: aligning the lowest foot
        // bone to the floor sank the men to the chest in ai-ag 48001310581. The mesh is baked once
        // here, the gap between its lowest vertex and the lowest foot bone is kept, and the per-frame
        // align adds that gap back rather than re-baking the mesh every frame.
        float meshLo = MeshLow(h.visual);
        if (meshLo < 1e6f && low2 < 1e6f)
        {
            e.footDelta = meshLo - low2;
            low2 = meshLo;
            h.sole = 0.01f;
        }
        if (low2 < 1e6f) h.visual.localPosition = h.visual.localPosition + Vector3.up * ((e.t.position.y + h.sole) - low2);
        e.baseVisY = h.visual.localPosition.y;
        Debug.Log("SOLDIER POSEFIT " + e.t.name + " posedSpan " + span.ToString("0.000") + " hip " + hip0.ToString("0.000") +
                  " head " + head0.ToString("0.000") + " bindSpan " + (e.bindHead - 0.06f).ToString("0.000") +
                  " scale " + h.visual.localScale.y.ToString("0.000") +
                  " bindHip " + e.bindHip.ToString("0.000") + " bindHead " + e.bindHead.ToString("0.000") + " root " + e.t.position.y.ToString("0.000"));
    }

    // ---------------------------------------------------------------- hearing
    // He does not need to see you to know where you are. A rifle shot, a boot on the road and a
    // grenade going off all put a point in his head and raise how sure he is that somebody is there.
    void HearNoise(Vector3 p, float radius, float gain)
    {
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e == null || e.t == null || e.hp <= 0f || !e.t.gameObject.activeSelf) continue;
            float d = Vector3.Distance(e.t.position, p);
            if (d > radius) continue;
            float k = 1f - Mathf.Clamp01(d / radius);
            e.hearPos = p; e.hearT = Time.time; e.hearLoud = Mathf.Max(e.hearLoud, k * gain);
            if (e.lastSeen > 1.2f) e.lastKnown = p;
            e.aware = Mathf.Max(e.aware, 0.22f + 0.55f * k * gain);
        }
    }

    Vector3 stepFrom; float stepT;
    // Read from the player's own state rather than hooked into the weapon: the game already stamps
    // the frame a round left his barrel, and his speed says whether his boots are making noise.
    // HOW LOUD IS A BOOT. One radius for every way of moving was the reason a squad could be
    // walked past: a sprint down an open street and a crouched creep along a wall carried the same
    // fifteen metres. Now a sprint carries twenty-six, a walk thirteen, a crouched creep five, and
    // standing still carries nothing. A landing is its own noise - it is the one beat where the
    // player cannot help making some - so dropping off a wall or down a stairwell is heard at
    // twelve metres even if he was silent the whole way there.
    bool hearAir;
    void HearPlayer(float dt, Vector3 pp)
    {
        if (Time.time - lastShotT < 0.06f) HearNoise(pp, 48f, 1f);
        bool air = cc != null && !cc.isGrounded;
        if (air) hearAir = true;
        else if (hearAir) { hearAir = false; HearNoise(pp, 12f, 0.6f); }   // PLAYTEST: new sound, a landing at 12 m / 0.6
        var a = new Vector3(pp.x, 0f, pp.z); var b = new Vector3(stepFrom.x, 0f, stepFrom.z);
        float moved = Vector3.Distance(a, b);
        stepT += dt;
        if (moved > 1.6f)
        {
            float sp = moved / Mathf.Max(stepT, 0.0001f);
            stepFrom = pp; stepT = 0f;
            // PLAYTEST: crouched movement was silent, now heard at 5 m / 0.25
            if (crouchT >= 0.5f) HearNoise(pp, 5f, 0.25f);
            // PLAYTEST: any movement over 2.6 m/s was one radius of 15 m / 0.5, now a sprint is 26 m / 0.75
            else if (sp > 4f) HearNoise(pp, 26f, 0.75f);
            // PLAYTEST: a walk under 4 m/s used to be the same 15 m, now 13 m / 0.45
            else if (sp > 1.6f) HearNoise(pp, 13f, 0.45f);
        }
        else if (stepT > 1f) { stepFrom = pp; stepT = 0f; }
    }

    // A body that has been shot lies on the road, not through it. The death pose turns the model
    // around the pivot between his boots, which is right for standing and wrong for lying down, so
    // half of him ended up under the tarmac. This measures the lowest bone of the pose each frame
    // after the animation has run and rests it on the floor.
    void GroundDead(Enemy e, float dt)
    {
        var h = e.h;
        if (h == null || h.visual == null) return;
        float low = float.MaxValue;
        if (h.headBone != null) low = Mathf.Min(low, h.headBone.position.y);
        if (e.hips != null) low = Mathf.Min(low, e.hips.position.y);
        if (h.footL != null) low = Mathf.Min(low, h.footL.position.y);
        if (h.footR != null) low = Mathf.Min(low, h.footR.position.y);
        if (low > 1e6f) return;
        float gy; string what;
        if (!GroundY(e.t.position, out gy, out what)) gy = e.gy;   // the last floor he stood on
        float d = (gy + 0.12f) - low;
        if (Mathf.Abs(d) < 0.01f) return;
        h.visual.localPosition = h.visual.localPosition + Vector3.up * d;
    }

    // His head goes where the trouble is before the rest of him does. This runs after the animation
    // has posed the skeleton, so it is a turn on top of the clip rather than a fight with it, and it
    // is clamped to the neck's own range - the body still has to turn itself.
    void HeadLook(Enemy e, float dt)
    {
        var h = e.h;
        if (h == null || h.headBone == null) return;
        var to = e.lookAt - h.headBone.position;
        if (to.sqrMagnitude < 0.4f) return;
        var want = Quaternion.LookRotation(to.normalized, Vector3.up);
        var turn = Quaternion.RotateTowards(h.headBone.rotation, want, 70f);
        h.headBone.rotation = Quaternion.Slerp(h.headBone.rotation, turn, Mathf.Clamp01(dt * 7f));
    }

    // A temporary readout for this one build: the measured floor under every soldier against his own
    // Y and his lowest foot, on screen for the first fifteen seconds of a match so it can be
    // screenshotted without a PC, a cable or a log reader. It removes itself; nothing else depends on it.
    float groundDbgT, groundDbgRefresh; string[] groundDbg = new string[10]; int groundDbgN;
    void UpdateGroundDbg(float dt)
    {
        if (groundDbgT <= 0f) return;
        groundDbgT -= dt;
        groundDbgRefresh -= dt;
        if (groundDbgRefresh > 0f) return;
        groundDbgRefresh = 0.5f;
        groundDbgN = 0;
        for (int i = 0; i < enemies.Count && groundDbgN < groundDbg.Length; i++)
        {
            var e = enemies[i];
            if (e == null || e.t == null || e.h == null) continue;
            float gy; string what; bool ok = GroundY(e.t.position, out gy, out what);
            float fy = e.h.footL != null ? e.h.footL.position.y : e.t.position.y;
            if (e.h.footR != null) fy = Mathf.Min(fy, e.h.footR.position.y);
            groundDbg[groundDbgN++] = e.t.name + " floor " + (ok ? gy.ToString("0.00") : "MISS") +
                "  root " + e.t.position.y.ToString("0.00") + "  foot " + fy.ToString("0.00");
        }
    }

    float groundLogT;
    void LateUpdate()
    {
        // the front end owns the screen until a match starts: the start screen, the menu, the settings,
        // the soldier customization and the intro all run from here
        FrontTick();
        // the feet are put on the floor whatever state the game is in: the capture runs outside
        // St.Playing, and gating this on the state is what left every soldier buried in the stills
        if (enemies == null || enemies.Count == 0) return;
        float dt = Time.deltaTime;
        // runs in every state, like the feet below it, so the capture passes still see a squad
        DeployTick(dt);
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e == null || e.t == null || e.h == null) continue;
            if (!e.t.gameObject.activeSelf) continue;
            if (e.hp <= 0f) { GroundDead(e, dt); continue; }
            FeetAlign(e, dt);
            HeadLook(e, dt);
        }
        if (state != St.Playing) return;
        UpdateGroundDbg(dt);
        // numbers that can be checked without playing: the measured floor under each soldier against his
        // own Y, five seconds in and every ten after that
        groundLogT += dt;
        if (groundLogT > 5f)
        {
            groundLogT = 0f;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null || e.t == null || e.h == null) continue;
                float gy; string what; bool ok = GroundY(e.t.position, out gy, out what);
                float fy = e.h.footL != null ? e.h.footL.position.y : e.t.position.y;
                if (e.h.footR != null) fy = Mathf.Min(fy, e.h.footR.position.y);
                if (e.h.toeL != null) fy = Mathf.Min(fy, e.h.toeL.position.y);
                if (e.h.toeR != null) fy = Mathf.Min(fy, e.h.toeR.position.y);
                Debug.Log("GROUND " + e.t.name + " team=" + e.team + " floor=" + (ok ? gy.ToString("0.000") : "MISS") +
                          " root=" + e.t.position.y.ToString("0.000") + " lowestFoot=" + fy.ToString("0.000") +
                          " sole=" + e.h.sole.ToString("0.000") + " on=" + what);
            }
        }
    }

    // Capture only: the numbers behind "half his body is in the ground", printed so a fix can be
    // checked from a log instead of argued about from a picture.
    public void CapSoldierDump()
    {
        for (int i = 0; i < enemies.Count && i < 6; i++)
        {
            var e = enemies[i];
            if (e == null || e.t == null || e.h == null) continue;
            float fy = e.h.footL != null ? e.h.footL.position.y : e.t.position.y;
            if (e.h.footR != null) fy = Mathf.Min(fy, e.h.footR.position.y);
            if (e.h.toeL != null) fy = Mathf.Min(fy, e.h.toeL.position.y);
            if (e.h.toeR != null) fy = Mathf.Min(fy, e.h.toeR.position.y);
            float gy; string what; bool ok = GroundY(e.t.position, out gy, out what);
            Debug.Log("SOLDIERDUMP " + e.t.name + " posY=" + e.t.position.y.ToString("F3")
                + " visLocalY=" + e.h.visual.localPosition.y.ToString("F3")
                + " lowestFoot=" + fy.ToString("F3")
                + " floor=" + (ok ? gy.ToString("F3") : "MISS") + " on=" + what
                + " sole=" + e.h.sole.ToString("F3") + " scale=" + e.h.visual.localScale.y.ToString("F3"));
        }
    }

    // Capture only: stand the camera in front of one soldier so his feet, his grip and his back can
    // be looked at instead of guessed at.
    public bool CapFrameSoldier(int idx, float dist, bool behind = false)
    {
        if (enemies == null || idx < 0 || idx >= enemies.Count) return false;
        var e = enemies[idx];
        if (e == null || e.t == null) return false;
        Vector3 p = e.t.position;
        Vector3 f = e.t.forward; f.y = 0f; f.Normalize();
        Vector3 dir = behind ? -f : f;
        Vector3 camPos = p + dir * dist + Vector3.up * 1.15f;
        CapPose(camPos, Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg, -6f, 0f);
        return true;
    }

    int Alive(int team) { int n = 0; foreach (var e in enemies) if (e.team == team && e.t.gameObject.activeSelf && e.hp > 0) n++; return n; }

    // ------------------------------------------------------------------ waiting in a flat
    // A MAN WAITING IN A FLAT is the one soldier in this file who is not looking for the player. He is
    // put on a spot inside the room, he watches the doorway, and he stays quiet until the door opens or
    // he sees you. Three pieces: where he stands, what he watches, and the beat when the door goes.
    bool InFlat(Enemy e)
    {
        var ins = MapKit.InteriorSpawns;
        if (ins == null || ins.Count == 0) return false;
        for (int i = 0; i < ins.Count; i++) if (Vector3.Distance(ins[i], e.home) < 1.5f) return true;
        return false;
    }

    // THE DOOR OF HIS FLAT, not the neighbour's. Straight-line distance cannot tell those apart: in a
    // corridor a neighbour's door can be nearer through a wall than his own door at the end of the
    // room. The walking distance on the graph can, because the neighbour's door has to be reached
    // round through the corridor. Straight line is only the fallback when the graph has no route.
    Vector3 FlatDoor(Vector3 home)
    {
        var doors = DistrictDoor.All;
        if (doors == null || doors.Count == 0) return Vector3.zero;
        // the matrix and the node list have to be the same generation: a nav rebuild replaces both,
        // and an index from one read against the other is an exception inside Update
        bool haveGraph = pd != null && wp != null && wp.Count == pd.GetLength(0) && wp.Count == pd.GetLength(1);
        int homeNode = haveGraph ? NearestNode(home) : -1;
        Vector3 walkBest = Vector3.zero, lineBest = Vector3.zero;
        float walkD = 1e9f, lineD = 8f;
        for (int i = 0; i < doors.Count; i++)
        {
            var dr = doors[i];
            if (dr == null) continue;
            var dp = dr.transform.position;
            float line = Vector3.Distance(dp, home);
            if (line < lineD) { lineD = line; lineBest = dp; }
            if (homeNode < 0) continue;
            int dn = NearestNode(dp);
            if (dn < 0 || dn >= pd.GetLength(1) || pd[homeNode, dn] > 1e8f) continue;
            if (pd[homeNode, dn] < walkD) { walkD = pd[homeNode, dn]; walkBest = dp; }
        }
        return walkBest != Vector3.zero ? walkBest : lineBest;
    }

    // one post per man, never the same node twice
    bool PostTaken(Vector3 node, Enemy who)
    {
        for (int i = 0; i < enemies.Count; i++)
        {
            var o = enemies[i];
            if (o == null || o == who || o.post == Vector3.zero) continue;
            if ((o.post - node).sqrMagnitude < 1.44f) return true;
        }
        return false;
    }

    // WHERE HE WAITS. A room node near his anchor, on his level, that the doorway cannot see into -
    // that is the whole trick, you have to step in and look instead of seeing him from the corridor -
    // and one he can shoot from if there is a choice.
    Vector3 PickPost(Enemy e)
    {
        var rooms = MapKit.RoomNodes;
        if (rooms == null || rooms.Count == 0) return Vector3.zero;
        Vector3 door = FlatDoor(e.home);
        Vector3 best = Vector3.zero; float bestScore = -1e9f;
        for (int i = 0; i < rooms.Count; i++)
        {
            var n = rooms[i];
            float fromHome = new Vector2(n.x - e.home.x, n.z - e.home.z).magnitude;
            if (fromHome > 14f || fromHome < 0.6f) continue;
            if (Mathf.Abs(n.y - e.home.y) > 1.2f) continue;
            if (PostTaken(n, e)) continue;
            var chest = n + Vector3.up * 1.15f;
            // the doorway must not see into the post: a man standing in the opening is seen from the
            // corridor before the player is in the room, which is the whole thing this is for
            if (door != Vector3.zero && !Physics.Linecast(door + Vector3.up * 1.4f, chest, NavMask, QueryTriggerInteraction.Ignore)) continue;
            // somewhere to shoot from: one of four directions is clear at six metres
            bool peek = false;
            for (int k = 0; k < 4 && !peek; k++)
            {
                var dir = Quaternion.Euler(0f, k * 90f + 45f, 0f) * Vector3.forward;
                peek = !Physics.Raycast(chest, dir, 6f, NavMask, QueryTriggerInteraction.Ignore);
            }
            float score = (peek ? 5f : 0f) - fromHome * 0.12f;
            if (score > bestScore) { bestScore = score; best = n; }
        }
        if (best == Vector3.zero) return Vector3.zero;
        e.postFace = door != Vector3.zero ? door : best + Vector3.forward;
        return best;
    }

    // PLAYTEST, the numbers this adds, all new (old value: none of them existed - a man whose home was
    // a flat advanced on the player from the first frame like every other soldier):
    //   post search 14 m from his anchor, same level within 1.2 m, 0.6 m off the anchor at least
    //   the doorway he watches is the nearest door by walking distance on the graph, 8 m straight line
    //   the door is polled every 0.25 s, and only the shut-to-open frame counts
    //   the reaction pause is 0.35-0.6 s, one shout per 6 s
    //   he counts as found at 10 m with aware over 0.6, or the moment he can see you, or when a round
    //   lands on him inside 1.5 s
    //   he fights from inside the flat until the player is inside 4 m with no cover node left
    void GuardTick(Enemy e, float dt, float d)
    {
        if (e.indoorOut) return;
        if (e.post == Vector3.zero)
        {
            if (!InFlat(e)) return;
            e.post = PickPost(e);
            if (e.post == Vector3.zero) return;
            // he is already there when you open the door: nobody watches a soldier walk to a window
            e.t.position = e.post; e.gy = e.post.y; e.snap = true;
            e.lastPos = e.post; e.lastKnown = e.post;
            e.lookAt = e.postFace != Vector3.zero ? e.postFace : e.post;
            if (actLogs < 220) { actLogs++; Debug.Log("SOLDIER POST " + e.t.name + " " + e.role + " waiting in a flat"); }
        }
        e.guardPoll -= dt;
        if (e.guardPoll <= 0f)
        {
            // THE DOOR. Four times a second per flat man, the nearest door within eight metres, and
            // only the frame it goes from shut to open counts for anything.
            e.guardPoll = 0.25f;
            var doors = DistrictDoor.All;
            if (doors != null)
                for (int i = 0; i < doors.Count; i++)
                {
                    var dr = doors[i];
                    if (dr == null || !dr.IsOpen) continue;
                    if (Vector3.Distance(dr.transform.position, e.post) > 8f) continue;
                    if (e.doorSeen == dr.GetInstanceID()) continue;
                    e.doorSeen = dr.GetInstanceID();
                    // PLAYTEST: the reaction pause is new (old value: none - he turned and fired on
                    // the same frame). 0.35-0.6 s, the same field the flinch uses.
                    e.react = Mathf.Max(e.react, UnityEngine.Random.Range(0.35f, 0.6f));
                    e.aware = Mathf.Max(e.aware, 0.45f);
                    e.hearPos = dr.transform.position; e.hearT = Time.time;
                    e.guardEngaged = true;
                    if (Time.time >= e.guardSayT) { SoldierVoice.Say(SoldierVoice.Line.Spot); e.guardSayT = Time.time + 6f; }
                    if (actLogs < 220) { actLogs++; Debug.Log("SOLDIER DOOR " + e.t.name + " " + e.role + " the door opened"); }
                    break;
                }
            // and he is pushed out only when there is nothing left in the room to fight from: the
            // player is inside four metres and the graph has no cover node left inside the flat
            if (e.guardEngaged && d < 4f)
            {
                var c = FindCover(e.t.position, cc != null ? cc.transform.position : e.t.position, 12f);
                if (Vector3.Distance(c, e.t.position) < 1f || Vector3.Distance(c, e.post) > 12f)
                {
                    e.indoorOut = true;
                    if (actLogs < 220) { actLogs++; Debug.Log("SOLDIER OUT " + e.t.name + " " + e.role + " pushed out of the flat"); }
                }
            }
        }
        // he stops waiting when he can see you, when he half knows you are in the flat with him, or
        // when a round lands on him. A firefight outside the window is not enough.
        if (!e.guardEngaged && (e.canSee || (e.aware > 0.6f && d < 10f) || Time.time - e.shotAtT < 1.5f)) e.guardEngaged = true;
    }

    void Say(Enemy e, AudioClip[] pool, float vol, float gap)
    {
        // He asked for the man's voice out of the fight. Weapon, footstep and explosion audio is
        // untouched; every vocal line goes through Say, so this one switch removes all of it.
        if (!SquadVoiceOn) return;
        if (e == null || e.src == null || pool == null || pool.Length == 0) return;
        if (gap > 0f && Time.time < e.voiceCd) return;
        e.voiceCd = Time.time + gap + UnityEngine.Random.Range(0f, 1.5f);
        e.src.pitch = UnityEngine.Random.Range(0.9f, 1.08f);
        e.src.PlayOneShot(pool[UnityEngine.Random.Range(0, pool.Length)], vol);
    }

    void Say(Enemy e, AudioClip c, float vol, float gap)
    {
        if (!SquadVoiceOn) return;
        if (e == null || e.src == null || c == null) return;
        if (gap > 0f && Time.time < e.voiceCd) return;
        e.voiceCd = Time.time + gap + UnityEngine.Random.Range(0f, 1.5f);
        e.src.pitch = UnityEngine.Random.Range(0.88f, 1.1f);
        e.src.PlayOneShot(c, vol);
    }

    // ---- SQUAD CALLS. A squad that says nothing reads as four men who happen to be in the same
    // place. These are the three lines that make a fight read as a story in order: I see him
    // (contact), cover me while I move, and he is gone so I am going after him. One voice at a
    // time per squad, with a gap, so the four of them do not talk over each other.
    readonly float[] callT = new float[2];
    static int callLogs;
    void SquadCall(Enemy e, int kind)
    {
        if (!SquadVoiceOn || e == null || e.src == null) return;
        if (e.team < 0 || e.team > 1) return;
        if (Time.time < callT[e.team]) return;
        AudioClip c = kind == 0 ? cCallContact : kind == 1 ? cCallCover : cCallMove;
        if (c == null) return;
        callT[e.team] = Time.time + (kind == 0 ? 3f : kind == 1 ? 4f : 5f);
        Say(e, c, 0.95f, 0f);
        if (callLogs < 60)
        {
            callLogs++;
            Debug.Log("SOLDIER CALL team=" + e.team + " " + (kind == 0 ? "CONTACT" : kind == 1 ? "COVER ME" : "GOING AFTER HIM")
                + " from " + e.t.name + " in " + e.st);
        }
    }

    void PlayAt(Enemy e, AudioClip c, float vol)
    {
        if (e == null || e.src == null || c == null) return;
        e.src.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
        e.src.PlayOneShot(c, vol);
    }

    // ---- ALLY POLICE. Team 0 does not fight its own war any more: it walks with the player, takes a
    // slot around him, holds its post until he moves off, and fires warning shots at anything that
    // comes into view. Every round is deliberately placed beside the man it is aimed at, and HitBot
    // refuses its damage as a second belt, so the player is the only one who can kill.
    static readonly float[] AllyAngle = { 140f, 220f, 90f, 270f };
    const float AllyRing = 4.5f, AllyLeash = 12f, AllySight = 34f;

    // ---------------------------------------------------------------- the squad's loadout
    // The player's side is not four men with one rifle each: every one of them carries a primary, a
    // pistol, a knife and two grenades, and picks from that loadout by the fight in front of him.
    // PLAYTEST: the draw times are Mohammed's numbers and nothing fires before its weapon is up.
    // Old value: no weapon choice at all - an ally fired a tracer every 1.2-2.4 s with the same gun.
    static readonly float[] AllyDraw = { 0.55f, 0.30f, 0.48f, 0.72f, 0.28f, 0.78f, 0.55f };  // wpns order
    const int W_RIFLE = 0, W_PISTOL = 1, W_SMG = 2, W_SHOTGUN = 3, W_KNIFE = 4, W_SNIPER = 5;
    // PLAYTEST: all new numbers. Knife at 2.2 m, close range 9 m, grenade between 12 and 26 m at two
    // men inside 6 m of each other, never within 9 m of a mate or 8 m of the player.
    const float AllyKnifeRange = 2.2f, AllyCloseRange = 9f;
    // PLAYTEST: an ally opens fire at 34 m but only lands rounds inside 25 m. Old value: every burst
    // inside sight range hit, so a man across the street was as dangerous as the one at the wall.
    const float AllyDmgRange = 25f;
    const float AllyNadeMin = 12f, AllyNadeMax = 26f, AllyNadeCluster = 6f;
    // A SQUAD ROUND WOUNDS. Mohammed's rule: the squad softens a man and the player is the one who
    // finishes him. The floor lives in HitBot, which is the only place hp goes down, so no call site
    // can route around it and a stray squad round can never be a kill.
    // PLAYTEST: new - an ally's round used to do no damage at all, and before that it was placed
    // 0.9-1.7 m to the side of the man it was aimed at. 6 hp and a 0.5 damage share are first guesses.
    const float SquadHpFloor = 6f, AllyDmgShare = 0.5f, AllyWoundSlow = 7f;

    // ---------------------------------------------------------------- downed, dragged, revived
    // A squad mate does not die and does not come back from the reserve. Lethal damage puts him on
    // the ground: hurt, calling for help, still on the field and still counted among the living, and
    // only the player can bring him back. The bleedout is the clock that makes reviving urgent.
    // PLAYTEST: new - old value: a squad mate died like an enemy and was redeployed from the reserve.
    const float BleedoutSecs = 90f;
    // THE MODE SWITCH, in one place, so the two cannot drift. A story mission has no bleedout: a man
    // on the ground stays on the ground until the player picks him up, however long that takes, and
    // nothing removes him from the mission and nothing fails because he is there. Every competitive
    // mode - online and the district - keeps the 90 s clock. DownTick and the HUD read this and
    // nothing else reads the mode for it.
    static bool BleedoutOn { get { return !InCampaign; } }
    // REVIVE IS A HOLD, Battlefield 3 style: five pulses of the context button, a third of a second
    // each, 1.75 s in total, with the progress on screen over the man. He gets up on 45 hp, so a
    // revived man is back in the fight and not whole.
    // PLAYTEST: new - old value: a squad mate could not be revived at all.
    const int RevivePulses = 5;
    const float RevivePulseSecs = 0.35f, ReviveHp = 45f, ReviveReach = 2.5f;

    // THREE TYPES A MATCH, NOT ONE PER MAN. A street where every man carries a different gun reads as chaos,
    // and a model cache that has to keep fourteen alive thrashes, which on a phone is a load stall every few
    // seconds. Three silhouettes already read as an army with different kit, and the variety comes back
    // across matches instead of within one.
    void PickMatchEnemyGuns()
    {
        var pool = WeaponCatalog.EnemyPool;
        var used = new List<int>();
        int guard = 0;
        while (used.Count < 3 && guard++ < 60 && pool.Length > 0)
        {
            int pick = pool[UnityEngine.Random.Range(0, pool.Length)];
            if (!used.Contains(pick)) used.Add(pick);
        }
        for (int i = 0; i < 3; i++) matchEnemyGuns[i] = used.Count > 0 ? used[i % used.Count] : 0;
        gunsPicked = true;
        Debug.Log("ENEMYGUNS: this match " + WeaponCatalog.All[matchEnemyGuns[0]].id + ", "
            + WeaponCatalog.All[matchEnemyGuns[1]].id + ", " + WeaponCatalog.All[matchEnemyGuns[2]].id);
    }

    void InitEnemyLoadout(Enemy e)
    {
        if (!gunsPicked) PickMatchEnemyGuns();
        e.awMag = new int[wpns.Length]; e.awRes = new int[wpns.Length];
        for (int i = 0; i < wpns.Length; i++) { e.awMag[i] = wpns[i].mag; e.awRes[i] = wpns[i].reserveMax; }
        e.awMag[W_KNIFE] = 1; e.awRes[W_KNIFE] = 0;
        e.awPrimary = matchEnemyGuns[UnityEngine.Random.Range(0, 3)];
        e.aw = e.awPrimary; e.nades = 2; e.awDraw = 0f; e.awReload = 0f;
    }

    void InitAllyLoadout(Enemy e)
    {
        e.awMag = new int[wpns.Length]; e.awRes = new int[wpns.Length];
        // a cautious man carries the rifle and stays at range, an aggressive one carries the shotgun
        // and closes. Both carry the pistol, the knife and two grenades.
        e.awPrimary = e.temper == 0 ? W_SHOTGUN : W_RIFLE;
        for (int i = 0; i < wpns.Length; i++) { e.awMag[i] = wpns[i].mag; e.awRes[i] = wpns[i].reserveMax; }
        e.awMag[W_KNIFE] = 1; e.awRes[W_KNIFE] = 0;
        e.aw = e.awPrimary; e.nades = 2; e.awDraw = 0f; e.awReload = 0f;
    }

    void RefillAllyLoadout(Enemy e)
    {
        for (int i = 0; i < wpns.Length && i < e.awMag.Length; i++) { e.awMag[i] = wpns[i].mag; e.awRes[i] = wpns[i].reserveMax; }
        e.awMag[W_KNIFE] = 1; e.awRes[W_KNIFE] = 0;
        e.aw = e.awPrimary; e.nades = 2; e.awDraw = 0f; e.awReload = 0f;
    }

    void AllyReload(Enemy e)
    {
        e.awReload = Mathf.Max(0.6f, wpns[e.aw].reloadTime * 0.9f);
        // the magazine is the event, so the order is raised on the frame it goes dry
        Order(CommanderVoice.Line.ReloadPush, e, 8f);
    }

    // THE ENEMY CARRIES THE WEAPON THE TABLE GAVE HIM. One model copied twenty times is what the street
    // looked like: the same rifle on every man. His gun object is parented to his hand and oriented by the
    // body rig, so the pack model goes in under it, fitted by its real length with its grip on that origin.
    // Until the model is resident the code-built gun stays, so he is never empty-handed.
    void EnemyGunReport()
    {
        if (enemies == null || cc == null) { PerfOverlay.Extra = "ENEMYGUN no player"; return; }
        Enemy best = null; float bestD = 1e9f;
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e == null || e.t == null || e.h == null || e.h.gun == null) continue;
            float d = (e.t.position - cc.transform.position).sqrMagnitude;
            if (d < bestD) { bestD = d; best = e; }
        }
        if (best == null) { PerfOverlay.Extra = "ENEMYGUN no man with a gun"; return; }
        int w = (best.aw >= 0 && best.aw < WeaponCatalog.Count) ? best.aw : 0;
        string want = WeaponCatalog.All[w].modelKey;
        bool pack = !string.IsNullOrEmpty(best.gunModelFor);
        float cm = -1f;
        var socket = WeaponModels.Find(best.h.gun.transform, "Socket_Grip");
        if (socket != null && best.h.handBone != null) cm = Vector3.Distance(socket.position, best.h.handBone.position) * 100f;
        PerfOverlay.Extra = "ENEMYGUN " + (pack ? "pack " + best.gunModelFor : "code " + want)
            + " d " + Mathf.Sqrt(bestD).ToString("F1") + "m grip-hand " + (cm < 0f ? "n/a" : cm.ToString("F1") + "cm");
        Debug.Log("ENEMYGUN: " + PerfOverlay.Extra);
    }

    void FitEnemyGun(Enemy e)
    {
        if (e == null || e.h == null || e.h.gun == null) return;
        int w = (e.aw >= 0 && e.aw < WeaponCatalog.Count) ? e.aw : e.awPrimary;
        if (w < 0 || w >= WeaponCatalog.Count) return;
        var def = WeaponCatalog.All[w];
        if (string.IsNullOrEmpty(def.modelKey)) return;
        if (e.gunModelFor == def.id) return;
        if (!WeaponModels.Ensure(def.modelKey)) return;      // not resident yet: the code gun stands in
        var slot = e.h.gun.transform;
        var pg = WeaponModels.Spawn(def.modelKey, slot);
        if (pg == null) return;
        for (int i = slot.childCount - 1; i >= 0; i--)
        {
            var ch = slot.GetChild(i);
            if (ch != null && ch != pg.transform) Destroy(ch.gameObject);
        }
        Models.FitGun(pg, slot, def.len, Vector3.zero);
        WeaponLod.Attach(pg);
        e.gunModelFor = def.id;
        if (actLogs < 240) { actLogs++; Debug.Log("ENEMY WEAPON " + e.t.name + " " + def.id + " (" + def.modelKey + ")"); }
    }

    void AllySwitch(Enemy e, int w)
    {
        e.aw = w; e.awDraw = w < AllyDraw.Length ? AllyDraw[w] : 0.55f;
        // the held model is the only silhouette a player can read at distance: the knife is stowed,
        // the pistol reads smaller in the same hand, the long guns are full size
        // the scale trick belongs to the code-built gun, whose models were all authored at rifle size. A pack
        // model is fitted by its measured length instead, so scaling it here would shrink it twice.
        if (e.h != null && e.h.gun != null && string.IsNullOrEmpty(e.gunModelFor))
            e.h.gun.transform.localScale = Vector3.one * (w == W_KNIFE ? 0.001f : w == W_PISTOL ? 0.62f : 1f);
        FitEnemyGun(e);
        if (actLogs < 220) { actLogs++; Debug.Log("ALLY WEAPON " + e.t.name + " " + wpns[w].name + (e.temper == 0 ? " aggressive" : " cautious")); }
    }

    // THE DECISION TABLE. Range first, then the magazine, then temperament, and never a swap in the
    // middle of a firefight unless the weapon in his hands is empty.
    void AllyWeaponTick(Enemy e, float dt, Enemy foe, float fd, bool seeFoe)
    {
        if (e.awMag == null) return;
        if (e.awDraw > 0f) e.awDraw = Mathf.Max(0f, e.awDraw - dt);
        if (e.awReload > 0f)
        {
            e.awReload -= dt;
            if (e.awReload <= 0f)
            {
                int take = Mathf.Min(wpns[e.aw].mag - e.awMag[e.aw], e.awRes[e.aw]);
                e.awMag[e.aw] += take; e.awRes[e.aw] -= take;
            }
            return;
        }
        bool contact = Time.time - e.firedAt < 2.4f || Time.time - e.shotAtT < 1.5f;
        int want = e.aw;
        if (e.awMag[e.aw] <= 0 && e.aw != W_KNIFE)
        {
            // EMPTY FORCES THE SWITCH. Reload if there is anything to reload, otherwise the pistol,
            // otherwise the knife: he is never left standing with nothing in his hands.
            if (e.awRes[e.aw] > 0) { AllyReload(e); return; }
            want = (e.aw != W_PISTOL && e.awMag[W_PISTOL] > 0) ? W_PISTOL : W_KNIFE;
        }
        else if (seeFoe && foe != null && !contact)
        {
            bool behind = Vector3.Dot(foe.t.forward, (e.t.position - foe.t.position).normalized) > 0.3f;
            if (fd < AllyKnifeRange && (behind || e.temper == 0)) want = W_KNIFE;
            else if (fd < AllyCloseRange) want = (e.awPrimary == W_SHOTGUN || e.temper == 0) ? W_SHOTGUN : W_SMG;
            else want = e.awPrimary;
            // PLAYTEST: 3 m of slack so he does not swap back and forth across the 9 m line. Old value:
            // no loadout at all. A weapon already suited to the range by this margin is kept.
            if (e.aw == W_SMG && fd <= AllyCloseRange + 3f) want = W_SMG;
            else if (e.aw == W_SHOTGUN && fd <= AllyCloseRange + 4f) want = W_SHOTGUN;
        }
        else if (!seeFoe && e.aw != e.awPrimary && Time.time - e.firedAt > 3f)
            want = e.awPrimary;                                   // the fight is over, back to the primary
        if (want != e.aw) AllySwitch(e, want);
    }

    // A GRENADE IS FOR MEN BEHIND SOMETHING. Two of them inside six metres of each other, out of his
    // own line of sight, with no mate inside nine metres of where it lands and not at the player's feet.
    void AllyNade(Enemy e, Enemy foe, float fd)
    {
        if (e.nades <= 0 || Time.time < e.nadeCd || foe == null || cc == null) return;
        if (fd < AllyNadeMin || fd > AllyNadeMax) return;
        if (Time.time - e.firedAt > 6f) return;        // no grenade into a street that has gone quiet
        int n = 0; Vector3 c = Vector3.zero;
        foreach (var o in enemies)
        {
            if (o.hp <= 0f || o.team == e.team || !o.t.gameObject.activeSelf) continue;
            if (Vector3.Distance(o.t.position, foe.t.position) > AllyNadeCluster) continue;
            n++; c += o.t.position;
        }
        if (n < 2) return;
        c /= n;
        // they have to be behind cover: a grenade at men standing in the open is a wasted grenade
        if (SeesFree(e.t.position + Vector3.up * 1.5f, c + Vector3.up * 1.0f, e, 60f, 60f)) return;
        // PLAYTEST: the blast reaches 9 m for soldiers and 8 m for the player, and the fuse runs 2.6 s,
        // so the ground has to be clear by more than that: a mate walking in must not be caught.
        foreach (var a in enemies)
            if (a.team == e.team && a.hp > 0f && Vector3.Distance(a.t.position, c) < 13f) return;
        if (Vector3.Distance(cc.transform.position, c) < 11f) return;
        var go = new GameObject("Grenade");
        var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(go.transform, false);
        body.transform.localScale = new Vector3(0.075f, 0.042f, 0.075f);
        body.GetComponent<Renderer>().sharedMaterial = matGren;
        body.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Vector3 from = e.t.position + Vector3.up * 1.4f + e.t.forward * 0.35f;
        go.transform.position = from;
        grenades.Add(new Gren { t = go.transform, v = (c - from) / 1.15f + Vector3.up * 3.4f, fuse = 2.6f });
        e.nades--; e.nadeCd = Time.time + UnityEngine.Random.Range(35f, 55f);
        SoldierVoice.Say(SoldierVoice.Line.Grenade);
        if (actLogs < 220) { actLogs++; Debug.Log("ALLY NADE " + e.t.name + " at " + n + " men behind cover"); }
    }

    // THE PLAYER'S HANDS. Press the context button at a man on the ground and he takes hold of him;
    // press it again and he lets go. The body follows a step behind his shoulder, on the floor, so he
    // can pull it out of the open and behind a wall instead of reviving it where it fell.
    bool GrabDowned()
    {
        if (dragging != null) { ReleaseDrag(); return true; }
        Enemy best = null; float bd = 2.6f;
        foreach (var o in enemies)
        {
            if (!o.downed || !o.t.gameObject.activeSelf) continue;
            float d = Vector3.Distance(o.t.position, cc.transform.position);
            if (d < bd) { bd = d; best = o; }
        }
        if (best == null) return false;
        dragging = best; best.dragging = true;
        if (Sfx.I != null) Sfx.I.Gear();
        if (actLogs < 220) { actLogs++; Debug.Log("SQUAD DRAG " + best.t.name + " grabbed at " + bd.ToString("0.0") + " m"); }
        return true;
    }

    void ReleaseDrag()
    {
        if (dragging == null) return;
        dragging.dragging = false;
        dragging = null;
    }

    void DragTick(float dt)
    {
        if (dragging == null) return;
        if (!dragging.downed || !dragging.t.gameObject.activeSelf) { dragging = null; return; }
        var pp = cc.transform.position;
        // he lets go if he walks off without releasing, or if the body is left behind
        if (Vector3.Distance(pp, dragging.t.position) > 3.6f) { ReleaseDrag(); return; }
        var fwd = cc.transform.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; else fwd.Normalize();
        var want = pp - fwd * 1.15f + cc.transform.right * 0.28f;
        if (Physics.Raycast(want + Vector3.up * 2f, Vector3.down, out var hh, 4f, NavMask, QueryTriggerInteraction.Ignore)) want = hh.point;
        // the body is pulled, not teleported: it eases to the spot so a fast turn does not snap it
        dragging.t.position = Vector3.Lerp(dragging.t.position, want + Vector3.up * 0.02f, Mathf.Clamp01(dt * 9f));
        var look = pp - dragging.t.position; look.y = 0f;
        if (look.sqrMagnitude > 0.04f)
            dragging.t.rotation = Quaternion.Slerp(dragging.t.rotation, Quaternion.LookRotation(look.normalized), Mathf.Clamp01(dt * 6f));
    }

    Enemy NearestDowned(float reach)
    {
        Enemy best = null; float bd = reach;
        if (cc == null) return null;
        foreach (var o in enemies)
        {
            if (!o.downed || !o.t.gameObject.activeSelf) continue;
            float d = Vector3.Distance(o.t.position, cc.transform.position);
            if (d < bd) { bd = d; best = o; }
        }
        return best;
    }

    // THE HOLD. Eight pulses, a click on each, and the bar over the man fills. Let go and the work
    // he has already done drains back out, so leaving him half-done is not a free revive later.
    void ReviveTick(float dt, bool held)
    {
        var near = dragging != null ? null : NearestDowned(ReviveReach);
        if (held && near != null)
        {
            reviving = near;
            near.reviveProg += dt;
            int heard = Mathf.FloorToInt(near.reviveProg / RevivePulseSecs);
            if (heard > reviveHeard) { reviveHeard = heard; if (Sfx.I != null) Sfx.I.Gear(); }
            if (near.reviveProg >= RevivePulses * RevivePulseSecs) { Revive(near); }
        }
        else
        {
            if (reviving != null && reviving.downed && reviving.reviveProg > 0f)
                reviving.reviveProg = Mathf.Max(0f, reviving.reviveProg - dt * 0.5f);
            reviving = null; reviveHeard = 0;
        }
    }

    void Revive(Enemy v)
    {
        v.downed = false; v.dragging = false; v.reviveProg = 0f; v.downT = 0f;
        v.hp = ReviveHp; v.alert = true; v.shootCd = 1.2f; v.cur = 0f;
        if (v.col != null) v.col.enabled = true;
        if (v.hcol != null) v.hcol.enabled = true;
        if (v.h != null) v.h.Revive();
        Say(v, cCallMove, 1f, 0f);
        CommanderVoice.Say(CommanderVoice.Line.Revive);
        reviving = null; reviveHeard = 0;
        if (actLogs < 220) { actLogs++; Debug.Log("SQUAD REVIVED " + v.t.name + " at " + ReviveHp.ToString("0") + " hp"); }
    }

    void Down(Enemy v)
    {
        v.downed = true; v.dragging = false; v.hp = 1f; v.downT = BleedoutSecs; v.reviveProg = 0f;
        v.cur = 0f; v.alert = false; v.wantCover = false; v.cover = Vector3.zero; v.peek = Vector3.zero;
        v.awDraw = 0f; v.awReload = 0f; v.shootCd = 1f;
        if (v.h != null) v.h.Down();
        if (v.col != null) v.col.enabled = false;
        if (v.hcol != null) v.hcol.enabled = false;
        Say(v, voicePain, 1f, 0f);
        // one call, from the one place a squadmate goes down: the squad reports it
        SoldierVoice.Say(SoldierVoice.Line.ManDown);
        CommanderVoice.Say(CommanderVoice.Line.ManDown);
        // and the commander follows it up: two men on the ground is a bad day, no one standing is the
        // player on his own. Counted here because this is the only place a squadmate goes down.
        int mates = 0, matesUp = 0, matesDown = 0;
        foreach (var m in enemies)
        {
            if (m == v || m.team != TeamPlayer) continue;
            mates++;
            if (m.downed) matesDown++;
            else if (m.hp > 0f && m.t != null && m.t.gameObject.activeSelf) matesUp++;
        }
        if (mates > 0 && matesUp == 0)
            CommanderVoice.SayEitherSoon(CommanderVoice.Line.AloneA, CommanderVoice.Line.AloneB, 2.6f);
        else if (matesDown >= 1)
            CommanderVoice.SaySoon(CommanderVoice.Line.Losing, 2.6f);
        if (actLogs < 220) { actLogs++; Debug.Log("SQUAD DOWN " + v.t.name + " bleedout " + BleedoutSecs.ToString("0") + " s"); }
    }

    // ---- THE COMMANDER'S ORDERS -------------------------------------------------------------
    // She speaks about what her men are actually doing, so every call below sits on the frame the
    // action starts. She only speaks while she is in contact: an order in an empty street is a voice
    // with nobody there, and it would give away the shape of the fight before the player meets it.
    bool InContact()
    {
        if (cc == null) return false;
        var pp0 = cc.transform.position;
        foreach (var o in enemies)
        {
            if (o.team == TeamPlayer || o.hp <= 0f || !o.alert) continue;
            if (o.t == null || !o.t.gameObject.activeSelf) continue;
            if (Vector3.Distance(pp0, o.t.position) <= 50f) return true;
        }
        return false;
    }

    // A MAN DOES NOT FIRE THROUGH HIS OWN. A metre either side of the line from the muzzle to the
    // target, and only when the mate is actually between the two of them: that is the shot that would
    // go through a back, not the one past a shoulder at forty metres.
    bool MateInLine(Enemy e, Vector3 tp)
    {
        var a = e.t.position; a.y = 0f;
        var b = tp; b.y = 0f;
        var ab = b - a; float len = ab.magnitude;
        if (len < 0.5f) return false;
        var dir = ab / len;
        for (int i = 0; i < enemies.Count; i++)
        {
            var o = enemies[i];
            if (o == e || o.hp <= 0f || o.team != e.team || o.t == null) continue;
            var q = o.t.position; q.y = 0f;
            float along = Vector3.Dot(q - a, dir);
            if (along < 0.5f || along > len - 0.5f) continue;
            if (Vector3.Distance(q, a + dir * along) < 1.0f) return true;
        }
        return false;
    }

    // Is he standing in the lane? A metre of clearance either side of the line from the shooter to
    // the target, and only counted when he is actually between the two of them.
    bool PlayerInLine(Vector3 from, Vector3 to, Vector3 p)
    {
        if (cc == null) return false;
        var a = from; a.y = 0f; var b = to; b.y = 0f; var q = p; q.y = 0f;
        var ab = b - a; float len = ab.magnitude;
        if (len < 0.5f) return false;
        var dir = ab / len;
        float along = Vector3.Dot(q - a, dir);
        if (along < 0.5f || along > len - 0.5f) return false;
        var closest = a + dir * along;
        return Vector3.Distance(q, closest) < 1.2f;
    }

    // Two men do not share a wall: whoever asked first keeps it, the second finds his own.
    bool AllyCoverTaken(Vector3 spot, Enemy who)
    {
        foreach (var o in enemies)
        {
            if (o == who || o.team != TeamPlayer || o.cover == Vector3.zero) continue;
            if (Vector3.Distance(o.cover, spot) < 1.6f) return true;
        }
        return false;
    }

    void Order(CommanderVoice.Line line, Enemy who, float cool)
    {
        if (who == null || who.t == null || cc == null || who.orderT > 0f) return;
        if (!InContact()) return;
        who.orderT = cool;
        CommanderVoice.Order(line, Vector3.Distance(cc.transform.position, who.t.position));
    }

    void OrderEither(CommanderVoice.Line a, CommanderVoice.Line b, Enemy who, float cool)
    {
        if (who == null || who.t == null || cc == null || who.orderT > 0f) return;
        if (!InContact()) return;
        who.orderT = cool;
        CommanderVoice.OrderEither(a, b, Vector3.Distance(cc.transform.position, who.t.position));
    }

    // The clock on the ground. He calls for help, he bleeds, and at zero he is gone for good.
    void DownTick(Enemy e, float dt)
    {
        // campaign: the clock never starts. He lies there and calls, and he is the player's problem for
        // as long as the player leaves him there. Nothing removes him and nothing fails on him.
        if (BleedoutOn) e.downT -= dt;
        if (UnityEngine.Random.value < dt * 0.14f) Say(e, voicePain, 0.9f, 5f);
        if (BleedoutOn && e.downT <= 0f)
        {
            e.downed = false; e.squadGone = true; e.hp = 0f; e.deadT = 0f;
            if (e.h != null) e.h.downed = false;
            if (actLogs < 220) { actLogs++; Debug.Log("SQUAD LOST " + e.t.name + " bled out"); }
        }
    }

    void AllyTick(Enemy e, float dt, Vector3 ep, Vector3 eye)
    {
        // a man on the ground runs nothing: no slot, no weapon, no fire
        if (e.downed) { DownTick(e, dt); return; }
        if (e.h == null || cc == null) return;
        if (e.st != AIState.Escort) { e.st = AIState.Escort; e.stT = 0f; }
        e.stT += dt;
        if (e.flash > 0f) e.flash -= dt;
        if (e.orderT > 0f) e.orderT -= dt;
        var pp = cc.transform.position;
        var fwd = cc.transform.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; else fwd.Normalize();
        // HE STANDS HIS POST until the player comes within ten metres of it. That is the street full
        // of police Mohammed asked for: fixed men on fixed corners who only fall in with the player
        // once he is on top of them, instead of four escorts walking at him from the first frame.
        if (!e.alert && Vector3.Distance(ep, pp) <= 10f) e.alert = true;

        int slot = e.allySlot < 0 ? 0 : (e.allySlot & 3);
        var dirSlot = Quaternion.Euler(0f, AllyAngle[slot], 0f) * fwd;
        // PLAYTEST: a ring is four men orbiting a point; a squad walks in a wedge behind him. Old value:
        // every ally on the same 4.5 m circle (temperament 3.4 m or 6.1 m) whatever the player was
        // doing, so a man he walked past kept station beside him like a moon. Now two men at 3.2 m and
        // two at 4.6 m behind, 1.7 m and 2.6 m to either side, all of them behind his shoulder.
        var right = Vector3.Cross(Vector3.up, fwd); right.y = 0f;
        if (right.sqrMagnitude < 0.01f) right = Vector3.right; else right.Normalize();
        float back = slot < 2 ? 3.2f : 4.6f;
        float lat = (slot < 2 ? 1.7f : 2.6f) * ((slot & 1) == 0 ? -1f : 1f);
        // THE TWO POLICE FALL IN ON THE OUTSIDE. Their slots are 4 and 5, which wrap to 0 and 1, so
        // without this they stood in the same square metre as the two soldiers.
        if (e.allySlot >= PerTeam) lat *= 2.4f;
        // the anchor only moves when he has actually gone somewhere or turned a long way. Recomputed
        // every frame it slid round the player's feet and the two behind him never settled.
        if (e.followAnchor == Vector3.zero || Vector3.Distance(pp, e.followAnchor) > 2.5f ||
            Mathf.Abs(Mathf.DeltaAngle(e.followYaw, cc.transform.eulerAngles.y)) > 70f)
        {
            e.followAnchor = pp;
            e.followYaw = cc.transform.eulerAngles.y;
        }
        var slotPos = e.alert ? e.followAnchor - fwd * back + right * lat : e.home;
        // NEVER IN HIS FACE: a slot that lands inside the cone he is looking down is pushed out to the
        // side, so a man who stops and turns round does not find a rifle barrel in his chest.
        var relP = slotPos - pp; relP.y = 0f;
        if (relP.magnitude < 2.5f && Vector3.Dot(relP.normalized, fwd) > 0.5f)
            slotPos = pp + right * (lat < 0f ? -2.2f : 2.2f) - fwd * 0.8f;
        RaycastHit gh;
        if (Physics.Raycast(slotPos + Vector3.up * 4f, Vector3.down, out gh, 9f, NavMask)) slotPos = gh.point;
        // HE STOPS WHEN THE PLAYER STOPS: inside a metre and a half of his slot with the player under
        // 0.4 m/s he holds what he has, instead of shuffling at the spot for the length of a firefight.
        if (pSpeed < 0.4f && Vector3.Distance(ep, slotPos) < 1.5f) slotPos = ep;
        // LOW ON HEALTH, THEY CLOSE UP: two thirds of the usual spacing once he is under a third, so
        // the squad is a wall around him instead of a wedge behind him. Old value: the same spacing at
        // 10 hp as at 100.
        if (health > 0f && health <= 35f && e.alert) slotPos = pp + (slotPos - pp) * 0.65f;

        Enemy foe = null; float fd = 1e9f;
        foreach (var o in enemies)
        {
            if (o == e || o.hp <= 0f || o.team == e.team || !o.t.gameObject.activeSelf) continue;
            float dd = Vector3.Distance(ep, o.t.position);
            if (dd < fd) { fd = dd; foe = o; }
        }
        bool seeFoe = foe != null && fd < AllySight && SeesFree(eye, foe.t.position + Vector3.up * 1.15f, e, AllySight, 80f);
        // THE FIRST MAN TO PUT EYES ON A NEW ENEMY CALLS HIM. Order() carries the commander's own 6 s
        // gap and drops a line that would cut into one, so four men seeing him at once still make one
        // call. Nothing is called over a dead man's radio.
        if (seeFoe && !dead && foe != e.contactOn)
        {
            e.contactOn = foe;
            Order(CommanderVoice.Line.Contact, e, 4f);
        }
        AllyWeaponTick(e, dt, foe, fd, seeFoe);
        bool weaponUp = e.awDraw <= 0f && e.awReload <= 0f;
        // a grenade is for the men he cannot see, so it is asked for outside the sight test
        if (weaponUp) AllyNade(e, foe, fd);

        // ---- COVER. In contact and with the player standing still, a man works a wall within nine
        // metres of him instead of standing in the open beside him. While the player is walking nobody
        // breaks for cover: a squad does not get left behind for a wall.
        if (InContact() && pSpeed < 0.8f && foe != null)
        {
            e.coverT -= dt;
            if (e.cover == Vector3.zero || e.coverT <= 0f)
            {
                e.coverT = UnityEngine.Random.Range(2.5f, 4f);
                var spot = FindCover(pp, foe.t.position, 11f);
                float dp = Vector3.Distance(spot, pp);
                // 4.5-9 m off him: near enough to be his squad, far enough not to stand in his lap
                bool ok = dp > 4.5f && dp <= 9f && !AllyCoverTaken(spot, e);
                e.cover = ok ? spot : Vector3.zero;
            }
            if (e.cover != Vector3.zero) slotPos = e.cover;
        }
        else e.cover = Vector3.zero;

        // NEVER THROUGH THE PLAYER: if he stands inside the line to the man being shot at, this one
        // steps out to the side instead of firing past his ear. Old behaviour: allies fired through
        // him freely, so a player pushing up his own squad's lane ate their tracers.
        bool lineBlocked = foe != null && seeFoe && PlayerInLine(ep, foe.t.position, pp);
        if (lineBlocked)
        {
            var sideOut = Vector3.Cross(Vector3.up, foe.t.position - ep); sideOut.y = 0f;
            if (sideOut.sqrMagnitude > 0.01f)
                slotPos = ep + sideOut.normalized * ((e.allySlot & 1) == 0 ? 2.6f : -2.6f);
        }

        float toSlot = Vector3.Distance(ep, slotPos);
        bool move = toSlot > (e.alert ? 2f : 2.5f) || Vector3.Distance(ep, pp) > AllyLeash;
        // THE TEMPERAMENT SHOWS IN THE DISTANCE HE KEEPS. An aggressive man walks at the enemy until he
        // is inside twelve metres; a cautious one gives ground back toward the player rather than let a
        // rifleman close on him. Nothing else about the two differs.
        if (seeFoe && foe != null && e.alert)
        {
            var toFoe = foe.t.position - ep; toFoe.y = 0f;
            if (toFoe.sqrMagnitude > 0.04f)
            {
                toFoe.Normalize();
                // he walks at the enemy, or he gives ground back toward the player: the two moments the
                // commander has a name for, and each one is the man actually doing it
                if (e.aw == W_KNIFE || (e.temper == 0 && fd > 12f && fd < AllySight)) { slotPos = ep + toFoe * 4f; move = true; Order(CommanderVoice.Line.Flank, e, 10f); }
                else if (e.temper == 1 && fd < 9f) { slotPos = pp + dirSlot * (AllyRing * 1.5f); move = true; OrderEither(CommanderVoice.Line.HoldA, CommanderVoice.Line.HoldB, e, 10f); }
            }
        }
        // ---- HE GETS HIT. For three seconds the squad answers it: every man within six metres of him
        // turns on where the round came from and suppresses it, and the closest of them covers the
        // ground to his shoulder. Old behaviour: nothing.
        if (!dead && Time.time - squadHitAt < 3f)
        {
            if (Vector3.Distance(ep, pp) <= 6f && Vector3.Distance(ep, squadHitFrom) < 45f)
                OrderEither(CommanderVoice.Line.SuppressA, CommanderVoice.Line.SuppressB, e, 8f);
            if (Vector3.Distance(ep, pp) <= 3f)
            {
                slotPos = pp + right * (lat < 0f ? -1.6f : 1.6f) - fwd * 0.6f;
                move = true;
            }
        }
        // he starts walking: the order for a squad that moves
        if (move && !e.wasMove) Order(CommanderVoice.Line.Move, e, 10f);
        e.wasMove = move;
        // and the one who was away and is back with the player: "with me", not "move"
        float dpp0 = Vector3.Distance(ep, pp);
        if (dpp0 > 22f) e.wasFar = true;
        else if (e.wasFar && dpp0 < 14f) { e.wasFar = false; Order(CommanderVoice.Line.Rally, e, 12f); }

        var goal = slotPos;
        if (move)
        {
            e.repath -= dt;
            if (e.repath <= 0f || e.navTo < 0 || wp == null || e.navTo >= wp.Count)
            {
                e.repath = UnityEngine.Random.Range(0.5f, 0.9f);
                e.navTo = PathStep(ep, slotPos);
            }
            if (e.navTo >= 0 && wp != null && e.navTo < wp.Count)
            {
                var node = wp[e.navTo];
                goal = node;
                if (Vector3.Distance(node, slotPos) < 1.6f) e.navTo = -1;
                else if (new Vector2(ep.x - node.x, ep.z - node.z).magnitude < 1.2f) e.repath = 0f;
            }
        }

        float wantSpeed = 0f;
        if (move)
        {
            var dir = goal - ep; dir.y = 0f;
            if (dir.sqrMagnitude > 0.04f)
            {
                dir.Normalize();
                var probe = ep + Vector3.up * 0.6f;
                bool clear = !Physics.Raycast(probe, dir, 0.35f, NavMask);
                if (!clear && e.steerT <= 0f)
                {
                    foreach (float ang in SteerAngles)
                    {
                        var alt = Quaternion.Euler(0f, ang, 0f) * dir;
                        if (Physics.Raycast(probe, alt, 0.7f, NavMask)) continue;
                        e.steer = alt; e.steerT = 0.45f; break;
                    }
                }
                if (!clear && e.steerT > 0f) clear = true;
                if (clear)
                {
                    float runSpd = Mathf.Min(e.spd * 1.2f, 4.4f);
                    wantSpeed = toSlot > 14f ? runSpd : toSlot > 5f ? e.spd : e.spd * 0.7f;
                }
                if (!seeFoe)
                {
                    // the same capped turn as the enemy side, so an ally swinging round a corner and an
                    // enemy doing it read as the same kind of body
                    float dps = e.cur > 2.5f ? 140f : 260f;
                    e.t.rotation = UnityEngine.Quaternion.RotateTowards(e.t.rotation, Quaternion.LookRotation(dir), dps * dt);
                }
            }
        }
        // PLAYTEST: weight. Old value 8 m/s2 up and 12 down, which is full speed in a third of a second
        // and a dead stop in a quarter: no body does either. 4.5 and 7 give a man about a second to
        // reach his run and about two thirds of a second to come to rest, and the step rate on the
        // animation side is fed from the speed this produces, so the feet slow down with him.
        e.cur = Mathf.MoveTowards(e.cur, wantSpeed, (wantSpeed > e.cur ? 4.5f : 7f) * dt);
        if (e.cur > 0.01f)
        {
            var dir2 = goal - ep; dir2.y = 0f;
            if (e.steerT > 0f) { e.steerT -= dt; dir2 = e.steer; }
            else if (dir2.sqrMagnitude > 0.04f) dir2.Normalize();
            if (dir2.sqrMagnitude > 0.04f)
            {
                var step = dir2.normalized * e.cur * dt;
                bool moved = false;
                if (HasFloor(e.t.position + step, e.t.position.y)) { e.t.position += step; moved = true; }
                else if (EdgeTurn(e, dir2, step.magnitude)) moved = true;
                else e.cur = 0f;
                // A man with no floor ahead and no edge turn that works had no limit before this: he
                // stood still for the rest of the match, retesting the same wall every frame. Now the
                // failure is counted, and a man who has not moved for a second and a half picks a new
                // goal instead of leaning on the same one.
                if (moved) e.stuckT = 0f;
                else
                {
                    e.stuckT += dt;
                    if (e.stuckT > 1.5f)
                    {
                        e.stuckT = 0f;
                        e.steerT = 0f;
                        e.cover = Vector3.zero;
                        e.repath = 0f;
                        // a fresh route from where he actually stands, back toward his own anchor: the
                        // old one was picked from a position he never reached
                        e.navTo = PathStep(ep, e.home);
                        e.lastKnown = e.home;
                    }
                }
            }
        }

        if (seeFoe && foe != null)
        {
            var look = foe.t.position - ep; look.y = 0f;
            if (look.sqrMagnitude > 0.04f)
                e.t.rotation = Quaternion.Slerp(e.t.rotation, Vector3.Dot(look, look) > 0f ? Quaternion.LookRotation(look.normalized) : e.t.rotation, Mathf.Clamp01(dt * 8f));
            e.shootCd -= dt;
            bool canHit = (e.aw != W_KNIFE || fd <= AllyKnifeRange) && !lineBlocked;
            if (weaponUp && canHit && e.shootCd <= 0f) { AllyFire(e, foe, fd); ShotHeard(e.t.position); }
        }

        float sp = (e.t.position - e.lastPos).magnitude / Mathf.Max(dt, 0.0001f);
        if (sp > 0.8f)
        {
            e.stepAcc += (e.t.position - e.lastPos).magnitude;
            if (e.stepAcc >= 1.4f)
            {
                e.stepAcc = 0f;
                bool tile = e.t.position.y < -1f;
                PlayAt(e, (tile ? stepTile : stepOut)[UnityEngine.Random.Range(0, 6)], sp > 4.5f ? 0.55f : 0.42f);
            }
        }
        e.lastPos = e.t.position;
        e.src.volume = Mathf.Clamp01(FpsSettings.voice) * 0.85f;
        e.h.blendSpeed = sp;
        // a man drawing a weapon or reloading has it down, which is the visible cost of the switch
        e.h.SetBase(sp > 0.6f ? Human.A.Run : (!weaponUp ? Human.A.Idle : seeFoe ? Human.A.Aim : Human.A.Idle));
    }

    // A warning shot: the muzzle, the tracer and the crack are real, and the round is placed a metre
    // to the side of the man it was aimed at. It reads as a policeman firing over a suspect rather
    // than at him, and it cannot kill because nothing here is ever resolved as a hit.
    void AllyFire(Enemy e, Enemy foe, float fd)
    {
        if (e.h == null || foe == null || e.awMag == null) return;
        int w = e.aw;
        e.firedAt = Time.time;
        // THE KNIFE IS NOT A SHOT. At contact range he lunges: no tracer, no muzzle flash, and the
        // sound is his boots and his breath, not a rifle.
        if (w == W_KNIFE)
        {
            e.h.Play(Human.A.Shoot);
            HearNoise(e.t.position, 12f, 0.35f);
            e.shootCd = UnityEngine.Random.Range(0.7f, 1.1f);
            if (UnityEngine.Random.value < 0.8f && fd <= AllyDmgRange)
            {
                var chest = foe.t.position + Vector3.up * 1.15f;
                HitBot(foe, wpns[w].dmg * AllyDmgShare, chest, (chest - e.t.position).normalized, e);
            }
            return;
        }
        // BURST SIZED BY THE WEAPON: five from an SMG, three from a rifle, one from a shotgun, a pistol
        // or a sniper. The rounds leave together and the weapon's own cooldown is what the burst costs.
        int rounds = w == W_SMG ? 5 : (w == W_RIFLE ? 3 : 1);
        rounds = Mathf.Min(rounds, Mathf.Max(1, e.awMag[w]));
        var muz = e.h.gun != null ? e.h.gun.transform.Find("Muzzle") : null;
        var mz = muz != null ? muz.position : e.t.position + Vector3.up * 1.2f + e.t.forward * 0.3f;
        // PLAYTEST: the round lands ON the man now. Old value: 0.9-1.7 m to the side, so a partner's
        // fire was a light show. 0.18 m of visual jitter is the tracer only - the damage point is his
        // chest, and HitBot's floor is what keeps it a wound.
        float spread = w == W_SHOTGUN ? 0.34f : (w == W_SMG ? 0.26f : (w == W_PISTOL ? 0.14f : 0.18f));
        for (int i = 0; i < rounds; i++)
        {
            var side = Vector3.Cross(Vector3.up, (foe.t.position - e.t.position).normalized);
            float off = UnityEngine.Random.Range(0.9f, 1.7f) * spread * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
            var aim = foe.t.position + Vector3.up * 1.15f + side * off + new Vector3(0f, UnityEngine.Random.Range(-0.18f, 0.18f), 0f);
            AddTracer(mz, aim, 0.07f, w == W_SNIPER ? 0.4f : 0.26f);
            SpawnGlow(mz, w == W_SHOTGUN ? 1.2f : 0.9f, w == W_SHOTGUN ? 3.2f : 2.4f, 0.18f, new Color(1f, 0.88f, 0.55f, 1f), false);
        }
        SpawnGlow(mz, 0.5f, 1.4f, 0.3f, new Color(1f, 0.62f, 0.22f, 0.85f), true);
        e.awMag[w] -= rounds;
        e.h.Play(Human.A.Shoot);
        if (cc != null) PlayGunAt(e, EnemyShot(Vector3.Distance(e.t.position, cc.transform.position)), 0.7f);
        HearNoise(e.t.position, 34f, 0.75f);
        // the burst costs the weapon's own cooldown, then he pauses: a cautious man pauses longer
        e.shootCd = wpns[w].cd * rounds + UnityEngine.Random.Range(0.5f, 1.4f) + (e.temper == 0 ? 0f : 0.45f);
        // and the burst can land. The damage goes through HitBot like every other round in the game,
        // so it carries the floor with it: he can be brought to 6 hp and no further.
        float land = w == W_SHOTGUN ? 0.8f : w == W_KNIFE ? 0.8f : w == W_SMG ? 0.5f : 0.6f;
        // outside 25 m the burst is still a burst: muzzle, tracer, crack, and no round on the man
        if (fd <= AllyDmgRange && UnityEngine.Random.value < land)
        {
            var chest = foe.t.position + Vector3.up * 1.15f;
            HitBot(foe, wpns[w].dmg * AllyDmgShare, chest, (chest - e.t.position).normalized, e);
        }
    }

    int PickTarget(Enemy e, Vector3 pp, out Vector3 tp, out bool isPlayer)
    {
        int best = -1; float bd = 1e9f; tp = e.t.position; isPlayer = false;
        if (capSolo && capSoloIdx >= 0 && capSoloIdx < enemies.Count && e == enemies[capSoloIdx])
        { tp = pp; isPlayer = true; return -1; }
        for (int i = 0; i < enemies.Count; i++)
        {
            var o = enemies[i];
            if (o == e || o.team == e.team) continue;
            if (!o.t.gameObject.activeSelf || o.hp <= 0 || o.downed) continue;
            float d = (o.t.position - e.t.position).sqrMagnitude;
            if (d < bd) { bd = d; best = i; tp = o.t.position; }
        }
        if (e.team == TeamRival && !dead)
        {
            float dp = (pp - e.t.position).sqrMagnitude;
            // the player is the one who came here to shoot them, so a rival squad engages him even
            // when a soldier of the other squad happens to stand a little closer. A man who walks
            // past the rifle pointed at him to shoot at somebody else is the "stupid" he named.
            if (dp < bd * 2.25f) { bd = dp; best = -1; tp = pp; isPlayer = true; }
        }
        return best;
    }

    void HitBot(Enemy v, float dmg, Vector3 point, Vector3 dir, Enemy by)
    {
        if (v == null || v.hp <= 0) return;
        // a man on the ground is out of the fight and cannot be shot any further
        if (v.downed) return;
        // by == null means the player fired it, and the player stands on team 0
        if (!FriendlyFire && v.team == (by != null ? by.team : TeamPlayer)) return;
        // NOTHING A SQUAD MATE FIRES TAKES A MAN OFF THE FIELD. His round lands and it hurts, and it
        // can take the man to SquadHpFloor and not one point past it. Everything that kills - the
        // feed line, ConquestDeath, teamDown, the regroup window - is downstream of hp <= 0, so the
        // clamp here is the whole guarantee: a squad round cannot be a kill anywhere in this file.
        bool squadRound = by != null && by.team == TeamPlayer;
        if (squadRound) dmg = Mathf.Min(dmg, Mathf.Max(0f, v.hp - SquadHpFloor));
        // A SQUAD MATE GOES DOWN INSTEAD OF DYING, whatever hits him and from where.
        if (v.team == TeamPlayer && v.hp - dmg * v.dmgTake <= 0f) { Down(v); return; }
        if (dmg <= 0f) { v.alert = true; v.wantCover = true; return; }
        v.hp -= dmg * v.dmgTake; v.flash = 0.08f; v.alert = true;
        // A MAN WHO HAS BEEN SHOT BY THE SQUAD is hurt and slowed and looking for a wall, and that is
        // what the player then walks up to finish. It reads as a wound, not as chip damage.
        if (squadRound) v.woundT = AllyWoundSlow;
        // being hit is a reason to get behind something, not to keep walking into it.
        // PLAYTEST: the heavy (kind 2) used to ignore a hit completely while he was above 60 hp,
        // which is the man who stands in the open and eats the magazine; now everyone takes cover
        // and the heavy is the one who comes back out soonest, three seconds instead of six.
        v.wantCover = true;
        // THE ROUND LANDS ON HIM, not on a number. The hit clip is the same chest hit from every
        // direction, so the direction the round came from is carried by the body instead: it rocks
        // away from it, leans, twists, and takes a step back out of it, then settles. This is the
        // one thing the player feels on every single hit, which is why it is worth more than any
        // amount of extra behaviour behind it.
        // PLAYTEST: new - a hit used to be a white flash and a clip with no direction in it at all;
        // 0.28 s / 7 deg lean / 8 deg twist / 14 cm step back are first guesses
        Flinch(v, dir);
        v.hitFrom = by != null ? by.t.position : (cc != null ? cc.transform.position : v.t.position);
        v.shotAtT = Time.time;
        v.aware = Mathf.Max(v.aware, 0.85f);
        v.react = Mathf.Max(v.react, 0.12f);
        v.lookAt = v.hitFrom;
        BloodBurst(point, dir, v.hp <= 0);
        if (v.hp > 0) { if (v.h != null) v.h.Play(Human.A.Hit); Say(v, voicePain, 0.8f, 1.2f); Say(v, cCallFire, 0.9f, 0f); return; }
        if (by != null) teamKills[by.team]++;
        LastKillAt = Time.time;
        // REGROUP, first half: two men down and the survivors break contact instead of walking into
        // the same doorway one at a time until the last of them is dead.
        teamDown[v.team]++;
        if (teamDown[v.team] >= 2 && regroupT[v.team] <= 0f)
            regroupT[v.team] = Time.time + UnityEngine.Random.Range(5f, 7f);
        if (v.h != null) { v.h.Die(); v.col.enabled = false; v.hcol.enabled = false; } else v.t.gameObject.SetActive(false);
        Say(v, voiceDeath, 1f, 0f);
        // "Tango down" is a report about an enemy, so it plays when one of theirs goes down and never
        // when one of ours does. The squad set has no man-down take yet; when one lands it goes in a
        // slot of its own, because a squadmate going down is a different call.
        if (v.team == TeamRival) SoldierVoice.Say(SoldierVoice.Line.Down);
        if (by != null) Say(by, cCallKill, 1f, 3f);
        foreach (var ally in enemies)
        {
            if (ally == v || ally.team != v.team || ally.hp <= 0) continue;
            if (Vector3.Distance(ally.t.position, v.t.position) > 25f) continue;
            // a man who watches his neighbour go down knows two things: where it came from, and that
            // standing in the open is how it happens. He turns that way, and if he is hurt himself he
            // pulls back instead of taking the same round.
            ally.aware = Mathf.Max(ally.aware, 0.8f);
            ally.lastKnown = v.hitFrom;
            ally.lookAt = v.hitFrom;
            ally.react = Mathf.Max(ally.react, 0.22f);
            // A body changes two men in two different ways, and before this it changed them in the
            // same one: everybody ducked. The aggressive man (temper 0) takes it as a reason to
            // push - six seconds of faster, tighter fire with no ducking at all - while the careful
            // man behind him does what he already did and gets behind something.
            // PLAYTEST: new - the push used to be identical to the duck, so 6 s / 0.75 fire interval
            // / +10% accuracy are first guesses
            if (ally.temper == 0) ally.rageT = 6f;
            if (ally.hp < 45f) { ally.st = AIState.Retreat; ally.stT = 0f; ally.cover = Vector3.zero; }
            else if (ally.rageT > 0f) { ally.wantCover = false; ally.aware = 1f; }
            else ally.wantCover = true;
            Say(ally, cCallDown, 0.9f, 4f);
        }
        v.deadT = 0f;
        FeedAdd(by != null ? FoeName(by) : PlayerTag(), FoeName(v), false, by == null);
    }

    // BUDDY PAIRS. Fire discipline used to be one trigger token per squad: whoever grabbed it
    // fired and the rest waited their turn, which still reads as four men taking turns rather
    // than two men working together. Now the squad works in pairs. In each pair one man has the
    // trigger and one man moves, and the two swap every two to three seconds. At most two men in
    // a squad can fire at once, and the other two are visibly running somewhere, which is what a
    // firefight looks like from the other side of the yard.
    void PairTick()
    {
        for (int t = 0; t < 2; t++)
        {
            if (Time.time < pairSwapT[t]) continue;
            // BOUNDING OVERWATCH. Roles used to flip every two to three seconds, so a man barely
            // reached his position before he was told to run again. Five seconds is long enough for
            // a bound to read as a bound: the covering half holds and fires, the moving half crosses
            // ground, then they trade.
            pairSwapT[t] = Time.time + UnityEngine.Random.Range(4.5f, 6.5f);
            pairFlip[t] = !pairFlip[t];
            int shooters = 0, movers = 0;
            for (int i = 0; i < enemies.Count; i++)
            {
                var o = enemies[i];
                if (o.team != t || o.hp <= 0f || !o.t.gameObject.activeSelf) continue;
                if (o.pairShooter) shooters++; else movers++;
            }
            if (pairLogs < 40)
            {
                pairLogs++;
                Debug.Log("SOLDIER PAIR team=" + t + " roles swap: shooting=" + shooters + " moving=" + movers);
            }
        }
        for (int t = 0; t < 2; t++)
        {
            int alive = 0;
            for (int i = 0; i < enemies.Count; i++)
            {
                var o = enemies[i];
                if (o.team == t && o.hp > 0f && o.t.gameObject.activeSelf) alive++;
            }
            for (int i = 0; i < enemies.Count; i++)
            {
                var o = enemies[i];
                if (o.team != t || o.hp <= 0f || !o.t.gameObject.activeSelf) continue;
                // the pair and his half of it were set at spawn and are not touched here; only the
                // trigger moves. The last man standing never loses it to a role swap.
                bool was = o.pairShooter;
                o.pairShooter = alive <= 1 || ((o.pairIdx == 0) != pairFlip[t]);
                if (was != o.pairShooter) o.holdFire = 0f;   // a fresh role starts its wait clean
            }
        }
    }

    // the rings the enemy LOD works in, squared so the per-frame test is a compare and not a sqrt
    const float NearSq = 30f * 30f, ShadowSq = 35f * 35f, FarSq = 85f * 85f;

    void UpdateEnemies(float dt)
    {
        var pp = cc.transform.position;
        HearPlayer(dt, pp);
        PairTick();
        // the director is one shared decision for the whole field, not a per-man one: inside the
        // soldier loop below it was called eight times for the same frame, and it only did its work
        // on the first of them because of its own timer. It runs once here, before anybody reads it.
        UpdateDirector(dt);
        if (cc != null)
        {
            var pnow = cc.transform.position;
            if (pPrevOk && dt > 0.0001f)
                pSpeed = Mathf.Lerp(pSpeed, new Vector3(pnow.x - pPrev.x, 0f, pnow.z - pPrev.z).magnitude / dt, Mathf.Clamp01(dt * 12f));
            pPrev = pnow; pPrevOk = true;
        }
        // the nearest live grenade, worked out once for the whole field: the soldier loop below asks
        // the same question four times a frame, and a grenade in the air is not a per-man fact
        nadeHot = Vector3.zero; nadeHotFuse = 0f;
        for (int i = 0; i < grenades.Count; i++)
        {
            var g = grenades[i];
            if (g.t == null || g.fuse <= 0f) continue;
            if (nadeHotFuse <= 0f || g.fuse < nadeHotFuse) { nadeHotFuse = g.fuse; nadeHot = g.t.position; }
        }
        if (Time.time > aiReportT)
        {
            aiReportT = Time.time + 3f;
            int alive = 0, see = 0, shots = 0; float near = 999f;
            foreach (var e0 in enemies)
            {
                if (e0.hp <= 0f || !e0.t.gameObject.activeSelf) continue;
                alive++;
                if (e0.canSee) see++;
                if (Time.time - e0.firedAt < 3f) shots++;
                near = Mathf.Min(near, Vector3.Distance(e0.t.position, pp));
            }
            Debug.Log("AI REPORT alive=" + alive + " seePlayer=" + see + " shots3s=" + shots +
                      " nearest=" + near.ToString("0") + " hp=" + health.ToString("0"));
        }
        foreach (var e in enemies)
        {
            if (!e.t.gameObject.activeSelf) continue;
            // Distance LOD. Every man used to be AlwaysAnimate and always drawn, which the spawn code
            // itself called out as the cost of twelve to fifteen bodies. Inside the near ring nothing
            // changes; past it the skeleton is only updated while he is on screen, shadows drop first,
            // and past the fog line the body stops drawing. Nothing is destroyed, so coming back in is
            // instant, and the colliders are untouched, so he can still be shot at any distance.
            float d2 = (e.t.position - pp).sqrMagnitude;
            if (e.anim != null)
            {
                var want = d2 < NearSq ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
                if (e.anim.cullingMode != want) e.anim.cullingMode = want;
            }
            if (e.rs != null && e.rs.Length > 0)
            {
                bool draw = d2 < FarSq, cast = d2 < ShadowSq;
                for (int ri = 0; ri < e.rs.Length; ri++)
                {
                    var rr = e.rs[ri]; if (rr == null) continue;
                    if (rr.enabled != draw) rr.enabled = draw;
                    var sm = cast ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (rr.shadowCastingMode != sm) rr.shadowCastingMode = sm;
                }
            }
            // every soldier is put on the floor of the level he is actually standing on before
            // anything else in the frame reads his height
            Ground(e, dt);
            if (e.holdClip >= 0 && e.h != null)
            {
                e.h.SetBase((Human.A)e.holdClip);
                var hc = (Human.A)e.holdClip;
                if (e.holdClip >= 4 && Time.time - e.holdSetT > 0.55f) { e.h.Play(hc); e.holdSetT = Time.time; }
            }
            if (e.h != null) e.h.Tick(dt);
            // applied after the animation has been evaluated, so it reads on top of whatever clip he
            // is in instead of fighting it, and taken from the model's own base every frame so the
            // offset can never accumulate
            if (e.h != null && e.h.visual != null && e.hp > 0f && e.flinchT < e.flinchDur)
            {
                e.flinchT += dt;
                float fu = Mathf.Clamp01(e.flinchT / e.flinchDur);
                float fa = (1f - fu) * (1f - fu);
                e.h.visual.localRotation = e.h.visual.localRotation * Quaternion.Euler(e.flinchPitch * fa, 0f, e.flinchRoll * fa);
                var vlp = e.h.visual.localPosition;
                e.h.visual.localPosition = new Vector3(e.h.visualBase.x + e.flinchLocal.x * fa, vlp.y, e.h.visualBase.z + e.flinchLocal.z * fa);
            }
            if (capSolo && e != (capSoloIdx >= 0 && capSoloIdx < enemies.Count ? enemies[capSoloIdx] : null))
            {
                if (e.hp > 0f && e.h != null) e.h.Tick(dt);
                continue;
            }
            if (e.hp <= 0)
            {
                // a squad mate who bled out stays where he fell: he is not in the reserve
                if (e.squadGone) { if (e.h != null) e.h.Tick(dt); continue; }
                if (e.deadT <= 0f)
                    // a short beat before his side may put the next man on, so a kill is felt as a gap
                    // instead of a replacement standing in the same frame the body dropped
                    teamDeployT[e.team] = Mathf.Max(teamDeployT[e.team], Time.time + ReinforceBeat);
                e.deadT += dt;
                // the body stays where it fell for a moment, then leaves the field and waits in the
                // reserve. He used to count down 8 seconds of his own and revive, so every man who died
                // in the same burst came back in the same frame.
                if (e.deadT > DeadLinger) ReviveEnemy(e);
                continue;
            }
            var ep = e.t.position;
            var eye = ep + Vector3.up * 1.5f;
            // ALLY POLICE. Team 0 is the escort: it keeps a slot around the player and fires warning
            // shots, and it never runs the enemy squad machine below. It cannot land a round either,
            // here or in HitBot, so the player stays the only man who takes anybody off the field.
            if (e.team == TeamPlayer) { AllyTick(e, dt, ep, eye); continue; }
            Vector3 tp; bool isPlayer;
            int ti = PickTarget(e, pp, out tp, out isPlayer);
            if (ti < 0 && !isPlayer) continue;
            var flat = tp - ep; flat.y = 0;
            float d = Vector3.Distance(ep, tp);
            // ---- perception: a cone in front of him, a ray that is allowed to land on the target,
            // and ears. What comes out is one number, aware, and everything below reads that instead
            // of a raw line-of-sight flag.
            var tgt = isPlayer ? cc.transform : (ti >= 0 ? enemies[ti].t : null);
            // PERCEPTION IS TIME SLICED. The cone and the ray are the expensive part, and they do
            // not need to run for every soldier on every frame: each man re-checks on his own
            // offset, so twelve of them cost a couple of rays a frame instead of twelve.
            e.senseT -= dt;
            if (e.senseT <= 0f)
            {
                e.senseT = UnityEngine.Random.Range(0.09f, 0.16f);
                var seen = Sees(e, eye, tp + Vector3.up * 1.15f, tgt, e.alert ? 70f : 58f, e.alert ? 85f : 64f);
                // The player is not a navmesh object. A ray filtered by the nav mask passes straight
                // through him when his capsule sits on a layer that mask does not carry, and the
                // squad then walks around a man it never saw. For him only, the ray is unfiltered.
                if (!seen && isPlayer) seen = SeesFree(eye, tp + Vector3.up * 1.15f, e, e.alert ? 70f : 58f, e.alert ? 85f : 64f);
                e.canSee = seen;
                e.senseTp = tp;
            }
            bool canSee = e.canSee;
            if (canSee)
            {
                bool first = !e.alert;
                // REACTION TIME. The beat between seeing the player and pulling the trigger was a
                // fixed 140-300 ms at every difficulty. It is 250-500 ms at the bottom of the slider
                // and 150-300 at the top, the scout is quicker than that and the armoured man slower,
                // so the same squad reads as fair on easy and sharp on hard.
                // PLAYTEST: the beat that reads as thinking. Old value 0.20-0.40 s, which is a machine
                // that had already decided; 0.32-0.58 is long enough to see him see you, and it is the
                // first thing the player reads as intelligence rather than reflex.
                if (first) e.react = UnityEngine.Random.Range(0.32f, 0.58f) * (e.kind == 1 ? 0.75f : e.kind == 2 ? 1.25f : 1f) * Mathf.Lerp(1.25f, 0.75f, aiAggro);
                e.lastSeen = 0f; e.lastKnown = tp; e.sweep = 0; e.sweepTo = Vector3.zero;
                // CONTACT IS SHARED. A squad that can see the player and says nothing is four men
                // each guessing on their own: the one who never got eyes walked the same straight
                // line he started on. When one of them gets eyes on, the rest of his team inside
                // thirty metres are handed the position, a floor on their suspicion and a fresh
                // last-seen, so the man behind the wall comes round the corner already knowing
                // where to come. Throttled to once every second and a half, because the same eyes
                // re-confirm the same body every frame and the loop is over the whole squad.
                // PLAYTEST: new - there was no sharing at all, so this radius (30 m) and this
                // cadence (1.5 s) are first guesses and want a real fight to tune
                if (Time.time - e.sharedT > 1.5f)
                {
                    e.sharedT = Time.time;
                    for (int bi = 0; bi < enemies.Count; bi++)
                    {
                        var b = enemies[bi];
                        if (b == e || b.hp <= 0f || b.team != e.team) continue;
                        if ((b.t.position - ep).sqrMagnitude > 900f) continue;
                        b.lastKnown = tp; b.lookAt = tp;
                        b.aware = Mathf.Max(b.aware, 0.55f);
                        if (b.lastSeen > 1.5f) b.lastSeen = 1.5f;
                    }
                }
                e.aware = Mathf.Min(1f, e.aware + dt * 4.2f);
                if (first) { SoldierVoice.Say(SoldierVoice.Line.Spot); CommanderVoice.Say(CommanderVoice.Line.Contact); }
            }
            else
            {
                e.lastSeen += dt;
                if (e.lastSeen > 3f) e.engaged = false;
                e.aware = Mathf.Max(0f, e.aware - dt * (e.lastSeen > 8f ? 0.4f : 0.07f));
            }
            e.lookAt = canSee ? tp : (Time.time - e.hearT < 2.5f ? e.hearPos : e.lastKnown);
            // A MAN WAITING IN A FLAT is not in the street machine at all. He stands on his post,
            // watches the doorway, and stays quiet until the door opens or he sees you. This runs
            // before the state chain so that nothing downstream can walk him out of the room on the
            // frame the match starts, which is what every other soldier in this file does.
            GuardTick(e, dt, d);
            // a sound close by puts him on alert with nothing in sight at all
            if (Time.time - e.hearT < 2.5f) e.aware = Mathf.Max(e.aware, 0.22f + 0.55f * e.hearLoud);
            e.alert = e.aware > 0.45f;
            if (canSee && e.react > 0f) e.react -= dt;
            if (e.alert && canSee && UnityEngine.Random.value < dt * 0.06f) Say(e, UnityEngine.Random.value < 0.5f ? cCallCover : cCallMove, 0.85f, 9f);
            // ---------------- squad AI: cover, advance, flank, suppress, retreat, grenade
            int mates = 0, foes = 0; float mateNear = 999f;
            foreach (var o in enemies)
            {
                if (o == e || o.hp <= 0f) continue;
                if (o.team == e.team) { mates++; mateNear = Mathf.Min(mateNear, Vector3.Distance(o.t.position, ep)); }
                else foes++;
            }
            e.stT += dt; e.think -= dt; e.nadeCd -= dt; e.aimT = Mathf.Max(0f, e.aimT - dt);
            e.woundT = Mathf.Max(0f, e.woundT - dt);
            e.rageT = Mathf.Max(0f, e.rageT - dt);
            if (Time.time > squadNext[e.team])
            {
                squadNext[e.team] = Time.time + Mathf.Lerp(6f, 2.5f, aiAggro) * UnityEngine.Random.Range(0.85f, 1.15f);
                Enemy lead = null; float bestHp = -1f;
                foreach (var o in enemies) if (o.hp > 0f && o.team == e.team && o.hp > bestHp) { bestHp = o.hp; lead = o; }
                // one man short is still a squad that pushes: Cover is for being properly outnumbered
                bool strong = mates + 1 >= foes;
                // the squad's standing order is read off the fight, not rolled: outnumbered means
                // hold what you have, and a squad that is on top pushes or comes round the side
                // depending on how hard the player is making them work
                squadOrder[e.team] = strong
                    ? (aiAggro > 0.5f ? AIState.Advance : AIState.Flank)
                    : AIState.Cover;
                squadWave[e.team] = UnityEngine.Random.Range(2.5f, 4.5f);
                if (lead != null) Say(lead, squadOrder[e.team] == AIState.Advance ? cCallMove : cCallCover, 0.9f, 0f);
            }
            AIState order = squadOrder[e.team];
            // REGROUP, second half: once the clock runs out the survivors have had their five seconds
            // out of contact, and the count starts again from zero.
            if (regroupT[e.team] > 0f && Time.time > regroupT[e.team]) { teamDown[e.team] = 0; regroupT[e.team] = 0f; }
            if (e.think <= 0f)
            {
                // a man forty metres away is not the fight: he thinks less often, which is the
                // cheapest frame time on a phone there is and looks no different from the front
                e.think = d > 45f ? UnityEngine.Random.Range(1.5f, 2.5f) : UnityEngine.Random.Range(0.55f, 1.15f);
                AIState next = e.st;
                bool hurt = e.hp < 32f, outnumbered = foes > mates + 1;
                // WAITING beats every score below it: a man who has not been found yet does not
                // advance, flank or take cover on his own initiative, he holds what he was given.
                bool waiting = e.post != Vector3.zero && !e.guardEngaged && !e.indoorOut;
                bool alone = mateNear > 14f;
                if (waiting) next = AIState.Alert;
                else if (e.wantCover && !hurt) { next = AIState.Cover; e.wantCover = false; e.cover = Vector3.zero; e.peek = Vector3.zero; }
                else if (hurt) next = AIState.Retreat;
                // and once it is a fight he fights it from inside the room: no charging out of a
                // flat into the street while the man who came in is still in the corridor
                else if (e.post != Vector3.zero && !e.indoorOut && (next == AIState.Advance || next == AIState.Flank)) next = AIState.Cover;
                else if (teamDown[e.team] >= 2 && Time.time < regroupT[e.team]) next = AIState.Retreat;   // pull out and reform
                else if (!canSee && e.aware > 0.2f && e.lastSeen > 0.5f && e.lastSeen < 7f) next = AIState.Alert;
                else if (e.nadeCd <= 0f && !canSee && e.lastSeen < 4f && d > 9f && d < 26f) next = AIState.Grenade;
                else if (alone && !canSee) next = AIState.Cover;                    // regroup, never wander off alone
                else
                {
                    // ---- DETERMINISTIC CHOICE. What made the squad read as men who could not make
                    // up their minds was this: the branches below were dice rolls, so the same
                    // situation gave a different answer every time. Nothing here rolls. Each state is
                    // scored from numbers the man can actually see - the distance, whether he has eyes
                    // on you, how many mates are still up, whether his pair already has the trigger -
                    // and the highest score wins. Ties fall to cover, then suppression, then the
                    // flank, then the advance, always in that order.
                    float sCov = 0f, sSup = 0f, sFlk = 0f, sAdv = 0f;
                    if (canSee)
                    {
                        // BOUNDING OVERWATCH, second half. The man with the trigger pins you and does
                        // not move; his partner moves and does not stop to shoot. Suppression is worth
                        // nothing to the mover and the advance is worth nothing to the holder, so the
                        // two halves of the squad do two different things instead of both running.
                        sSup = e.pairShooter ? 1.7f : 0f;             // the man with the trigger pins you
                        sFlk = e.pairShooter ? 0.15f : 0.95f;         // his partner comes round the side
                        sAdv = (d > 12f ? 1.3f : 0.8f) * (outnumbered ? 0.5f : 1f) + (e.pairShooter ? -0.8f : 0.6f);
                        sCov = (outnumbered ? 1.5f : 0.5f) + (e.pairShooter ? 0.2f : -0.3f);
                    }
                    else
                    {
                        sAdv = 1.5f;                                  // he walks to where you were
                        sFlk = e.lastSeen < 9f ? 1.2f : 0.3f;
                        sCov = alone ? 1.4f : 0.35f;
                        sSup = 0f;
                    }
                    // the squad's standing order tilts the choice without dictating it
                    if (order == AIState.Cover) { sCov *= 1.35f; sSup *= 1.2f; }
                    else if (order == AIState.Flank) { sFlk *= 1.35f; }
                    else { sAdv *= 1.3f; }
                    // what he is and how he is built, fixed, not rolled: an armoured man would rather
                    // stand and keep firing than duck, a scout would rather come round the side than
                    // walk up the middle, a pusher treats cover as a step on the way in and a careful
                    // man treats an advance as something to do from behind something
                    if (e.kind == 2) { sSup += 0.8f; sCov -= 0.3f; }
                    if (e.kind == 1) { sFlk += 0.8f; }
                    if (e.temper == 0) { sAdv += 0.5f; sFlk += 0.3f; }
                    else { sCov += 0.6f; sSup += 0.4f; sAdv -= 0.4f; }
                    if (alone) sAdv -= 0.6f;
                    next = AIState.Cover; float best = sCov;
                    if (sSup > best) { best = sSup; next = AIState.Suppress; }
                    if (sFlk > best) { best = sFlk; next = AIState.Flank; }
                    if (sAdv > best) { best = sAdv; next = AIState.Advance; }
                }
                // a state that is overruled every second reads as a man who cannot make up his mind.
                // Anything that is not urgent holds for a second and a half, a man searching for a
                // noise keeps searching until he has covered the ground, and a man behind cover stays
                // there long enough to be seen using it instead of twitching out of it.
                bool urgent = e.wantCover || hurt || e.lastSeen < 0.4f;
                if (!urgent && e.stT < 0.9f) next = e.st;
                if (e.st == AIState.Alert && !canSee && e.stT < 4f) next = AIState.Alert;
                if (e.st == AIState.Cover && !canSee && e.stT < 2.5f) next = AIState.Cover;
                // kind and temperament are folded into the score above now, so there is nothing left
                // to roll here. One hard rule survives, because it is the line he drew: the careful
                // man does not stand in your face at nine metres whatever the score says.
                if (e.temper != 0 && canSee && d < 9f && !hurt) next = AIState.Cover;
                if (next != e.st)
                {
                    if (actLogs < 160) { actLogs++; Debug.Log("SOLDIER ACT " + e.t.name + " " + e.role + " " + e.st + "->" + next + " seen=" + (canSee ? 1 : 0) + " aware=" + e.aware.ToString("0.00") + " d=" + d.ToString("0") + " mag=" + e.mag + " react=" + e.react.ToString("0.00")); }
                    e.st = next; e.stT = 0f; e.cover = Vector3.zero; e.peek = Vector3.zero;
                    // a sweep budget belongs to one alert: left over, the next noise he hears would
                    // be dropped on the first frame because the counter was already spent
                    e.sweep = 0; e.sweepTo = Vector3.zero;
                    // fixed per man rather than rolled, so the two men of a pair split left and right
                    // and the same man always comes round the same side
                    e.flankSide = ((e.pair + e.kind) & 1) == 0 ? -1 : 1;
                    e.supA = Vector3.zero; e.supB = Vector3.zero; e.supToB = false;
                    // the man who is about to run asks the one with the trigger to keep firing
                    if ((next == AIState.Cover || next == AIState.Flank) && !e.pairShooter) SoldierVoice.Say(SoldierVoice.Line.Cover);
                }
            }
            // SUPPRESSION, THEIR SIDE. A man with rounds cracking past him does not stand in the open
            // and aim: he gets behind something and stays there until the fire moves off. He loses his
            // aim for a third of a second every frame he is under it, so a burst into a position is
            // worth firing even when it hits nothing.
            if (e.suppT > 0f)
            {
                e.suppT -= dt;
                if (e.st != AIState.Retreat && e.st != AIState.Grenade)
                {
                    // the cover point is chosen ONCE, on the frame he goes down, and then kept: picking
                    // it every frame re-rolled the random term in FindCover and walked him from spot to
                    // spot in the middle of the burst he is trying to escape
                    if (e.st != AIState.Cover) { e.cover = Vector3.zero; e.peek = Vector3.zero; }
                    e.st = AIState.Cover; e.stT = 0f;
                }
                e.aimT = Mathf.Max(e.aimT, 0.35f);
            }
            // ---- A LIVE GRENADE OUTRANKS EVERY ORDER HE HAS. Old behaviour: a grenade landed in the
            // middle of a squad and every man stood in it, because nothing in this loop knew the
            // grenade existed. He now breaks whatever he was doing and runs nine metres out of the
            // blast, which is the one piece of this file that reads as fear rather than as a state.
            if (nadeHotFuse > 0f && Vector3.Distance(ep, nadeHot) < 7f && e.st != AIState.Retreat)
            {
                e.st = AIState.Retreat; e.stT = 0f;
                var away = ep - nadeHot; away.y = 0f;
                if (away.sqrMagnitude < 0.04f) away = e.t.forward;
                away.Normalize();
                var flee = ep + away * 9f;
                RaycastHit fh;
                e.cover = Physics.Raycast(flee + Vector3.up * 4f, Vector3.down, out fh, 9f, NavMask) ? fh.point : flee;
                // one shout for the squad, not four: whoever notices first is the one who says it
                if (Time.time >= nadeCallAt)
                {
                    nadeCallAt = Time.time + 2.5f;
                    SoldierVoice.Say(SoldierVoice.Line.Grenade);
                    if (actLogs < 200)
                    {
                        actLogs++;
                        Debug.Log("SOLDIER GRENADE FLEE " + e.t.name + " " + Vector3.Distance(ep, nadeHot).ToString("0.0") + "m from the fuse");
                    }
                }
            }
            Vector3 goal = ep; bool move = false; bool hunting = false;
            bool shootOk = canSee && e.st != AIState.Retreat && e.st != AIState.Grenade && e.st != AIState.Alert;
            switch (e.st)
            {
                case AIState.Retreat:
                    if (e.cover == Vector3.zero) e.cover = FindCover(ep, tp, 14f);
                    goal = e.cover; move = true;
                    if (e.stT > 5f) { e.st = AIState.Cover; e.stT = 0f; e.cover = Vector3.zero; }
                    break;
                case AIState.Alert:
                    // A POSTED MAN DOES NOT SWEEP. The sweep below is for a man who heard a noise in
                    // the street; a man waiting in a room stands where he was put and watches the door.
                    if (e.post != Vector3.zero && !e.indoorOut)
                    {
                        goal = e.post; move = Vector3.Distance(ep, e.post) > 0.9f;
                        if (!e.guardEngaged && e.postFace != Vector3.zero) e.lookAt = e.postFace;
                        break;
                    }
                    // he heard something or half saw it. He walks to the spot at a walk, head
                    // sweeping, and commits to nothing until he finds a body there. Standing on the
                    // spot and giving up is what a noise is worth if he does nothing with it, so he
                    // walks two six-metre sweeps around it before he lets it go.
                    // PLAYTEST: was 0 sweeps (he stood on the spot for 6 s), now 2 sweeps of 3-6 m
                    if (e.sweepTo == Vector3.zero && e.sweep < 2 && Vector3.Distance(ep, e.lastKnown) < 1.8f)
                    {
                        e.sweep++;
                        var sd = UnityEngine.Random.insideUnitCircle.normalized;
                        var sc = e.lastKnown + new Vector3(sd.x, 0f, sd.y) * UnityEngine.Random.Range(3f, 6f);
                        RaycastHit sg;
                        e.sweepTo = Physics.Raycast(sc + Vector3.up * 4f, Vector3.down, out sg, 9f, NavMask) ? sg.point : sc;
                        e.stT = 0f;
                    }
                    goal = e.sweepTo != Vector3.zero ? e.sweepTo : e.lastKnown;
                    move = Vector3.Distance(ep, goal) > 1.6f;
                    if (e.sweepTo != Vector3.zero && !move) { e.sweepTo = Vector3.zero; e.stT = 0f; }
                    if (e.stT > 6f || (e.sweep >= 2 && e.sweepTo == Vector3.zero))
                    { e.st = AIState.Advance; e.stT = 0f; e.sweepTo = Vector3.zero; e.sweep = 0; }
                    break;
                case AIState.Cover:
                    // A spot that hides him from the player is no use if the round came from
                    // somewhere else: the man who hit him from a doorway he never saw needs a wall
                    // between him and that doorway. When he has no eyes on the shooter the cover is
                    // picked against where the fire came from.
                    // PLAYTEST: cover used to be chosen against the target position every time
                    if (e.cover == Vector3.zero) e.cover = FindCover(ep, (!canSee && e.hitFrom != Vector3.zero) ? e.hitFrom : tp, 10f);
                    // the graph does not know about rooms, so a flat man handed a street node would
                    // fight from the pavement he is not standing on: keep him on his own post instead
                    if (e.post != Vector3.zero && !e.indoorOut && Vector3.Distance(e.cover, e.post) > 12f) { e.cover = e.post; e.peek = Vector3.zero; }
                    // behind it and still blind: step round the edge for a look and a burst rather
                    // than standing there waiting to be shot
                    if (e.peek == Vector3.zero && e.stT > 1.1f && !canSee)
                    {
                        var side = Vector3.Cross(Vector3.up, tp - ep); side.y = 0f;
                        if (side.sqrMagnitude > 0.01f) e.peek = ep + side.normalized * (UnityEngine.Random.value < 0.5f ? -1.7f : 1.7f);
                    }
                    goal = e.peek != Vector3.zero ? e.peek : e.cover;
                    move = Vector3.Distance(ep, goal) > 0.8f;
                    // PEEK, AIM, FIRE, DUCK. The beats used to overlap: he stepped out of cover and
                    // fired in the same second, so a muzzle appeared from behind a wall with no
                    // warning at all. Now he stops at the edge and aims for a fifth of a second in
                    // which nothing happens, then fires; when the burst ends he steps back inside.
                    if (!canSee) e.aimed = false;
                    if (e.peek != Vector3.zero && canSee)
                    {
                        move = false;
                        if (!e.aimed) { e.aimed = true; e.aimT = 0.22f; }
                    }
                    // PLAYTEST: everyone sat in cover the same 6 s; the heavy now leaves after 3 s
                    if (e.stT > (e.kind == 2 ? 3f : 6f)) { e.st = AIState.Advance; e.stT = 0f; e.cover = Vector3.zero; e.peek = Vector3.zero; }
                    break;
                case AIState.Suppress:
                {
                    // He used to plant his feet for two and a half seconds, which from the player's
                    // side is a man standing in the open waiting to be shot. Now he fires a burst
                    // from where he is, shifts two to four metres sideways, and fires again from
                    // there: the base of fire keeps its head down and keeps moving. His spread is
                    // already the widest of any soldier, so the shots he sends while walking read
                    // as suppression rather than as a man aiming.
                    if (e.supA == Vector3.zero) { e.supA = ep; e.supB = Vector3.zero; e.supToB = false; }
                    if (e.supB == Vector3.zero && e.stT > 0.8f)
                    {
                        var side = Vector3.Cross(Vector3.up, tp - ep); side.y = 0f;
                        if (side.sqrMagnitude < 0.01f) side = e.t.right;
                        var cand = e.supA + side.normalized * (UnityEngine.Random.value < 0.5f ? -1f : 1f) * UnityEngine.Random.Range(2.5f, 4.5f);
                        RaycastHit gh;
                        e.supB = Physics.Raycast(cand + Vector3.up * 4f, Vector3.down, out gh, 9f, NavMask) ? gh.point : e.supA;
                        e.supToB = true;
                        if (aiStepLog < 60)
                        {
                            aiStepLog++;
                            Debug.Log("SOLDIER SUPPRESS " + e.t.name + " shifts " + Vector3.Distance(e.supA, e.supB).ToString("0.0") + "m sideways and keeps firing");
                        }
                    }
                    goal = e.supToB ? e.supB : e.supA;
                    move = Vector3.Distance(ep, goal) > 0.6f;
                    if (e.stT > 2.4f) { e.st = AIState.Cover; e.stT = 0f; e.cover = Vector3.zero; }
                    break;
                }
                case AIState.Flank:
                    if (e.cover == Vector3.zero)
                    {
                        var toT = e.lastKnown - ep; toT.y = 0f;
                        if (toT.sqrMagnitude < 0.5f) toT = e.t.forward;
                        toT.Normalize();
                        // PLAYTEST: the flank point was 8-14 m straight out to one side of where he
                        // last saw the player, so a pair closed in level with him and both ended up in
                        // front; it is now 9-15 m to the side and 2-6 m past him, which puts the pair
                        // behind his shoulders instead of beside him
                        var side = new Vector3(-toT.z, 0f, toT.x) * e.flankSide * UnityEngine.Random.Range(9f, 15f);
                        var cand = e.lastKnown + side + toT * UnityEngine.Random.Range(2f, 6f);
                        RaycastHit gh;
                        e.cover = Physics.Raycast(cand + Vector3.up * 4f, Vector3.down, out gh, 9f, NavMask) ? gh.point : cand;
                    }
                    goal = e.cover; move = Vector3.Distance(ep, e.cover) > 1.2f;
                    if (!move) { e.st = AIState.Advance; e.stT = 0f; }
                    break;
                case AIState.Grenade:
                    if (e.stT > 0.9f && e.stT < 1.0f)
                    {
                        Explode(e.lastKnown);
                        e.nadeCd = UnityEngine.Random.Range(18f, 30f);
                        SoldierVoice.Say(SoldierVoice.Line.Grenade);
                        // a live grenade is the one order that cannot wait its turn
                        CommanderVoice.Say(CommanderVoice.Line.Grenade);
                    }
                    if (e.stT > 1.2f) { e.st = AIState.Advance; e.stT = 0f; }
                    break;
                default:
                    // NO MORE OMNISCIENCE. This line used to hand the whole squad the player's true
                    // position nine seconds after losing him, so a man who had never seen or heard
                    // anything walked straight to where the player was standing. What he gets now is
                    // the last place he has a reason to believe in, and that belief expires: inside
                    // twelve seconds it is a search of the ground around it, with each man taking his
                    // own quarter of the ring instead of the squad piling onto one point, and after
                    // that he has nothing and goes back to his post.
                    // PLAYTEST: the twelve-second expiry and the nine-metre search ring are first
                    // guesses. The real fix is a mission objective to advance on; until the game has
                    // one, home is where a man with no information belongs.
                    bool hasRecentInfo = e.lastSeen < 12f;
                    bool huntsNow = hasRecentInfo && cc != null;
                    if (huntsNow && !e.hunted) SoldierVoice.Say(SoldierVoice.Line.Backup);
                    e.hunted = huntsNow;
                    hunting = huntsNow;
                    Vector3 advGoal;
                    if (hasRecentInfo)
                    {
                        float sAng = (e.pair * 2 + (e.pairShooter ? 0 : 1)) * 90f + 45f;
                        advGoal = e.lastKnown + (Quaternion.Euler(0f, sAng, 0f) * Vector3.forward) * 9f;
                    }
                    else advGoal = e.home;
                    // SQUAD ADVANCE. Four men handed the same point walk the same line and arrive as
                    // one clump, which reads as a single body with four heads. Each man now takes a
                    // slot on a line abreast around the squad's anchor - two metres apart, centred on
                    // the point the squad is moving to - so the squad comes at you across the width of
                    // the room instead of stacking in one square metre of it.
                    {
                        var toA = advGoal - ep; toA.y = 0f;
                        if (toA.sqrMagnitude > 1f)
                        {
                            var side = Vector3.Cross(Vector3.up, toA.normalized);
                            int slotIdx = e.pair * 2 + (e.pairShooter ? 0 : 1);
                            advGoal += side * ((slotIdx - 1.5f) * 2.2f);
                        }
                    }
                    goal = advGoal; move = Vector3.Distance(ep, advGoal) > 2.5f;
                    // COVER ON THE WAY. A man crossing an open room in a straight line is the
                    // clearest "that is not a soldier" there is. Every second and a half he asks one
                    // question: am I in the open, and is there something to duck behind within six
                    // metres that is closer to you than I am? If there is he takes it, fires from it,
                    // and carries on from there. Never in the last eight metres, so he does not stop
                    // short of the man he is coming for.
                    e.coverT -= dt;
                    if (e.coverT <= 0f && Vector3.Distance(ep, advGoal) > 8f)
                    {
                        e.coverT = 1.5f;
                        bool exposed = !Physics.Linecast(tp + Vector3.up * 1.5f, ep + Vector3.up * 1.15f, NavMask, QueryTriggerInteraction.Ignore);
                        if (exposed)
                        {
                            var spot = FindCover(ep, tp, 6.5f);
                            if (spot != ep && Vector3.Distance(spot, tp) < Vector3.Distance(ep, tp) - 1.5f)
                            {
                                e.cover = spot; e.peek = Vector3.zero;
                                e.st = AIState.Cover; e.stT = 0f;
                                break;
                            }
                        }
                    }
                    if (move)
                    {
                        // walk the map's waypoint graph instead of straight into a wall: the metro
                        // has two floors and the stairs are the only way between them, so a soldier
                        // without a path just piles up against the concourse wall forever
                        e.repath -= dt;
                        if (e.repath <= 0f || e.navTo < 0 || wp == null || e.navTo >= wp.Count)
                        {
                            e.repath = UnityEngine.Random.Range(0.6f, 1.1f);
                            e.navTo = PathStep(ep, advGoal);
                        }
                        if (e.navTo >= 0 && wp != null && e.navTo < wp.Count)
                        {
                            var node = wp[e.navTo];
                            goal = node;
                            if (Vector3.Distance(node, advGoal) < 1.6f) e.navTo = -1;
                            else if (new Vector2(ep.x - node.x, ep.z - node.z).magnitude < 1.2f) e.repath = 0f;
                        }
                    }
                    break;
            }
            // SQUAD SPACING. Two soldiers handed the same waypoint walk the same line and stack,
            // which reads as one soldier with four legs. Each keeps 2.2 m from his neighbours, and
            // the push is strongest when they are closest, so a squad moves as a body instead of a
            // crowd - and a squad that has to come round a corner spreads instead of queueing.
            {
                var sep = Vector3.zero;
                for (int j = 0; j < enemies.Count; j++)
                {
                    var o = enemies[j];
                    if (o == e || o.hp <= 0f) continue;
                    var dv = e.t.position - o.t.position; dv.y = 0f;
                    float dm = dv.magnitude;
                    if (dm > 0.05f && dm < 2.2f) sep += dv.normalized * ((2.2f - dm) / 2.2f);
                }
                if (sep.sqrMagnitude > 0.0001f) goal += sep * 1.6f;
            }
            if (shootOk)
            {
                if (flat.sqrMagnitude > 0.04f) e.t.rotation = Quaternion.Slerp(e.t.rotation, Quaternion.LookRotation(flat.normalized), dt * 9f);
                // and the weapon he is holding follows the same line, every frame: a direction measured
                // once at spawn left the barrel pointing at the sky as soon as the clip moved his hand
                Models.AimGun(e.h, flat.sqrMagnitude > 0.04f ? flat : e.t.forward);
                // FIRE DISCIPLINE. Every man who can see you pulled his own trigger on his own
                // clock, so a squad fired as one machine and the player had nothing to read: no
                // gap to move in, no man to pick. Each squad now has two trigger slots - one for
                // the riflemen, one for the base of fire (a man in Suppress) - and a man who fires
                // holds the slot for a moment, so his mates bound instead of adding a muzzle to the
                // same shot. Counting "who fired in the last second" was not enough: every man
                // eventually waited out the hold and the squad drifted back to four muzzles at
                // once, which is what the first build's log showed. A slot nobody claims for 2.5 s
                // is taken anyway, so a squad can never go silent.
                int slot = (e.team == 0 ? 0 : 2) + (e.st == AIState.Suppress ? 1 : 0);
                bool mayFire = e.pairShooter && Time.time >= fireToken[slot];
                // a squad that can see the player and has not put a round down range for a second is
                // not doing fire discipline, it is doing nothing: the man with the trigger fires
                if (!mayFire && isPlayer && e.pairShooter && Time.time - teamLastShot[e.team] > 1f) mayFire = true;
                if (mayFire) e.holdFire = 0f;
                // only a man whose pair gave him the trigger gets the silence escape; the man who
                // is meant to be running does not steal it back after two and a half seconds
                else if (e.pairShooter) { e.holdFire += dt; if (e.holdFire > 2.5f) mayFire = true; }
                e.shootCd -= dt;
                if (e.reloadT > 0f)
                {
                    e.reloadT -= dt;
                    if (e.reloadT <= 0f) { e.mag = MagFor(e.cls); e.burst = BurstFor(e.cls); }
                }
                else if (e.burstGap > 0f) e.burstGap -= dt;
                else if (!mayFire)
                {
                    // his mate has the trigger, so he does not add a second muzzle to the same shot.
                    // But a man who can see you and is close enough to shoot stands his ground and
                    // aims: running a lap in front of you is what reads as a soldier with no idea.
                    if (!(canSee && d < 18f) && e.stT > 0.9f && e.st != AIState.Advance && e.st != AIState.Flank && e.st != AIState.Retreat)
                    { e.st = AIState.Flank; e.stT = 0f; e.cover = Vector3.zero; e.peek = Vector3.zero; }
                }
                // ...and he does not fire through the man in front of him. A squad in a street is a
                // queue, and a rifleman three metres behind his mate used to put his rounds through
                // the man's back on the way to the player.
                else if (e.shootCd <= 0f && e.react <= 0f && e.aimT <= 0f && (d < 50f || e.cls == 1) && !MateInLine(e, tp))
                {
                    float baseCd = e.cls == 1 ? UnityEngine.Random.Range(1.8f, 2.8f) : e.cls == 2 ? UnityEngine.Random.Range(0.11f, 0.18f) : e.cls == 3 ? UnityEngine.Random.Range(0.32f, 0.55f) : (e.st == AIState.Suppress ? UnityEngine.Random.Range(0.3f, 0.6f) : UnityEngine.Random.Range(0.45f, 1.05f));
                    // PLAYTEST: a man whose mate just dropped fires on his normal interval, now 0.75x
                    e.shootCd = baseCd * Mathf.Lerp(1.35f, 0.72f, aiAggro) * (e.temper == 0 ? 0.85f : 1.18f) * (e.rageT > 0f ? 0.75f : 1f);
                    float clsSpread = e.cls == 1 ? 0.12f : e.cls == 2 ? 0.85f : e.cls == 3 ? 0.75f : (e.st == AIState.Suppress ? 0.9f : 0.45f);
                    float spread = clsSpread * Mathf.Lerp(1.3f, 0.75f, aiAggro);
                    // MOTION ERROR. A running man is a harder target than a standing one, and the
                    // squad had no model for that at all. The aim point now carries a lateral error
                    // that grows with the player's speed and never goes away, plus the class spread,
                    // which tightens over the first second and a half of held sight.
                    // PLAYTEST: 0.08 m of error per metre per second, capped at 0.7 m, and the sight
                    // curve reaching 45 percent of the base spread are first guesses
                    float motionError = Mathf.Clamp(pSpeed * 0.08f, 0f, 0.7f);
                    float sightK = Mathf.Clamp01((Time.time - e.engagedAt) / 1.4f);
                    float aimError = spread * Mathf.Lerp(1f, 0.45f, sightK) + motionError;
                    var aim = tp + Vector3.up * 1.15f + new Vector3(UnityEngine.Random.Range(-aimError, aimError), UnityEngine.Random.Range(-0.35f, 0.35f), UnityEngine.Random.Range(-aimError, aimError));
                    e.firedAt = Time.time;
                    teamLastShot[e.team] = Time.time;
                    fireToken[slot] = Time.time + 0.45f;
                    if (fireLogs < 120 && Time.time > fireLogT)
                    {
                        fireLogT = Time.time + 2f;
                        int shooting = 0, holding = 0;
                        for (int k = 0; k < enemies.Count; k++)
                        {
                            var o = enemies[k];
                            if (o.hp <= 0f || o.team != e.team) continue;
                            if (Time.time - o.firedAt < 0.3f) shooting++;
                            else if (o.holdFire > 0.05f) holding++;
                        }
                        fireLogs++;
                        Debug.Log("SOLDIER FIRE team=" + e.team + " shooting=" + shooting + " holding=" + holding + " role=" + (e.pairShooter ? "shooter" : "mover") + " d=" + d.ToString("0"));
                    }
                    // The round leaves the weapon, not his face. The flash, the tracer and the smoke
                    // all start at the Muzzle child the weapon carries; without one they start at
                    // his right hand, and only if he has neither does the point fall back to his
                    // chest. The old origin was 1.5 m above his root plus 0.7 m forward, which is
                    // why every fire frame read as a man firing from his own ear.
                    { Transform muz = (e.h != null && e.h.gun != null) ? e.h.gun.transform.Find("Muzzle") : null;
                    var mz = muz != null ? muz.position
                             : (e.h != null && e.h.handBone != null
                                 ? e.h.handBone.position + (aim - e.h.handBone.position).normalized * 0.06f
                                 : ep + Vector3.up * 1.2f + e.t.forward * 0.3f);
                      // he said the fire still was not obvious, so an enemy round is now a thick,
                      // long-held streak plus a flash big enough to read across the yard, and a puff
                      // of smoke behind it so the eye finds the source even at the edge of the frame
                      AddTracer(mz, aim, 0.085f, 0.34f);
                      SpawnGlow(mz, 0.9f, 2.4f, 0.20f, new Color(1f, 0.88f, 0.55f, 1f), false);
                      SpawnGlow(mz, 0.5f, 1.4f, 0.32f, new Color(1f, 0.62f, 0.22f, 0.85f), true); }
                    // NOT STANDING IN THE OPEN. A man who can see the player with nothing between them
                    // does not keep trading shots from the middle of the street for the whole fight: two
                    // and a half seconds of that and he wants a wall, and the cover logic that already
                    // exists takes him to one. The check is the line test itself, run on the beat.
                    if (canSee && e.st != AIState.Cover && !e.wantCover)
                    {
                        e.openT += dt;
                        if (e.openT > 2.5f)
                        {
                            e.openT = 0f;
                            if (Physics.Linecast(tp + Vector3.up * 1.5f, ep + Vector3.up * 1.15f, NavMask, QueryTriggerInteraction.Ignore)) e.wantCover = true;
                        }
                    }
                    else e.openT = 0f;
                    if (e.h != null) e.h.Play(Human.A.Shoot);
                    PlayGunAt(e, EnemyShot(Vector3.Distance(e.t.position, cc.transform.position)), 0.7f);
                    // a firefight is loud: the rest of his squad comes to look, and so does the other one
                    HearNoise(e.t.position, 34f, 0.75f);
                    float hitP = Mathf.Clamp(0.60f - d * 0.010f, 0.12f, 0.5f) * (e.st == AIState.Suppress ? 0.6f : 1f);
                    // THE MOTION ERROR HAS TO REACH THE HIT ROLL, or it only moves the tracer and a
                    // sprinter is hit exactly as often as a man standing still. It is taken on its
                    // own and not out of the aim point, so the class spread that was already tuned
                    // keeps the accuracy it had: a standing player is hit exactly as often as before,
                    // and only movement takes anything away.
                    // PLAYTEST: free below 0.12 m of motion error, worth nothing at 0.67 m
                    hitP *= Mathf.Clamp01(1f - Mathf.Max(0f, motionError - 0.12f) / 0.55f);
                    if (e.cls == 1) hitP = Mathf.Clamp(0.85f - d * 0.004f, 0.25f, 0.8f);   // the sniper is meant to reach
                    else
                    {
                        // ENGAGEMENT RANGE. A rifleman you cannot see should not be killing you. Past
                        // 45 m his round still cracks and still traces but does not land. The floor
                        // used to be 12% at any range, which with six men down a sixty-metre corridor
                        // came to about six damage a second from ground that looked empty - that is
                        // how the player died in thirteen seconds without ever seeing who shot him.
                        hitP *= Mathf.Clamp01((45f - d) / 10f);
                        // and the first round of an engagement is a warning: the tracer arrives
                        // before anything can land, so the player always gets one beat to react
                        if (!e.engaged)
                        {
                            e.engaged = true; e.engagedAt = Time.time; hitP = 0f;
                            // LOOK, THEN SHOOT. The first round of an engagement is already a warning
                            // that cannot land; the body now also holds its aim for a third of a second
                            // before that round leaves, which is the difference between a man raising a
                            // rifle and a turret coming on.
                            e.aimT = Mathf.Max(e.aimT, 0.30f);
                        }
                    }
                    if (e.cls == 2) hitP *= 0.75f;
                    // ACCURACY RAMP. He is not a machine that locks on. For the first half second of an
                    // engagement he is still finding the range and his fire is at a third of its final
                    // accuracy; it tightens over the next second and a half. A player who stands in the
                    // open for three seconds still dies - this is not a survival game - but he is not
                    // killed by the first man who comes round a corner.
                    hitP *= Mathf.Lerp(0.35f, 1f, Mathf.Clamp01((Time.time - e.engagedAt) / 1.4f));
                    // PLAYTEST: new - the rage window is 10% tighter than normal, was 1.0x
                    if (e.rageT > 0f) hitP *= 1.1f;
                    if (UnityEngine.Random.value < hitP)
                    {
                        float clsDmg = e.cls == 1 ? 32f : e.cls == 2 ? 6f : e.cls == 3 ? 11f : 8f;
                        // an ally's round is a warning, not a wound
                        if (e.team == TeamPlayer) Spark(aim);
                        else if (isPlayer) Damage(clsDmg, e.t.position);
                        else if (ti >= 0) HitBot(enemies[ti], 14f, aim, (aim - eye).normalized, e);
                    }
                    else
                    {
                        Spark(aim);
                        // A round that misses still goes past the player's ear, and that crack is
                        // what tells him he is being shot at instead of just that something sparked.
                        // Within two metres of him, and one at a time: an automatic weapon puts six
                        // rounds a second past a man, and six whizzes stacked is a buzz, not a fight.
                        // The aim point is normally half a metre off his head, so the two metres is
                        // almost always true; the quarter second between cracks is what makes it read
                        // as rounds passing rather than a tone.
                        if (isPlayer && Sfx.I != null && Time.time - whizzT > 0.35f)
                        {
                            float near = Vector3.Distance(aim, cc.transform.position + Vector3.up * 1.62f);
                            if (near < 2f) { whizzT = Time.time; Sfx.I.Whizz(); suppressT = 0.9f; landDip -= 0.01f; }
                        }
                    }
                    // a burst ends and a magazine runs out, and both cost him time in which he is
                    // not shooting at you: that pause is most of what makes a fight feel like one
                    e.mag--; e.burst--;
                    // the burst is over: he steps back behind the wall instead of standing out in
                    // the open with an empty rifle, which is the beat that makes cover read as cover
                    if (e.st == AIState.Cover && e.burst <= 0) { e.peek = Vector3.zero; e.aimed = false; }
                    if (e.mag <= 0)
                    {
                        e.reloadT = UnityEngine.Random.Range(1.9f, 2.7f);
                        // the body changes magazine while the timer runs: the reload pose is the rifle
                        // set's own clip, and it lasts about as long as the pause it covers
                        if (e.h != null) e.h.Play(Human.A.Reload);
                        e.burst = BurstFor(e.cls);
                        if (actLogs < 200) { actLogs++; Debug.Log("SOLDIER RELOAD " + e.t.name + " " + e.role); }
                    }
                    else if (e.burst <= 0)
                    {
                        e.burst = BurstFor(e.cls);
                        // FIRE DISCIPLINE. A four-round burst with a 0.45-1.05 s interval between
                        // rounds and only 0.7-1.6 s between bursts is one continuous stream with
                        // hiccups: from the other side there is no beat in it at all. The pause is
                        // now the loudest part of the pattern - 1.1-2.4 s for a rifleman, 2.0-3.0 s
                        // after the heavy has emptied twelve, and half again as long again for a man
                        // who is himself being suppressed, which is what makes returning fire pay.
                        // PLAYTEST: the gap was 0.7-1.6 s for every class, now 1.1-2.4 s / heavy
                        // 2.0-3.0 s / x1.6 under suppression
                        float gap = e.cls == 2 ? UnityEngine.Random.Range(2.0f, 3.0f) : UnityEngine.Random.Range(1.1f, 2.4f);
                        if (e.suppT > 0f) gap *= 1.6f;
                        e.burstGap = gap;
                    }
                }
            }
            // A real ramp in and out of moving, so starts and stops have weight instead of the speed
            // jumping from zero to full in one frame, and a turn that is slower the faster he is
            // going, so he leans into a corner rather than pivoting on the spot.
            // Which way his body points. A man in cover stands with his shoulder to the wall and his
            // front to the danger, so the player sees a soldier watching him instead of a back, and a
            // man who can see you turns to face you instead of firing out of the side of his shoulder.
            // Only the fight states do this; a man walking somewhere keeps facing where he walks.
            bool faceThreat = (canSee && e.st != AIState.Retreat && e.st != AIState.Grenade)
                              || e.st == AIState.Cover || e.st == AIState.Suppress;
            if (faceThreat)
            {
                var fp = canSee ? tp : (e.lastSeen < 9f ? e.lastKnown : ep + e.t.forward);
                var fy = fp - ep; fy.y = 0f;
                if (fy.sqrMagnitude > 0.25f)
                {
                    float tr = e.st == AIState.Cover ? 3.2f : 6f;
                    e.t.rotation = Quaternion.Slerp(e.t.rotation, Quaternion.LookRotation(fy.normalized), Mathf.Clamp01(dt * tr));
                }
            }
            float wantSpeed = 0f;
            if (move)
            {
                var dir = goal - ep; dir.y = 0;
                if (dir.sqrMagnitude > 0.04f)
                {
                    dir.Normalize();
                    var probe = ep + Vector3.up * 0.6f;
                    bool clear = !Physics.Raycast(probe, dir, 0.35f, NavMask);
                    if (!clear)
                    {
                        // the straight line to the goal is blocked. Before this, that was the whole
                        // behaviour: speed zero, no re-path, so a goal behind a wall froze a soldier
                        // for the rest of the match. Try the sides and slide along the obstacle.
                        aiBlocked++;
                        if (e.steerT <= 0f)
                        {
                            foreach (float a in SteerAngles)
                            {
                                var alt = Quaternion.Euler(0f, a, 0f) * dir;
                                if (Physics.Raycast(probe, alt, 0.7f, NavMask)) continue;
                                e.steer = alt; e.steerT = 0.45f; aiSteer++;
                                if (aiStepLog < 40)
                                {
                                    aiStepLog++;
                                    Debug.Log("SOLDIER STEP " + e.t.name + " " + e.st + " blocked straight, sliding "
                                        + a.ToString("0") + " deg, blocked=" + aiBlocked + " steered=" + aiSteer);
                                }
                                break;
                            }
                        }
                        if (e.steerT > 0f) clear = true;
                    }
                    if (clear)
                    {
                        // a squad that is hunting the player moves at a jog, which is what puts a run
                        // in the animation and closes the map instead of strolling across it
                        // SPEED BY DISTANCE. Far away he runs, in the middle he jogs, close he
                        // walks with the weapon up. One speed for every situation is what made the
                        // whole squad look like it was on rails.
                        // capped at 4.7 m/s. Two reasons, and they agree: the player runs at 4.6, so
                        // an enemy outrunning him in a chase reads as cheating; and the jog clip
                        // (JogSpeed 3.4, clipRateMax 1.6) can follow a man up to 5.4, so 4.7 leaves
                        // the feet room to keep up. The pusher class is 3.7 * 1.35 = 5.0, which is
                        // exactly what the cap is for.
                        // the braces are load bearing: C# refuses a declaration as the single
                        // statement of an if, and that is what broke the build on 0a0cee6.
                        float runSpd = Mathf.Min(e.spd * 1.35f, 4.7f);
                        // PLAYTEST: running to cover was 0.65 x his speed inside eight metres, which is a
                        // stroll across open ground with rounds coming in; it is now the full run
                        // PLAYTEST: a man retreating fell through to the last case and came out at
                        // 0.65 x his speed, which is a stroll out of a blast or out of a beaten squad.
                        // Retreat is a run now.
                        wantSpeed = e.st == AIState.Alert ? e.spd * 0.55f
                                 : e.st == AIState.Retreat ? runSpd
                                 : (e.st == AIState.Cover && !canSee) ? runSpd
                                 : hunting ? runSpd
                                 : (d > 20f ? runSpd : d > 8f ? e.spd * 1.05f : e.spd * 0.65f);
                        // PLAYTEST: new - a man the squad has wounded moves at 0.7x for 7 s. Old value:
                        // nothing, a squad round did not exist.
                        if (e.woundT > 0f) wantSpeed *= 0.7f;
                    }
                    if (!canSee && !faceThreat)
                    {
                        // TURN IN AN ARC. The slerp took a fifth of the turn in its first frame and then
                        // crawled the rest, which reads as a snap followed by a drift, not as a man
                        // turning. The body now rotates at a capped number of degrees a second, so a turn
                        // has a start, a middle and an end: 260 on the spot, 140 at a run.
                        // PLAYTEST: new - old value was a per-frame slerp factor of 4.5 (running) / 7
                        float degPerSec = e.cur > 2.5f ? 140f : 260f;
                        var wantRot = Quaternion.LookRotation(dir);
                        e.t.rotation = UnityEngine.Quaternion.RotateTowards(e.t.rotation, wantRot, degPerSec * dt);
                    }
                }
            }
            // PLAYTEST: weight. Old value 8 m/s2 up and 12 down, which is full speed in a third of a second
        // and a dead stop in a quarter: no body does either. 4.5 and 7 give a man about a second to
        // reach his run and about two thirds of a second to come to rest, and the step rate on the
        // animation side is fed from the speed this produces, so the feet slow down with him.
        e.cur = Mathf.MoveTowards(e.cur, wantSpeed, (wantSpeed > e.cur ? 4.5f : 7f) * dt);
            if (e.cur > 0.01f)
            {
                var dir2 = goal - ep; dir2.y = 0f;
                if (e.steerT > 0f)
                {
                    // sliding along what blocked him: move where the clear side is, not into the wall
                    e.steerT -= dt;
                    dir2 = e.steer;
                }
                else if (dir2.sqrMagnitude > 0.04f) dir2.Normalize();
                if (dir2.sqrMagnitude > 0.04f)
                {
                    var step = dir2.normalized * e.cur * dt;
                    // A step is only taken onto ground. The water below the quay and the gaps in the
                    // bridge are real drops, and the ground probe below keeps a soldier at the last
                    // floor he stood on when it misses: walking straight off the edge is what put
                    // soldiers standing in mid-air over the water. So the floor is checked first.
                    if (HasFloor(e.t.position + step, e.t.position.y))
                        e.t.position += step;
                    else if (!EdgeTurn(e, dir2, step.magnitude))
                        e.cur = 0f;      // nothing to step onto and no way round: stand, as before
                }
            }
            else if (!canSee && !faceThreat)
            {
                // standing with nothing to shoot: cover where the enemy was last seen instead of
                // freezing on whatever direction he last aimed at
                var look = e.lastKnown - ep; look.y = 0f;
                if (look.sqrMagnitude > 1f) e.t.rotation = Quaternion.Slerp(e.t.rotation, Quaternion.LookRotation(look.normalized), dt * 2.5f);
            }
            if (e.h != null)
            {
                float sp = (e.t.position - e.lastPos).magnitude / Mathf.Max(dt, 0.0001f);
                // his boots on the floor: a sound every 1.4 m of travel, played from his own 3D
                // source, so an enemy coming up behind the player is heard before he is seen
                if (e.hp > 0f && sp > 0.8f)
                {
                    e.stepAcc += (e.t.position - e.lastPos).magnitude;
                    if (e.stepAcc >= 1.4f)
                    {
                        e.stepAcc = 0f;
                        bool tile = e.t.position.y < -1f;
                        PlayAt(e, (tile ? stepTile : stepOut)[UnityEngine.Random.Range(0, 6)], sp > 4.5f ? 0.55f : 0.42f);
                    }
                }
                e.lastPos = e.t.position;
                e.src.volume = Mathf.Clamp01(FpsSettings.voice) * 0.85f;   // the slider works mid match
                e.h.blendSpeed = sp;
                e.h.SetBase(sp > 0.6f ? Human.A.Run : (shootOk ? Human.A.Aim : Human.A.Idle));
                if (e.flash > 0) e.flash -= dt;
            }
            else if (e.flash > 0)
            {
                e.flash -= dt;
                foreach (var r in e.rs) r.enabled = ((int)(Time.time * 40) % 2) == 0 || e.flash <= 0.02f;
                if (e.flash <= 0) foreach (var r in e.rs) r.enabled = true;
            }
        }
    }

    // short haptic taps; Handheld.Vibrate is a long buzz, so the Android vibrator is used directly
    static AndroidJavaObject vibro;
    static bool vibroTried;
    static void Buzz(long ms)
    {
        if (FpsSettings.vibration != 1) return;
        try
        {
            if (!vibroTried)
            {
                vibroTried = true;
                var act = new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>("currentActivity");
                vibro = act.Call<AndroidJavaObject>("getSystemService", "vibrator");
            }
            if (vibro != null) vibro.Call("vibrate", ms);
        }
        catch (Exception) { }
    }

    void Damage(float a, Vector3 from)
    {
        // THE FLASH IS AS STRONG AS THE HIT. It used to be 0.35 s of the same red whether the round
        // was a rifle shot from across the yard or a sniper round in the chest. Strength and length
        // both follow the damage now, with a low ceiling on purpose: this is a phone screen with
        // enemies on it, and a flash that hides them costs more than it gives.
        // PLAYTEST: the 0.2-0.5 s window and the 0.22-0.6 alpha range are first guesses
        hurtAmt = Mathf.Clamp01(a / 32f);
        hurtDur = Mathf.Lerp(0.2f, 0.5f, hurtAmt);
        hurtT = hurtDur;
        health -= a; Buzz(30); regenDelay = 5f;
        // the squad sees him take it. Old behaviour: allies never reacted to the player being hit at all.
        squadHitAt = Time.time; squadHitFrom = from;
        // nearly out, and she can hear it: once every 75 s, and only while she is in contact
        if (health > 0f && health <= 30f && Time.time >= lastChanceAt && InContact())
        { lastChanceAt = Time.time + 75f; CommanderVoice.SayEither(CommanderVoice.Line.LastA, CommanderVoice.Line.LastB); }
        Vector3 hd = from - cc.transform.position; hd.y = 0f;
        if (hd.sqrMagnitude > 0.01f) { hitDirDeg = Mathf.DeltaAngle(yaw, Mathf.Atan2(hd.x, hd.z) * Mathf.Rad2Deg); hitDirT = 1.4f; }
        if (FpsSettings.shake > 0) { shakeAmp = Mathf.Max(shakeAmp, FpsSettings.shake == 2 ? 0.55f : 0.3f); shakeT = Mathf.Max(shakeT, 0.16f); }
        SoldierVoice.Say(SoldierVoice.Line.Hurt);   // the player's own grunt when he is hit
        // the round landing on him, not just the screen flashing red: a gasp that gets shorter and
        // louder the closer he is to going down
        if (Sfx.I != null) { Sfx.I.Pain(health); Sfx.I.HitArmor(); }   // his own gasp plus the round landing on the vest
        if (health <= 0 && !dead)
        {
            health = 0; dead = true; deadT = 0; Progress.EndRound(kills);
            BeginDeath();
            streak = 0;
            lives--;
            if (lives <= 0) { matchWon = false; SetState(St.Over); }
        }
    }

    // ---- DEATH. It used to be a cut: the frame froze, the update returned, and two and a half
    // seconds later the man was standing again with no fall and no sound. Now the camera goes down
    // with him: the knees give first, the head tips over to one side, the rifle drops out of frame,
    // and the last thing heard is his own gasp and the weight of him hitting the floor.
    Vector3 dCamPos0, dCamEul0, dWpnPos0, dWpnEul0;
    bool dLanded;
    void BeginDeath()
    {
        // the death camera owns the screen from here: the damage flash, the shake and the direction
        // bar are cleared so nothing from the last second of the fight is still drawing over it
        hurtT = 0f; hurtDur = 0f; hurtAmt = 0f; shakeT = 0f; shakeAmp = 0f; suppressT = 0f; hitDirT = 0f;
        dCamPos0 = camRig != null ? camRig.localPosition : Vector3.zero;
        dCamEul0 = camRig != null ? camRig.localRotation.eulerAngles : Vector3.zero;
        if (weapon != null) { dWpnPos0 = weapon.localPosition; dWpnEul0 = weapon.localRotation.eulerAngles; }
        dLanded = false;
        if (Sfx.I != null) Sfx.I.DeathGroan();   // the long one, not the same grunt he makes when a round hits him
    }

    void TickDeath(float dt)
    {
        if (!dLanded && deadT >= 1.02f) { dLanded = true; if (Sfx.I != null) Sfx.I.BodyFall(); }
        float k = Mathf.Clamp01(deadT / 1.15f);
        float e = 1f - Mathf.Pow(1f - k, 3f);            // fast at first, settling as he lands
        float roll = Mathf.Clamp01((deadT - 0.35f) / 0.8f);
        if (camRig != null)
        {
            camRig.localPosition = new Vector3(dCamPos0.x * (1f - e), Mathf.Lerp(dCamPos0.y, 0.30f, e), dCamPos0.z);
            camRig.localRotation = Quaternion.Euler(
                Mathf.LerpAngle(dCamEul0.x, dCamEul0.x - 26f, e), 0f,
                Mathf.LerpAngle(dCamEul0.z, 58f, Mathf.SmoothStep(0f, 1f, roll)));
        }
        if (weapon != null)
        {
            weapon.localPosition = Vector3.Lerp(dWpnPos0, dWpnPos0 + new Vector3(0.06f, -0.5f, -0.12f), e);
            weapon.localRotation = Quaternion.Slerp(Quaternion.Euler(dWpnEul0), Quaternion.Euler(dWpnEul0 + new Vector3(58f, 18f, 35f)), e);
        }
    }

    void Respawn()
    {
        BlackoutDiag.Step(20, "respawn enter");
        float span = BlackoutDiag.NowMs;
        dead = false; health = 100; regenDelay = 0f; hitDirT = 0f;
        // every timer the hit left behind starts from zero on a new life: no red edge, no shake, no
        // suppression and no direction bar carried over from the death that ended the last one
        hurtT = 0f; hurtDur = 0f; hurtAmt = 0f; shakeT = 0f; shakeAmp = 0f; suppressT = 0f; whizzT = -99f; throwT = 0f; kills = 0; grenCount = GrenMax; grenCd = 0f; for (int wi = 0; wi < wpns.Length; wi++) { ammoW[wi] = wpns[wi].mag; resW[wi] = wpns[wi].reserveMax; }
        // everything below is indexed by this number, so it is checked before the first use of it: a
        // mode that asks for a slot the weapon table does not have threw here and left the whole start
        // half done, with the menu still on screen and nothing said
        int startW = 0;
        try { startW = ModeWeapon(); }
        catch (Exception ex)
        {
            BlackoutDiag.Record("ModeWeapon", ex);
            BlackoutDiag.FileNote("STARTGUARD respawn: ModeWeapon threw, starting with slot 0");
        }
        // THE MISSION OPENS ON THE RIFLE WHILE THE HOLD IS BEING REBUILT. The start weapon is the
        // mission's, and a mission that opens on the pistol slot opens on a rig with no scaling of its own,
        // which is the empty screen he reported. EquipSlot already refuses the other slots; this is the
        // same rule at the one place the weapon is chosen without asking.
        if (HandsRig.SimpleHold && startW != 0) startW = 0;
        if (startW < 0 || startW >= wpns.Length)
        {
            BlackoutDiag.FileNote("STARTGUARD respawn: weapon slot " + startW + " is outside the table of " + wpns.Length + ", using 0");
            startW = 0;
        }
        // what the match starts with is the primary slot, so the button comes back to it
        primaryW = (startW == 1 || startW == 4) ? 0 : startW;
        wslot = startW == 1 ? 1 : startW == 4 ? 2 : 0;
        if (curW != startW)
        {
            curW = startW;
            try { BuildWeaponModel(startW); }
            catch (Exception ex)
            {
                BlackoutDiag.Record("BuildWeaponModel", ex);
                BlackoutDiag.FileNote("STARTGUARD respawn: weapon model " + startW + " did not build, the old one stays");
            }
        }
        mag = wpns[startW].mag; ammo = ammoW[startW]; reserve = resW[startW]; reloadT = 0;
        BlackoutDiag.Span("respawn_weapon", BlackoutDiag.NowMs - span);
        BlackoutDiag.Step(21, "respawn ammo done");
        // a campaign death restarts the sub-stage he is on, not the chapter
        Vector3 at = Campaign.Running ? Campaign.Checkpoint : Level.PlayerStart;
        if (cc == null)
            BlackoutDiag.FileNote("STARTGUARD respawn: the player has no CharacterController, placement skipped");
        else { cc.enabled = false; cc.transform.position = at; cc.enabled = true; }
        yaw = Campaign.Running ? Campaign.CheckpointYaw : Level.PlayerYaw; pitch = 0; velY = 0;
        teamKills[0] = 0; teamKills[1] = 0;
        BlackoutDiag.Step(22, "respawn placed, enemies " + enemies.Count);
        span = BlackoutDiag.NowMs;
        for (int i = 0; i < enemies.Count; i++)
        {
            BlackoutDiag.Step(200 + i, "revive " + i);
            var en = enemies[i];
            if (en == null || en.t == null)
            {
                BlackoutDiag.FileNote("STARTGUARD respawn: enemy " + i + " has no transform, revive skipped");
                continue;
            }
            try { ReviveEnemy(en); }
            catch (Exception ex)
            {
                BlackoutDiag.Record("ReviveEnemy", ex);
                BlackoutDiag.FileNote("STARTGUARD respawn: enemy " + i + " did not revive, the rest continue");
            }
        }
        BlackoutDiag.Span("respawn_revive", BlackoutDiag.NowMs - span);
        BlackoutDiag.Step(39, "respawn done");
    }

    // ---------------------------------------------------------------- input
    // ================================================================ state
    enum St { Splash, Title, Menu, Playing, Paused, Settings, Credits, Map, MapPick, Loadout, Over, Intro, Customize, IntroVideo }
    // This build boots into the match instead of the menu, so a test run is seconds not a click-through.
    // Set it to false to get the front end back; nothing else reads it.
    public const bool QuickBoot = true;

    St state = St.Title, settingsFrom = St.Title;
    bool pausedByUser;
    int tab = 0, loadoutTab;
    // a match has a beginning and an end now: clear the station and it is won, lose every life and
    // it is lost. Both numbers are here so they are one edit to change.
    const int LivesMax = 3, WinKills = 25;
    // ---- the district: five waves against one building.
    // The numbers are picked for a phone, not for a shooter on a desk: eight men on the field (the
    // roster the squad setting already gives), each wave 25% tougher than the last, and a man who
    // reaches the wall takes 0.35 hp a second plus 15% a wave. Eight men at the wall in the last wave
    // are worth about 4.5 hp a second, so a player who ignores them loses the building in roughly
    // twenty seconds, and one man alone cannot bring it down inside a wave.
    public const int DistrictWaves = 5;
    const float BuildingMaxHp = 100f, BuildingRadius = 14f, BuildingDrain = 0.35f;
    float buildingHp = BuildingMaxHp; Vector3 buildingPos;

    // ---- decisions inside the fight.
    // Three moments in the district where the player chooses instead of being told. The panel never
    // stops the game: the clock runs, the men keep coming, and letting the window close means the
    // third answer. What he picks changes the next wave for real: how long the pause before it lasts,
    // how tough it is, and how fast it takes the building down. The word stays on the hud after.
    int decisionStage;            // 0 nothing offered yet, 1..3 the moment that was offered
    float decisionOpenT;          // seconds left on the open panel
    int decisionPick = -1;        // what was chosen at the open moment
    string decisionTag = "", decisionTitle = "";
    float wavePrepT, waveDelayMul = 1f, waveHpMul = 1f, waveDrainMul = 1f;
    const float WavePrepBase = 9f, DecisionWindow = 14f;
    int lives = LivesMax, matchKills;
    // what the end screen reports: how long the match ran, and the longest run of kills without
    // going down. Both are reset with the match.
    float matchT; int streak, bestStreak;
    bool matchWon, deathByFall;
    // campaign: the mission's own progress, reset with the match
    float objT; int objWaves; float lastChanceAt;
    // campaign: kills inside the current sub-stage. matchKills runs for the whole match and is what
    // the free modes count, so an assault sub-stage needs its own counter or the second one would be
    // complete the moment it starts.
    int stageKills;
    int ObjectiveKills { get { return Campaign.Running ? stageKills : matchKills; } }
    // the wave the fight is on, read by the audio side so a tension track can follow it. Nothing
    // depends on it yet; it exists so the music is a listener, not a rewrite of the wave code.
    public static int WaveNumber { get; private set; }
    public static int WaveTotal { get; private set; }

    // locomotion
    Camera camComp;
    Vector3 hvel; float stamina = 1f, staminaDelay, crouchT, stridePhase, landDip, adsT, adsTarget, rollT, sprintT, bobBlend, airT;
    // how much of a stair or ledge rise the camera is still holding back, paid out over about an
    // eighth of a second instead of in the frame the body stepped up
    float stepSmooth;
    bool sprinting, crouchToggle, staminaLock, wasGrounded = true, firePrev, swapPressed, pausePressed, mapPressed;
    // how long the stick has been pinned forward, and whether the run it started is still latched on
    float sprintHoldT; bool sprintLatch;
    float fallSpeed, swayX, swayY; Vector2 lookDelta;
    // the view drags on a man the crosshair is already over, worked out once a frame and reused by
    // every look call that frame
    int aimSlowFrame = -1; float aimSlow = 1f;
    int lastStepIdx; float breathT;

    // weapons
    // THE WEAPONS ARE DATA NOW. One WeaponDef per weapon lives in Assets/Scripts/WeaponCatalog.cs, and
    // every array in this file that used to describe a weapon is built from that one table: the stats here,
    // the draw time, the hand offsets, the grip, the model length, the sights and the starting ammo. Adding
    // a weapon is one entry there, not eight lists kept in step here.
    readonly Wpn[] wpns = WeaponCatalog.WpnTable();
    // weapon attachments, chosen in the loadout screen and applied to the real weapon stats
    bool attScope, attMag, attSup, attGrip; bool attApplied;
    // true while the scope is up and the weapon is out of the frame, so the switch happens once per
    // transition instead of writing every renderer every frame
    bool scopeHidden;
    float[] baseMag, baseKick, baseSpread; int[] baseRes;
    void LoadAtt()
    {
        attScope = PlayerPrefs.GetInt("att_scope", 0) == 1;
        attMag = PlayerPrefs.GetInt("att_mag", 0) == 1;
        attSup = PlayerPrefs.GetInt("att_sup", 0) == 1;
        attGrip = PlayerPrefs.GetInt("att_grip", 0) == 1;
    }
    void SaveAtt()
    {
        PlayerPrefs.SetInt("att_scope", attScope ? 1 : 0);
        PlayerPrefs.SetInt("att_mag", attMag ? 1 : 0);
        PlayerPrefs.SetInt("att_sup", attSup ? 1 : 0);
        PlayerPrefs.SetInt("att_grip", attGrip ? 1 : 0);
        PlayerPrefs.Save();
    }
    void ApplyAttachments()
    {
        if (baseMag == null)
        {
            baseMag = new float[wpns.Length]; baseKick = new float[wpns.Length]; baseSpread = new float[wpns.Length]; baseRes = new int[wpns.Length];
            for (int i = 0; i < wpns.Length; i++) { baseMag[i] = wpns[i].mag; baseKick[i] = wpns[i].kick; baseSpread[i] = wpns[i].spreadBase; baseRes[i] = wpns[i].reserveMax; }
            attApplied = true;
        }
        for (int i = 0; i < wpns.Length; i++)
        {
            if (i == 4) continue;   // the knife has no ammo or recoil to tune
            wpns[i].mag = Mathf.Max(1, Mathf.RoundToInt(baseMag[i] * (attMag ? 1.5f : 1f)));
            wpns[i].reserveMax = Mathf.RoundToInt(baseRes[i] * (attMag ? 1.5f : 1f));
            wpns[i].kick = baseKick[i] * (attGrip ? 0.72f : 1f);
            wpns[i].spreadBase = baseSpread[i] * (attSup ? 0.88f : 1f);
        }
        if (mag > wpns[curW].mag) mag = wpns[curW].mag;
    }
    int curW = 0; readonly int[] ammoW = WeaponCatalog.Ammo(); readonly int[] resW = WeaponCatalog.Reserve();
    // the loot boxes: what the last one gave him and how long the line stays up, the throttle that keeps the
    // street stocked without filling it, and which spawn anchor the next box is measured from
    public string pickupMsg; public float pickupT;
    float pickupCool = 3f; int pickupAnchor;
    // the three enemy weapon types this match draws from, and the clock that tells a new match from the last
    static readonly int[] matchEnemyGuns = new int[3];
    bool gunsPicked; float lastMatchT; int gunReportT;
    public Transform PlayerEye { get { return cam; } }

    // WHAT A BOX GIVES HIM. A weapon goes into the primary slot and comes up if he is holding it; ammunition
    // tops up the weapon in his hands. One line on the HUD says which, because the box is gone by then.
    public void GrantPickup(string id, int amount)
    {
        string what;
        if (!string.IsNullOrEmpty(id))
        {
            int idx = WeaponCatalog.IndexOf(id);
            if (idx < 0) return;
            var def = WeaponCatalog.All[idx];
            primaryW = idx;
            ammoW[idx] = Mathf.Min(wpns[idx].reserveMax, ammoW[idx] + amount);
            if (wslot == 0 && curW != idx) EquipWeapon(idx, true);
            what = def.name + "  +" + amount;
        }
        else
        {
            if (curW == 4) return;                       // the knife takes no ammunition
            reserve = Mathf.Min(wpns[curW].reserveMax, reserve + amount);
            what = wpns[curW].name + "  +" + amount;
        }
        pickupMsg = what; pickupT = 2.6f;
        if (Sfx.I != null) Sfx.I.WeaponReady();
        Debug.Log("PICKUP: " + what);
    }
    // How long each weapon takes to come up, by class, in the order of wpns[]. A pistol is quick, an
    // LMG is slow: this is the number that makes a swap a decision instead of a teleport, and it is what
    // the draw animation is divided by, so the hands travel for as long as the timer says.
    static readonly float[] DrawTime = WeaponCatalog.DrawTimes();
    // the slots a man carries, in the order he carries them: 0 primary, 1 sidearm, 2 knife
    int wslot = 0;
    int primaryW = 0;
    float drawTotal = 0.42f;
    // MODE: the weapon system is split in two. The campaign hands the player a character and the
    // mission's weapon and neither is his to change: the story decided both. Every other mode is the
    // one where the pack is his to choose from, and the swap button cycles it in the field.
    // One flag decides which, and everything that touches the weapon reads it: the button, the swap
    // itself, and what the loadout screen lets him change.
    public enum Mode { Campaign, Online, District }
    public static Mode matchMode = Mode.Campaign;
    // InCampaign, not Campaign: a member called Campaign would shadow the Campaign class inside this
    // partial class, and every Campaign.Running in the file would then be read as a member of a bool.
    public static bool InCampaign { get { return matchMode == Mode.Campaign; } }
    // The weapon a match starts with, and in the campaign the only one it may ever use.
    static int ModeWeapon()
    {
        int n = GunModel.Length;
        int w = InCampaign ? Mission.Cur.weapon : PlayerPrefs.GetInt("bl_weapon", 0);
        return Mathf.Clamp(w, 0, n - 1);
    }
    public static readonly string[] GunModel = { "M4A1", "Makarov", "Suomi_KP", "Shotgun", "", "Sniper", "Grease_Gun" };
    public static readonly float[] GunLen = WeaponCatalog.Lens();
    float reloadTotal = 2f; int reloadStage;
    int shotIdx; float recoilIdxT, spreadAdd, spread = 0.5f, hitMarkerT; bool hitKill;
    // how much of a burst's climb is still owed back to the player, in degrees of pitch
    float recoilClimb;
    // PLAYTEST: new - how much of a burst's climb comes back once the trigger is out, by slot
    // (rifle, pistol, smg, shotgun, knife, sniper, lmg). Nothing came back before.
    static readonly float[] RecoilBack = { 0.70f, 0.75f, 0.72f, 0.80f, 0f, 0.70f, 0.60f };
    // how much of the world-holding beat on a kill is left to run, on unscaled time
    float hitStopT;
    float suppressT;   // how long the player has been under fire, drives the spread penalty
    class DmgNum { public Vector3 p; public float v, t, head; }
    readonly List<DmgNum> dmgNums = new List<DmgNum>();
    // AI director: it reads how the player is actually doing (accuracy, health, kills) and moves the
    // whole enemy team between cautious and aggressive instead of running one fixed difficulty.
    float aiAggro = 0.82f, aiDirT, dmgTaken; int shotsFired, shotsHit;
    // the player's ground speed, measured from his own movement. A man crossing open ground at a
    // run is a harder thing to hit than a man standing still, and the squad had no idea of it: every
    // round was aimed at the point he occupied on the frame it was fired.
    Vector3 pPrev; bool pPrevOk; float pSpeed;
    // He asked for the Call of Duty tempo: they come at you and get round you, and they still use
    // cover instead of standing in the open. aiAggro is the one number that decides how far the team
    // leans that way, and the floor is what keeps a director that reads a struggling player from
    // quietly turning the squad back into men who shoot from a distance and never close.
    const float AggroFloor = 0.62f;
    // how much of each squad pushes: half of six a side is three men coming at you and three holding
    // a corner and covering them. This is the number to move if the mix feels wrong in play.
    const float AggressiveShare = 0.5f;
    void UpdateDirector(float dt)
    {
        aiDirT -= dt;
        if (aiDirT > 0f) return;
        aiDirT = 5f;
        float acc = shotsFired > 0 ? (float)shotsHit / shotsFired : 0.45f;
        float score = Mathf.Clamp01(acc * 0.45f + Mathf.Clamp01(health / 100f) * 0.35f + Mathf.Clamp01(kills / 12f) * 0.20f);
        aiAggro = Mathf.Lerp(aiAggro, score, 0.5f);
        float bias = FpsSettings.difficulty == 0 ? -0.14f : FpsSettings.difficulty == 2 ? 0.16f : 0f;
        aiAggro = Mathf.Clamp(aiAggro + bias, AggroFloor, 1f);
        shotsFired = 0; shotsHit = 0; dmgTaken = 0f;
    }
    // the team label in strings.txt carries a score slot ("YOUR TEAM  {0}"), and the kill feed was
    // pasting the whole template into the line. Fill the slot with nothing and keep the name.
    string FeedTeam(bool ours) { return Loc.F(ours ? "hud.metro" : "hud.street", "").Trim(); }

    // touch buttons
    enum Btn { Fire, Aim, Jump, Crouch, Reload, Swap, Pause, FireL, Map, Gren, Open, LeanL, LeanR }
    readonly int[] btnFinger = { -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1 };
    readonly Vector2[] btnLast = new Vector2[13];
    const int NBtn = 13;
    // the peek: the camera leans out of cover and comes back, and the body never follows it
    float leanT, leanTarget;

    // the door the player is standing at: the HUD puts a button up for it, and a press
    // swings it. Nothing else in the game uses a context button, so it is one field, not a system.
    DistrictDoor focusDoor;
    // the man the player has hold of, if any. One at a time, and only a man on the ground.
    Enemy dragging;
    Enemy reviving; int reviveHeard;
    bool doorPressed, openHeld;

    // frame stats
    readonly float[] ft = new float[180]; int ftI; float statT, avgFps = 60f, lowFps = 60f, holdT; string holdWarn = "";
    // THE NUMBER ON SCREEN IS A ONE SECOND AVERAGE. The stat block above smooths over 180 frames, which is
    // three seconds of history at sixty; that is right for the automatic quality step and wrong for a player
    // reading the corner while he walks, so the readout keeps its own one second window.
    float fps1s = 60f, fpsAccT, fpsAccFrames;
    // The render counters the phone itself reports: without them "it feels slow" is the only
    // measurement we have, and nobody can tell a draw-call problem from a shading one.
    Unity.Profiling.ProfilerRecorder drawCalls, setPasses;
    void StartPerfCounters()
    {
        try
        {
            drawCalls = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
            setPasses = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
        }
        catch (System.Exception e) { Debug.LogWarning("PERF: render counters unavailable: " + e.Message); }
    }
    int DrawCalls { get { return drawCalls.Valid ? (int)drawCalls.LastValue : -1; } }

    // ---- static batching of the map shell
    // A street built in code is hundreds of separate meshes and every one of them is a draw call.
    // The shell can be merged into one; anything that moves or breaks cannot, because a merged mesh
    // cannot lose a piece or turn on a hinge. So the rule is: only renderers the map already marked
    // static, with no behaviour of any kind on them or above them, and never a breakable.
    int batchBefore = -1;
    void BatchShell(GameObject root)
    {
        if (root == null) return;
        var keep = new List<GameObject>();
        int left = 0;
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
        {
            var go = r.gameObject;
            var mf = r.GetComponent<MeshFilter>();
            if (!go.isStatic || mf == null || mf.sharedMesh == null) { left++; continue; }
            if (go.name.StartsWith("Break") || go.name.IndexOf("Door", System.StringComparison.OrdinalIgnoreCase) >= 0) { left++; continue; }
            if (HasBehaviour(r.transform, root.transform)) { left++; continue; }
            keep.Add(go);
        }
        try { StaticBatchingUtility.Combine(keep.ToArray(), root); }
        catch (System.Exception e) { Debug.LogWarning("BATCH: skipped, " + e.Message); return; }
        Debug.Log("BATCH: combined " + keep.Count + " static renderers, left " + left + " alone (breakables, doors, anything with a behaviour)");
    }

    // True when anything from this transform up to the map root carries a script. A door, a lift, a
    // spinning fan: they all have one, and merging their mesh would freeze them.
    static bool HasBehaviour(Transform t, Transform stop)
    {
        for (var c = t; c != null && c != stop; c = c.parent)
            foreach (var mb in c.GetComponents<MonoBehaviour>()) if (mb != null) return true;
        return false;
    }
    int SetPasses { get { return setPasses.Valid ? (int)setPasses.LastValue : -1; } }

    // audio
    readonly List<AudioClip> music = new List<AudioClip>(); int musicI;
    AudioSource sFx, sUi, sMusic, sVoice, sGun;
    // the menu keeps its rotation; a match hands the music to SceneMusic, which plays one bed per place
    public void StopRotationMusic() { if (sMusic != null) { sMusic.Stop(); sMusic.volume = 0f; } } float gunT; AudioClip[] gunC = new AudioClip[5], gunP = new AudioClip[5], gunS = new AudioClip[5], gunSh = new AudioClip[5];
    AudioClip[] gunCIn = new AudioClip[5], gunPIn = new AudioClip[5], gunSIn = new AudioClip[5], gunShIn = new AudioClip[5];
    AudioClip[] gunNear = new AudioClip[16];
    // THE AKM'S OWN SHOT, CHOSEN BY THE PLAYER FROM FOUR TAKES. Two clips from one session: the dry one he
    // picked as the shot, and the same shot with its tail, which is what the open street and the far end of
    // the map get instead of a dry click in a field.
    AudioClip akmFire, akmFireFar;
    AudioClip[] gunFar40 = new AudioClip[4], gunFar120 = new AudioClip[4], gunFar300 = new AudioClip[4];
    bool roofed; float roofT; AudioClip cMagOut, cMagIn, cCharge, cEmpty, cHit, cUi, cTone, cPad, cMusicTest;
    AudioClip[] stepTile = new AudioClip[6], stepOut = new AudioClip[6]; AudioReverbFilter rev; float revT;
    // the street's answer to a shot: one source, one echo in flight, and the clip waiting to be played
    AudioSource echoSrc; AudioClip echoC; float echoV, echoT = -1f;
    Light flashlight; readonly List<Light> flickers = new List<Light>(); readonly List<float> flickBase = new List<float>();

    void BuildAudio()
    {
        sFx = gameObject.AddComponent<AudioSource>(); sUi = gameObject.AddComponent<AudioSource>();
        sMusic = gameObject.AddComponent<AudioSource>(); sVoice = gameObject.AddComponent<AudioSource>();
        // the weapon gets its own source: a new shot has to be able to cut the tail of the last one,
        // which cannot be done on the shared effects source
        sGun = gameObject.AddComponent<AudioSource>();
        sFx.playOnAwake = sUi.playOnAwake = sVoice.playOnAwake = sGun.playOnAwake = false; sMusic.loop = true;
        // twelve CC0 single footsteps: six on hard ground, six on dirt, so a stride does not repeat
        // itself inside two seconds. A generated take is made only for a slot the pack leaves empty,
        // not for all twelve and then thrown away, which is what happened before.
        for (int i = 0; i < 6; i++)
        {
            var h = Resources.Load<AudioClip>("Audio/step_hard" + (i + 1)); stepTile[i] = h != null ? h : ProcAudio.Step(true, i % 3);
            var d = Resources.Load<AudioClip>("Audio/step_dirt" + (i + 1)); stepOut[i] = d != null ? d : ProcAudio.Step(false, i % 3);
        }
        // the distance layer: the same weapons recorded from far away, played when the shot comes from
        // across the map instead of from the next container
        // the enemy weapon set: four real takes per class close up, and the same four pushed out
        // to 40, 120 and 300 m, so a firefight across the map is a different sound from one in the room
        for (int c2 = 0; c2 < 4; c2++)
        {
            string cls = c2 == 0 ? "rifle" : c2 == 1 ? "smg" : c2 == 2 ? "pistol" : "shotgun";
            gunFar40[c2] = Resources.Load<AudioClip>("Audio/gun_" + cls + "_far40");
            gunFar120[c2] = Resources.Load<AudioClip>("Audio/gun_" + cls + "_far120");
            gunFar300[c2] = Resources.Load<AudioClip>("Audio/gun_" + cls + "_far300");
            for (int i = 0; i < 4; i++)
                gunNear[c2 * 4 + i] = Resources.Load<AudioClip>("Audio/gun_" + cls + "_near" + (i + 1));
        }
        cMagOut = ProcAudio.MagOut(); cMagIn = ProcAudio.MagIn(); cCharge = ProcAudio.Charge(); cEmpty = ProcAudio.Empty();
        for (int i = 0; i < 5; i++)
        {
            var rc = Resources.Load<AudioClip>("Audio/rifle" + (i + 1)); if (rc != null) gunC[i] = rc;
            var pc = Resources.Load<AudioClip>("Audio/pistol" + (i + 1)); if (pc != null) gunP[i] = pc;
            var sc = Resources.Load<AudioClip>("Audio/smg" + (i + 1)); if (sc != null) gunS[i] = sc;
            var shc = Resources.Load<AudioClip>("Audio/shotgun" + (i + 1)); if (shc != null) gunSh[i] = shc;
            gunCIn[i] = Resources.Load<AudioClip>("Audio/rifle" + (i + 1) + "_in");
            gunPIn[i] = Resources.Load<AudioClip>("Audio/pistol" + (i + 1) + "_in");
            gunSIn[i] = Resources.Load<AudioClip>("Audio/smg" + (i + 1) + "_in");
            gunShIn[i] = Resources.Load<AudioClip>("Audio/shotgun" + (i + 1) + "_in");
        }
        // whatever the pack does not ship falls back to one generated take per class, made once here
        // rather than five times at the top of this method and then replaced a few lines later
        for (int i = 0; i < 5; i++)
        {
            if (gunC[i] == null) gunC[i] = ProcAudio.Gun(i % 3, 1.6f);
            if (gunP[i] == null) gunP[i] = gunC[i];
            if (gunS[i] == null) gunS[i] = gunC[i];
            if (gunSh[i] == null) gunSh[i] = gunC[i];
            if (gunCIn[i] == null) gunCIn[i] = gunC[i];
            if (gunPIn[i] == null) gunPIn[i] = gunP[i];
            if (gunSIn[i] == null) gunSIn[i] = gunS[i];
            if (gunShIn[i] == null) gunShIn[i] = gunSh[i];
        }
        // the two takes the player chose, loaded once
        akmFire = Resources.Load<AudioClip>("Audio/akm_fire");
        akmFireFar = Resources.Load<AudioClip>("Audio/akm_fire_far");
        HLog("AUDIO akm: fire " + (akmFire != null ? akmFire.name + " " + akmFire.length.ToString("F2") + "s" : "MISSING")
             + ", far " + (akmFireFar != null ? akmFireFar.name + " " + akmFireFar.length.ToString("F2") + "s" : "MISSING"));
        var lc = Resources.Load<AudioClip>("Audio/magout"); if (lc != null) cMagOut = lc;
        lc = Resources.Load<AudioClip>("Audio/magin"); if (lc != null) cMagIn = lc;
        lc = Resources.Load<AudioClip>("Audio/charge"); if (lc != null) cCharge = lc;
        lc = Resources.Load<AudioClip>("Audio/empty"); if (lc != null) cEmpty = lc;
        cBeep = ProcAudio.Tone(1180f, 0.10f);   // low-ammo warning, generated so it needs no asset
        voicePain = LoadVoice("voice_pain", 3); voiceShout = LoadVoice("voice_shout", 3); voiceDeath = LoadVoice("voice_death", 3);
        cBoom = LoadVoice("explosion", 4);
        cBoomSmall = LoadVoiceAny("gren_boom", 4);
        cCallContact = Resources.Load<AudioClip>("Audio/voice_call_contact");
        cCallReload = Resources.Load<AudioClip>("Audio/voice_call_reload");
        cCallGrenade = Resources.Load<AudioClip>("Audio/voice_call_grenade");
        cCallFire = Resources.Load<AudioClip>("Audio/voice_call_fire");
        cCallDown = Resources.Load<AudioClip>("Audio/voice_call_down");
        cCallMove = Resources.Load<AudioClip>("Audio/voice_call_move");
        cCallCover = Resources.Load<AudioClip>("Audio/voice_call_cover");
        cCallKill = Resources.Load<AudioClip>("Audio/voice_call_kill");
        cHit = ProcAudio.Hit(); cUi = ProcAudio.Tick(); cTone = ProcAudio.Tone(880f, 0.25f); cPad = ProcAudio.Pad(); cMusicTest = ProcAudio.Tone(220f, 0.6f);
        // The menu plays one track now, and it is not this source: SceneMusic plays music_menu.mp3,
        // looping, crossfaded like every other bed. The old rotation is gone with it, and the owner's
        // own recording (Audio/bg_music.ogg) stays in the repository unused - he asked for it kept, not
        // deleted, and it is listed in CREDITS_AUDIO.txt as his.
        music.Clear();
        musicI = 0;
        // One theme for the whole game. BlackoutMusic owns the loop and outlives the scene, so the bed
        // that started on the start screen is still the same one playing here: no restart, no gap.
        if (sMusic != null) { sMusic.Stop(); sMusic.clip = null; }
        BlackoutMusic.EnsurePlaying();
        Vfx.Init(cam, matTracer, matSmoke, matDark);
        runClip = Resources.Load<AudioClip>("Audio/run_loop");
        sRun = gameObject.AddComponent<AudioSource>(); sRun.playOnAwake = false; sRun.loop = true; sRun.clip = runClip; sRun.volume = 0f;
        if (runClip != null) sRun.Play();
        rev = camGoRef.AddComponent<AudioReverbFilter>(); rev.reverbPreset = AudioReverbPreset.Off;
        ApplyVolumes();
    }
    GameObject camGoRef; AudioSource sRun; AudioClip runClip;
    static AudioClip[] LoadVoice(string name, int n)
    {
        var list = new List<AudioClip>();
        for (int i = 1; i <= n; i++) { var c = Resources.Load<AudioClip>("Audio/" + name + i); if (c != null) list.Add(c); }
        return list.ToArray();
    }

    // the same, but it also looks in Audio/Sfx, where the grenade takes already live. LoadVoice on its
    // own would have found nothing there and the small blast would have played silence.
    static AudioClip[] LoadVoiceAny(string name, int n)
    {
        var list = new List<AudioClip>();
        for (int i = 1; i <= n; i++)
        {
            var c = Resources.Load<AudioClip>("Audio/" + name + i);
            if (c == null) c = Resources.Load<AudioClip>("Audio/Sfx/" + name + i);
            if (c != null) list.Add(c);
        }
        return list.ToArray();
    }

    // The same stepping Sfx.Pick uses: never the same take twice running, so two blasts in a row are two
    // different bangs and not the same one repeated.
    void PickBlast(AudioClip[] pool, ref int last, float vol)
    {
        if (pool == null || pool.Length == 0) return;
        int i = UnityEngine.Random.Range(0, pool.Length);
        if (pool.Length > 1 && i == last) i = (i + 1) % pool.Length;
        last = i;
        PlayFx(pool[i], vol);
    }
    int lastBoom = -1, lastBoomSmall = -1;

    // THE ONE HE PICKED GETS 40%. Four takes, and take 3 by ear is now explosion1, so index 0 is his
    // and it is weighted double the others: 0, 0, 1, 2, 3. The lastBoom guard stops a 40% take landing
    // twice running, which is the one thing that would make the set sound like a loop. PickBlast steps
    // evenly and would make his pick one of four, so it is not used here.
    AudioClip PickBoom()
    {
        if (cBoom == null || cBoom.Length == 0) return null;
        int n = cBoom.Length;
        int i;
        if (n < 4) i = UnityEngine.Random.Range(0, n);
        else { int r = UnityEngine.Random.Range(0, 5); i = r < 2 ? 0 : r - 1; }
        if (n > 1 && i == lastBoom) i = (i + 1) % n;
        lastBoom = i;
        return cBoom[i];
    }

    void ApplyVolumes()
    {
        AudioListener.volume = FpsSettings.master;
        if (sFx == null) return;
        sFx.volume = FpsSettings.fx; sUi.volume = FpsSettings.fx; if (sGun != null) sGun.volume = FpsSettings.fx; sVoice.volume = FpsSettings.voice;
        BlackoutMusic.SetVolume(FpsSettings.music); BlackoutMusic.SetMuted(FpsSettings.musicMute);
    }
    void PlayFx(AudioClip c, float v = 1f) { if (sFx != null && c != null) sFx.PlayOneShot(c, v); }
    // one track after another, so the fight never runs out of music
    System.Collections.IEnumerator MusicLoop()
    {
        while (true)
        {
            if (audioHeld) { yield return new WaitForSeconds(0.25f); continue; }   // a paused source reports itself as not playing
            if (!SceneMusic.On && music.Count > 1 && sMusic != null && !sMusic.isPlaying)
            {
                musicI = (musicI + 1) % music.Count;
                sMusic.clip = music[musicI];
                sMusic.Play();
            }
            yield return new WaitForSeconds(0.75f);
        }
    }
    // One shot is one sound. The rifle clips are 1.5 s long and the rifle fires eleven times a
    // second, so the old path stacked sixteen copies of the same tail on one source: that is the
    // repeating, swimming sound that was reported. A new shot now cuts the tail of the last one
    // when they are close, and the pitch moves a little so no two shots are identical.
    // the enemy's own weapon by distance: close-up takes under 25 m, then the 40, 120 and 300 m sets
    AudioClip EnemyShot(float d)
    {
        AudioClip c = null;
        if (d <= 25f) c = gunNear[UnityEngine.Random.Range(0, gunNear.Length)];
        else if (d <= 60f) c = gunFar40[UnityEngine.Random.Range(0, 4)];
        else if (d <= 160f) c = gunFar120[UnityEngine.Random.Range(0, 4)];
        else c = gunFar300[UnityEngine.Random.Range(0, 4)];
        return c != null ? c : gunC[0];
    }
    // is there a roof over the player right now: the indoor takes of the weapons carry a room tail.
    // RaycastAll and skip anything inside 1.2 m, so the player's own capsule is never mistaken for a roof.
    bool Roofed()
    {
        if (Time.time - roofT < 0.5f) return roofed;
        roofT = Time.time;
        var hits = Physics.RaycastAll(cam.position + Vector3.up * 0.2f, Vector3.up, 9f, ~0, QueryTriggerInteraction.Ignore);
        float best = 99f;
        for (int i = 0; i < hits.Length; i++)
            if (hits[i].distance > 1.2f && hits[i].distance < best) best = hits[i].distance;
        roofed = best < 8.5f;
        return roofed;
    }

    // The radio bed has to describe the street it is heard on, so the street tells it what it is doing.
    // Once a second is enough: a dispatch line runs for seconds, and a state that changes faster than
    // that is a state the radio could not follow anyway.
    float radioSceneT = -99f;
    void RadioScene()
    {
        if (cam == null) return;
        if (Time.time - radioSceneT < 1f) return;
        radioSceneT = Time.time;
        Vector3 p = cam.position;
        bool police = false, mate = false;
        float near = 999f;
        // the radio answers to the last shot anyone took, not only the player's: an exchange the player
        // has not fired in is still an exchange the street is having
        float shotAge = Time.time - LastShotAt;
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e == null || e.t == null || e.hp <= 0f) continue;
            if (!e.t.gameObject.activeSelf) continue;
            float d = Vector3.Distance(e.t.position, p);
            // the street police are the only men on this map whose radio the player could be hearing
            if (e.police) { if (d < 70f) police = true; continue; }
            if (e.team == TeamPlayer) { if (d < 18f) mate = true; continue; }
            if (d < near) near = d;
            float s = Time.time - e.firedAt;
            if (s < shotAge) shotAge = s;
        }
        if (shotAge < 0f) shotAge = 0f;
        bool indoors = Roofed();
        RadioChatter.Scene(police, indoors && !mate,
            Blackout.Cinematics.CutscenePlayer.IsPlaying,
            Level.Index >= 0 && Level.Index < Maps.All.Length ? Maps.All[Level.Index].name : "",
            near, shotAge, Time.time - LastKillAt);
    }
    void PlayGun(AudioClip c, float v)
    {
        if (sGun == null || c == null) return;
        float now = Time.time;
        if (sGun.isPlaying && now - gunT < 0.26f) sGun.Stop();
        sGun.pitch = UnityEngine.Random.Range(0.955f, 1.045f);
        sGun.PlayOneShot(c, Mathf.Clamp01(v));
        gunT = now;
        // THE STREET ANSWERS. A shot in a street comes back off the buildings a fifth of a second
        // later, low and quiet. Outdoors the camera reverb is off, so there was nothing after the
        // bang at all and the street sounded like a room with no walls.
        // PLAYTEST: new. 0.22 s and 0.22 of the shot's volume outdoors, 0.12 s and 0.30 indoors,
        // filtered at 1.6 kHz. One echo in flight at a time, so a burst cannot stack into a roar.
        if (echoT < 0f)
        {
            bool in2 = Roofed();
            echoT = in2 ? 0.12f : 0.22f;
            echoC = c;
            echoV = Mathf.Clamp01(v) * (in2 ? 0.30f : 0.22f);
        }
    }

    // ---- THE CITY BEYOND THE FIGHT, IN TWO DRAW CALLS.
    //
    // Everything far away is one mesh per look: a fixed pool of billboard quads written into a single
    // vertex buffer with per-vertex colour, so seven hundred live particles cost two draw calls and no
    // GameObject each. No collider, no light, no per-particle material instance, nothing that casts a
    // shadow. The LOD rule is the budget: a puff past 110 m updates every third frame, and nothing is
    // spawned past 170 m at all.
    class FarFx { public Vector3 p, v; public float t, life, s0, s1, a; public Color c; }
    readonly List<FarFx> farSmoke = new List<FarFx>(), farSpark = new List<FarFx>();
    const int FarSmokeMax = 420, FarSparkMax = 260;
    Mesh farSmokeMesh, farSparkMesh;
    Transform farSmokeT, farSparkT;
    readonly List<Vector3> fxV = new List<Vector3>(), fxN = new List<Vector3>();
    readonly List<Vector2> fxUv = new List<Vector2>();
    readonly List<Color> fxC = new List<Color>();
    readonly List<int> fxI = new List<int>();
    // six smoke columns on the skyline, and when each next breathes
    static readonly Vector3[] farCol = new Vector3[6];
    static readonly float[] farColNext = new float[6];

    void FarBuild(Mesh m, List<FarFx> list)
    {
        if (m == null) return;
        fxV.Clear(); fxUv.Clear(); fxC.Clear(); fxI.Clear();
        var cr = cam != null ? cam.transform.right : Vector3.right;
        var cu = cam != null ? cam.transform.up : Vector3.up;
        for (int i = 0; i < list.Count; i++)
        {
            var f = list[i];
            float k = Mathf.Clamp01(f.t / f.life);
            float size = Mathf.Lerp(f.s0, f.s1, k);
            // it arrives, it holds, it goes: a quad that only faded in would read as a lamp turning on
            float alpha = f.a * Mathf.Clamp01(k * 5f) * (1f - k);
            var col = new Color(f.c.r, f.c.g, f.c.b, alpha);
            var c0 = f.p - cr * size - cu * size;
            var c1 = f.p + cr * size - cu * size;
            var c2 = f.p + cr * size + cu * size;
            var c3 = f.p - cr * size + cu * size;
            int b = fxV.Count;
            fxV.Add(c0); fxV.Add(c1); fxV.Add(c2); fxV.Add(c3);
            fxUv.Add(new Vector2(0f, 0f)); fxUv.Add(new Vector2(1f, 0f)); fxUv.Add(new Vector2(1f, 1f)); fxUv.Add(new Vector2(0f, 1f));
            fxC.Add(col); fxC.Add(col); fxC.Add(col); fxC.Add(col);
            fxI.Add(b); fxI.Add(b + 1); fxI.Add(b + 2);
            fxI.Add(b); fxI.Add(b + 2); fxI.Add(b + 3);
        }
        m.Clear();
        if (fxV.Count == 0) return;
        m.SetVertices(fxV); m.SetUVs(0, fxUv); m.SetColors(fxC); m.SetTriangles(fxI, 0);
        m.RecalculateBounds();
    }

    void FarEnsure()
    {
        if (farSmokeT != null) return;
        var smokeMat = FxMat("Shaders/Fx", Color.white, false);
        var sparkMat = FxMat("Shaders/Fx", Color.white, true);
        // the quads are written in world space, so the object that carries the mesh has to sit at the
        // origin with no rotation and no scale: parented to the game object, every puff drifted and
        // stretched with it
        var a = new GameObject("FarSmoke");
        farSmokeT = a.transform;
        farSmokeT.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        farSmokeT.localScale = Vector3.one;
        var mf = a.AddComponent<MeshFilter>();
        farSmokeMesh = new Mesh(); farSmokeMesh.MarkDynamic(); mf.sharedMesh = farSmokeMesh;
        var mr = a.AddComponent<MeshRenderer>();
        mr.sharedMaterial = smokeMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        var b = new GameObject("FarSpark");
        farSparkT = b.transform;
        farSparkT.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        farSparkT.localScale = Vector3.one;
        var mf2 = b.AddComponent<MeshFilter>();
        farSparkMesh = new Mesh(); farSparkMesh.MarkDynamic(); mf2.sharedMesh = farSparkMesh;
        var mr2 = b.AddComponent<MeshRenderer>();
        mr2.sharedMaterial = sparkMat; mr2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr2.receiveShadows = false;
        for (int i = 0; i < farCol.Length; i++) farCol[i] = Vector3.zero;
    }

    void FarSpawn(List<FarFx> list, int cap, Vector3 p, Vector3 v, float life, float s0, float s1, Color c, float a)
    {
        if (list.Count >= cap) return;
        list.Add(new FarFx { p = p, v = v, life = life, s0 = s0, s1 = s1, c = c, a = a });
    }

    void FarTick(float dt)
    {
        var pp = cam != null ? cam.transform.position : transform.position;
        // SMOKE ON THE SKYLINE. Six columns between seventy and a hundred and sixty metres, each
        // breathing out a puff every half second to a second and a half, drifting with the wind and
        // growing as it goes. It is the cheapest possible way to say the city is burning somewhere he
        // is not standing.
        for (int i = 0; i < farCol.Length; i++)
        {
            if (farCol[i] == Vector3.zero || Vector3.Distance(farCol[i], pp) > 200f)
            {
                float ang = UnityEngine.Random.Range(0f, 360f) * Mathf.Deg2Rad;
                float d = UnityEngine.Random.Range(70f, 160f);
                farCol[i] = pp + new Vector3(Mathf.Cos(ang) * d, UnityEngine.Random.Range(6f, 16f), Mathf.Sin(ang) * d);
                farColNext[i] = UnityEngine.Random.Range(0.2f, 1.6f);
            }
            farColNext[i] -= dt;
            if (farColNext[i] > 0f) continue;
            farColNext[i] = UnityEngine.Random.Range(0.5f, 1.5f);
            float shade = UnityEngine.Random.Range(0.16f, 0.30f);
            FarSpawn(farSmoke, FarSmokeMax, farCol[i] + new Vector3(UnityEngine.Random.Range(-2f, 2f), 0f, UnityEngine.Random.Range(-2f, 2f)),
                     new Vector3(0.5f, UnityEngine.Random.Range(0.6f, 1.2f), 0.2f),
                     UnityEngine.Random.Range(6f, 9f), 2.2f, UnityEngine.Random.Range(8f, 13f),
                     new Color(shade, shade, shade * 1.06f), UnityEngine.Random.Range(0.06f, 0.13f));
        }
        // LOD: past a hundred and ten metres a puff is advanced every third frame, because nothing at
        // that distance moves enough in one frame for the eye to see the difference
        float step = dt;
        for (int i = farSmoke.Count - 1; i >= 0; i--)
        {
            var f = farSmoke[i];
            bool near = Vector3.Distance(f.p, pp) < 110f;
            if (!near && (Time.frameCount % 3) != 0) continue;
            f.t += near ? step : step * 3f;
            if (f.t >= f.life) { farSmoke.RemoveAt(i); continue; }
            f.p += f.v * (near ? step : step * 3f);
            f.v.y += 0.05f * (near ? step : step * 3f);
        }
        for (int i = farSpark.Count - 1; i >= 0; i--)
        {
            var f = farSpark[i];
            f.t += dt;
            if (f.t >= f.life) { farSpark.RemoveAt(i); continue; }
            f.p += f.v * dt;
            f.v.y -= 9.8f * dt * 0.6f;
        }
        FarEnsure();
        FarBuild(farSmokeMesh, farSmoke);
        FarBuild(farSparkMesh, farSpark);
    }

    // A DISTANT BURST HAS DEBRIS. Two sparks thrown off the wall and a puff of dust behind them, in
    // the same two meshes, so a firefight two blocks over costs nothing per round: no new object, no
    // new material, no light.
    // PLAYTEST: new - 2.2 m/s of lateral scatter, 0.35 s of spark, 1.6 s of dust.
    void FarSparkBurst(Vector3 at)
    {
        for (int i = 0; i < 2; i++)
            FarSpawn(farSpark, FarSparkMax, at,
                     new Vector3(UnityEngine.Random.Range(-2.2f, 2.2f), UnityEngine.Random.Range(1f, 3.2f), UnityEngine.Random.Range(-2.2f, 2.2f)),
                     0.35f, 0.35f, 0.05f, new Color(1f, 0.82f, 0.45f), 0.9f);
        FarSpawn(farSmoke, FarSmokeMax, at, new Vector3(0f, 0.5f, 0f), 1.6f, 0.8f, 2.6f,
                 new Color(0.42f, 0.40f, 0.37f), 0.16f);
    }

    // the echo of a shot: one pooled source on the camera, low-passed, played late
    void EchoTick(float dt)
    {
        if (echoT < 0f) return;
        echoT -= dt;
        if (echoT > 0f) return;
        echoT = -1f;
        if (echoC == null) return;
        if (echoSrc == null)
        {
            var go = new GameObject("ShotEcho");
            go.transform.SetParent(cam != null ? cam.transform : transform, false);
            echoSrc = go.AddComponent<AudioSource>();
            echoSrc.playOnAwake = false; echoSrc.spatialBlend = 0f; echoSrc.dopplerLevel = 0f;
            var lp = go.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = 1600f;
        }
        echoSrc.pitch = UnityEngine.Random.Range(0.94f, 1.03f);
        echoSrc.PlayOneShot(echoC, echoV);
    }
    void PlayGunAt(Enemy e, AudioClip c, float vol)
    {
        if (e == null || e.src == null || c == null) return;
        float now = Time.time;
        if (e.src.isPlaying && now - e.gunT < 0.26f) e.src.Stop();
        e.src.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
        e.src.PlayOneShot(c, vol);
        e.gunT = now;
    }
    void PlayUi() { if (Sfx.I != null && Sfx.I.HasClick) Sfx.I.Click(); else if (sUi != null) sUi.PlayOneShot(cUi, 0.8f); }
    void PlayTest(int i)
    {
        if (sFx == null) return;
        if (i == 0) { if (Sfx.I != null && Sfx.I.HasClick) Sfx.I.Click(); else sUi.PlayOneShot(cTone, 0.8f); }
        else if (i == 1) sFx.PlayOneShot(gunC[1], 0.9f);
        else if (i == 2) sUi.PlayOneShot(cMusicTest, 0.9f);
        else if (cCallContact != null) sVoice.PlayOneShot(cCallContact, 0.9f);
        else sVoice.PlayOneShot(cTone, 0.8f);
    }

    // ================================================================ state changes
    void SetState(St s)
    {
        try { SetStateCore(s); }
        catch (Exception ex) { BlackoutDiag.Record("SetState(" + s + ")", ex); }
    }

    void SetStateCore(St s)
    {
        float span = BlackoutDiag.NowMs;
        BlackoutDiag.Step(40, "setState " + s);
        BlackoutDiag.StepLog("setstate " + s + " enter");
        if (s == St.Menu) BlackoutDiag.TraceOn(25f);
        // the first frames of a match are the ones nobody has ever seen a log of: arm the trace
        // again here so a Play pressed late is still written down, and count the frames
        if (s == St.Playing) { BlackoutDiag.TraceOn(40f); playFrames = 0; playTraceLines = 0; }
        state = s;
        // The theme is the same clip everywhere now, so the only thing left to tell it is when the game
        // is actually frozen: the pause screen, and settings opened from the pause screen.
        BlackoutMusic.SetGamePaused(s == St.Paused || (s == St.Settings && settingsFrom == St.Paused));
        if (s != St.Playing && sRun != null) sRun.volume = 0f;
        // IntroVideo is on the running side of this switch on purpose: a paused clock is the one thing
        // that can leave a VideoPlayer sitting on its first frame for the whole clip, and the intro is
        // the first thing he sees. The match has not started yet, so nothing else moves.
        // every screen a player reads runs on a live clock. Only the pause and the end-of-match card
        // stop it, and nothing else in the tree writes Time.timeScale: a hit stop that was still
        // counting when the player left the match used to leave the scale at 0.08 behind a screen
        // that could not put it back.
        hitStopT = 0f;
        Time.timeScale = (s == St.Paused || s == St.Over) ? 0f : 1f;
        // ONE LINE PER STATE CHANGE, WITH THE THREE THINGS THAT DECIDE WHETHER HE CAN PLAY AGAIN: the state
        // itself, the clock, and how many fingers the input layer still thinks are down. He gets stuck in
        // the pause screen, and this is the line that says which of the three was wrong when it happened.
        HLog("STATE " + s + " timeScale " + Time.timeScale.ToString("F2") + " touches " + Input.touchCount
             + " from " + settingsFrom + " paused=" + pausedByUser);
        // ids are built from rect coordinates and two screens can produce the same number: a press
        // that was held across a state change must not belong to a row on the screen it lands on
        pressId = 0; activeSlider = 0;
        if (s == St.Playing) { fireHeld = false; for (int i = 0; i < NBtn; i++) btnFinger[i] = -1; moveFinger = lookFinger = -1; moveVec = Vector2.zero; holdT = 0; }
        BlackoutDiag.Step(41, "setState weapon " + s);
        float spanW = BlackoutDiag.NowMs;
        if (weapon == null)
            BlackoutDiag.FileNote("STARTGUARD setstate " + s + ": no weapon transform yet, the toggle is skipped");
        else
            weapon.gameObject.SetActive(s != St.Splash && s != St.Title && s != St.Menu);
        BlackoutDiag.Span("setstate_weapon", BlackoutDiag.NowMs - spanW);
        BlackoutDiag.Step(42, "setState done " + s);
        BlackoutDiag.StepLog("setstate " + s + " done");
        BlackoutDiag.Span("setstate_" + s, BlackoutDiag.NowMs - span);
    }

    // Leaving a match: put the state back where the front end expects it, and let go of the map.
    // Unity keeps a Resources asset alive until something unloads it, so without this every match a
    // player starts keeps its props, textures and materials in memory for the rest of the session.
    // The unload waits a frame, because the frame that drops the references has to finish first.
    void LeaveMatchToMenu()
    {
        Respawn();
        SetState(St.Menu);
        StartCoroutine(UnloadAssetsSoon());
    }

    System.Collections.IEnumerator UnloadAssetsSoon()
    {
        yield return null;
        // this is the one call in the menu path that can take seconds: it walks every asset in memory
        float span = BlackoutDiag.NowMs;
        yield return Resources.UnloadUnusedAssets();
        BlackoutDiag.Span("unload_assets", BlackoutDiag.NowMs - span);
    }

    // Campaign from the menu: the story picks up where it stopped, on that chapter's map. When the map
    // already is that chapter's map the match starts here; otherwise the scene reloads onto it and the
    // boot after the reload drops straight into play.
    void PlayCampaign()
    {
        matchMode = Mode.Campaign;
        int ch = Campaign.StoredChapter();
        // a chapter whose map is not in this build cannot open: the story starts at the first chapter
        // that has one rather than loading an index that does not exist
        if (ch < 0 || Campaign.MapOf(ch) < 0) ch = Campaign.FirstPlayable;
        int map = Campaign.MapOf(ch);
        if (map < 0 || map == Level.Index) { StartGame(); return; }
        Level.Index = map;
        Campaign.Resume = ch;
        metroSpawns.Clear(); streetSpawns.Clear();
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    // The action a tap runs. Guarded on its own, not only by the draw pass, because a throw here is the
    // difference between "the match started and the phone froze" and "the match never started".
    // A tap that starts a match must not run inside the draw pass: it loads a weapon model, moves the
    // player and changes the state, and anything slow or thrown there happens with a frame half drawn.
    // The row queues it, and the next Update runs it with nothing being rendered.
    System.Action pendingAction;
    // Render the world once into a tiny texture, so the cost of the first draw - shader compilation,
    // texture upload, the render target setup - lands on the press rather than on the first frame the
    // player is looking at. Nothing is read back; the picture goes nowhere.
    void WarmWorldOnce()
    {
        var c = cam != null ? cam.GetComponent<Camera>() : null;
        if (c == null) return;
        var prev = c.targetTexture;
        RenderTexture rt = null;
        try
        {
            rt = RenderTexture.GetTemporary(32, 32, 16);
            c.targetTexture = rt;
            c.Render();
        }
        catch (Exception ex) { BlackoutDiag.Record("warm world", ex); }
        finally
        {
            c.targetTexture = prev;
            if (rt != null) RenderTexture.ReleaseTemporary(rt);
        }
    }

    // ---------------------------------------------------------------- preload
    // Async, so nothing waits: the point is that the bytes are in memory before the frame that needs
    // them. The requests are kept, because an AsyncOperation nothing holds can be collected while it is
    // still loading.
    static readonly List<AsyncOperation> preloadOps = new List<AsyncOperation>();
    void PreloadGuns()
    {
        for (int i = 0; i < GunModel.Length; i++)
        {
            if (string.IsNullOrEmpty(GunModel[i])) continue;
            var op = Resources.LoadAsync<GameObject>("Models/Guns/" + GunModel[i]);
            if (op != null) preloadOps.Add(op);
        }
        var knife = Resources.LoadAsync<GameObject>("Models/Guns/Knife"); if (knife != null) preloadOps.Add(knife);
        var kmat = Resources.LoadAsync<Material>("Models/Guns/Knife_Mat"); if (kmat != null) preloadOps.Add(kmat);
        // The hands and the pistol rig are the two biggest things the match frame can still have to
        // load on the main thread: the TT33 prefab is 108 MB with its textures, and the pistol rig is
        // built on the first frame the pistol is in hand. Loading the bytes here leaves only the
        // Instantiate for that frame.
        AddPreload(Resources.LoadAsync<GameObject>("Hands/AK74M/scene"));
        AddPreload(Resources.LoadAsync<GameObject>("Hands/TT33/TT33_mobile"));
        AddPreload(Resources.LoadAsync<RuntimeAnimatorController>("Hands/AK74M/AK"));
        AddPreload(Resources.LoadAsync<Texture2D>("Hands/AK74M/textures/arms_baseColor"));
        AddPreload(Resources.LoadAsync<Texture2D>("Hands/AK74M/textures/arms_normal"));
    }

    static void AddPreload(AsyncOperation op) { if (op != null) preloadOps.Add(op); }

    // runs after the frame is drawn: with the Update counter it says which side of the frame stopped
    System.Collections.IEnumerator EndOfFrameBeat()
    {
        while (true)
        {
            yield return new WaitForEndOfFrame();
            BlackoutDiag.EndOfFrameBeat();
        }
    }

    // The press on Play, measured end to end: the tap, the frame the match starts on, and the first
    // frame that actually finished after it. Three numbers, so a wait is either the start of the match
    // or the first picture of it, and never both guessed at once.
    float playTapMs = -1f;
    static string playLine = "";
    public static string ProbePlay { get { return playLine; } }

    void StartGame()
    {
        playTapMs = BlackoutDiag.NowMs;
        playLine = "";
        BlackoutDiag.ClearStartFail();
        // The frame the last match started on belongs to that match. Without this, the second match
        // never logs its first Playing frame and the line reads as if the frame never came.
        playFrame0 = -1;
        BlackoutDiag.PlayFrame = -1;
        pendingAction = StartGameNow;
    }

    void StartGameNow()
    {
        try { StartGameCore(); }
        catch (Exception ex)
        {
            // A start that throws used to leave the game sitting on the menu looking fine, with a 44
            // character line as the only sign. Now the whole exception, its stack and the step the
            // start path had reached go to the steps file behind a STARTFAIL line, the panel says it
            // in red, and the state is put back to the menu instead of being left half built.
            BlackoutDiag.StartFailed("StartGame", ex);
            try { SetState(St.Menu); }
            catch (Exception e2) { BlackoutDiag.Record("StartGame back to menu", e2); }
        }
    }

    void StartGameCore()
    {
        BlackoutDiag.BeginWindow("StartGame", 5f);
        BlackoutDiag.Step(10, "startGame enter");
        float span = BlackoutDiag.NowMs;
        float tapToCore = playTapMs > 0f ? span - playTapMs : -1f;
        float fFields = 0f, fCamp = 0f, fResp = 0f, fState = 0f, fWarm = 0f;
        Blackout.Cinematics.CinemaHooks.Reset();   // a match start inherits nothing from the menu
        WaveNumber = 0; WaveTotal = 0; lives = LivesMax; matchKills = 0; matchT = 0f; streak = 0; bestStreak = 0; matchWon = false; objT = 0f; objWaves = 0; stageKills = 0;
        // the building he is defending is the one he starts in front of
        buildingHp = BuildingMaxHp; buildingPos = Level.PlayerStart;
        decisionStage = 0; decisionOpenT = 0f; decisionPick = -1; decisionTag = ""; decisionTitle = "";
        wavePrepT = 0f; waveDelayMul = 1f; waveHpMul = 1f; waveDrainMul = 1f;
        if (matchMode == Mode.District) Debug.Log("DISTRICT: 5 waves, building at " + buildingPos.ToString("F1") + ", " + BuildingMaxHp + " hp, radius " + BuildingRadius + " m");
        fFields = BlackoutDiag.NowMs - span;
        BlackoutDiag.Span("start_fields", fFields);
        // the campaign builds its structure for the map being played; every other mode has none
        BlackoutDiag.Step(11, "fields reset");
        span = BlackoutDiag.NowMs;
        if (InCampaign)
        {
            // the campaign builds its structure for the map being played: a failure in it must not take
            // the whole start down, because the match can run without it
            try
            {
                if (Campaign.Begin(Level.Index))
                {
                    // THE STORY DIRECTOR HAS TO BE TOLD WHICH STAGE IS RUNNING. It loads its stage data and then
                    // sits idle: nothing in the campaign ever started one, so the eighteen stages were read and
                    // never played. The id is chapter * 100 + sub-stage + 1, which is the scheme the stage data
                    // uses: 101 for chapter one's first sub-stage through 603 for chapter six's last.
                    StoryStart(Campaign.Index * 100 + Campaign.StageIndex + 1);
                }
            }
            catch (Exception ex)
            {
                BlackoutDiag.Record("Campaign.Begin", ex);
                BlackoutDiag.FileNote("STARTGUARD campaign begin failed, the match starts without its structure");
            }
        }
        else Campaign.Stop();
        fCamp = BlackoutDiag.NowMs - span;
        BlackoutDiag.Span("start_campaign", fCamp);
        BlackoutDiag.Step(12, "campaign ready");
        span = BlackoutDiag.NowMs;
        Respawn();
        fResp = BlackoutDiag.NowMs - span;
        BlackoutDiag.Span("start_respawn", fResp);
        BlackoutDiag.Step(16, "respawn returned");
        span = BlackoutDiag.NowMs;
        SetState(St.Playing);
        fState = BlackoutDiag.NowMs - span;
        BlackoutDiag.Span("start_setstate", fState);
        BlackoutDiag.Step(19, "startGame done");
        // What the frame he is about to see is made of, in numbers: how many renderers the scene has
        // and how many are on, where the camera sits against the spawn point, and whether the post
        // chain is alive. A blank screen then has a number next to it instead of a guess.
        // A diagnostic that walks every renderer in the city: on a phone that is a scan of thousands
        // of objects on the frame of the press, for a number nobody reads while playing. It runs only
        // with the dev overlay up now.
        if (DevHud) try
        {
            var rs = FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int ron = 0;
            for (int i = 0; i < rs.Length; i++) if (rs[i].enabled && rs[i].gameObject.activeInHierarchy) ron++;
            BlackoutDiag.StepLog("world " + ron + "/" + rs.Length + " rend cam "
                + (cam != null ? cam.position.x.ToString("F1") + "," + cam.position.y.ToString("F1") + "," + cam.position.z.ToString("F1") : "none")
                + " spawn " + Level.PlayerStart.x.ToString("F1") + "," + Level.PlayerStart.y.ToString("F1") + "," + Level.PlayerStart.z.ToString("F1")
                + " ccY " + (cc != null ? cc.transform.position.y.ToString("F1") : "none")
                + " post " + (post == null ? "none" : (post.enabled ? "on" : "OFF")));
        }
        catch (Exception ex) { BlackoutDiag.Record("world audit", ex); }
        // One off-screen render of the world he is about to see, into a texture too small to matter:
        // the shaders this world needs are compiled and its textures bound here, on the frame of the
        // press, while the menu is still the last thing on screen - not on the first frame he is
        // looking at. A slow one is a Play that takes a moment instead of a frozen picture.
        span = BlackoutDiag.NowMs;
        WarmWorldOnce();
        fWarm = BlackoutDiag.NowMs - span;
        BlackoutDiag.Span("warm_world", fWarm);
        StartCoroutine(PlayFirstFrame(tapToCore, fFields, fCamp, fResp, fState, fWarm));
        BlackoutDiag.StepLog("world warmed " + Mathf.RoundToInt(BlackoutDiag.NowMs - span) + "ms");
        BlackoutDiag.StepLog("startGame returned, first frame next");
        groundDbgT = 15f; groundDbgRefresh = 0f;
    }

    // The first frame after the press, measured where it actually lands: at the end of that frame, not
    // at the end of the call that started the match. The gap between the two is the first picture.
    System.Collections.IEnumerator PlayFirstFrame(float tapToCore, float fFields, float fCamp, float fResp, float fState, float fWarm)
    {
        float tEnd = BlackoutDiag.NowMs;
        yield return new WaitForEndOfFrame();
        float tapToFirst = playTapMs > 0f ? BlackoutDiag.NowMs - playTapMs : -1f;
        float firstFrame = tapToFirst - (tEnd - playTapMs);
        playLine = "PLAY " + Mathf.RoundToInt(tapToFirst) + "ms  tap>core " + Mathf.RoundToInt(tapToCore)
                 + "  fields " + Mathf.RoundToInt(fFields) + "  camp " + Mathf.RoundToInt(fCamp)
                 + "  respawn " + Mathf.RoundToInt(fResp) + "  state " + Mathf.RoundToInt(fState)
                 + "  warm " + Mathf.RoundToInt(fWarm) + "  firstframe " + Mathf.RoundToInt(firstFrame);
        Debug.Log(playLine);
        try { BlackoutDiag.FileNote(playLine); } catch (Exception) { }
        playTapMs = -1f;
        // What the warm render did not absorb lands on the frames right after it: the post chain, the
        // render targets and anything still compiling. Two more frames are timed, because a small
        // number here is the only evidence that the 32x32 pass actually covered the scene, and a large
        // one says the warm was the wrong shape.
        float t1 = BlackoutDiag.NowMs;
        yield return null;
        float f2 = BlackoutDiag.NowMs - t1;
        float t2 = BlackoutDiag.NowMs;
        yield return null;
        float f3 = BlackoutDiag.NowMs - t2;
        string next = "PLAYNEXT frame2=" + Mathf.RoundToInt(f2) + "ms frame3=" + Mathf.RoundToInt(f3)
                    + "ms warm=" + Mathf.RoundToInt(fWarm) + "ms";
        Debug.Log(next);
        try { BlackoutDiag.FileNote(next); } catch (Exception) { }
    }

    // bloom and grading: one switch that the video tab drives
    void ApplyPost()
    {
        if (post == null) return;
        // the preset picks the tier of the night stack: low gets none of it, medium and high the
        // middle one, ultra the full one. This is the in-game switch that turns the heavy parts off
        // on a phone that cannot hold them, and the A/B button in the pause menu bypasses it.
        if (NightFX.Active) NightFX.SetTier(FpsSettings.preset == 0 ? 0 : FpsSettings.preset == 1 ? 1 : 2);
        // the lamp posts the map just built get real light, not only an emissive head
        StreetLights.Attach();
        // one grade, not two: when the stack is drawing, the game's own pass is switched off entirely
        // instead of being layered under it, which would double the bloom and crush the shadows
        post.enabled = !NightFX.EffectiveOn;
        post.bloom = FpsSettings.bloom;
        // the night grade is what tints the whole frame crimson; in daylight it is off and the colour
        // is left alone, which is both what he asked for and one full-screen pass cheaper
        post.grade = DayLight ? false : FpsSettings.grade;
        post.brightness = FpsSettings.brightness;
        post.vignette = FpsSettings.vignette ? 0.55f : 0f;
        post.contrast = 1.06f; post.saturation = DayLight ? 1.06f : 1.14f; post.tint = DayLight ? 0.03f : 0.12f;
        // and then the look table has the last word: one place for the grade, the vignette, the bloom
        // level and the fog, one tier per quality preset, one switch that turns all of it off
        Look.SetTierFromPreset(FpsSettings.preset);
        Look.Apply(post);
        var c = cam != null ? cam.GetComponent<Camera>() : null;
        // HDR costs bandwidth; the two lower presets stay in LDR and keep the cheaper path
        if (c != null) c.allowHDR = FpsSettings.preset >= 2;
    }

    // draw distance: the fog closes where the camera stops drawing, so nothing pops in
    void ApplyViewDist()
    {
        RenderSettings.fogEndDistance = FpsSettings.viewDist;
        RenderSettings.fogStartDistance = FpsSettings.viewDist * 0.35f;
        var c = cam != null ? cam.GetComponent<Camera>() : null;
        if (c != null) c.farClipPlane = FpsSettings.viewDist * 1.25f;
    }

    void ResetStats() { holdT = 0; holdWarn = ""; }

    // ================================================================ touch layout
    Vector2 BtnCenter(int b, out float r)
    {
        float W = Screen.width, H = Screen.height, s = FpsSettings.hud;
        // the touch layout is measured from the SHORT side of the screen, not from the height.
        // In landscape those are the same number, so nothing moves there; on a tall screen the old
        // height-based maths drew 2.2x discs and pushed the whole cluster off the right edge.
        float U = Mathf.Min(W, H);
        Vector2 c;
        switch ((Btn)b)
        {
            // the action cluster is pulled in towards the thumb: the whole set now sits inside one
            // thumb arc around the fire button instead of reaching from 0.32 to 0.80 of the screen
            // height, which is what made it feel spread out and slow to reach
            // two rows of three in the bottom right corner, plus the two small ones on the top edge:
            // the whole action set now sits within 0.39 of the screen height from the right edge and
            // below 0.46 of the height, so nothing covers the weapon or the middle of the screen
            case Btn.Fire: r = 0.0845f * U * s; c = new Vector2(W - 0.121f * U, H - 0.280f * U); break;
            case Btn.Aim: r = 0.050f * U * s; c = new Vector2(W - 0.121f * U, H - 0.460f * U); break;
            // the two lean buttons sit under the aim button, in the same thumb column, because leaning is
            // most useful while aimed and the thumb is already there.
            // LEFT is the disc nearer the left edge of the screen and it leans left. The pair was the other
            // way round, so the disc on the left leaned right and the input read as inverted on the phone;
            // what was wrong was the layout, not the lean sign.
            case Btn.LeanL: r = 0.042f * U * s; c = new Vector2(W - 0.390f * U, H - 0.560f * U); break;
            case Btn.LeanR: r = 0.042f * U * s; c = new Vector2(W - 0.280f * U, H - 0.560f * U); break;
            case Btn.Crouch: r = 0.047f * U * s; c = new Vector2(W - 0.280f * U, H - 0.460f * U); break;
            case Btn.Gren: r = 0.045f * U * s; c = new Vector2(W - 0.390f * U, H - 0.460f * U); break;
            case Btn.Reload: r = 0.047f * U * s; c = new Vector2(W - 0.280f * U, H - 0.280f * U); break;
            case Btn.Jump: r = 0.045f * U * s; c = new Vector2(W - 0.390f * U, H - 0.280f * U); break;
            case Btn.Swap: r = 0.040f * U * s; c = new Vector2(W - 0.170f * U, 0.09f * U); break;
            case Btn.Pause: r = 0.040f * U; c = new Vector2(W - 0.065f * U, 0.09f * U); break;
            case Btn.Map: r = 0.040f * U; c = new Vector2(W - 0.265f * U, 0.09f * U); break;   // not drawn: the map opens from the pause menu
            // the door button keeps its place above the action cluster, in the same thumb column as
            // fire and aim: the branch that added it is not in the layout patch, so its spot is set
            // relative to the new cluster rather than at the absolute 0.446 of the height it had
            case Btn.Open: r = 0.050f * U * s; c = new Vector2(W - 0.121f * U, H - 0.640f * U); break;
            default: r = 0.065f * U * s; c = new Vector2(0.37f * W, 0.52f * U); break;   // FireL
        }
        // left handed players get the whole action cluster mirrored, and everyone can nudge it
        if (b != (int)Btn.Pause && b != (int)Btn.Map)
        {
            if (FpsSettings.hudLayout == 1) c.x = W - c.x;
            c.x += FpsSettings.hudOffX * W;
            c.y += FpsSettings.hudOffY * U;
        }
        // nothing may leave the screen: a disc whose centre plus radius is outside the screen is a
        // button he can see and cannot press
        float pad = 0.006f * U;
        c.x = Mathf.Clamp(c.x, r + pad, Mathf.Max(r + pad, W - r - pad));
        c.y = Mathf.Clamp(c.y, r + pad, Mathf.Max(r + pad, H - r - pad));
        return c;
    }

    // the map and the left handed duplicate are not on the hud: the map opens from the pause menu,
    // and one fire disc is enough
    static bool OnHud(int b) { return b != (int)Btn.FireL && b != (int)Btn.Map && !(InCampaign && b == (int)Btn.Swap); }

    // the short label under each disc: the icons alone did not say what a button does
    static readonly string[] BtnName = { "FIRE", "AIM", "JUMP", "CROUCH", "RELOAD", "SWAP", "PAUSE", null, null, "GRENADE", "OPEN" };
    static string BtnLabel(int b) { string n = b >= 0 && b < BtnName.Length ? BtnName[b] : null; return n == null ? null : Loc.L(n); }

    int HitBtn(Vector2 p)
    {
        int best = -1; float bd = 1e9f;
        for (int b = 0; b < NBtn; b++)
        {
            if (!OnHud(b)) continue;
            if ((Btn)b == Btn.Open && focusDoor == null && NearestDowned(2.6f) == null) continue;   // nothing to open, nothing to pick up
            float r; var c = BtnCenter(b, out r);
            float d = (p - c).magnitude;
            if (d <= r * 1.25f && d < bd) { bd = d; best = b; }
        }
        return best;
    }

    // ---------------------------------------------------------------- aim slowdown
    // The crosshair drags on a man it is already over: the view slows while a live enemy sits
    // inside a six degree cone around it, hardest from eight metres in and almost gone by thirty
    // two. This is the half of aim assist a thumb can feel; the shot bend in Fire() is the half it
    // cannot. Nothing here moves the crosshair, so a round still leaves where the player put it.
    float AimSlow()
    {
        if (aimSlowFrame == Time.frameCount) return aimSlow;
        aimSlowFrame = Time.frameCount; aimSlow = 1f;
        // the setting the player already has: aim assist off means no drag either, or the switch
        // would only turn off half of what it names
        if (FpsSettings.autoAim <= 0) return aimSlow;
        if (state != St.Playing || cc == null || cam == null || enemies == null || enemies.Count == 0) return aimSlow;
        Vector3 eye = cam.position, fwd = cam.forward, bestTo = Vector3.zero;
        float bestAng = 6f; bool found = false;
        for (int i = 0; i < enemies.Count; i++)
        {
            var e2 = enemies[i];
            if (e2 == null || e2.hp <= 0f || e2.team == TeamPlayer || !e2.t.gameObject.activeSelf) continue;
            Vector3 to = (e2.t.position + Vector3.up * 1.2f) - eye;
            float dist = to.magnitude;
            if (dist > 60f || dist < 0.4f) continue;
            float ang = Vector3.Angle(fwd, to);
            if (ang >= bestAng) continue;
            bestAng = ang; bestTo = to; found = true;
        }
        if (!found) return aimSlow;
        // a man behind a wall is not a target: one ray, and only once something is already close
        float len = bestTo.magnitude;
        RaycastHit bh;
        if (Physics.Raycast(eye, bestTo / len, out bh, len, NavMask, QueryTriggerInteraction.Ignore))
        {
            var who = EnemyFrom(bh.collider.transform, enemies);
            if (who == null || who.hp <= 0f) return aimSlow;
        }
        // PLAYTEST: 0.45 of the look speed at eight metres and 0.85 at thirty two are first guesses,
        // and the high level drags a little harder than the low one so the setting moves both halves
        float lo = FpsSettings.autoAim >= 2 ? 0.35f : 0.45f, hi = FpsSettings.autoAim >= 2 ? 0.75f : 0.85f;
        float near = Mathf.Lerp(lo, hi, Mathf.InverseLerp(8f, 32f, len));
        // and it lets go at the edge of the cone, so a man walking past the crosshair does not hold
        // the whole view back with him
        aimSlow = Mathf.Lerp(1f, near, Mathf.Clamp01(1f - (bestAng - 3f) / 3f));
        return aimSlow;
    }

    void ApplyLook(Vector2 d)
    {
        float dpi = Screen.dpi > 0 ? Mathf.Clamp(420f / Screen.dpi, 0.5f, 2f) : 1f;
        // THE LOOK SPEED FOLLOWS THE ZOOM. A narrower field of view sweeps more of the screen for the same
        // finger movement, so the input is scaled by tan(fov/2) over tan(hip/2): the same swipe moves the
        // view the same distance on screen at any setting, aimed or not. The player's ADS slider still
        // multiplies on top of it.
        float hipFovS = Mathf.Max(20f, FpsSettings.fov + FeelConfig.FovAdd);
        float camFovS = camComp != null ? camComp.fieldOfView : hipFovS;
        float sensScale = Mathf.Tan(Mathf.Clamp(camFovS, 5f, 120f) * 0.5f * Mathf.Deg2Rad)
                        / Mathf.Tan(hipFovS * 0.5f * Mathf.Deg2Rad);
        float k = FeelConfig.TouchSens * FpsSettings.sens * FpsSettings.touchSens * dpi
                * (1f - (1f - FpsSettings.adsSens) * adsT) * sensScale;
        // PLAYTEST: the view used to move at the same speed whether a man was under the crosshair
        // or empty sky was. Old: yaw += d.x * k; pitch += d.y * k;
        float slow = AimSlow();
        // INVERT VERTICAL LOOK. The switch existed in the settings and nothing read it, so it moved the
        // view the same way in both positions. One factor here, and the row is live.
        float flip = FpsSettings.invertY ? -1f : 1f;
        yaw += d.x * k * slow; pitch += d.y * k * slow * flip;
        lookDelta += d;
    }

    void ReadInput()
    {
        // a story stage can take the controls away without stopping the world: no move, no look, no
        // fire, and the fingers are released so nothing stays held down when it hands them back
        if (StoryControlLock)
        {
            jumpPressed = false; reloadPressed = false; swapPressed = false; pausePressed = false;
            mapPressed = false; grenPressed = false; doorPressed = false;
            lookDelta = Vector2.zero; moveVec = Vector2.zero; fireHeld = false;
            moveFinger = lookFinger = -1;
            return;
        }
        jumpPressed = false; reloadPressed = false; swapPressed = false; pausePressed = false; mapPressed = false; grenPressed = false; lookDelta = Vector2.zero; doorPressed = false;
        float W = Screen.width, H = Screen.height;
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            Vector2 p = ToUi(new Vector2(t.position.x, H - t.position.y));
            if (t.phase == TouchPhase.Began)
            {
                // two corner hotspots, above everything and away from the sticks: the top left turns the
                // readout on and off, the top right walks the three load levels so he can stand still and
                // read three numbers instead of waiting for a build
                // A DRAWN BUTTON WINS OVER THE TWO CORNER HOTSPOTS. The pause disc sits inside the
                // bottom right hotspot, so the hotspot swallowed every pause tap and cycled the load
                // level instead of pausing - the button was drawn, receiving nothing, and the menu it
                // should open never opened. HitBtn runs first and the hotspots only see what missed.
                int b = HitBtn(p);
                if (b < 0 && t.position.y > H * 0.86f && t.position.x < W * 0.18f) { PerfOverlay.On = !PerfOverlay.On; continue; }
                if (b < 0 && t.position.y > H * 0.86f && t.position.x > W * 0.82f) { PerfOverlay.CycleLoad(); ApplyLoadMode(); continue; }
                if (b >= 0 && btnFinger[b] == -1)
                {
                    btnFinger[b] = t.fingerId; btnLast[b] = p;
                    switch ((Btn)b)
                    {
                        case Btn.Jump: jumpPressed = true; break;
                        case Btn.Crouch: crouchToggle = !crouchToggle; if (Sfx.I != null) Sfx.I.Gear(); break;
                        case Btn.Aim: adsTarget = adsTarget > 0.5f ? 0f : 1f; break;
                        case Btn.Reload: reloadPressed = true; break;
                        case Btn.Swap: swapPressed = true; break;
                        case Btn.Pause: pausePressed = true; break;
                        case Btn.Map: mapPressed = true; break;
                        case Btn.Gren: grenPressed = true; break;
                        case Btn.Open: doorPressed = true; break;
                    }
                }
                else if ((FpsSettings.hudLayout == 1 ? p.x > W * 0.58f : p.x < W * 0.42f) && p.y > H * 0.15f && moveFinger == -1) { moveFinger = t.fingerId; moveOrigin = p; moveVec = Vector2.zero; }
                else if (p.x >= W * 0.42f && lookFinger == -1) { lookFinger = t.fingerId; lookLast = p; }
            }
            else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
            {
                if (t.fingerId == moveFinger)
                {
                    float R = Mathf.Min(W, H) * 0.11f; var d = p - moveOrigin;
                    if (d.magnitude > R) { moveOrigin += d.normalized * (d.magnitude - R); d = p - moveOrigin; }
                    var n = d / R; float m = n.magnitude;
                    if (m < 0.05f) moveVec = Vector2.zero;
                    else { float f = Mathf.Pow(Mathf.Clamp01((m - 0.05f) / 0.95f), 1.1f); moveVec = new Vector2(n.x / m * f, -n.y / m * f); }
                }
                else if (t.fingerId == lookFinger) { ApplyLook(p - lookLast); lookLast = p; }
                else
                {
                    for (int b = 0; b < NBtn; b++)
                        if (btnFinger[b] == t.fingerId && (b == (int)Btn.Fire || b == (int)Btn.FireL)) { ApplyLook(p - btnLast[b]); btnLast[b] = p; }
                }
            }
            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                if (t.fingerId == moveFinger) { moveFinger = -1; moveVec = Vector2.zero; }
                if (t.fingerId == lookFinger) lookFinger = -1;
                for (int b = 0; b < NBtn; b++) if (btnFinger[b] == t.fingerId) btnFinger[b] = -1;
            }
        }
        fireHeld = btnFinger[(int)Btn.Fire] >= 0 || btnFinger[(int)Btn.FireL] >= 0;
        // held, not toggled: on a touchscreen a toggle makes the player guess which way it will go
        int leanL = btnFinger[(int)Btn.LeanL], leanR = btnFinger[(int)Btn.LeanR];
        leanTarget = leanL >= 0 && leanR < 0 ? -1f : leanR >= 0 && leanL < 0 ? 1f : 0f;

        // the back button is read before the touch branch: a thumb resting on the stick must not
        // swallow it, or the phone quits the match when the player meant to pause
        if (Input.GetKeyDown(KeyCode.Escape)) pausePressed = true;
        if (Input.touchCount == 0)
        {
            float h = Input.GetAxisRaw("Horizontal"), v = Input.GetAxisRaw("Vertical");
            if (Mathf.Abs(h) + Mathf.Abs(v) > 0) moveVec = new Vector2(h, v).normalized; else if (moveFinger == -1) moveVec = Vector2.zero;
            ApplyLook(new Vector2(Input.GetAxis("Mouse X") * 12f, -Input.GetAxis("Mouse Y") * 12f));
            fireHeld = Input.GetMouseButton(0);
            if (Input.GetKeyDown(KeyCode.Space)) jumpPressed = true;
            if (Input.GetKeyDown(KeyCode.R)) reloadPressed = true;
            if (Input.GetKeyDown(KeyCode.M)) mapPressed = true;
            if (Input.GetKeyDown(KeyCode.C)) { crouchToggle = !crouchToggle; if (Sfx.I != null) Sfx.I.Gear(); }
            if (Input.GetKeyDown(KeyCode.Q)) swapPressed = true;
            if (Input.GetKeyDown(KeyCode.G)) grenPressed = true;
            if (Input.GetKeyDown(KeyCode.E)) doorPressed = true;
            if (Input.GetMouseButtonDown(1)) adsTarget = adsTarget > 0.5f ? 0f : 1f;
        }
        if (capInput)
        {
            moveVec = new Vector2(0f, capForward ? 1f : 0f);
            fireHeld = capFire;
            adsTarget = capAds;
        }
        pitch = Mathf.Clamp(pitch, -85f, 85f);
    }

    // ================================================================ weapon models
    // The right hand's anchor in weapon space. Every gun model is slid until its own pistol grip
    // lands here, so the gun is held at the grip instead of being centred on its bounding box.
    public static readonly Vector3[] GunGripAt = WeaponCatalog.Grips();
    static readonly bool[] TwoHanded = WeaponCatalog.TwoHanded();

    // Where each hand actually closes on each weapon, in weapon space, added to the grip point that
    // FitGun measured from the model.
    //
    // The glove is a palm the size of a palm with the fingers running across it, so the hand has to
    // sit BESIDE the grip, not on it. Centred on the grip point, the palm sphere covered the grip
    // completely and the fingers crossed through the receiver, which is what read as the hand being
    // buried in the gun and the grip looking twisted.
    //
    // Now, against a pistol grip modelled as 3.6 cm wide by 10.5 cm tall by 4.8 cm front to back
    // around the measured grip point, and a receiver box from the grip to the measured handguard
    // point: the right palm sits 5.6 cm out on the right (the side a right hand holds from), 3 cm
    // down so it holds the lower half of the grip, and is pitched 16 degrees forward with 32 degrees
    // of yaw so the fingers come across the front of the grip instead of through its middle.
    // Measured overlap with the rifle: palm 12.9 mm -> 1.8 mm, fingers 19.0 mm -> 4.6 mm, i.e.
    // touching the grip, not inside it. The palm is also flatter front to back (7.6 cm, was 9.2)
    // so the grip is not swallowed by the glove.
    //
    // The knife is the exception. Its handle runs along the blade, so the fist has to be turned 90
    // degrees to close around it, and the handle then sits through the middle of the fist.
    static readonly Vector3[] HandRightAt = WeaponCatalog.HandRightAt();
    static readonly Vector3[] HandRightRot = WeaponCatalog.HandRightRot();
    // left hand offset from the measured handguard point, and the pistol's two-handed wrap
    static readonly Vector3[] HandLeftAt = WeaponCatalog.HandLeftAt();

    Vector3 gripNow = new Vector3(0f, -0.105f, 0.10f), foreNow = new Vector3(0f, -0.06f, 0.34f);

    // Weapon materials are shared with every enemy rifle, so a skin makes a copy instead of
    // recolouring the asset under them.
    // The gun material is rebuilt at run time from the base-colour map alone. The packed metal and
    // normal maps are dropped: a normal map is flat light blue, and if one ends up bound where the
    // colour map should be, the whole gun reads as a light-blue slab. This cannot do that.
    static Material SafeGunMat(string name)
    {
        var tex = Resources.Load<Texture2D>("Models/Guns/" + name + "_Base_Color");
        var sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        if (sh == null) return Resources.Load<Material>("Models/Guns/" + name + "_Mat");
        var m = new Material(sh);
        if (tex != null) { m.SetTexture("_MainTex", tex); m.color = Color.white; }
        else m.color = new Color(0.16f, 0.17f, 0.19f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.35f);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.45f);
        Debug.Log("VIEWMODEL mat " + name + " tex=" + (tex != null) + " shader=" + sh.name);
        return m;
    }

    static Material Tinted(Material src)
    {
        var m = new Material(src);
        var t = Progress.GunTint();
        m.color = new Color(src.color.r * t.r, src.color.g * t.g, src.color.b * t.b);
        return m;
    }

    // The squad wears the skin too. It is blended rather than replaced, so a bright skin still reads
    // as cloth in the dark station instead of glowing.
    static string KindName(int k) { return k == 1 ? "FAST" : k == 2 ? "ARMOUR" : "NORMAL"; }
    static Color TeamTint(int team, int i, int kind = 0)
    {
        var c = (team == TeamPlayer ? MetroTint : StreetTint)[i % 4];
        // the armoured man wears darker kit and the scout lighter, so the three kinds can be told
        // apart at range without a label over his head
        if (kind == 2) c = new Color(c.r * 0.55f, c.g * 0.58f, c.b * 0.62f);
        else if (kind == 1) c = new Color(Mathf.Min(1f, c.r * 1.18f), Mathf.Min(1f, c.g * 1.18f), Mathf.Min(1f, c.b * 1.15f));
        if (team != TeamPlayer) return c;
        // the soldier customization in the front end owns the player's side: the uniform he picks is the
        // one his squad wears, instead of the old points-bought skin tint. The enemies returned above
        // never reach this line, so their colours are untouched.
        var s = LookUniform;
        return new Color(Mathf.Lerp(c.r, s.r * 0.55f, 0.6f), Mathf.Lerp(c.g, s.g * 0.55f, 0.6f), Mathf.Lerp(c.b, s.b * 0.55f, 0.6f));
    }

    // Where the sight sits on each weapon, in the weapon's own space: above the bore and a little
    // forward of the grip. A table because every gun model was built at a different height, and it is
    // the only thing the aim correction needs to know about the model.
    static readonly float[] SightRise = WeaponCatalog.SightRise();
    static readonly float[] SightAhead = WeaponCatalog.SightAhead();
    int sightLogW = -1;

    // ADS: the sight goes to the middle of the screen. The gun is built on the centre line, so it
    // lands near the middle on its own, but "near" is a rifle pointing a degree off the round it
    // fires. This measures where the sight actually is on screen and moves the weapon by exactly the
    // error, so the sight sits on the crosshair whatever the model does. The camera does not move to
    // the weapon: the weapon comes to the eye, and the zoom is the field of view.
    // THE WEAPON TRANSFORM HAS ONE WRITER AND THESE ARE ITS RATES. Exponential smoothing, not dt * k: a
    // frame that took longer than 40 ms used to make dt * 25 clamp to 1, which is no smoothing at all, so
    // a phone that dipped snapped the rifle from pose to pose instead of easing it. A change of frame rate
    // no longer changes how the weapon feels.
    const float WeaponFollow = 25f;   // 1/s: 63% of the way to the target pose in 40 ms
    const float SwayFollow = 10f;
    const float LagFollow = 11f;

    Vector3 CenterSightFix(float ae)
    {
        if (cam == null || weapon == null || curW < 0 || curW >= SightRise.Length || curW == 4) return Vector3.zero;  // 4 is the knife: no sight
        var camc = camComp != null ? camComp : (camComp = cam.GetComponent<Camera>());
        if (camc == null) return Vector3.zero;
        Vector3 sightLocal = gripNow + new Vector3(0f, SightRise[curW], SightAhead[curW]);
        Vector3 vp = camc.WorldToViewportPoint(weapon.TransformPoint(sightLocal));
        if (vp.z <= 0.01f) return Vector3.zero;       // behind the lens: nothing to aim with
        // the sight's distance in front of the lens turns a viewport error into metres on that plane,
        // and the weapon is a child of the camera, so those metres are its own x and y
        float halfTan = Mathf.Tan(camc.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float mPerVpY = 2f * vp.z * halfTan;
        float mPerVpX = mPerVpY * camc.aspect;
        Vector3 fix = new Vector3(-(vp.x - 0.5f) * mPerVpX, -(vp.y - 0.5f) * mPerVpY, 0f) * ae;
        // one line per weapon the first time it settles aimed: it is the distance between where the
        // model's sight actually sits and where the table said, in centimetres. A capture reads it out
        // and the table gets the real number instead of my estimate.
        if (ae > 0.9f && sightLogW != curW)
        {
            sightLogW = curW;
            Debug.Log("SIGHT: w=" + curW + " correction " + (fix.x * 100f).ToString("F1") + " , " + (fix.y * 100f).ToString("F1") + " cm");
        }
        // returned, not applied: the weapon is written once a frame, below, from a target that already
        // includes this. Adding it after the write made the second writer read the first one's result.
        // AND IN THE WEAPON'S OWN UNITS: the error above is in metres on the sight's plane, and this number
        // is added to a local position, which the viewmodel scale divides. Without this the sight would be
        // corrected by a third of the error it was measured to have.
        float ws = weapon.lossyScale.x;
        if (ws < 0.0001f) ws = 1f;
        return fix / ws;
    }

    void BuildWeaponModel(int w)
    {
        // Destroy is deferred to the end of the frame, so the old fill light is still alive while this
        // runs: the "if (vmLight == null)" below would see it, skip the rebuild, and the light would
        // vanish for good the moment the frame ended. It is dropped by hand and forgotten here.
        if (vmLight != null) Destroy(vmLight.gameObject);
        vmLight = null;
        for (int i = weapon.childCount - 1; i >= 0; i--) Destroy(weapon.GetChild(i).gameObject);
        magObj = null; chargeObj = null;
        gripNow = GunGripAt[w];
        foreNow = gripNow + new Vector3(0f, 0.035f, 0.30f);
        Vector3 muz = gripNow + new Vector3(0f, 0.10f, 0.50f);
        bool real = false;
        // THE PACK MODEL COMES FIRST, WHEN THIS WEAPON HAS ONE. It is a .glb in StreamingAssets, loaded on
        // demand; if it is not resident yet the load starts here and the code-built mesh stands in for the
        // frames until it lands, so the hands are never empty. When it does land, WeaponModels.Loaded brings
        // us back here for the weapon in hand.
        var def = (w >= 0 && w < WeaponCatalog.Count) ? WeaponCatalog.All[w] : null;
        if (def != null && !string.IsNullOrEmpty(def.modelKey))
        {
            if (WeaponModels.Ensure(def.modelKey))
            {
                var pg = WeaponModels.Spawn(def.modelKey, weapon);
                if (pg != null)
                {
                    // FitGun puts the measured grip on the grip point and aligns the barrel to the weapon
                    // object, which is what makes the pack's own pivot (grip, receiver, or forward of it on
                    // the RPG) irrelevant. The pack's sockets then give the exact muzzle and handguard.
                    var rig = Models.FitGun(pg, weapon, def.len, gripNow);
                    gripNow = rig.grip; foreNow = rig.fore; muz = rig.muzzle;
                    var mn = WeaponModels.Find(pg.transform, "Socket_Muzzle");
                    if (mn != null) muz = weapon.InverseTransformPoint(mn.position);
                    var hg = WeaponModels.Find(pg.transform, "Socket_Handguard");
                    if (hg != null) foreNow = weapon.InverseTransformPoint(hg.position);
                    if (!Progress.Plain)
                    {
                        var tint = Progress.GunTint();
                        foreach (var r in pg.GetComponentsInChildren<Renderer>())
                        {
                            var arr = r.materials;
                            for (int i = 0; i < arr.Length; i++)
                                if (arr[i] != null && arr[i].HasProperty("_Color"))
                                    arr[i].color = new Color(arr[i].color.r * tint.r, arr[i].color.g * tint.g, arr[i].color.b * tint.b);
                            r.materials = arr;
                        }
                    }
                    real = true;
                    Debug.Log("WEAPON: " + def.id + " drawn from " + def.modelKey + ", grip " + gripNow.ToString("F3") + ", muzzle " + muz.ToString("F3"));
                }
            }
            else if (!WeaponModels.Busy(def.modelKey))
                Debug.LogWarning("WEAPON: " + def.modelKey + " not resident and not loading, code mesh stands in");
        }
        if (!real && w == 4)
        {
            var kpf = Resources.Load<GameObject>("Models/Guns/Knife");
            if (kpf != null)
            {
                var kg = Instantiate(kpf); kg.name = "GunModel";
                foreach (var c in kg.GetComponentsInChildren<Collider>()) Destroy(c);
                var rig = Models.FitGun(kg, weapon, 0.34f, gripNow);
                gripNow = rig.grip; foreNow = rig.fore; muz = rig.muzzle;
                var kmat = Resources.Load<Material>("Models/Guns/Knife_Mat");
                if (kmat != null && !Progress.Plain) kmat = Tinted(kmat);
                if (kmat != null)
                    foreach (var r in kg.GetComponentsInChildren<Renderer>())
                    {
                        var karr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                        for (int i = 0; i < karr.Length; i++) karr[i] = kmat;
                        r.sharedMaterials = karr;
                    }
                real = true;
            }
            else
            {
                var bl = Part(weapon, new Vector3(0f, 0.005f, 0.17f), new Vector3(0.026f, 0.075f, 0.30f));
                bl.localRotation = Quaternion.Euler(0, 0, 0);
                Part(weapon, new Vector3(0f, 0.038f, 0.30f), new Vector3(0.020f, 0.028f, 0.10f));
                Part(weapon, new Vector3(0f, -0.055f, 0.10f), new Vector3(0.030f, 0.020f, 0.16f));
                Part(weapon, new Vector3(0f, 0f, -0.03f), new Vector3(0.052f, 0.085f, 0.022f));
                Part(weapon, new Vector3(0f, -0.005f, -0.13f), new Vector3(0.036f, 0.052f, 0.17f));
                muz = new Vector3(0f, 0.02f, 0.36f);
            }
        }
        else if (!real)
        {
            var pf = Resources.Load<GameObject>("Models/Guns/" + GunModel[w]);
            if (pf != null)
            {
                var g = Instantiate(pf); g.name = "GunModel";
                foreach (var c in g.GetComponentsInChildren<Collider>()) Destroy(c);
                var rig = Models.FitGun(g, weapon, GunLen[w], gripNow);
                gripNow = rig.grip; foreNow = rig.fore; muz = rig.muzzle;
                var gunMat = SafeGunMat(GunModel[w]);
                if (gunMat != null && !Progress.Plain) gunMat = Tinted(gunMat);
                if (gunMat != null)
                    foreach (var r in g.GetComponentsInChildren<Renderer>())
                    {
                        var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                        for (int i = 0; i < arr.Length; i++) arr[i] = gunMat;
                        r.sharedMaterials = arr;
                    }
                // The Makarov pack ships the spare magazine as a separate child that sits beside the
                // pistol once the model is assembled; keep it out of the held weapon.
                if (GunModel[w] == "Makarov")
                    foreach (var r in g.GetComponentsInChildren<Renderer>())
                        if (r.gameObject.name.ToLower().Contains("magazine")) r.enabled = false;
                real = true;
            }
            else if (w == 0)
            {
                Part(weapon, new Vector3(0, 0, 0), new Vector3(0.07f, 0.11f, 0.5f));
                Part(weapon, new Vector3(0, -0.10f, -0.12f), new Vector3(0.06f, 0.16f, 0.09f)).localRotation = Quaternion.Euler(12, 0, 0);
                Part(weapon, new Vector3(0, -0.05f, 0.30f), new Vector3(0.03f, 0.03f, 0.22f));
                Part(weapon, new Vector3(0, 0.07f, 0.05f), new Vector3(0.03f, 0.04f, 0.2f));
                muz = new Vector3(0, -0.05f, 0.45f);
            }
            else
            {
                Part(weapon, new Vector3(0, 0, 0.02f), new Vector3(0.05f, 0.07f, 0.26f));
                Part(weapon, new Vector3(0, -0.09f, -0.06f), new Vector3(0.045f, 0.12f, 0.06f)).localRotation = Quaternion.Euler(14, 0, 0);
                Part(weapon, new Vector3(0, 0.045f, 0.02f), new Vector3(0.02f, 0.015f, 0.2f));
                muz = new Vector3(0, 0.0f, 0.17f);
            }
        }
        muzzle = new GameObject("Muzzle").transform; muzzle.SetParent(weapon, false); muzzle.localPosition = muz;
        // the weapon sits in the darkest corner of the frame, and in a night street it read as a
        // black shape. A short-range fill light rides with the gun: it lifts the metal without
        // touching the level, because its range ends before the wall in front of the player.
        if (vmLight == null && !skVmOwnsFrame)
        {
            var vl = new GameObject("VmLight");
            vl.transform.SetParent(weapon, false);
            vl.transform.localPosition = new Vector3(0.05f, 0.10f, 0.22f);
            vmLight = vl.AddComponent<Light>();
            vmLight.type = LightType.Point;
            vmLight.range = 1.0f;
            vmLight.intensity = 1.15f;
            vmLight.color = new Color(1f, 0.96f, 0.90f);
            vmLight.shadows = LightShadows.None;
            Debug.Log("VIEWMODEL: fill light on the weapon");
        }
        muzzleLight = muzzle.gameObject.AddComponent<Light>();
        muzzleLight.type = LightType.Point;
        muzzleLight.range = w == 4 ? 3f : 9f;
        muzzleLight.intensity = 0f;
        muzzleLight.color = new Color(1f, 0.78f, 0.45f); muzzleLight.shadows = LightShadows.None;
        BuildGunExtras(real);
        BuildFlash();
        // THE SECOND RIFLE CAME BACK BECAUSE THIS METHOD REBUILDS IT. The hide ran once, at attach; every
        // rebuild after that - a weapon switch, and the WeaponModels.Loaded callback that fires when a pack
        // model finishes loading - created fresh enabled renderers, and his frame held the model's rifle and
        // the game's at once. The flag is what the hide sets, so the rebuild respects it.
        if (gameWeaponHidden) HideGameWeapon(true);
    }

    // true while the viewmodel is the ready-made model with its own rifle: the game's weapon keeps its
    // transforms (the muzzle, the attachments, the ammo path read them) and draws nothing
    bool gameWeaponHidden;
    Renderer[] hiddenGun;

    // The array is cached: this runs every frame to keep the weapon off, and GetComponentsInChildren
    // allocates a new array on every call, which is not something to do at 25 fps on his phone. A rebuild
    // passes rescan: true because the old renderers are gone with the old model.
    void HideGameWeapon(bool rescan = false)
    {
        if (weapon == null) return;
        if (hiddenGun == null || rescan) hiddenGun = weapon.GetComponentsInChildren<Renderer>(true);
        int n = 0;
        for (int i = 0; i < hiddenGun.Length; i++)
        {
            var r = hiddenGun[i];
            if (r == null || !r.enabled) continue;
            r.enabled = false; n++;
        }
        if (n > 0) HLog("HANDS: game weapon renderers off again " + n + (rescan ? " (after a rebuild)" : ""));
    }

    Transform magObj, chargeObj;
    // viewmodel feel: the gun trails the camera, gets drawn on swap, ejects brass, and the left
    // hand stays on the handguard instead of floating
    float lagYaw, lagPitch, prevYaw, prevPitch, drawT, idleT;
    class Shell { public Transform t; public Vector3 v; public float life; public float spin; }
    readonly List<Shell> shells = new List<Shell>();
    static readonly float[][] RecoilPat = {
        new[]{ 0.00f, 0.06f, 0.10f, 0.14f, 0.16f, 0.12f, 0.06f, 0.00f, -0.06f, -0.10f, -0.06f, 0.02f },
        new[]{ 0.00f, 0.10f, 0.16f, 0.12f, 0.04f, -0.02f },
        new[]{ 0.00f, 0.04f, 0.07f, 0.09f, 0.10f, 0.08f, 0.05f, 0.01f, -0.03f, -0.05f },
        new[]{ 0.00f, 0.22f, 0.30f, 0.20f, 0.08f, 0.00f },
        new[]{ 0f },
        new[]{ 0.00f, 0.34f, 0.26f, 0.12f, 0.00f, -0.10f },
        new[]{ 0.00f, 0.03f, 0.06f, 0.08f, 0.09f, 0.09f, 0.07f, 0.05f, 0.02f, -0.02f, -0.05f, -0.07f }
    };
    int SlotOf(int w) { return (w >= 0 && w < WeaponCatalog.Count) ? WeaponCatalog.All[w].slot : 0; }

    static float Pat(int w, int i)
    {
        // PLAYTEST: the pattern table has one row per PLAYER SLOT, but the table of weapons is longer
        // than that (the pack's 512 px set is appended after the seven slots), so every weapon past
        // index 6 was reading a flat zero here: nine weapons in the table had no horizontal recoil at
        // all and nobody noticed, because the pattern's own row is what curves the climb. Old value:
        // return 0 for any index without a row. Now it falls back to the weapon's slot.
        if (w < 0) return 0f;
        if (w >= RecoilPat.Length)
        {
            if (w >= WeaponCatalog.Count) return 0f;
            w = WeaponCatalog.All[w].slot;
            if (w < 0 || w >= RecoilPat.Length) return 0f;
        }
        var a = RecoilPat[w];
        return a[((i % a.Length) + a.Length) % a.Length];
    }
    // ---- blood on the ground and the walls ---------------------------------
    // A quad the size of a hand, laid on the surface the round hit and left there: it is what makes a
    // fight leave a mark on the street instead of the street staying clean while men fall in it. One
    // shared material, so forty of them cost one material and one texture; capped by the look table
    // and destroyed oldest-first, so a long fight cannot fill the map with quads.
    Material matBlood;
    class Decal { public Transform t; public float life; }
    readonly List<Decal> decals = new List<Decal>();

    void BloodDecal(Vector3 p, Vector3 n)
    {
        if (!Look.ImpactDecals || FpsSettings.blood <= 0) return;
        if (matBlood == null) matBlood = FxMat("Shaders/Fx", new Color(0.38f, 0.02f, 0.02f, 0.92f), false);
        if (matBlood == null) return;
        var go = new GameObject("BloodDecal");
        go.transform.position = p + n * 0.015f;
        go.transform.rotation = Quaternion.LookRotation(-n) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
        go.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.20f, 0.40f);
        var mf = go.AddComponent<MeshFilter>(); mf.sharedMesh = quadMesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = matBlood;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        decals.Add(new Decal { t = go.transform, life = 24f });
        int cap = Look.Tier >= 2 ? 40 : 20;
        while (decals.Count > cap)
        {
            var old = decals[0]; decals.RemoveAt(0);
            if (old.t != null) Destroy(old.t.gameObject);
        }
    }

    void TickDecals(float dt)
    {
        for (int i = decals.Count - 1; i >= 0; i--)
        {
            var d = decals[i];
            d.life -= dt;
            if (d.t == null || d.life <= 0f) { if (d.t != null) Destroy(d.t.gameObject); decals.RemoveAt(i); }
        }
    }

    void EjectShell(Vector3 from, Vector3 dir)
    {
        // the casings are the first thing a weak phone pays for: a cube, a renderer and a body each,
        // so the look table decides whether they exist at all and how many may be alive
        int cap = Look.CasingCap;
        if (cap <= 0) return;
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var col = go.GetComponent<Collider>(); if (col) Destroy(col);
        go.name = "Shell"; go.transform.SetParent(null, false);
        go.transform.position = from; go.transform.localScale = new Vector3(0.012f, 0.012f, 0.026f);
        var r = go.GetComponent<Renderer>(); r.sharedMaterial = matFx;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var s = new Shell { t = go.transform, life = 2.4f, spin = UnityEngine.Random.Range(280f, 620f) };
        s.v = dir * UnityEngine.Random.Range(1.6f, 2.6f) + cam.right * UnityEngine.Random.Range(0.8f, 1.9f) + Vector3.up * UnityEngine.Random.Range(0.6f, 1.4f);
        shells.Add(s);
        while (shells.Count > cap)
        {
            var old = shells[0]; shells.RemoveAt(0);
            if (old.t != null) Destroy(old.t.gameObject);
        }
    }
    void UpdateShells(float dt)
    {
        for (int i = shells.Count - 1; i >= 0; i--)
        {
            var s = shells[i];
            s.life -= dt;
            if (s.t == null || s.life <= 0f) { if (s.t != null) Destroy(s.t.gameObject); shells.RemoveAt(i); continue; }
            s.v += Vector3.down * 9.8f * dt;
            s.t.position += s.v * dt;
            s.t.Rotate(new Vector3(s.spin, s.spin * 0.6f, 0f) * dt, Space.Self);
        }
        TickDecals(dt);
    }
    // ---- hands
    // Smooth primitives (a sphere palm, capsule fingers and forearm), not boxes, placed on points
    // measured from the gun model itself: the right hand on the pistol grip, the left on the
    // handguard. That is what makes the gun read as held instead of floating in front of the eye.
    Transform MakeGlove(string name, bool mirror)
    {
        float s = mirror ? -1f : 1f;
        var h = new GameObject(name).transform; h.SetParent(cam, false);
        // A near-black glove on a dark gun read as no hand at all, and he asked for the hand to be
        // visible on the grip: tan leather, with a sleeve behind it so an arm comes in from the frame
        // edge the way it does in every shooter.
        var glove = new Material(Shader.Find("Standard")); glove.color = new Color(0.36f, 0.30f, 0.23f);
        glove.SetFloat("_Glossiness", 0.28f); glove.SetFloat("_Metallic", 0.02f);
        var sleeveMat = new Material(Shader.Find("Standard")); sleeveMat.color = new Color(0.17f, 0.19f, 0.16f);
        sleeveMat.SetFloat("_Glossiness", 0.12f); sleeveMat.SetFloat("_Metallic", 0.0f);
        Smooth(h, Vector3.zero, new Vector3(0.080f, 0.104f, 0.076f), glove, PrimitiveType.Sphere);
        for (int i = 0; i < 4; i++)
        {
            var f = Smooth(h, new Vector3(s * -0.030f, 0.050f - i * 0.030f, 0.006f), new Vector3(0.026f, 0.060f, 0.026f), glove, PrimitiveType.Capsule);
            f.localRotation = Quaternion.Euler(0f, 0f, s * 74f);
        }
        var th = Smooth(h, new Vector3(s * 0.030f, 0.052f, -0.012f), new Vector3(0.028f, 0.050f, 0.028f), glove, PrimitiveType.Capsule);
        th.localRotation = Quaternion.Euler(14f, 0f, s * -58f);
        var arm = Smooth(h, new Vector3(s * 0.010f, -0.135f, -0.130f), new Vector3(0.086f, 0.150f, 0.086f), glove, PrimitiveType.Capsule);
        arm.localRotation = Quaternion.Euler(-26f, 0f, s * 5f);
        var sleeve = Smooth(h, new Vector3(s * 0.014f, -0.230f, -0.235f), new Vector3(0.105f, 0.240f, 0.105f), sleeveMat, PrimitiveType.Capsule);
        sleeve.localRotation = Quaternion.Euler(-30f, 0f, s * 4f);
        h.localScale = Vector3.one * 1.18f;
        h.gameObject.SetActive(false);
        return h;
    }

    Transform Smooth(Transform parent, Vector3 lp, Vector3 sc, Material m, PrimitiveType t)
    {
        var g = GameObject.CreatePrimitive(t);
        var c = g.GetComponent<Collider>(); if (c) Destroy(c);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp; g.transform.localScale = sc;
        var r = g.GetComponent<Renderer>(); r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g.transform;
    }

    // ================================================================ first person arms
    // The arms model is a rigged pair of first person arms in Assets/Resources/Models/Arms. It ships
    // with an authored grip pose (finger_gun_idle), so the hand and the fingers are not guessed:
    // that clip is sampled once at startup, and the arm chain is then solved with a two bone IK so
    // the wrist sits on the weapon's measured grip and handguard. The elbow is pushed toward a pole
    // point below the frame, which is what keeps it out of the camera when he turns and aims.
    //
    // Bone names go through a candidate list because the rig can be swapped: this one uses
    // upper_arm / forearm / hand, the fallback naming is bicep / forearm / wrist.
    static readonly string[][] ArmChainR = {
        new[] { "shoulder.R", "shoulder.r", "clavicle_r", "clavicle.R" },
        new[] { "upper_arm.R", "bicep.r", "upperarm_r", "upperarm.R" },
        new[] { "forearm.R", "forearm.r", "lowerarm_r", "lowerarm.R" },
        new[] { "hand.R", "wrist.r", "hand_r", "hand.R" }
    };
    static readonly string[][] ArmChainL = {
        new[] { "shoulder.L", "shoulder.l", "clavicle_l", "clavicle.L" },
        new[] { "upper_arm.L", "bicep.l", "upperarm_l", "upperarm.L" },
        new[] { "forearm.L", "forearm.l", "lowerarm_l", "lowerarm.L" },
        new[] { "hand.L", "wrist.l", "hand_l", "hand.L" }
    };

    // A viewmodel is decoration. It must never be able to take the boot down with it: the template
    // branch below ran outside every guard, and it is the branch that runs on the phone because the
    // fbx sits in Resources. One null clip in the controller's array was enough to stop the game from
    // opening instead of leaving the player with the primitive gloves, so the whole build is wrapped
    // and a failure is recorded where the probe can read it.
    void BuildArms()
    {
        try { BuildArmsInner(); }
        catch (Exception e)
        {
            Debug.LogWarning("ARMS: build failed, the primitive gloves stay: " + e);
            BlackoutDiag.Record("BuildArms", e);
            armsReady = false; armRoot = null; armsAnimator = null;
        }
    }

    void BuildArmsInner()
    {
        if (cam == null) { Debug.LogWarning("ARMS: no camera yet, the primitive gloves stay"); return; }
        // The CC0 template arms come first: they are a modelled, skinned pair of hands with an authored
        // AssaultRifle_Idle animation, so the grip is drawn rather than solved. The clips are wired as an
        // Animator state, which is the part that kept failing when we asked Resources for them.
        var tplPf = Resources.Load<GameObject>("Models/ArmsTpl/Arms");
        if (tplPf != null)
        {
            var tinst = Instantiate(tplPf); tinst.name = "ArmsTpl";
            armRoot = tinst.transform; armRoot.SetParent(cam, false);
            armBaseScale = armRoot.localScale;
            var ac = Resources.Load<RuntimeAnimatorController>("Models/ArmsTpl/ArmsIdle");
            var an = tinst.GetComponentInChildren<Animator>();
            if (an == null) an = tinst.AddComponent<Animator>();
            if (ac != null) { an.runtimeAnimatorController = ac; an.applyRootMotion = false; }
            // The two clip lengths come from the controller, not from the fbx: the clips live inside the
            // model file and Resources does not hand out a model's sub-assets at run time.
            armsAnimator = ac != null ? an : null;
            // animationClips can come back null, or with null entries, when the controller is loaded
            // at run time from a model file: that is the dereference that stopped the boot
            var clips0 = ac != null ? ac.animationClips : null;
            if (clips0 != null) foreach (var c0 in clips0)
            {
                if (c0 == null) continue;
                string n0 = c0.name.ToLower();
                if (n0.Contains("shoot")) shootLen = Mathf.Max(0.08f, c0.length);
                else if (n0.Contains("reload")) reloadLen = Mathf.Max(0.2f, c0.length);
            }
            armsState = "idle"; armsT = 0f;
            if (armsAnimator != null) armsAnimator.Play("idle", 0, 0f);
            Debug.Log("ARMS: states idle/shoot/reload, shoot " + shootLen.ToString("F2") + "s reload " +
                      reloadLen.ToString("F2") + "s, controller " + (ac != null ? ac.name : "none"));
            foreach (var smr0 in tinst.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                smr0.updateWhenOffscreen = true;
                Debug.Log("ARMS: template mesh " + smr0.name + " bounds size " + smr0.bounds.size.ToString("F3")
                    + " center " + smr0.bounds.center.ToString("F3") + " bones " + (smr0.bones == null ? 0 : smr0.bones.Length));
            }
            armsAnim = true; armsReady = true;
            armAnimPos = new Vector3(0.02f, -0.18f, 0.42f); armAnimEul = Vector3.zero; armAnimScale = 1f;
            Debug.Log("ARMS: template arms up, controller " + (ac != null ? ac.name : "none") + ", animator " + (an != null)
                + ", skinned meshes " + tinst.GetComponentsInChildren<SkinnedMeshRenderer>().Length
                + ", renderers " + tinst.GetComponentsInChildren<Renderer>().Length);
            return;
        }
        try
        {
            // the free candidate rig comes first: it is CC0, it has a full finger rig and it is a
            // modelled hand rather than the blocky gloves he rejected. The old rig stays as the
            // fallback so the build never ends up with no arms at all.
            // the PSX rig was built as first person arms: it carries a full finger rig, a texture and
            // the handIK/elbowIK helpers the pose solver needs, so it is tried before the OpenGameArt
            // candidate, which is a bare mesh with no authored pose.
            var psxPf = Resources.Load<GameObject>("Models/Arms/arms_rig");
            var candPf = Resources.Load<GameObject>("Models/ArmsCand/oga_arms");
            bool candidate = psxPf == null && candPf != null;
            var pf = psxPf != null ? psxPf : candPf;
            if (pf == null) { Debug.Log("ARMS: no arms model in Resources, keeping the primitive gloves"); return; }
            var inst = Instantiate(pf); inst.name = "Arms";
            armRoot = inst.transform; armRoot.SetParent(cam, false);
            armBaseScale = armRoot.localScale;
            // an imported model can carry its own Animator, which would fight the pose set by hand
            foreach (var an0 in inst.GetComponentsInChildren<Animator>()) an0.enabled = false;
            armClavR = FindBoneAny(armRoot, ArmChainR[0]); armBicepR = FindBoneAny(armRoot, ArmChainR[1]);
            armForeR = FindBoneAny(armRoot, ArmChainR[2]); armWristR = FindBoneAny(armRoot, ArmChainR[3]);
            armClavL = FindBoneAny(armRoot, ArmChainL[0]); armBicepL = FindBoneAny(armRoot, ArmChainL[1]);
            armForeL = FindBoneAny(armRoot, ArmChainL[2]); armWristL = FindBoneAny(armRoot, ArmChainL[3]);
            if (armClavR == null || armBicepR == null || armForeR == null || armWristR == null
                || armClavL == null || armBicepL == null || armForeL == null || armWristL == null)
            {
                Debug.Log("ARMS: the rig is missing arm bones, keeping the primitive gloves");
                Destroy(inst); armRoot = null; return;
            }
            // the authored grip pose: fingers curled on a weapon, sampled once. The takes live inside
            // the model file, and asking Resources for the folder came back with none of them, so the
            // arms sat in bind pose with the hands nowhere near the weapon: the floating rifle he
            // called out. Ask for the model's own sub-assets as well as the folder.
            var allClips = new System.Collections.Generic.List<AnimationClip>(Resources.LoadAll<AnimationClip>("Models/Arms"));
            allClips.AddRange(Resources.LoadAll<AnimationClip>("Models/Arms/clips"));
            if (allClips.Count == 0)
                allClips.AddRange(Resources.LoadAll<AnimationClip>("Models/Arms/arms_rig"));
            AnimationClip grip = null;
            foreach (var c in allClips) if (c.name.ToLower().Contains("finger_gun_idle")) { grip = c; break; }
            if (grip == null) foreach (var c in allClips) if (c.name.ToLower().Contains("grab")) { grip = c; break; }
            if (grip == null)
            {
                // the takes live inside the fbx and cannot be reached through Resources at runtime, so
                // the fingers are curled by hand and the wrist is still solved onto the weapon's own
                // grip point. That is a real hand on the weapon even with no clip to sample.
                Debug.Log("ARMS: no reachable grip clip in " + allClips.Count + " clips, posing the fingers by hand");
            }
            if (grip != null)
            {
                try { grip.SampleAnimation(inst, 0f); armHandAuthored = true; }
                catch (Exception e) { Debug.LogWarning("ARMS: grip pose: " + e.Message); }
            }
            var tex = Resources.Load<Texture2D>("Models/Arms/arms_01");
            var sh = Shader.Find("Standard"); if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var m = new Material(sh);
            if (tex != null) { m.SetTexture("_MainTex", tex); m.color = Color.white; }
            else m.color = new Color(0.80f, 0.66f, 0.55f);
            m.SetFloat("_Glossiness", 0.20f); m.SetFloat("_Metallic", 0.0f);
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // the rest pose has the arms spread, so once they are posed the skinned bounds are no
            // longer where the mesh is: keep it drawn even when the game thinks it is off screen
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;
            CollectFingers(armWristR, fingersR, fingerRestR);
            CollectFingers(armWristL, fingersL, fingerRestL);
            if (!armHandAuthored) CurlFingers();
            armsReady = true;
            float rawReach = Vector3.Distance(armBicepR.position, armForeR.position) + Vector3.Distance(armForeR.position, armWristR.position);
            try
            {
                var sb = new System.Text.StringBuilder();
                DumpTree(armRoot, 0, sb);
                Debug.Log("ARMDUMP " + sb.ToString());
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>())
                    Debug.Log("ARMBOUNDS " + smr.name + " on=" + smr.enabled + " size=" + smr.bounds.size.ToString("F3")
                        + " center=" + smr.bounds.center.ToString("F3") + " bones=" + (smr.bones == null ? 0 : smr.bones.Length)
                        + " root=" + (smr.rootBone != null ? smr.rootBone.name : "none"));
                Debug.Log("ARMPOS cam=" + cam.position.ToString("F3") + " wristR=" + armWristR.position.ToString("F3")
                    + " bicepR=" + armBicepR.position.ToString("F3") + " root=" + armRoot.position.ToString("F3"));
            }
            catch (Exception e) { Debug.LogWarning("ARMDUMP: " + e.Message); }
            Debug.Log("ARMS: rig up, " + allClips.Count + " clips, grip pose " + (grip != null ? grip.name : "none") + ", fingers "
                + fingersR.Count + " right / " + fingersL.Count + " left, reach " + (rawReach * armScale).ToString("F3") + " m");
        }
        catch (Exception e) { Debug.LogWarning("ARMS: " + e.Message); armsReady = false; armRoot = null; }
    }

    static void DumpTree(Transform t, int d, System.Text.StringBuilder sb)
    {
        if (d > 5) return;
        sb.Append(d).Append(':').Append(t.name).Append(' ');
        for (int i = 0; i < t.childCount; i++) DumpTree(t.GetChild(i), d + 1, sb);
    }

    static Transform FindBone(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            var r = FindBone(t.GetChild(i), name);
            if (r != null) return r;
        }
        return null;
    }

    static Transform FindBoneAny(Transform t, string[] names)
    {
        foreach (var n in names) { var r = FindBone(t, n); if (r != null) return r; }
        return null;
    }

    // every finger bone hangs off the hand, three joints per finger
    static void CollectFingers(Transform wrist, List<Transform> outList, List<Quaternion> rest)
    {
        outList.Clear(); rest.Clear();
        var stack = new List<Transform>();
        for (int i = 0; i < wrist.childCount; i++) stack.Add(wrist.GetChild(i));
        while (stack.Count > 0)
        {
            var t = stack[stack.Count - 1]; stack.RemoveAt(stack.Count - 1);
            string n = t.name;
            string nl = n.ToLowerInvariant();
            // the PSX rig names its digits finger.R.01 / thumb.L.02, so a plain prefix test found none
            // of them and the hand came up with no fingers at all. Match on the word, not the prefix.
            bool isFinger = nl.StartsWith("finger") || nl.StartsWith("f_") || nl.StartsWith("thumb")
                || nl.Contains("index") || nl.Contains("middle") || nl.Contains("ring") || nl.Contains("pinky")
                || nl.Contains("digits") || nl.Contains("pinky");
            if (!isFinger) continue;
            outList.Add(t); rest.Add(t.localRotation);
            for (int i = 0; i < t.childCount; i++) stack.Add(t.GetChild(i));
        }
    }

    void CurlFingers()
    {
        for (int i = 0; i < fingersR.Count; i++) CurlOne(fingersR[i], fingerRestR[i], armCurlSignR);
        for (int i = 0; i < fingersL.Count; i++) CurlOne(fingersL[i], fingerRestL[i], armCurlSignL);
    }

    // Fallback only, for a rig without an authored grip pose: the fingers close from the rest pose
    // joint by joint, the first joint taking the most, which is what makes a fist read as gripping.
    void CurlOne(Transform b, Quaternion rest, float sign)
    {
        string n = b.name;
        float a;
        bool thumb = n.ToLower().Contains("thumb");
        bool first = n.Contains("1") || n.Contains(".01");
        bool second = n.Contains("2") || n.Contains(".02");
        if (thumb) a = first ? 16f : (second ? 30f : 22f);
        else a = first ? 52f : (second ? 66f : 38f);
        a *= armCurl * sign;
        b.localRotation = armCurlAxis == 0 ? rest * Quaternion.Euler(a, 0f, 0f) : rest * Quaternion.Euler(0f, 0f, a);
    }

    // capture only: park the model in front of the camera at a fixed offset, with no IK and no
    // pose, so a render shows what the mesh itself looks like and whether it draws at all
    public void CapArmsRaw(int mode)
    {
        if (mode < 0) { armRaw = false; return; }
        if (armRoot == null) return;
        armRaw = true;
        armRoot.localScale = armBaseScale * (mode == 1 ? 1f : 0.45f);
        armRoot.localPosition = new Vector3(0f, -0.22f, 0.62f);
        armRoot.localRotation = Quaternion.identity;
        Debug.Log("ARMSRAW mode " + mode + " pos " + armRoot.position.ToString("F3"));
    }

    // capture only: one grip per call so a single build can photograph every state of the rig
    public void CapHandsBias(int v)
    {
        if (handsRig == null) { HLog("HANDS: bias asked for with no rig"); return; }
        // scale 0.50 won the size question, so these four carry that size and change only the angle: the
        // arms clip holds the rifle tilted up and to the right in our camera
        float[] sc = { 0.50f, 0.50f, 0.50f, 0.50f };
        Vector3[] eu = {
            new Vector3(0f, 0f, 0f),
            new Vector3(25f, -25f, 0f),
            new Vector3(35f, -45f, 0f),
            new Vector3(20f, -60f, 0f),
        };
        Vector3 p = new Vector3(0.14f, -0.18f, 0.42f);
        int i = Mathf.Clamp(v, 0, 3);
        handsRig.SetBias(p, sc[i], eu[i]);
    }

    // capture only: the size question, so one build answers it instead of one build per guess
    public void CapHandsSize(int v)
    {
        if (handsRig == null) { HLog("HANDS: size asked for with no rig"); return; }
        float[] sc = { 0.35f, 0.28f, 0.50f };
        Vector3[] p = {
            new Vector3(0.14f, -0.18f, 0.42f),
            new Vector3(0.14f, -0.18f, 0.42f),
            new Vector3(0.16f, -0.20f, 0.62f),
        };
        int i = Mathf.Clamp(v, 0, 2);
        handsRig.SetBias(p[i], sc[i], Vector3.zero);
        HLog("HANDS: size " + sc[i].ToString("F2") + " offset " + p[i].ToString("F2"));
    }

    public void CapHandsGrip(int g)
    {
        // a grenade or an empty hand is not holding the rifle, so the rifle leaves the frame for those
        // two poses only; the hand rig hangs off the camera, so hiding the weapon does not hide the hands
        if (weapon != null) weapon.gameObject.SetActive(g != 3 && g != 4);
        // the old template arms are a separate object under the camera and the capture pass can wake them
        // up again, so they are put away here or they draw over the rig
        if (armRoot != null) armRoot.gameObject.SetActive(false);
        if (handR != null) handR.gameObject.SetActive(false);
        if (handL != null) handL.gameObject.SetActive(false);
        if (handsRig != null) handsRig.gameObject.SetActive(true);
        handsGripOverride = g;
        if (handsRig != null) handsRig.SetGrip((HandsRig.Grip)Mathf.Clamp(g, 0, 4));
        HLog("HANDS: capture grip " + g + " rig " + (handsRig != null ? "yes" : "NO") + " ready " + (handsRig != null && handsRig.Ready));
    }

    public bool CapHandsReady { get { return handsRig != null && handsRig.Ready; } }

    void PoseArms(float dt)
    {
        if (armRoot == null) return;
        if (armsAnim)
        {
            armRoot.localScale = armBaseScale * armAnimScale;
            armRoot.localPosition = armAnimPos;
            armRoot.localRotation = Quaternion.Euler(armAnimEul);
            return;
        }
        if (armRaw) return;
        armRoot.localScale = armBaseScale * armScale;
        armRoot.position = cam.position;
        armRoot.rotation = cam.rotation;
        AimBone(armClavR, armBicepR, cam.TransformPoint(armBicepCamR));
        AimBone(armClavL, armBicepL, cam.TransformPoint(armBicepCamL));
        Vector3 tR = weapon.TransformPoint(gripNow + armWristOffR);
        Quaternion hR = weapon.rotation * Quaternion.LookRotation(Vector3.left, Vector3.forward) * Quaternion.Euler(armHandEulR);
        Quaternion hL = weapon.rotation * Quaternion.LookRotation(Vector3.up, Vector3.right) * Quaternion.Euler(armHandEulL);
        SolveArm(armBicepR, armForeR, armWristR, tR, cam.TransformPoint(armPoleCamR), hR, !armHandAuthored);
        if (TwoHanded[curW])
        {
            // the pistol is held in both hands on the grip; every long gun puts the left hand on the
            // handguard point measured from the model itself
            Vector3 tL = curW == 1
                ? weapon.TransformPoint(gripNow + armWristOffL + new Vector3(-0.030f, -0.030f, 0.020f))
                : weapon.TransformPoint(foreNow + armWristOffL);
            SolveArm(armBicepL, armForeL, armWristL, tL, cam.TransformPoint(armPoleCamL), hL, !armHandAuthored);
        }
        else
        {
            // knife: one hand only, so the support arm is aimed down out of the frame instead of
            // being left standing in the middle of the view
            SolveArm(armBicepL, armForeL, armWristL, cam.TransformPoint(new Vector3(-0.34f, -0.62f, 0.10f)), cam.TransformPoint(armPoleCamL), cam.rotation, false);
        }
    }

    static void AimBone(Transform bone, Transform child, Vector3 target)
    {
        Vector3 cur = child.position - bone.position;
        Vector3 want = target - bone.position;
        if (cur.sqrMagnitude < 1e-8f || want.sqrMagnitude < 1e-8f) return;
        bone.rotation = Quaternion.FromToRotation(cur, want) * bone.rotation;
    }

    // two bone IK: the elbow angle comes from the law of cosines, the elbow is pushed toward the
    // pole point, then each bone is aimed in turn so the wrist lands on the target
    static void SolveArm(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 pole, Quaternion handRot, bool setHand)
    {
        Vector3 S = upper.position;
        float L1 = Vector3.Distance(upper.position, lower.position);
        float L2 = Vector3.Distance(lower.position, hand.position);
        if (L1 < 1e-5f || L2 < 1e-5f) return;
        Vector3 toT = target - S;
        float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(L1 - L2) + 1e-4f, L1 + L2 - 1e-4f);
        Vector3 dir = toT.sqrMagnitude > 1e-8f ? toT.normalized : upper.forward;
        float cos = Mathf.Clamp((L1 * L1 + d * d - L2 * L2) / (2f * L1 * d), -1f, 1f);
        float sin = Mathf.Sqrt(Mathf.Max(0f, 1f - cos * cos));
        Vector3 pv = pole - S;
        pv -= dir * Vector3.Dot(pv, dir);
        if (pv.sqrMagnitude < 1e-6f) pv = Vector3.Cross(dir, Vector3.right);
        pv.Normalize();
        Vector3 elbow = S + dir * (L1 * cos) + pv * (L1 * sin);
        AimBone(upper, lower, elbow);
        AimBone(lower, hand, S + dir * d);
        // with an authored grip pose the wrist angle comes from that pose; overriding it here is
        // only for a rig without one
        if (setHand) hand.rotation = handRot;
    }

    // Capture only: one hand pose per call, so a single render pass can compare them side by side.
    public void CapArms(int v)
    {
        armHandEulR = Vector3.zero; armHandEulL = Vector3.zero;
        armCurl = 1f; armCurlAxis = 0; armCurlSignR = 1f; armCurlSignL = -1f;
        armScale = 1f;
        switch (v)
        {
            case 1: armBicepCamR = new Vector3(0.13f, -0.26f, 0.10f); break;
            case 2: armBicepCamL = new Vector3(-0.10f, -0.26f, 0.34f); break;
            case 3: armBicepCamR = new Vector3(0.16f, -0.30f, 0.06f); armBicepCamL = new Vector3(-0.12f, -0.28f, 0.30f); break;
            case 4: armScale = 1.15f; break;
            case 5: armScale = 0.9f; break;
            case 6: armPoleCamR = new Vector3(0.55f, -0.75f, -0.30f); armPoleCamL = new Vector3(-0.55f, -0.70f, -0.26f); break;
            case 7: armHandEulR = new Vector3(0f, 90f, 0f); armHandEulL = new Vector3(0f, 90f, 0f); break;
            case 8: armHandEulR = new Vector3(0f, -90f, 0f); armHandEulL = new Vector3(0f, -90f, 0f); break;
            case 9: armHandEulR = new Vector3(90f, 0f, 0f); armHandEulL = new Vector3(90f, 0f, 0f); break;
        }
        CurlFingers();
    }
    public bool CapArmsReady { get { return armsReady; } }

    // capture only: one placement for the template arms per call, so a single render pass shows which
    // offset actually puts the hands on the weapon
    public void CapArmsAnim(int v)
    {
        armAnimPos = new Vector3(0.02f, -0.18f, 0.42f); armAnimEul = Vector3.zero; armAnimScale = 1f;
        switch (v)
        {
            case 1: armAnimPos = new Vector3(0.06f, -0.22f, 0.50f); break;
            case 2: armAnimPos = new Vector3(-0.02f, -0.16f, 0.36f); break;
            case 3: armAnimEul = new Vector3(0f, -12f, 0f); break;
            case 4: armAnimScale = 1.25f; break;
            case 5: armAnimScale = 0.8f; break;
            case 6: armAnimEul = new Vector3(-8f, 0f, 0f); armAnimPos = new Vector3(0.02f, -0.20f, 0.46f); break;
            // the model may be authored in centimetres or in metres; these two settle which
            case 7: armAnimScale = 0.01f; break;
            case 8: armAnimScale = 100f; break;
        }
    }

    // The weapon and the arms are children of the camera, so they are drawn with the world's field of
    // view: the view narrowing from 65 degrees to 46 when aiming magnified the rifle by 1.4, and a
    // scoped 28 degree view magnified it by 2.3, which is a rifle across the whole frame. Real shooters
    // draw the viewmodel with its own fixed field of view so the zoom never touches it. This is that,
    // as a scale for the rig: tan(fov/2) / tan(base/2), so the weapon keeps the size on screen it has
    // when the view is not zoomed. The distance is left to Place(), which puts the sights where they
    // belong; the two together are what "the gun does not change size when you aim" means.
    float ViewmodelK()
    {
        var c = camComp != null ? camComp : (cam != null ? camComp = cam.GetComponent<Camera>() : null);
        if (c == null) return 1f;
        float baseFov = Mathf.Max(20f, FpsSettings.fov + FeelConfig.FovAdd);
        float k = Mathf.Tan(Mathf.Clamp(c.fieldOfView, 5f, 120f) * 0.5f * Mathf.Deg2Rad)
                / Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad);
        return Mathf.Clamp(k, 0.2f, 1.3f);
    }

    // THE MEASUREMENT THE PLAYER ASKED FOR, IN PIXELS. Hip, sights and mid-reload are each sampled where
    // that state is unambiguous, and each keeps its last value so a screenshot at any moment carries all
    // three. Nothing here changes what is drawn: it reads the projection and writes numbers.
    void SampleVmPx(float ae, float rp01)
    {
        if (handsRig == null || !handsRig.Ready) return;
        float w, h;
        if (!handsRig.PxSize(out w, out h)) return;
        float ax = handsRig.AxisPx();
        if (ae <= 0.05f && rp01 < 0f && sprintT < 0.2f)
        { pxHip = new Vector2(w, h); pxHipOk = true; pxAxisHip = ax; }
        else if (ae >= 0.90f && rp01 < 0f)
        { pxAds = new Vector2(w, h); pxAdsOk = true; pxAxisAds = ax; }
        else if (rp01 >= 0.30f && rp01 <= 0.70f)
        { pxMid = new Vector2(w, h); pxMidOk = true; pxAxisMid = ax; }
        if (!pxHipOk || !pxAdsOk || !pxMidOk) return;
        int sig = Mathf.RoundToInt(pxAds.x) * 7919 + Mathf.RoundToInt(pxMid.x) * 104729 + Mathf.RoundToInt(pxHip.y);
        if (sig == pxLogSig) return;
        pxLogSig = sig;
        BlackoutDiag.StepLog(VmPxLine() + " ax " + F0(pxAxisHip) + "/" + F0(pxAxisAds) + "/" + F0(pxAxisMid));
    }
    // Which rig a renderer belongs to, in one word. Both the overlay and the steps file label their audit
    // lines with it, so a line read off a screenshot and a line read off the file mean the same thing.
    string AuditTag(Renderer r)
    {
        if (r == null) return "?";
        if (handsRig != null && r.transform.IsChildOf(handsRig.transform)) return "RIG";
        if (armRoot != null && r.transform.IsChildOf(armRoot)) return "OLDARM";
        if (handR != null && r.transform.IsChildOf(handR)) return "GLOVE";
        if (handL != null && r.transform.IsChildOf(handL)) return "GLOVE";
        if (tt33 != null && r.transform.IsChildOf(tt33.transform)) return "TT";
        if (weapon != null && r.transform.IsChildOf(weapon)) return "WPN";
        return "CAM";
    }

    // THE COMPLETE AUDIT, IN THE STEPS FILE. The overlay shows the first nine so they can be read off a
    // screenshot; this writes every one of them, so the answer to "which renderer is the white one" is in
    // the log after the match even if the line was below the fold on the phone.
    void LogFrameAudit()
    {
        if (cam == null) return;
        var rs = cam.GetComponentsInChildren<Renderer>(true);
        BlackoutDiag.FileNote("AUDIT frame " + rs.Length + " rend, rig " + (handsRig != null && handsRig.Ready ? 1 : 0)
            + " inUse " + (rigInUse ? 1 : 0) + " oldArms " + (armRoot != null && armRoot.gameObject.activeSelf ? 1 : 0)
            + " curW " + curW + " owner " + (rigInUse ? "rig" : armsReady ? "oldarms" : "gloves"));
        for (int i = 0; i < rs.Length; i++)
        {
            var r = rs[i];
            if (r == null) continue;
            BlackoutDiag.FileNote(HandsRig.Audit(r, AuditTag(r)));
        }
    }
    static string F0(float v) { return v < 0f ? "-" : v.ToString("F0"); }
    static string Px(Vector2 v) { return Mathf.RoundToInt(v.x) + "x" + Mathf.RoundToInt(v.y); }
    // the overlay line: the three sizes, how much bigger the sights are than the hip in percent, and the
    // barrel-to-receiver length as the same three moments. The screen size is on it because the same
    // weapon is a different number of pixels on a different phone, and the ratio is what must not move.
    public string VmPxLine()
    {
        string s = "PXS hip " + (pxHipOk ? Px(pxHip) : "-")
                 + " ads " + (pxAdsOk ? Px(pxAds) : "-")
                 + " mid " + (pxMidOk ? Px(pxMid) : "-");
        if (pxHipOk && pxAdsOk && pxHip.x > 1f)
        {
            int g = Mathf.RoundToInt((pxAds.x - pxHip.x) / pxHip.x * 100f);
            s += " grow " + (g >= 0 ? "+" : "") + g + "%";
        }
        s += " scr " + Screen.width + "x" + Screen.height;
        return s;
    }

    void HandHold(float dt, float ae)
    {
        // The authored hands and rifle are right for the AK only. Every other weapon is the game's own mesh,
        // and the hands that hold it have to move with it, so they are the old arms that follow the weapon
        // object; the rig is switched off for them instead of holding an AK that is not there.
        bool rigOk = handsRig != null && handsRig.Ready;
        // (the old arms no longer decide anything here: the rig holds every weapon, and it is only the
        // pistol package - when the build carries it - that takes the frame away from it)
        // the reload progress, needed by both rigs, so it is computed once before either of them runs
        float rp01 = (reloadT > 0f && reloadTotal > 0.01f) ? 1f - reloadT / reloadTotal : -1f;
        // The pistol owns the frame whenever it is in hand, and its rig is attached BEFORE the decision
        // below. The other way round the pistol code could only be reached by switching the rifle rig on
        // first, so the two fought over SetActive every frame; and when Attach failed the rifle rig was
        // left holding an AK beside the pistol. If the package does not load, tt33 stays null and the
        // rifle rig is the fallback rather than an empty frame.
        bool tt = curW == 1;
        if (tt && (tt33 == null || !tt33.Ready)) tt33 = Tt33Rig.Attach(cam, cam, LookUniform);
        // The pistol package has to be READY before the fallback weapon goes off, not merely requested.
        // Hiding the game's own pistol because the slot says "pistol" is how a frame ends up with a pair of
        // hands and nothing in them: the TT-33 is the only thing that can draw the pistol once the
        // fallback is off, so it is the TT-33's readiness that decides, not the weapon index.
        bool ttReady = tt && tt33 != null && tt33.Ready;
        // THE RIG CARRIES EVERY WEAPON NOW. It used to own the frame only for the AK, because the arms and
        // the AK were one model and there was nothing else the hands could close on; the pistol package is
        // the only slot that still has its own arms of its own, so it keeps them when it is in the build.
        bool useRig = rigOk && (curW != 1 || tt33 == null);
        rigInUse = useRig;
        // THE RIG IN THE FRAME IS FPArmsRig, AND IT TAKES ITS DRIVE HERE. Everything below this point in
        // HandHold belongs to the old HandsRig - the socket hold, the support solve, the pose table - and it
        // is all guarded by useRig, which is false now that the old rig is not built. The aim and the shot's
        // kick still have to reach the viewmodel, so they are handed over before that block runs.
        if (acrVm != null && acrVm.Ready) acrVm.SetAim01(ae);
        if (packVm != null && packVm.Ready) packVm.SetAim01(ae);
        if (fpArms != null)
        {
            fpArms.SetAim01(ae);
            if (handsRig != null && handsRig.KickAmount > 0f) { fpArms.AddKick(handsRig.KickAmount); handsRig.KickAmount = 0f; }
        }
        // One line, once per change, saying which rig owns the frame and whether either of them has
        // anything switched on. The hands and the gun have now gone missing twice with nothing in
        // any log that said which of the two was supposed to be drawing.
        {
            int sig = (rigOk ? 1 : 0) | (rigInUse ? 2 : 0) | (state == St.Playing ? 4 : 0);
            if (sig != rigLogSig)
            {
                rigLogSig = sig;
                int onRend = 0;
                if (cam != null)
                {
                    var rs = cam.GetComponentsInChildren<Renderer>(true);
                    for (int i = 0; i < rs.Length; i++) if (rs[i].enabled && rs[i].gameObject.activeInHierarchy) onRend++;
                }
                BlackoutDiag.StepLog("rig ok" + (rigOk ? 1 : 0) + " use" + (rigInUse ? 1 : 0)
                    + " ready" + (handsRig != null && handsRig.Ready ? 1 : 0)
                    + " arms" + (armRoot != null && armRoot.gameObject.activeSelf ? 1 : 0)
                    + " gun" + (weapon != null && weapon.gameObject.activeSelf ? 1 : 0)
                    + " inv" + (handsRig != null && handsRig.InView ? 1 : 0)
                    + " rz" + (handsRig != null ? handsRig.ReceiverZ.ToString("F2") : "na")
                    + " rend" + onRend);
                // the whole frame, per renderer, at the moment the rig takes over: this is the pass that
                // names the white hand, and it runs once per change of owner rather than every frame
                LogFrameAudit();
            }
        }
        if (rigOk)
        {
            if (handsRig.gameObject.activeSelf != useRig) handsRig.gameObject.SetActive(useRig);
            if (armRoot != null && armRoot.gameObject.activeSelf == useRig) armRoot.gameObject.SetActive(!useRig);
            // UNLESS THE MODEL'S OWN RIFLE IS THE WEAPON. This restore was written when the game's rifle had
            // to come back whenever the rig stepped aside; with the ready-made model holding its own rifle,
            // bringing the game's back is a second gun in the frame, which is exactly what he saw.
            if (!useRig && modelRifleOn && !gameWeaponHidden)
            {
                modelRifleOn = false;
                if (wpnRend != null) for (int i = 0; i < wpnRend.Length; i++) if (wpnRend[i] != null) wpnRend[i].enabled = true;
            }
        }
        // Nothing may leave the game's own rifle hidden. The restore inside the rigOk block above only
        // runs while the rig is Ready; if the rig is destroyed or rebuilt mid-match (respawn, loadout
        // change) that block never runs and the renderers stay off, which is a player with no weapon
        // and no hands in frame. So the restore lives here, outside every condition.
        if (!useRig && modelRifleOn && !gameWeaponHidden)
        {
            modelRifleOn = false;
            if (wpnRend == null || wpnRend.Length == 0 || wpnRend[0] == null)
                wpnRend = weapon != null ? weapon.GetComponentsInChildren<Renderer>(true) : null;
            if (wpnRend != null) for (int i = 0; i < wpnRend.Length; i++) if (wpnRend[i] != null) wpnRend[i].enabled = true;
        }
        // AND IT STAYS OFF. Every rebuild and every one of these restores is re-checked here, so no path can
        // leave the game's rifle drawn beside the model's.
        if (gameWeaponHidden) HideGameWeapon();
        // The TT-33 ships its own two arms holding it, so with the pistol in hand the rifle rig is hidden
        // and the package's rig is driven instead. A pistol in a rifle hold is what this replaces: the old
        // code played the AK's pistol pose, which is a rifle grip with the rifle hidden, and the fingers
        // were never on the pistol's grip. This runs whether or not the rifle rig is in use, because the
        // pistol is the weapon in hand and nothing about the rifle rig may decide whether it appears.
        if (tt33 != null)
        {
            if (tt33.gameObject.activeSelf != ttReady) tt33.gameObject.SetActive(ttReady);
            if (handsRig != null && handsRig.gameObject.activeSelf == tt) handsRig.gameObject.SetActive(!tt);
            // the weapon is rebuilt on every swap, so the renderer list can be stale: gather it again
            // before touching it, or this hides the renderers of a gun that no longer exists
            if (wpnRend == null || wpnRend.Length == 0 || wpnRend[0] == null)
                wpnRend = weapon != null ? weapon.GetComponentsInChildren<Renderer>(true) : null;
            // the code-built pistol that used to stand in this slot is not the gun on screen any
            // more, so its renderers go off while the package is drawn and come back when it is not
            if (wpnRend != null)
                for (int i = 0; i < wpnRend.Length; i++)
                    if (wpnRend[i] != null && wpnRend[i].enabled == ttReady) wpnRend[i].enabled = !ttReady;
            if (tt && ttReady)
            {
                tt33.Drive(dt, ae, rp01, sprintT, bobBlend, stridePhase);
                // the flash, the smoke and the tracer all leave from this transform, so it is put
                // on the package's own bore rather than on the stand-in weapon's guessed offset
                if (muzzle != null && tt33.MuzzlePoint != null)
                {
                    muzzle.position = tt33.MuzzlePoint.position;
                    muzzle.rotation = tt33.MuzzlePoint.rotation;
                }
            }
        }
        // The same rule when there is no package at all: after a failed Attach tt33 is null, the block
        // above never runs, and the game's own pistol has to be the thing on screen instead of an empty
        // pair of hands. Scoped to the pistol, because with the rifle out the rig owns its own AK model
        // and forcing these on would draw a second rifle beside it.
        if (tt && !ttReady)
        {
            if (wpnRend == null || wpnRend.Length == 0 || wpnRend[0] == null)
                wpnRend = weapon != null ? weapon.GetComponentsInChildren<Renderer>(true) : null;
            if (wpnRend != null)
                for (int i = 0; i < wpnRend.Length; i++)
                    if (wpnRend[i] != null && !wpnRend[i].enabled) wpnRend[i].enabled = true;
        }
        if (useRig)
        {
            // THE PRIMITIVE GLOVES ARE A FALLBACK, AND THE RIG OWNING THE FRAME MEANS THEY ARE NOT IN IT.
            // They are switched on in the frame where the rig is not ready yet, and nothing switched them
            // off when it became ready: that is a spare hand hanging beside the rig's own two. They are also
            // the one surface in the frame still built from Shader.Find("Standard"), so a build that did not
            // carry that shader draws them with no shader at all, which is a white hand.
            if (handR != null && handR.gameObject.activeSelf) handR.gameObject.SetActive(false);
            if (handL != null && handL.gameObject.activeSelf) handL.gameObject.SetActive(false);
            if (handsGripOverride < 0)
                handsRig.SetGrip(curW == 4 ? HandsRig.Grip.Knife : (curW == 1 ? HandsRig.Grip.Pistol : HandsRig.Grip.Rifle));
            handsRig.SetAim(ae, ViewmodelK());
            // THE WEAPON'S OWN KICK. The camera already jumps on a shot; this is the weapon in his hands
            // answering it, and the rig's spring brings it back to centre by itself.
            if (handsRig.KickAmount > 0f) { handsRig.Kick(handsRig.KickAmount); handsRig.KickAmount = 0f; }
            // the step phase as 0..1 through one stride, so the walk clip is on his feet. The reload goes in
            // as how far through it we are (-1 when not reloading) so the reload clip runs with the real timer.
            handsRig.DrivePose(dt, bobBlend, stridePhase / (Mathf.PI * 2f), rp01, sprintT);
            // THE ARMS HOLD THE GAME'S OWN WEAPON. The AK inside the model is not drawn while the rig is
            // in the frame: the weapon in the hands is the one the game built, put on the grip its own
            // model measured, and the rig is placed onto it every frame. That is what makes a weapon the
            // arms have never seen behave exactly like the one they were authored around.
            // the socket hold is part of the rebuilt rig; the rig test rig holds its own weapon
            bool canHold = !HandsRig.RigTestMode && handsRig.HoldWeapon(weapon, gripNow, foreNow);
            if (!canHold) handsRig.ReleaseWeapon();
            // (the weapon's scale is written by the pose above, from the same number this rig uses, so the
            // arms and the weapon are one size and there is still one writer for it)
            // and the support hand is solved onto the foregrip of the weapon that is actually held.
            // The AK used to keep its clip's own grip, and that clip was authored on a different rifle: once
            // the arm retarget started running, the left hand left the AK's foregrip and floated beside the
            // barrel. It is solved now onto the point the artist put it on, carried by this rifle. Off during
            // the reload, where the clip takes that hand to the magazine, and during the sprint pose.
            if (canHold)
            {
                // the rig solves the support hand onto the held weapon's own fore-end by itself
            }
            else if (curW == 0) handsRig.SetSupportAuthored(rp01 < 0f && sprintT < 0.5f);
            else if (curW == 4) handsRig.SetSupport(false, Vector3.zero);
            else
            {
                Vector3 fore = curW == 1 ? weapon.TransformPoint(gripNow + HandLeftAt[1])
                                         : weapon.TransformPoint(foreNow + HandLeftAt[curW]);
                handsRig.SetSupport(true, fore);
            }
            // the rifle grip uses the model's own rifle, so the game's rifle mesh leaves the frame: one
            // AK in front of the hands, never two. The flash and the tracer then leave from the model's
            // own muzzle bone instead of a point guessed from the old rifle.
            // and only while the rig is verifiably in front of the camera: hiding the game's own rifle for a
            // viewmodel that is somewhere else is exactly how the player ended up holding nothing at all
            bool useModelRifle = !canHold && curW == 0 && handsRig.RifleShown && handsRig.InView;
            if (wpnRend == null || wpnRend.Length == 0 || wpnRend[0] == null)
            {
                wpnRend = weapon != null ? weapon.GetComponentsInChildren<Renderer>(true) : null;
                // apply the state to the new renderers, then record it. Recording first made the
                // comparison below find them already equal and skip the work, so a rebuilt weapon came
                // back visible next to the model's rifle
                if (wpnRend != null) for (int i = 0; i < wpnRend.Length; i++) if (wpnRend[i] != null) wpnRend[i].enabled = !useModelRifle;
                modelRifleOn = useModelRifle;
            }
            if (useModelRifle != modelRifleOn)
            {
                modelRifleOn = useModelRifle;
                if (wpnRend != null) for (int i = 0; i < wpnRend.Length; i++) if (wpnRend[i] != null) wpnRend[i].enabled = !useModelRifle;
            }
            if (useModelRifle && handsRig.MuzzlePoint != null && muzzle != null)
            {
                muzzle.position = handsRig.MuzzlePoint.position;
                muzzle.rotation = handsRig.MuzzlePoint.rotation;
            }
            // the three numbers, taken after the pose for this frame has been written, so they describe the
            // frame the player is looking at and not the one before it
            SampleVmPx(ae, rp01);
            return;
        }
        if (armsReady) { PoseArms(dt); return; }
        if (handR == null) return;
        float k = Mathf.Clamp01(dt * 22f);
        handR.gameObject.SetActive(true);
        Vector3 gr = weapon.TransformPoint(gripNow + HandRightAt[curW]);
        handR.position = Vector3.Lerp(handR.position, gr, k);
        handR.rotation = Quaternion.Slerp(handR.rotation, weapon.rotation * Quaternion.Euler(HandRightRot[curW]), k);
        if (throwT > 0f) { ThrowPose(); return; }
        // While the magazine is out the reload animation owns the left hand. Hiding it here is what
        // made the hand disappear in the middle of every reload: this runs after the reload does.
        if (reloadT > 0f) return;
        bool two = TwoHanded[curW];
        if (handL != null) handL.gameObject.SetActive(two);
        if (!two) return;
        // the pistol is held in both hands around the grip; every long gun puts the left hand on the
        // handguard point that FitGun measured from the model itself
        Vector3 lf = curW == 1
            ? weapon.TransformPoint(gripNow + HandLeftAt[1])
            : weapon.TransformPoint(foreNow + HandLeftAt[curW]);
        // sprinting: the support hand comes off the handguard and rides low with the weapon instead
        // of staying glued to a gun that is no longer pointing forward
        if (sprintT > 0.35f) lf = Vector3.Lerp(lf, weapon.TransformPoint(gripNow + new Vector3(-0.03f, -0.17f, 0.10f)), Mathf.Clamp01((sprintT - 0.35f) / 0.65f));
        handL.position = Vector3.Lerp(handL.position, lf, k);
        handL.rotation = Quaternion.Slerp(handL.rotation, weapon.rotation * Quaternion.Euler(-4f, -28f, 10f), k);
    }

    Transform PartM(Transform parent, Vector3 lp, Vector3 size, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var col = g.GetComponent<Collider>(); if (col) Destroy(col);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp; g.transform.localScale = size;
        var r = g.GetComponent<Renderer>(); r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g.transform;
    }

    void BuildGunExtras(bool real)
    {
        // A real model already carries its own magazine and charging handle. A box bolted onto it
        // reads as a cube, so the two animated parts only exist on the fallback box guns.
        if (real) return;
        var mag = new GameObject("Mag").transform; mag.SetParent(weapon, false);
        mag.localPosition = new Vector3(0f, -0.115f, 0.02f);
        PartM(mag, new Vector3(0f, 0f, 0f), new Vector3(0.042f, 0.135f, 0.072f), matGun);
        PartM(mag, new Vector3(0f, -0.078f, 0.004f), new Vector3(0.052f, 0.022f, 0.082f), matDark);
        magObj = mag;
        var ch = new GameObject("Charge").transform; ch.SetParent(weapon, false);
        ch.localPosition = new Vector3(0.045f, 0.03f, 0.06f);
        PartM(ch, Vector3.zero, new Vector3(0.018f, 0.02f, 0.05f), matDark);
        chargeObj = ch;
    }

    void AnimateReload(float pr, float dt)
    {
        Vector3 rest = gripNow + new Vector3(0f, -0.055f, 0.005f);
        Vector3 mp = rest; bool magOn = true;
        if (pr < 0.12f) mp = rest;
        else if (pr < 0.30f) { float k = Mathf.InverseLerp(0.12f, 0.30f, pr); mp = rest + new Vector3(0.012f, -0.32f * k, 0.02f * k); }
        else if (pr < 0.36f) magOn = false;
        else if (pr < 0.62f) { float k = Mathf.InverseLerp(0.36f, 0.62f, pr); mp = rest + new Vector3(0.022f, -0.36f * (1f - k * k), 0.03f * (1f - k)); }
        if (magObj != null) { magObj.gameObject.SetActive(magOn); magObj.localPosition = mp; }
        float pull = 0f;
        if (pr >= 0.68f && pr < 0.86f) pull = Mathf.Sin(Mathf.InverseLerp(0.68f, 0.86f, pr) * Mathf.PI);
        if (chargeObj != null) chargeObj.localPosition = new Vector3(0.045f, 0.03f, 0.06f - pull * 0.058f);
        if (handL == null) return;
        bool show = pr >= 0.06f && pr < 0.92f;
        handL.gameObject.SetActive(show);
        if (!show) return;
        Vector3 hp;
        if (pr < 0.62f) hp = weapon.TransformPoint(mp + new Vector3(0.02f, -0.03f, 0.03f));
        else if (pr < 0.88f) hp = weapon.TransformPoint(gripNow + new Vector3(0.055f, 0.09f, 0.02f - pull * 0.058f));
        else hp = weapon.TransformPoint(gripNow + new Vector3(-0.02f, -0.14f, 0.06f));
        handL.position = Vector3.Lerp(handL.position, hp, Mathf.Clamp01(dt * 26f));
        handL.rotation = Quaternion.Slerp(handL.rotation, weapon.rotation * Quaternion.Euler(8f, 0f, 14f), Mathf.Clamp01(dt * 16f));
    }

    // One way in and out of a weapon, so every switch keeps its own magazine and takes its own time.
    // Nothing else in the file should assign curW: the ammo in the gun has to be written back to the
    // weapon it came from before the next one comes up, or a swap is a free reload.
    void EquipWeapon(int w, bool sound)
    {
        if (w < 0 || w >= wpns.Length) return;
        ammoW[curW] = ammo; resW[curW] = reserve;
        curW = w;
        ammo = ammoW[w]; reserve = resW[w]; mag = wpns[w].mag;
        BuildWeaponModel(w);
        adsTarget = 0; adsT = 0f; shotIdx = 0; idleT = 0f;
        drawTotal = w < DrawTime.Length ? DrawTime[w] : 0.5f;
        drawT = drawTotal;
        fireCd = Mathf.Max(0.3f, drawTotal);
        if (weapon != null) weapon.localPosition = new Vector3(0.22f, -0.45f, 0.45f);
        if (sound) { if (Sfx.I != null) Sfx.I.WeaponSwitch(); else PlayFx(cCharge, 0.6f); }
        // the hands draw the new weapon instead of it appearing in them
        if (handsRig != null) handsRig.Draw();
        MountGameWeapon();
    }

    // the slots he asked for: what is in his hands, his pistol, his knife, and back round
    // THE LONG GUNS CARRY THE MODEL'S ANIMATION. Every weapon .glb here is authored in metres with the bore on
    // Z, the same convention as the rifle inside the hands model, so the mesh hangs off the model's rifle bone
    // and takes its Idle/Walk/Run/Shot/Reload. Pistols, the knife and the RPG are left alone on purpose: a
    // rifle grip on a pistol puts the support hand in empty air, and that is a job for their own clips.
    // matched on the HUD name, because that is what the runtime weapon table carries: Wpn has name and
    // numbers and no id, and the id lives on the catalogue entry the table was built from
    static readonly string[] RigMountable = { "AK-47", "MP5A3", "M870", "SVD", "PKM", "M4A1", "AK-74M", "HK416D", "UZI", "SAIGA-12K", "M24" };

    bool gameWeaponMounted;

    void MountGameWeapon()
    {
        if (handsRig == null || weapon == null) return;
        bool longGun = curW >= 0 && curW < wpns.Length && System.Array.IndexOf(RigMountable, wpns[curW].name) >= 0;
        if (longGun && HandsRig.RigTestMode)
        {
            gameWeaponMounted = handsRig.MountWeapon(weapon);
            HLog("HANDS: weapon mount " + (gameWeaponMounted ? "ok " + handsRig.MountInfo : "FAILED, the model's own rifle stays"));
        }
        else if (gameWeaponMounted)
        {
            handsRig.UnmountWeapon();
            gameWeaponMounted = false;
            weapon.SetParent(cam, false);
            weapon.localPosition = new Vector3(0.22f, -0.22f, 0.45f);
            HLog("HANDS: weapon unmounted, " + wpns[curW].name + " is not on the mounted list");
        }
    }

    void EquipSlot(int s, bool sound)
    {
        // THE PISTOL SLOT IS OFF. His call: the pistol is not the problem, the rifle is, and a slot that
        // draws a rig with no scaling of its own is a broken weapon on screen. Until that rig gets its own
        // job, every slot request lands on the rifle.
        if (HandsRig.SimpleHold && s != 0)
        {
            Debug.Log("WPN: slot " + s + " is disabled while the rifle hold is being rebuilt");
            s = 0;
        }
        wslot = Mathf.Clamp(s, 0, 2);
        int w = wslot == 0 ? primaryW : wslot == 1 ? 1 : 4;
        EquipWeapon(w, sound);
    }

    void SwapWeapon()
    {
        if (reloadT > 0) return;
        // the campaign weapon is the mission's, so there is nothing to swap to
        if (InCampaign) return;
        EquipSlot(wslot == 0 ? 1 : wslot == 1 ? 2 : 0, true);
    }

    // ================================================================ loop
    void FrameStats(float raw)
    {
        fpsAccT += raw; fpsAccFrames += 1f;
        if (fpsAccT >= 1f) { fps1s = fpsAccFrames / fpsAccT; fpsAccT = 0f; fpsAccFrames = 0f; }
        ft[ftI] = raw; ftI = (ftI + 1) % ft.Length;
        statT += raw;
        if (statT >= 0.5f)
        {
            statT = 0;
            float sum = 0, worst = 0; int n = 0; var tmp = new List<float>(ft.Length);
            for (int i = 0; i < ft.Length; i++) if (ft[i] > 0) { sum += ft[i]; n++; tmp.Add(ft[i]); }
            if (n > 10)
            {
                avgFps = n / sum; tmp.Sort(); int k = Mathf.Max(0, tmp.Count - 1 - tmp.Count / 100);
                worst = tmp[k]; lowFps = 1f / Mathf.Max(worst, 0.0001f);
            }
        }
        if (state == St.Playing)
        {
            holdT += raw;
            int cap = FpsSettings.fpsCap;
            if (holdT > 6f && avgFps < cap * 0.92f)
            {
                int lower = 30; foreach (int c in FpsSettings.caps) if (c < cap) lower = c;
                holdWarn = "This phone holds about " + Mathf.RoundToInt(avgFps) + " fps here, not " + cap + ". " + (cap > 30 ? "Pick " + lower + " fps or lower the graphics." : "Lower the graphics.");
            }
            else if (holdT > 6f) holdWarn = "";
        }
    }

    void OnApplicationPause(bool paused)
    {
        PauseAudio(paused);
        if (!paused) return;
        Progress.Flush();
        if (state == St.Playing) SetState(St.Paused);
    }

    // The war theme is one source on this object, the ambience is a set of them on its own host and the
    // run loop is a third, so the listener is what silences all of them at once. Home, the app switcher,
    // a notification and the back button all reach us as a pause or as a lost focus; without this the
    // music kept playing out of the speaker after he had left the game.
    bool audioHeld;
    void PauseAudio(bool hold)
    {
        if (hold == audioHeld) return;
        audioHeld = hold;
        AudioListener.pause = hold;
        if (sMusic != null) { if (hold) sMusic.Pause(); else if (sMusic.clip != null && !sMusic.isPlaying) sMusic.UnPause(); }
        if (sRun != null) { if (hold) sRun.Pause(); else sRun.UnPause(); }
    }

    // The exit row: finishing the activity does not always take the process with it, and a source that
    // is still playing when the window goes away is exactly what plays on in the background.
    void StopAllAudio()
    {
        audioHeld = false;
        if (sMusic != null) sMusic.Stop();
        if (sRun != null) sRun.Stop();
        if (sFx != null) sFx.Stop();
        if (sUi != null) sUi.Stop();
        if (sVoice != null) sVoice.Stop();
        if (sGun != null) sGun.Stop();
        AudioListener.pause = false;
        AudioListener.volume = 0f;
    }

    void OnApplicationQuit() { StopAllAudio(); }

    // The frame that just ended is the number that tells a slow frame apart from a dead one, so it is
    // taken before anything else. A throw inside the body used to end Update for that frame and print
    // to a log nobody can read on the phone; now it is caught, shown in the probe box, and the next
    // frame runs normally.
    void Update()
    {
        // counted before anything can throw: if these stop rising the main thread itself is stuck, not
        // the draw pass, and that is a different bug with a different fix
        BlackoutDiag.UpdateTick();
        BlackoutDiag.Beat();
        // the same two counters the panel draws, into the file: a phone that has frozen cannot be
        // screenshotted, and the file is the only thing that comes back from that run
        BlackoutDiag.Heartbeat(state.ToString());
        BlackoutDiag.Frame(Time.unscaledDeltaTime * 1000f);
        // the frame rate, written down with the map and the men in it: every ten seconds one line, in
        // the steps file he can send from inside the game and in logcat
        try { PerfLog.Frame(Time.unscaledDeltaTime * 1000f, Level.Name, state.ToString(), MenAlive, GuiDrawsLast, DrawCalls); }
        catch (Exception) { }
        // a frame that took a quarter of a second is a stall he will see as a freeze: name it, with the
        // state it happened in, in the log and in the file the diag writes
        float hitchMs = Time.unscaledDeltaTime * 1000f;
        if (hitchMs > 250f)
        {
            // the state it happened in, the boot stage if the boot is what is running, and the last
            // numbered step of the start path if one was marked: between them that names the line
            string h = "HITCH " + Mathf.RoundToInt(hitchMs) + "ms in " + state
                     + (booting ? " stage " + bootStage : "")
                     + (BlackoutDiag.StepNo > 0 ? " step " + BlackoutDiag.StepNo + " " + BlackoutDiag.StepLabel : "");
            string where = state + (booting ? " s" + bootStage : "")
                         + (BlackoutDiag.StepNo > 0 ? " p" + BlackoutDiag.StepNo : "");
            BlackoutDiag.Hitch(hitchMs, where);
            BlackoutDiag.Note(h);
            // the panel note lives on a screen he has to photograph; the file is what a later launch
            // reads back, and a hitch after the match started is exactly the one worth keeping there
            try { BlackoutDiag.FileNote(h); } catch (Exception) { }
        }
        try { UpdateBody(); }
        catch (Exception ex) { BlackoutDiag.Record("Update", ex); }
        try { RadioScene(); }
        catch (Exception ex) { BlackoutDiag.Record("RadioScene", ex); }
        PlayTrace("update done");
    }

    int playFrame0 = -1;

    // One line every two seconds saying which half of the frame is still running and what the camera
    // and the post chain are doing. The trace window does not apply: after a run that froze, this is
    // the only evidence left of what the picture was made of. "upd" comes from Update, "gui" from
    // OnGUI, so a state where the game runs but nothing is drawn shows one of them and not the other.
    float beatUpdT = -1f, beatGuiT = -1f;
    void Beat(string half)
    {
        try
        {
            float now = BlackoutDiag.NowMs;
            if (half == "upd") { if (beatUpdT > 0f && now - beatUpdT < 2000f) return; beatUpdT = now; }
            else { if (beatGuiT > 0f && now - beatGuiT < 2000f) return; beatGuiT = now; }
            var c = camComp != null ? camComp : (cam != null ? cam.GetComponent<Camera>() : null);
            string camS = c == null ? "none" : (c.enabled ? "on" : "OFF") + " m" + c.cullingMask
                + " p" + c.transform.position.x.ToString("F0") + "," + c.transform.position.y.ToString("F0") + "," + c.transform.position.z.ToString("F0");
            string postS = post == null ? "none" : (post.enabled ? "on" : "OFF") + (post.AnyEffect ? "+fx" : "");
            BlackoutDiag.FileNote(half + " " + state + " f" + Time.frameCount + " cam" + camS
                + " n" + Camera.allCamerasCount + " post" + postS
                + " wp" + (Level.Waypoints != null ? Level.Waypoints.Count : -1)
                + " dt" + Time.unscaledDeltaTime.ToString("F3"));
        }
        catch (Exception) { }
    }
    void UpdateBody()
    {
        // the boot now runs across frames, so Update runs while the world is half built: nothing below
        // this line is safe until it is finished
        if (booting) return;
        // whatever a row on a menu asked for, run here: outside the draw pass, one frame later
        if (pendingAction != null)
        {
            var act = pendingAction; pendingAction = null;
            try { act(); }
            catch (Exception ex) { BlackoutDiag.Record("queued action", ex); }
        }
        // the first frames of a match, one line in and one line out: with the gui enter line that
        // follows, these say whether Update came back and the picture never did
        PlayTrace("update enter");
        Beat("upd");
        // the two frames either side of the start: if both are logged the match is running and only the
        // picture is wrong, which is the difference between a draw bug and a stuck thread
        if (state == St.Playing && playFrame0 < 0)
        {
            playFrame0 = Time.frameCount; BlackoutDiag.PlayFrame = playFrame0;
            Debug.Log("MATCH: first Playing frame " + playFrame0);
        }
        else if (state == St.Playing && playFrame0 > 0 && Time.frameCount == playFrame0 + 1)
            Debug.Log("MATCH: second Playing frame reached, the first one finished");
        // the Input Manager half of the tap is read once per frame, before anything looks at it
        PollTapInput();
        if (error != null || cc == null) return;
        if (FpsSettings.viewDirty) { FpsSettings.viewDirty = false; ApplyViewDist(); }
        // the render counter reports the frame that just finished, so the "after" number is only
        // honest one frame past the merge
        if (batchBefore >= 0 && DrawCalls > 0)
        {
            Debug.Log("BATCH: draw calls " + batchBefore + " before the merge, " + DrawCalls + " after");
            batchBefore = -1;
        }
        Progress.Tick();
        float raw = Time.unscaledDeltaTime;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        PlayTrace("ticks enter");
        if (state == St.Playing) matchT += dt;
        if (state == St.Playing && cc != null) StreetLights.Tick(dt, cc.transform.position);
        PlayTrace("streetlights done");
        if (state == St.Playing) PoliceTick(dt);
        PlayTrace("police done");
        FrameStats(raw);
        fpsSmooth = avgFps;
        // the backdrop hands its decoder back the moment the match starts: nothing draws it while
        // Playing, and a paused video player still holds one of the few hardware decoders a phone
        // has. It is built again from here the next time a menu wants the picture.
        PlayTrace("backdrop next");
        if (state == St.Playing) MenuBackdrop.Release();
        else
        {
            MenuBackdrop.Ensure(transform);
            MenuBackdrop.Show(true);
        }
        Bf4MenuTick();
        StoryTick();
        // the weapon cards render once, the first time the loadout is opened
        if (state == St.Loadout && !LoadoutCards.Ready) LoadoutCards.Build();

        if (state == St.Title || state == St.Menu)
        {
            yaw += raw * 5f; pitch = 6f;
            cc.transform.rotation = Quaternion.Euler(0, yaw, 0);
            camRig.localRotation = Quaternion.Euler(pitch, 0, 0);
            UpdateFlicker();
            return;
        }
        // back on the pause or result screen is the way out of it, and leaving the app pauses the
        // match and writes the points down instead of letting the phone decide
        if (state == St.Paused || state == St.Over)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { if (state == St.Paused) SetState(St.Playing); else SetState(St.Menu); }
            return;
        }
        // off the map. The port's water and the bridge's gaps are real drops, not invisible walls:
        // crossing the map's kill height costs a life and puts him back at his spawn.
        BlackoutDiag.Step(50, "tick mission");
        PlayTrace("mission enter");
        if (state == St.Playing && !dead) MissionTick(dt);
        PlayTrace("mission done");
        BlackoutDiag.Step(51, "tick mission done");
        if (state == St.Playing && !dead && cc.transform.position.y < Level.KillY)
        {
            Damage(9999f, cc.transform.position);
            deathByFall = true;
        }
        if (state != St.Playing) return;
        // THE STREET STAYS STOCKED, without a spawn table of its own: when fewer than four boxes are out, two
        // more go down on map spawn anchors. If the map has no anchors yet the retry is quick, so the first
        // boxes appear as soon as the world does.
        if (pickupT > 0f) pickupT -= dt;
        // a new match starts the clock again at zero, and that is the signal to draw three new enemy types
        if (matchT < lastMatchT) gunsPicked = false;
        lastMatchT = matchT;
        if (!gunsPicked) PickMatchEnemyGuns();
        // ONE LINE THAT SETTLES THE ENEMY GUN FIT. The nearest man's weapon: which model is on it, whether it
        // is the pack model or the code-built stand-in, and how far the model's own grip socket is from the
        // hand bone it should be in. Three lines a match, on the overlay and in the log.
        if (!dead && gunReportT < 3 && matchT > 5f + gunReportT * 12f) { gunReportT++; EnemyGunReport(); }
        pickupCool -= dt;
        if (!dead && pickupCool <= 0f && WeaponPickup.Count < 4)
        {
            WeaponPickup.Owner = this;
            int made = WeaponPickup.SpawnAll(transform, 2, pickupAnchor);
            pickupAnchor += 7;
            pickupCool = made > 0 ? 20f : 2f;
        }
        // a cutscene owns the camera: no input, no AI, no mission ticking until it ends
        // the flag is set by the cutscene player's own events, so it can outlive the cutscene that set
        // it. While it is set this tick returns every frame: the camera never moves, no input, no AI,
        // the picture never changes and the sound keeps playing - a frozen start. Only a cutscene that
        // is really playing may hold the match.
        if (Blackout.Cinematics.CinemaHooks.Active && Blackout.Cinematics.CutscenePlayer.IsPlaying) return;
        TickSky(dt);
        TickFall(dt);

        if (dead)
        {
            if (Sfx.I != null) Sfx.I.Vitals(0f, false);
            deadT += dt;
            // the deploy screen owns the respawn now: the clock on it decides when he goes back in
            if (deadT > DeployLimit) DeployNow(deployPick);
            return;
        }

        if (Sfx.I != null) { Sfx.I.Vitals(health / 100f, true); Sfx.I.Ambience(); }
        ReadInput();
        if (pausePressed)
        {
            focusDoor = null; pausedByUser = true;
            HLog("PAUSE pressed at frame " + Time.frameCount + ", state " + state + ", touches " + Input.touchCount);
            SetState(St.Paused);
            return;
        }
        if (mapPressed) { SetState(St.Map); return; }
        if (swapPressed) SwapWeapon();

        // the door in front of the player, and the button that opens it
        focusDoor = DistrictDoor.Focus(cam.position, cam.forward);
        // A MAN ON THE GROUND COMES BEFORE A DOOR: the same button takes hold of him and lets go.
        openHeld = Input.GetKey(KeyCode.E) || btnFinger[(int)Btn.Open] >= 0;
        if (doorPressed && GrabDowned()) doorPressed = false;
        DragTick(dt);
        ReviveTick(dt, openHeld);
        if (doorPressed && focusDoor != null) focusDoor.Toggle();

        var w = wpns[curW];
        cc.transform.rotation = Quaternion.Euler(0, yaw, 0);

        // crouch
        bool wantCrouch = crouchToggle;
        if (!crouchToggle && crouchT > 0.01f && Physics.Raycast(cc.transform.position + Vector3.up * 1.0f, Vector3.up, 0.95f, NavMask)) wantCrouch = true;
        crouchT = Mathf.MoveTowards(crouchT, wantCrouch ? 1f : 0f, dt * 5f);
        float chh = Mathf.Lerp(1.8f, 1.15f, crouchT); cc.height = chh; cc.center = new Vector3(0, chh / 2f, 0);

        // sprint and stamina
        float mvMag = moveVec.magnitude;
        // PLAYTEST: the run needed the stick pinned at the top of its travel the whole time, so a
        // thumb that eased back a centimetre dropped him to a walk mid-street.
        // Old: want = moveVec.y > 0.75f && mvMag > 0.9f && !wantCrouch && adsT < 0.2f && !fireHeld && reloadT <= 0f && !staminaLock;
        // A full push held for four tenths of a second now latches the run on. It comes off the
        // moment the stick falls under a third of its travel, or he crouches, aims, fires, reloads
        // or runs the stamina out, so a latch can never be the thing that keeps him running when he
        // asked to stop.
        bool push = moveVec.y > 0.75f && mvMag > 0.9f && !wantCrouch && adsT < 0.2f && reloadT <= 0f;
        sprintHoldT = push ? sprintHoldT + dt : 0f;
        if (sprintHoldT >= 0.4f) sprintLatch = true;
        if (sprintLatch && (mvMag < 0.35f || moveVec.y < 0.35f || wantCrouch || adsT > 0.4f || fireHeld || reloadT > 0f || staminaLock)) sprintLatch = false;
        bool want = (push || sprintLatch) && !staminaLock;
        sprinting = want && stamina > 0.02f;
        if (sprinting) { stamina = Mathf.Max(0f, stamina - dt * FeelConfig.SprintDrain); staminaDelay = 1f; if (stamina <= 0.02f) staminaLock = true; adsTarget = 0f; }
        else { staminaDelay -= dt; if (staminaDelay <= 0f) stamina = Mathf.Min(1f, stamina + dt * FeelConfig.StaminaRegen); }
        if (staminaLock && stamina > 0.3f) staminaLock = false;

        // speed with acceleration
        float mm = Mathf.Clamp01(mvMag);
        float tgt = mm < 0.55f ? mm / 0.55f * FeelConfig.WalkTop : Mathf.Lerp(FeelConfig.WalkTop, FeelConfig.RunTop, (mm - 0.55f) / 0.45f);
        if (sprinting) tgt = FeelConfig.SprintTop;
        if (crouchT > 0.5f) tgt *= 0.55f;
        if (adsT > 0.5f) tgt *= FeelConfig.AdsMove;
        if (moveVec.y < -0.2f) tgt *= 0.75f;
        // PLAYTEST: dragging a body costs him half his speed (old value: no dragging at all)
        if (dragging != null) tgt *= 0.5f;
        Vector3 wish = cc.transform.right * moveVec.x + cc.transform.forward * moveVec.y;
        wish = wish.sqrMagnitude > 0.0001f ? wish.normalized * tgt : Vector3.zero;
        bool grounded = cc.isGrounded;
        float acc = wish.sqrMagnitude > 0f ? (sprinting ? FeelConfig.AccelSprint : FeelConfig.AccelRun) : FeelConfig.AccelStop;
        if (!grounded) acc *= FeelConfig.AirControl;
        hvel = Vector3.MoveTowards(hvel, wish, acc * dt);

        // vertical, jump and landing
        if (grounded)
        {
            if (!wasGrounded && airT > 0.25f && fallSpeed > 6.5f) { landDip -= Mathf.Clamp(fallSpeed * 0.012f, 0.04f, 0.16f); if (Sfx.I != null) Sfx.I.Land(); }
            fallSpeed = 0f; airT = 0f; velY = -2f;
            if (jumpPressed && crouchT < 0.3f) { velY = Mathf.Sqrt(2f * JumpHeight * Gravity); if (Sfx.I != null) Sfx.I.Jump(); }
        }
        else { velY -= Gravity * dt; airT += dt; if (-velY > fallSpeed) fallSpeed = -velY; }
        wasGrounded = grounded;
        var vel = hvel; vel.y = velY;
        float yBefore = cc.transform.position.y;
        cc.Move(vel * dt);
        // PLAYTEST: the camera used to follow the body straight up a stair, so every step and every
        // fifteen centimetre ledge threw the whole rise into the view in one frame.
        // A rise of two to forty five centimetres while he is not jumping is taken back out of the
        // camera here and paid out over about an eighth of a second. A jump is left alone: its rise
        // is the jump, and smoothing it would eat the height.
        if (grounded && velY <= 0.01f)
        {
            float rise = cc.transform.position.y - yBefore;
            // a slope is not a step. On a hill the body rises a little every frame, and smoothing
            // that would sink the eye further and further down the hill; a step rises far more than
            // the ground it was walked over, so the ratio is what tells the two apart. A stair riser
            // clears the horizontal travel three or four times over, a thirty degree slope not at all.
            float horiz = new Vector2(vel.x, vel.z).magnitude * dt;
            if (rise > 0.02f && rise < 0.45f && rise > horiz * 1.2f) stepSmooth = Mathf.Min(stepSmooth + rise, 0.20f);
            // and down is the same in reverse: a fifteen centimetre drop holds the eye up for a
            // moment instead of dropping it in one frame
            else if (rise < -0.02f && rise > -0.45f && -rise > horiz * 1.2f) stepSmooth = Mathf.Max(stepSmooth + rise, -0.20f);
        }
        stepSmooth = Mathf.Lerp(stepSmooth, 0f, dt * 12f);

        // stride, bob, footsteps
        float hs = new Vector2(hvel.x, hvel.z).magnitude;
        bool moving = cc.isGrounded && hs > 0.3f;
        bobBlend = Mathf.MoveTowards(bobBlend, moving ? 1f : 0f, dt * 6f);
        // the weapon's own walk sway rides the same stride the camera bob does, so the two never disagree
        if (acrVm != null && acrVm.Ready) acrVm.SetMovement(bobBlend * Mathf.Clamp01(hs / 7.4f), sprinting);
        // one step per 1.4 m, which is what a man's stride is. At 2.45 m the bob ran at 0.4-0.8 Hz and the
        // footsteps landed once every 1.2 s at walking pace: a slow swim, not a walk. The phase drives the
        // camera bob, the weapon bob and the footstep, so this one number sets all three.
        if (moving) stridePhase += dt * hs / 1.4f * Mathf.PI;
        int stepIdx = Mathf.FloorToInt(stridePhase / Mathf.PI);
        if (stepIdx != lastStepIdx) { lastStepIdx = stepIdx; if (moving && !(sprinting && runClip != null)) Footstep(hs); }
        if (sRun != null) sRun.volume = Mathf.MoveTowards(sRun.volume, (moving && sprinting) ? FpsSettings.fx * 0.75f : 0f, dt * 7f);
        float amp = Mathf.Lerp(FeelConfig.BobLow, FeelConfig.BobHigh, Mathf.InverseLerp(2f, 7.4f, hs)) * (1f - 0.7f * adsT) * Mathf.Lerp(1f, 0.6f, crouchT);
        float bobY = -Mathf.Abs(Mathf.Cos(stridePhase)) * amp * bobBlend, bobX = Mathf.Sin(stridePhase) * amp * 0.7f * bobBlend;
        landDip = Mathf.Lerp(landDip, 0f, dt * 7f);
        breathT += dt;
        float breath = Mathf.Sin(breathT * 1.3f) * 0.12f * (1f - bobBlend) * (1f - 0.6f * adsT);
        camRig.localPosition = new Vector3(bobX, Mathf.Lerp(1.62f, 1.12f, crouchT) + bobY + landDip - stepSmooth, 0f);
        // The lean follows the strafe and the sign is the one that leans INTO it: pressing right rolls the
        // view right. It was inverted on the phone (a right strafe rolled the view left, reported from the
        // device), so the sign is what changed here, not the amount: RollMul still decides how far it goes.
        rollT = Mathf.Lerp(rollT, moveVec.x * FeelConfig.RollMul * (sprinting ? 1.5f : 1f), dt * 8f);
        camRig.localRotation = Quaternion.Euler(pitch - recoilVis + breath, 0, rollT);
        // The peek: the camera and the gun lean out of cover and the body stays put, which is what keeps
        // it fair - the man behind the wall is still behind the wall. One sphere cast clamps a lean into
        // something solid, so the camera never ends up inside geometry the collision does not know
        // about, and when nothing is leaning none of this runs.
        if (leanTarget != 0f || Mathf.Abs(leanT) > 0.002f)
        {
            float wantLean = leanTarget;
            if (wantLean != 0f)
            {
                Vector3 side = cc.transform.right * wantLean;
                RaycastHit lh;
                if (Physics.SphereCast(cc.transform.position + Vector3.up * 1.4f, 0.26f, side, out lh, 0.42f, ~0, QueryTriggerInteraction.Ignore))
                    wantLean *= Mathf.Clamp01((lh.distance - 0.08f) / 0.34f);
            }
            leanT = Mathf.MoveTowards(leanT, wantLean, dt * 4.5f);
            camRig.localPosition += new Vector3(leanT * 0.34f, -Mathf.Abs(leanT) * 0.045f, 0f);
            camRig.localRotation *= Quaternion.Euler(0f, 0f, -leanT * 9f);
        }
        if (shakeT > 0f)
        {
            shakeT -= dt; float sa = shakeAmp * Mathf.Clamp01(shakeT / 0.45f);
            camRig.localPosition += new Vector3(Mathf.Sin(Time.time * 74f) * sa * 0.012f, Mathf.Sin(Time.time * 57f) * sa * 0.016f, 0f);
            camRig.localRotation *= Quaternion.Euler(Mathf.Sin(Time.time * 63f) * sa * 0.6f, Mathf.Cos(Time.time * 49f) * sa * 0.6f, 0f);
        }

        // ads and fov
        // 0.22 s to come up, 0.18 s to come down: the reference's numbers, and asymmetric because the way
        // out of the sights is the one that has to feel quick.
        adsT = Mathf.MoveTowards(adsT, adsTarget, dt / (adsTarget > adsT ? 0.22f : 0.18f));
        // THROUGH THE GLASS. A scope is an optic model in front of the camera and the scope overlay is drawn
        // behind it, so aiming with one showed the outside of his own rifle and its tube rather than the
        // glass. Once the scope is up, the weapon and the rig leave the frame: what is left is the glass and
        // the reticle. The reticle is at the centre of the screen and the round leaves along the camera axis,
        // so the shot lands where the reticle points.
        {
            bool scoped = attScope && adsT > 0.6f;
            if (scoped != scopeHidden)
            {
                scopeHidden = scoped;
                if (wpnRend != null) for (int i = 0; i < wpnRend.Length; i++) if (wpnRend[i] != null) wpnRend[i].enabled = !scoped;
                if (handsRig != null) handsRig.SetScopeHidden(scoped);
                HLog("SCOPE " + (scoped ? "in the glass: the weapon and the rig are out of the frame" : "out of the glass: the weapon is back"));
            }
        }
        sprintT = Mathf.MoveTowards(sprintT, sprinting ? 1f : 0f, dt * 6f);
        float fovBase = FpsSettings.fov + FeelConfig.FovAdd;
        // one knob for the aim zoom: the aimed field of view is the hip one over FeelConfig.AdsZoom, so
        // 72 hip reads as 51 aimed and the ratio does not drift with the player's FOV setting
        // the aimed world view is fifteen degrees narrower than the hip one, the reference's 70 -> 55
        float fovAds = attScope ? FeelConfig.ScopeFov * (fovBase / 65f) : fovBase - 15f;
        float fovT = Mathf.Lerp(fovBase + (sprinting ? FeelConfig.SprintFovAdd : 0f), fovAds, Mathf.SmoothStep(0, 1, adsT));
        if (camComp == null && cam != null) camComp = cam.GetComponent<Camera>();
        if (camComp != null) camComp.fieldOfView = Mathf.Lerp(camComp.fieldOfView, fovT, Mathf.Clamp01(dt * FeelConfig.FovLerp));

        // weapon pose: hip, ads, sprint, bob, sway, recoil, reload
        // the aiming pose sat 0.34 m from the eye, so the receiver filled the middle of the screen as a
        // black slab and hid the target. Pushed forward it keeps the same sight line and shrinks.
        // The gun is drawn on the centre line now. It used to sit 20 cm to the right of the eye
        // while the round left the middle of the screen, so the eye read every shot as going
        // left of the weapon even when it landed exactly on the crosshair.
        // BF3 carry: the rifle sits close to the body and a little canted, right hand on the grip and
        // the left out on the fore-end, instead of lying square across the view.
        float wpnScale = 1f;
        Vector3 hip = new Vector3(0.06f, -0.19f, 0.33f), ads = new Vector3(0f, (curW == 0 || curW == 3) ? -0.085f : -0.075f, 0.47f), spr = new Vector3(0.12f, -0.27f, 0.32f);
        // capture only: four candidate weapon poses, so one run can show which one stops the rifle
        // lying across the screen at the hip and filling it with the receiver when aiming
        // THE FRAMING THE OWNER ASKED FOR, MEASURED AGAINST THE REFERENCE GAMES. In Battlefield and CoD the
        // weapon sits in the lower-right third with the muzzle pointing up towards the middle, and the world
        // keeps the rest of the frame. Ours sat 33 cm from the eye on the centre line, so the rifle covered
        // half the screen. These four candidates move it out, down and to the right, and two of them also
        // draw it slightly smaller; one run photographs all four so the choice is made from frames.
        if (capWpnPose == 1) { hip = new Vector3(0.15f, -0.24f, 0.52f); wpnScale = 0.95f; }
        else if (capWpnPose == 2) { hip = new Vector3(0.18f, -0.27f, 0.62f); wpnScale = 0.90f; }
        else if (capWpnPose == 3) { hip = new Vector3(0.13f, -0.22f, 0.45f); wpnScale = 1.00f; }
        float ae = Mathf.SmoothStep(0, 1, adsT);
        Vector3 pos = Vector3.Lerp(hip, ads, ae); pos = Vector3.Lerp(pos, spr, sprintT);
        // walking rocks the rifle; aimed, it nearly stops. The aim factor carries it, so the hip pose
        // keeps all of the bob and the aimed pose keeps a tenth of it.
        pos.x += Mathf.Sin(stridePhase) * 0.010f * bobBlend * (1f - 0.95f * ae);
        pos.y += (-Mathf.Abs(Mathf.Cos(stridePhase)) * 0.012f * bobBlend + Mathf.Sin(breathT * 1.3f) * 0.0015f) * (1f - 0.9f * ae);
        pos.z -= recoil * 0.06f;
        // the resting carry is canted a few degrees; at a run the muzzle drops and the gun turns in
        // toward the body the way BF3 carries it, and the roll reads as the lean of a man running
        float rx = Mathf.Lerp(-1.0f + sprintT * 35f, 0f, ae);
        float ry = Mathf.Lerp(3.0f - sprintT * 17f, 0f, ae);
        float rz = Mathf.Lerp(-4.0f - sprintT * 4f, 0f, ae);
        if (capWpnPose == 1) { ry += 7f; rz -= 2f; }
        else if (capWpnPose == 2) { ry += 9f; rz -= 3f; }
        else if (capWpnPose == 3) { ry += 6f; rz -= 1f; }
        float rpr = (reloadT > 0f && reloadTotal > 0.01f) ? 1f - reloadT / reloadTotal : -1f;
        if (rpr >= 0f)
        {
            float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(rpr / 0.13f));
            float down = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((rpr - 0.78f) / 0.12f));
            float tilt = up * (1f - down);
            // the magazine comes out and goes back with the gun barely moving, so the target stays in
            // view through the reload the way it does in BF3
            pos.y -= tilt * 0.08f; pos.x -= tilt * 0.045f; pos.z -= tilt * 0.012f;
            rx += tilt * 14f; ry += tilt * 4f; rz += tilt * 22f;
            float jolt = (rpr > 0.62f && rpr < 0.68f) ? Mathf.Sin(Mathf.InverseLerp(0.62f, 0.68f, rpr) * Mathf.PI) : 0f;
            rx -= jolt * 5f;
            camRig.localPosition += new Vector3(Mathf.Sin(rpr * 80f) * tilt * 0.004f, Mathf.Cos(rpr * 64f) * tilt * 0.003f - jolt * 0.01f, 0f);
        }
        AnimateReload(rpr, dt);
        // aimed, a turn of the head barely moves the rifle: the same look input swings it a third as far
        float swLim = Mathf.Lerp(1f, 0.3f, ae);
        float sw = Look.Sway;
        float tx = Mathf.Clamp(-lookDelta.x * 0.05f, -5f, 5f) * swLim * sw, ty = Mathf.Clamp(lookDelta.y * 0.05f, -4f, 4f) * swLim * sw;
        float swayK = 1f - Mathf.Exp(-SwayFollow * dt);
        swayX = Mathf.Lerp(swayX, tx, swayK); swayY = Mathf.Lerp(swayY, ty, swayK);
        float dyaw = Mathf.DeltaAngle(prevYaw, yaw), dpit = pitch - prevPitch;
        prevYaw = yaw; prevPitch = pitch;
        // the weight of the gun dragging behind the turn halves when the rifle is up at the eye
        float lagMul = Mathf.Lerp(1f, 0.5f, ae);
        float lagK = 1f - Mathf.Exp(-LagFollow * dt);
        lagYaw = Mathf.Lerp(lagYaw, Mathf.Clamp(-dyaw * 1.6f * lagMul, -8f, 8f), lagK);
        lagPitch = Mathf.Lerp(lagPitch, Mathf.Clamp(-dpit * 1.6f * lagMul, -7f, 7f), lagK);
        pos += new Vector3(lagYaw * 0.0018f, lagPitch * 0.0018f, 0f);
        rx += lagPitch * 0.55f; ry += lagYaw * 0.55f;
        if (drawT > 0f)
        {
            drawT = Mathf.Max(0f, drawT - dt);
            if (drawT == 0f && Sfx.I != null) Sfx.I.WeaponReady();
            float k = drawT / Mathf.Max(0.01f, drawTotal); k = k * k;
            pos += new Vector3(0.05f * k, -0.34f * k, -0.04f * k);
            rx += 26f * k; rz += 18f * k;
        }
        idleT += dt;
        if (idleT > 9f && reloadT <= 0f && !fireHeld)
        {
            float w2 = Mathf.Sin((idleT - 9f) * 1.1f);
            rz += w2 * 7f; ry += w2 * 4f; pos.y += w2 * 0.006f;
        }
        // keep the viewmodel out of the wall: with something solid closer than the barrel, pull the
        // gun back and tilt it up instead of letting it poke through the geometry
        RaycastHit wpHit;
        if (Physics.Raycast(new Ray(cam.position, cam.forward), out wpHit, 0.95f, ~0, QueryTriggerInteraction.Ignore)
            && EnemyFrom(wpHit.collider.transform, enemies) == null)
        {
            float need = Mathf.Clamp01((0.95f - wpHit.distance) / 0.95f);
            pos.z -= need * 0.26f;
            pos.y += need * 0.05f;
            rx += need * 30f;
            rz += need * 10f;
        }
        // aimed, the sight goes to the middle of the screen, measured rather than assumed, and folded into
        // the target before the one write instead of being added to the transform after it
        // THE GUN IS A CHILD OF THE CAMERA, SO THE ZOOM MAGNIFIES IT. Aiming narrowed the field of view from
        // 65 to 46 degrees, which draws everything on that camera 1.5x bigger, and a 28 degree scope 2.6x:
        // that is the weapon growing when he aims, for every weapon drawn by the game's own mesh. The hands
        // rig already compensates for it and this did not. Same factor, and this is the only line in the
        // project that writes weapon.localScale, so nothing else can fight it.
        // AND AT THE VIEWMODEL'S OWN SIZE WHEN THE RIG IS HOLDING IT. The arms are drawn at the rig's
        // scale, so a weapon at life size in those hands is a toy pistol in giant fingers; the factor is the
        // rig's own, read from the rig, so there is still one number and one writer.
        float vmBase = (handsRig != null && handsRig.HoldsWeapon) ? handsRig.ViewmodelScale : 1f;
        // A MOUNTED WEAPON IS NOT PLACED BY THIS CODE. It hangs off the model's rifle bone, so its transform
        // belongs to the hands' animation; writing it here every frame would drag it back out of the grip.
        if (!gameWeaponMounted)
        {
            if (weapon != null) weapon.localScale = Vector3.one * (ViewmodelK() * vmBase * wpnScale);
            Vector3 sightFix = ae > 0.02f ? CenterSightFix(ae) : Vector3.zero;
            weapon.localPosition = Vector3.Lerp(weapon.localPosition, pos + sightFix, 1f - Mathf.Exp(-WeaponFollow * dt));
            weapon.localRotation = Quaternion.Euler(rx + swayY * (1f - 0.85f * ae), ry + swayX * (1f - 0.85f * ae), rz);
        }
        HandHold(dt, ae);
        UpdateShells(dt);
        // PLAYTEST: the weapon itself was back in 0.33 s (9 per second); it is 12 now, which puts it
        // home in 0.25 s, inside the 0.2-0.3 s he asked for.
        recoilVis = Mathf.Lerp(recoilVis, 0f, dt * (WeaponCatalog.All[curW].id == "acr" ? 12f : 9f));
        recoil = Mathf.Lerp(recoil, 0f, dt * 12f);
        // ---- RECOIL THAT COMES BACK. Old behaviour: the muzzle climbed on every round and nothing
        // ever gave any of it back, so a magazine emptied at the sky left the player aiming a metre
        // high with no way of knowing by how much. A share of the burst's climb now settles over
        // about a third of a second once the trigger is out; the rest is the climb he corrects
        // himself, which is the part that makes sustained fire cost something.
        // PLAYTEST: 0.05 s of quiet before it starts and 12 per second of settle rate, so the aim is
        // home inside 0.25 s of the last round; the share that comes back is 0.70 of the climb, up from
        // 0.45, and the rest is the part the player corrects himself.
        if (recoilClimb > 0.0001f)
        {
            if (Time.time - LastShotAt > 0.05f)
            {
                float back = recoilClimb * Mathf.Clamp01(dt * 12f);
                pitch += back * (WeaponCatalog.All[curW].id == "acr" ? RecoilBack[SlotOf(curW)] : 0f);
                recoilClimb -= back;
            }
        }
        else recoilClimb = 0f;

        // spread
        float targetSpread = w.spreadBase * (1f - 0.6f * ae) + hs * 0.12f * (1f - 0.5f * ae) + (grounded ? 0f : 2.5f) - 0.12f * crouchT;
        spreadAdd = Mathf.Max(0f, spreadAdd - dt * 2.2f);
        // UNDER FIRE. Rounds cracking past widen his group by a third for as long as they keep
        // coming, and the dip above is the flinch. Both are small on purpose: this is a phone screen,
        // and a man who cannot aim at all while being shot at is not a fight, it is a punishment.
        suppressT = Mathf.Max(0f, suppressT - dt);
        float suppMul = suppressT > 0f ? 1.35f : 1f;
        spread = Mathf.Lerp(spread, Mathf.Max(0.05f, targetSpread) * suppMul + spreadAdd, Mathf.Clamp01(dt * 14f));

        // weapon logic
        fireCd -= dt; recoilIdxT -= dt; if (recoilIdxT <= 0f) shotIdx = 0;
        bool fireEdge = fireHeld && !firePrev; firePrev = fireHeld;
        if (reloadT > 0)
        {
            reloadT -= dt;
            float pr = reloadTotal > 0.01f ? 1f - reloadT / reloadTotal : 1f;
            // the three stages the animation already has, now with the recorded foley: magazine out,
            // magazine in, then the bolt. The generated tones stay as the fallback when Sfx is missing.
            if (reloadStage == 0 && pr > 0.14f) { reloadStage = 1; if (Sfx.I != null) Sfx.I.ReloadStage(0, curW); else PlayFx(cMagOut, 1.2f); }
            if (reloadStage == 1 && pr > 0.58f) { reloadStage = 2; if (Sfx.I != null) Sfx.I.ReloadStage(1, curW); else PlayFx(cMagIn, 1.25f); }
            if (reloadStage == 2 && pr > 0.80f) { reloadStage = 3; if (Sfx.I != null) Sfx.I.ReloadStage(2, curW); else PlayFx(cCharge, 1.15f); }
            if (reloadT <= 0)
            {
                int need = mag - ammo, take = Mathf.Min(need, reserve);
                ammo += take; reserve -= take; weapon.localRotation = Quaternion.identity;
            }
        }
        else
        {
            if (reloadPressed && curW != 4 && ammo < mag && reserve > 0) StartReload();
            bool trig = w.auto ? fireHeld : fireEdge;
            if (trig && fireCd <= 0f)
            {
                if (ammo > 0)
                {
                    Shoot(); PlayArms("shoot", shootLen); if (handsRig != null) handsRig.Shoot();
                    if (fpArms != null) fpArms.PlayShoot();
                    if (acrVm != null) acrVm.PlayShoot(fireCd > 0.02f ? fireCd : shootLen, recoilVis);
                    // One line, once, at the first shot: if the hands are still missing on the phone this
                    // is the line that says which condition failed, without a second build to find out.
                    if (!handsStateLogged)
                    {
                        handsStateLogged = true;
                        HLog("HANDS: state at first shot " + (handsRig != null ? handsRig.State : "NO RIG (attach failed)")
                            + " inUse=" + rigInUse + " curW=" + curW + " oldArms=" + armsReady);
                    }
                }
                else { fireCd = 0.25f; PlayFx(cEmpty, 1f); if (Sfx.I != null) Sfx.I.Dry(); if (reserve > 0) StartReload(); }
            }
        }
        // back to idle when the one shot or the one reload has played out; nothing else drives the arms
        if (armsState != "idle") { armsT -= dt; if (armsT <= 0f) PlayArms("idle", 0f); }
        if (flashT > 0) { flashT -= dt; if (flashT <= 0) { muzzleLight.intensity = 0f; if (flashQuad != null) flashQuad.gameObject.SetActive(false); } }
        if (hitMarkerT > 0) hitMarkerT -= dt;
        // the hold runs on unscaled time so it can never outlive itself, and it only puts the clock
        // back when the game is actually playing: a pause that lands on the same frame has already
        // set the scale to zero and has to keep it there
        if (hitStopT > 0f)
        {
            hitStopT -= Time.unscaledDeltaTime;
            if (hitStopT <= 0f) { hitStopT = 0f; if (state == St.Playing) Time.timeScale = 1f; }   // the one place the hit stop gives the clock back
        }
        for (int i = dmgNums.Count - 1; i >= 0; i--) { dmgNums[i].t -= dt; dmgNums[i].p += Vector3.up * dt * 1.2f; if (dmgNums[i].t <= 0f) dmgNums.RemoveAt(i); }

        revT -= dt;
        if (revT <= 0f && rev != null)
        {
            revT = 0.3f; float y = cc.transform.position.y;
            rev.reverbPreset = y > -1f ? AudioReverbPreset.Off : (y > -12f ? AudioReverbPreset.Hallway : AudioReverbPreset.Auditorium);
        }
        UpdateFlicker();
        Adapt(raw);
        // The five per-frame subsystems, timed every frame with fixed names, so a slow one is a number
        // in the panel and a line in the steps file instead of a guess. The clock is read either side of
        // each call and nowhere else: the measurement is the call.
        float ft = BlackoutDiag.NowMs;
        UpdateEnemies(dt);
        BlackoutDiag.FrameTimer(0, "update_enemies", BlackoutDiag.NowMs - ft);
        ft = BlackoutDiag.NowMs;
        UpdateGrenades(dt);
        BlackoutDiag.FrameTimer(1, "update_grenades", BlackoutDiag.NowMs - ft);
        // the light of the fight two blocks over. The sound is Ambience's; the glow pool is here.
        Vector3 farFlash;
        if (Ambience.TakeFlash(out farFlash))
        {
            SpawnGlow(farFlash, 1.6f, 7f, 0.10f, new Color(1f, 0.86f, 0.55f, 1f), false);
            FarSparkBurst(farFlash);
        }
        EchoTick(dt);
        FarTick(dt);
        ft = BlackoutDiag.NowMs;
        UpdateDebris(dt);
        BlackoutDiag.FrameTimer(2, "update_debris", BlackoutDiag.NowMs - ft);
        if (grenPressed || capGren) { ThrowGrenade(); capGren = false; }
        UpdateThrow(dt);
        ft = BlackoutDiag.NowMs;
        UpdateFx(dt);
        BlackoutDiag.FrameTimer(3, "update_fx", BlackoutDiag.NowMs - ft);
        ft = BlackoutDiag.NowMs;
        SoldierLod(dt);
        BlackoutDiag.FrameTimer(4, "soldier_lod", BlackoutDiag.NowMs - ft);
        if (hurtT > 0) hurtT -= dt;
        if (hitDirT > 0) hitDirT -= dt;
        // health comes back on its own after five seconds without taking a hit, the way CoD does it
        if (regenDelay > 0f) regenDelay -= dt;
        else if (!dead && health > 0f && health < 100f) health = Mathf.Min(100f, health + dt * 15f);
        UpdateGibs(dt);
        for (int fi = 0; fi < Level.Flicker.Count; fi++) { var fl = Level.Flicker[fi]; if (fl != null) fl.intensity = (Mathf.PerlinNoise(Time.time * (6f + fi), fi * 7.3f) > 0.35f) ? 1.1f : 0.15f; }
    }

    // ------------------------------------------------------- holding the frame rate
    // The preset is a guess about the phone; this is the measurement. If the last second ran under
    // the cap, the picture is drawn at fewer pixels, and only when the resolution is already at the
    // floor does the shadow distance give way. Nothing is switched off, so the look survives and
    // only the sharpness moves, which is the trade the user asked for: frames first, quality kept.
    float adaptT, adaptCool, perfLogT;
    const float AdaptFloor = 0.50f;
    bool emergencyDone;
    void Adapt(float dt)
    {
        perfLogT += dt;
        if (perfLogT > 15f)
        {
            perfLogT = 0f;
            Debug.Log("PERF: fps=" + Mathf.RoundToInt(avgFps) + " low=" + Mathf.RoundToInt(lowFps) + " cap=" + FpsSettings.fpsCap +
                      " preset=" + FpsSettings.preset + " resScale=" + FpsSettings.resScale.ToString("0.00") +
                      " shadowDistance=" + QualitySettings.shadowDistance + " msaa=" + FpsSettings.msaa +
                      " draw=" + DrawCalls + " setpass=" + SetPasses + " view=" + FpsSettings.viewDist);
        }
        adaptT += dt; adaptCool -= dt;
        if (adaptT < 1.5f || adaptCool > 0f || avgFps < 2f) return;
        adaptT = 0f;
        float target = Mathf.Max(20f, FpsSettings.fpsCap);
        // Far under the cap (he saw 6 fps of 60): stepping down a little at a time takes half a minute
        // of a slideshow. Go straight to the cheap path once: no shadows, no MSAA, no bloom, low scale.
        if (!emergencyDone && avgFps < Mathf.Min(24f, target * 0.4f))
        {
            emergencyDone = true;
            FpsSettings.shadows = 0; FpsSettings.msaa = 0; FpsSettings.bloom = 0; FpsSettings.preset = 1;
            FpsSettings.resScale = AdaptFloor;
            FpsSettings.Apply(); FpsSettings.ApplyResolution(); adaptCool = 4f;
            Debug.Log("PERF: EMERGENCY fps=" + Mathf.RoundToInt(avgFps) + " -> shadows off, msaa 0, bloom off, scale " + AdaptFloor);
            return;
        }
        if (avgFps < target * 0.90f)
        {
            if (FpsSettings.resScale > AdaptFloor + 0.001f)
            {
                FpsSettings.resScale = Mathf.Max(AdaptFloor, FpsSettings.resScale - 0.07f);
                FpsSettings.ApplyResolution(); adaptCool = 2.5f;
                Debug.Log("PERF: scale down fps=" + Mathf.RoundToInt(avgFps) + "/" + Mathf.RoundToInt(target) + " resScale=" + FpsSettings.resScale.ToString("0.00"));
            }
            else if (QualitySettings.shadowDistance > 22f)
            {
                QualitySettings.shadowDistance = Mathf.Max(22f, QualitySettings.shadowDistance - 8f); adaptCool = 3f;
                Debug.Log("PERF: shadow down fps=" + Mathf.RoundToInt(avgFps) + "/" + Mathf.RoundToInt(target) + " shadowDistance=" + QualitySettings.shadowDistance);
            }
        }
        else if (avgFps > target * 0.98f && FpsSettings.resScale < FpsSettings.TargetScale() - 0.001f)
        {
            FpsSettings.resScale = Mathf.Min(FpsSettings.TargetScale(), FpsSettings.resScale + 0.04f);
            FpsSettings.ApplyResolution(); adaptCool = 5f;
            Debug.Log("PERF: scale up fps=" + Mathf.RoundToInt(avgFps) + "/" + Mathf.RoundToInt(target) + " resScale=" + FpsSettings.resScale.ToString("0.00"));
        }
    }

    // What a soldier costs on a phone is not its triangles: it is the shadow pass and the eleven
    // small kit meshes and the rifle riding on its bones. Both are cut by distance on a slow tick,
    // so a soldier in front of the player keeps his shadow and one two streets away stops paying.
    float lodT;
    void SoldierLod(float dt)
    {
        lodT += dt; if (lodT < 0.4f) return; lodT = 0f;
        var p = cc.transform.position;
        float sd = QualitySettings.shadowDistance;
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e == null || e.t == null || e.rs == null) continue;
            float d = (e.t.position - p).magnitude;
            var sc = d <= sd ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            bool detail = d <= 45f;
            for (int r = 0; r < e.rs.Length; r++)
            {
                var rr = e.rs[r]; if (rr == null) continue;
                if (rr.shadowCastingMode != sc) rr.shadowCastingMode = sc;
                if (!(rr is SkinnedMeshRenderer) && rr.enabled != detail) rr.enabled = detail;
            }
        }
    }

    void StartReload()
    {
        reloadTotal = wpns[curW].reloadTime; reloadT = reloadTotal; reloadStage = 0; adsTarget = 0f;
        if (Sfx.I != null) Sfx.I.Reload();
        SoldierVoice.Say(SoldierVoice.Line.Reloading);
        PlayArms("reload", reloadLen);
        if (handsRig != null) handsRig.Reload();
        if (fpArms != null) fpArms.PlayReload();
        if (acrVm != null) acrVm.PlayReload(reloadTotal);
    }

    // Three named states and no transitions, so the code decides when each one starts: a transition
    // graph in a generated controller is the part that cannot be inspected before a build, and a
    // state nothing transitions to is never entered. A shot always wins; a reload never cuts a shot.
    void PlayArms(string st, float len)
    {
        if (armsAnimator == null) return;
        if (st == "reload" && armsState == "shoot" && armsT > 0f) return;
        armsAnimator.Play(st, 0, 0f);
        armsState = st; armsT = len;
    }

    void Footstep(float hs)
    {
        bool tile = cc.transform.position.y < -1f; int v = UnityEngine.Random.Range(0, 6);
        float vol = Mathf.Clamp(0.25f + hs * 0.08f, 0.2f, 0.8f) * (crouchT > 0.5f ? 0.5f : 1f) * FpsSettings.footsteps;
        if (Sfx.I != null) { Sfx.I.SetIndoor(tile); Sfx.I.Step(tile, vol); } else PlayFx(tile ? stepTile[v] : stepOut[v], vol);
    }

    void UpdateFlicker()
    {
        for (int i = 0; i < flickers.Count; i++)
        {
            if (flickers[i] == null) continue;
            float n = Mathf.PerlinNoise(Time.time * 9f + i * 17f, i * 3.1f);
            float on = n < 0.18f ? 0.15f : 1f;
            flickers[i].intensity = flickBase[i] * on;
        }
    }

    // HIT STOP. On a kill, and on a headshot, the world holds for forty-five milliseconds. That is
    // under three frames at sixty, which is the beat that makes a round read as landing on a body
    // instead of passing through it. It is spent on those two hits only: on every shot at eight
    // rounds a second the same dip stops reading as a rifle and starts reading as a stutter.
    // PLAYTEST: 45 ms at 0.08 scale - if it reads as a hitch rather than a punch, this number is
    // the one to move, and 0 here turns the whole thing off
    // THE ROUND LANDS ON HIM, not on a number. The hit clip is the same chest hit from every
    // direction, so the direction the round came from is carried by the body instead: it rocks away
    // from it, leans, twists, and takes a step back out of it, then settles. This is the one thing
    // the player feels on every single hit, which is why every path that takes health off a soldier
    // has to come through here - the player's own rounds included, which is where almost all of
    // them come from.
    // PLAYTEST: new - 0.28 s / 7 deg lean / 8 deg twist / 14 cm step back are first guesses
    void Flinch(Enemy v, Vector3 dir)
    {
        if (v == null || v.t == null) return;
        var push = v.t.InverseTransformDirection(dir); push.y = 0f;
        if (push.sqrMagnitude < 0.0001f) push = Vector3.back;
        push.Normalize();
        float pow = v.kind == 1 ? 1.4f : 1f;
        v.flinchDur = 0.28f; v.flinchT = 0f;
        v.flinchPitch = Mathf.Clamp(push.z, -1f, 1f) * 7f * pow;
        v.flinchRoll = -Mathf.Clamp(push.x, -1f, 1f) * 8f * pow;
        v.flinchLocal = new Vector3(push.x, 0f, push.z) * (0.14f * pow);
    }

    void HitStop()
    {
        if (state != St.Playing) return;
        hitStopT = 0.045f;
        Time.timeScale = 0.08f;
    }

    // ---------------------------------------------------------------- damage at range
    // A round lost nothing on the way out: a rifle took three rounds to drop a man at five metres
    // and the same three at eighty, and a shotgun still hurt at thirty. Each weapon now keeps its
    // full number inside its own distance and gives the rest back along a straight line. The floor
    // is set so the shot count at the far end is the one the weapon should be paying for the range
    // with: the rifle goes from three rounds to four, the SMG from five to eight, the pistol from
    // four to six, and the shotgun dies out completely past twenty two metres.
    // PLAYTEST: every distance and every floor below is a first guess, set by the shot count each
    // weapon should need at its far end, not by a measured table.
    float DmgMul(int wi, float dist)
    {
        float full, far, floorMul;
        switch (wi)
        {
            case 0: full = 25f; far = 65f; floorMul = 0.85f; break;   // RIFLE   34 -> 28.9, three rounds to four
            case 1: full = 12f; far = 40f; floorMul = 0.60f; break;   // PISTOL  30 -> 18,   four rounds to six
            case 2: full = 8f;  far = 32f; floorMul = 0.62f; break;   // SMG     22 -> 13.6, five rounds to eight
            case 3: full = 4f;  far = 22f; floorMul = 0.30f; break;   // SHOTGUN 15 a pellet -> 4.5
            case 6: full = 30f; far = 70f; floorMul = 0.88f; break;   // LMG     30 -> 26.4, still four rounds
            default: return 1f;                                       // KNIFE and SNIPER keep their number
        }
        if (dist <= full) return 1f;
        return Mathf.Lerp(1f, floorMul, Mathf.Clamp01((dist - full) / (far - full)));
    }

    void MeleeStab()
    {
        var w = wpns[curW];
        fireCd = w.cd; shotIdx++; recoilIdxT = 0.2f; recoilVis += 0.5f * Look.Recoil;
        if (handsRig != null) handsRig.KickAmount = 1f;   // the weapon answers the shot
        PlayFx(cHit, 1.15f);
        Vector3 origin = cam.position + cam.forward * 0.35f;
        RaycastHit hit;
        if (Physics.Raycast(new Ray(origin, cam.forward), out hit, 2.4f, ~0, QueryTriggerInteraction.Ignore))
        {
            var e = EnemyFrom(hit.collider.transform, enemies);
            if (e != null && e.team == TeamPlayer) e = null;
            if (e != null && e.hp > 0)
            {
                e.hp -= w.dmg; e.flash = 0.1f; e.alert = true; Flinch(e, cam.forward);
                if (Sfx.I != null) Sfx.I.Hit(2, e.hp <= 0);
                dmgNums.Add(new DmgNum { p = hit.point, v = w.dmg, t = 0.9f, head = 0f });
                if (e.h != null && e.hp > 0) e.h.Play(Human.A.Hit);
                hitMarkerT = 0.2f; hitKill = false;
                if (FpsSettings.blood > 0) { if (e.h != null) Human.Bloody(e.h.visual, 0.5f); else Human.Bloody(e.t, 0.5f); }
                BloodBurst(hit.point, cam.forward, e.hp <= 0);
                BloodDecal(hit.point, hit.normal);
                if (e.hp <= 0)
                {
                    kills++; matchKills++; if (Campaign.Running) stageKills++; streak++; if (streak > bestStreak) bestStreak = streak; hitKill = true; teamKills[TeamPlayer]++; LastKillAt = Time.time; Say(e, voiceDeath, 1f, 0f); Progress.AddKill(false); HitStop();
                    if (Mission.Cur.kind == Scenario.Assault && ObjectiveKills >= Mission.Cur.kills) ObjectiveDone();
                    if (Sfx.I != null) { if (kills % 5 == 0) Sfx.I.Streak(); else if (kills % 3 == 0) Sfx.I.Reward(0.5f); }
                    if (e.h != null) { e.h.Die(); e.col.enabled = false; e.hcol.enabled = false; } else e.t.gameObject.SetActive(false);
                    FeedAdd(PlayerTag(), FoeName(e), false, true);
                }
            }
            else
            {
                AddHole(hit.point, hit.normal); SpawnPuff(hit.point, 1, new Color(0.5f, 0.46f, 0.42f)); HitFx(hit);
                CarHit(hit.collider.transform, w.dmg);
                // and the destruction pack gets the same ray: a vehicle takes damage and burns, a barrier
                // or a door breaks, and a surface keeps its own impact mark. It decides for itself whether
                // the collider is one of its own, so a hit on the world costs one dictionary miss.
                if (PerfOverlay.DestructionOn) Blackout.Destruction.BlackoutDamage.Apply(hit, w.dmg, 3f, gameObject);
            }
        }
    }

    // the load switch behind the readout: the city stays, and the men and the destruction come and go so
    // the same view can be measured three ways without a new build
    void ApplyLoadMode()
    {
        bool men = PerfOverlay.LoadMode >= 1;
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e == null || e.t == null) continue;
            if (e.t.gameObject.activeSelf != men) e.t.gameObject.SetActive(men);
        }
        Debug.Log("PERF: load mode " + PerfOverlay.LoadName + " enemies=" + (men ? "on" : "off") +
                  " destruction=" + (PerfOverlay.DestructionOn ? "on" : "off"));
    }

    int LowAmmo() { return Mathf.Max(5, Mathf.RoundToInt(wpns[curW].mag * 0.25f)); }

    // when the last round left a barrel, which is what turns a street from its night bed to its war bed
    public static float LastShotAt;
    // when a man last went down, whoever put him down: the radio's "target down" needs a kill to
    // answer to, and without this it had no way to know one had happened
    public static float LastKillAt = -99f;

    // THE SHOT NEVER TOUCHES THE MAN WHO FIRED IT. Both traces in Shoot used to run against ~0, every
    // layer, and the only thing that kept a round off the player's own body was the muzzle sitting half
    // a metre in front of him. The mask drops the player's body layer, and the trace also skips his own
    // colliders by reference, because his CharacterController sits on the default layer where a mask
    // cannot pick him out without picking out the world with him.
    int shotMask = -1;
    int ShotMask()
    {
        if (shotMask >= 0) return shotMask;
        shotMask = ~0 & ~(1 << PlayerBody.BodyLayer);
        return shotMask;
    }

    bool OwnBody(Collider c)
    {
        if (c == null) return false;
        if (cc != null && c == cc) return true;
        return cc != null && c.transform.IsChildOf(cc.transform);
    }

    bool ShotTrace(Vector3 origin, Vector3 dir, out RaycastHit hit, float dist)
    {
        hit = default(RaycastHit);
        int mask = ShotMask();
        RaycastHit h;
        if (!Physics.Raycast(new Ray(origin, dir), out h, dist, mask, QueryTriggerInteraction.Ignore)) return false;
        if (!OwnBody(h.collider)) { hit = h; return true; }
        // he is standing inside his own round: walk past his colliders to the first thing behind them
        var all = Physics.RaycastAll(new Ray(origin, dir), dist, mask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue; bool got = false;
        for (int i = 0; i < all.Length; i++)
        {
            if (OwnBody(all[i].collider)) continue;
            if (all[i].distance < best) { best = all[i].distance; hit = all[i]; got = true; }
        }
        return got;
    }

    void Shoot()
    {
        LastShotAt = Time.time;
        if (curW == 4) { MeleeStab(); return; }
        var w = wpns[curW];
        fireCd = w.cd; ammo--; if (ammo == LowAmmo()) PlayFx(cBeep, 0.55f); shotIdx++; recoilIdxT = 0.28f; shotsFired++;
        ShotHeard(cam.position);
        float ae = 1f - 0.35f * adsT;
        // ---- THE SHAPE OF A BURST. Rounds one to three are the ones he controls: the same kick each
        // time, the same small sideways toss. From the fourth the climb grows until the ninth, and
        // after that the gun is a hose. That increase is what makes a burst feel like a weapon instead
        // of a laser with a shake on it.
        // PLAYTEST: old value was w.kick * Lerp(0.8, 1.3, shotIdx/10) - a slow ten-round ramp that
        // never passed 1.3x, so round thirty cost barely more than round one.
        // THE GATE. Optional patch, applied last: with it, the new recoil belongs to the ACR alone and
        // every other weapon in the table keeps the numbers it shipped with, line for line. Without it
        // the new curve is the rule for the whole arsenal.
        bool acrFeel = WeaponCatalog.All[curW].id == "acr";
        float burst = Mathf.Clamp01((shotIdx - 3) / 6f);
        float vk = acrFeel ? w.kick * Mathf.Lerp(0.90f, 1.90f, burst) * ae
                           : w.kick * Mathf.Lerp(0.8f, 1.3f, Mathf.Clamp01(shotIdx / 10f)) * ae;
        // PLAYTEST: the horizontal was a fixed table walked in the same order every magazine, which a
        // player learns in ten minutes and then beats. It is now a coin toss inside a band that widens
        // with the burst: +-0.10 deg on the controlled rounds, +-0.34 deg once it is a hose.
        float hk = acrFeel ? UnityEngine.Random.Range(-1f, 1f) * Mathf.Lerp(0.10f, 0.34f, burst) * ae
                           : Pat(curW, shotIdx) * 2.2f * ae + UnityEngine.Random.Range(-0.05f, 0.05f);
        idleT = 0f;
        pitch -= vk; yaw += hk; recoilVis += vk * 1.2f; recoil = 1f; spreadAdd += 0.22f;
        recoilClimb += vk;
        if (handsRig != null) handsRig.Fire();
        MuzzleFlash();
        if (curW != 4)
        {
            // brass leaves the ejection port behind the barrel, never the muzzle
            EjectShell(muzzle.position - cam.forward * 0.34f + cam.right * 0.03f + cam.up * 0.03f, cam.forward);
            if (Sfx.I != null) Sfx.I.Casing(GroundSurface());
        }
        float gv = (curW == 1 ? 0.85f : 1f) * (attSup ? 0.5f : 1f);
        // one of five real takes, and its room-tail twin when the player is under a roof
        int gi = UnityEngine.Random.Range(0, 5);
        AudioClip sOut, sIn;
        // THE PLAYER'S RIFLE FIRES THE RECORDED 5.56 TAKES, NOT THE SHORT LIBRARY CLIPS. gun_rifle_near1..4
        // are the AR-15 / M4 recordings from The Free Firearm Sound Library (CC0): 1.3-1.4 s, with the
        // room tail inside them, which is what a real shot sounds like. rifle1..5 were 0.5-0.7 s and read
        // as synthetic next to them. The distant takes, and every other weapon, are untouched.
        if (curW == 0)
        {
            int ri = UnityEngine.Random.Range(0, 4);
            sOut = gunNear[ri];
            sIn = gunNear[ri];
            if (sOut == null) { sOut = gunC[gi]; sIn = gunCIn[gi]; }
            // the take the player picked for this rifle wins over the library clips
            if (akmFire != null) { sOut = akmFire; sIn = akmFire; }
        }
        else if (curW == 3 || curW == 5) { sOut = gunSh[gi]; sIn = gunShIn[gi]; }
        else if (curW == 6) { sOut = gunC[gi]; sIn = gunCIn[gi]; }
        else
        {
            var so = curW == 1 ? gunP : gunS;
            var si = curW == 1 ? gunPIn : gunSIn;
            sOut = so[gi]; sIn = si[gi];
        }
        if (sOut == null) sOut = gunC[0];
        if (Roofed() && sIn != null) sOut = sIn;
        // the pistol has its own bang in the package, and its own muzzle flip in the same clip; the
        // rifle and the machine gun use the freesound takes when they are in the build; everything
        // else keeps the generated sound it already had
        var fsGun = Sfx.I != null ? Sfx.I.FsGun(curW) : null;
        if (curW == 1 && tt33 != null) tt33.Fire();
        else if (fsGun != null) Sfx.I.PlayRaw(fsGun, gv);
        else if (curW == 3) PlayGun(sOut, gv);
        else if (curW == 5) PlayGun(sOut, gv * 1.15f);
        else if (curW == 6) PlayGun(sOut, gv * 0.95f);
        else PlayGun(sOut, gv);
        // THE ROOM TAIL. Under a roof the dry take is the whole shot; out in the open the same shot with its
        // tail comes in underneath it at a third of the volume, which is what makes the street sound like a
        // street without the tail ever sitting on top of the footsteps.
        if (curW == 0 && akmFireFar != null && !Roofed() && akmFire != null) PlayGun(akmFireFar, gv * 0.32f);
        // smoke leaves the muzzle after the flash: a small puff that grows, fades and comes from the
        // pool, so a burst leaves a haze over the barrel instead of a new object per bullet
        if (muzzle != null) SpawnGlow(muzzle.position + cam.forward * 0.18f, 0.04f, 0.15f, 0.70f, new Color(0.72f, 0.73f, 0.76f, 0.15f), true);

        // aim assist: bends the shot toward a target already close to the crosshair, never past it
        Vector3 aimFwd = cam.forward;
        if (FpsSettings.autoAim > 0)
        {
            // A bend of five degrees moved the impact visibly off the crosshair, which in a shooter
            // reads as a broken gun. The gentle level is now 1.5 degrees, which only decides a shot
            // that was already going to graze, and the strong level 4.
            float cone = FpsSettings.autoAim >= 2 ? 4f : 1.5f, best = cone; Vector3 bestDir = aimFwd; bool found = false;
            foreach (var ae2 in enemies)
            {
                if (ae2.team == TeamPlayer || ae2.hp <= 0 || !ae2.t.gameObject.activeSelf) continue;
                Vector3 to = (ae2.t.position + Vector3.up * 0.35f) - cam.position;
                float ang = Vector3.Angle(aimFwd, to);
                if (ang < best) { best = ang; bestDir = to.normalized; found = true; }
            }
            if (found) aimFwd = Vector3.Slerp(aimFwd, bestDir, FpsSettings.autoAim >= 2 ? 0.6f : 0.35f).normalized;
        }
        // Hitscan. The eye finds where the crosshair points, the shot itself leaves the barrel and
        // lands on that point in the same frame: damage and the impact mark are applied on the hit.
        float aimDist = 120f;
        RaycastHit camHit;
        if (ShotTrace(cam.position, aimFwd, out camHit, 120f))
            aimDist = Mathf.Max(camHit.distance, 1f);
        int pellets = curW == 3 ? 8 : 1;
        // FIRST ROUND, WHERE THE BARREL POINTS. The bloom of a burst is a cost the player pays for
        // holding the trigger; the round that starts it is not part of that, and a rifle that misses
        // its first shot from a still stance reads as broken rather than as hard.
        // PLAYTEST: new - the first round of a burst carried the full standing spread (0.42 deg on the
        // ACR). It is now capped at 0.05 deg, and the cap still widens by a third under fire.
        float shotSpread = (acrFeel && shotIdx <= 1) ? Mathf.Min(spread, 0.05f) * (suppressT > 0f ? 1.35f : 1f) : spread;
        for (int pel = 0; pel < pellets; pel++)
        {
            Vector2 r = UnityEngine.Random.insideUnitCircle * Mathf.Tan((curW == 3 ? 3.4f : shotSpread) * Mathf.Deg2Rad);
            Vector3 dir = (aimFwd + cam.right * r.x + cam.up * r.y).normalized;
            Vector3 aimPoint = cam.position + dir * aimDist;
            Vector3 origin = muzzle != null ? muzzle.position : cam.position;
            Vector3 mdir = (aimPoint - origin).normalized;
            RaycastHit hit;
            bool got = ShotTrace(origin, mdir, out hit, 120f);
            // barrel pressed into a wall: the muzzle ray would hit the wall beside the player, so
            // fall back to the eye for that shot
            if (got && hit.distance < 0.5f && origin != cam.position)
            {
                origin = cam.position; mdir = dir;
                got = ShotTrace(origin, mdir, out hit, 120f);
            }
            Vector3 end = got ? hit.point : origin + mdir * 120f;
            // SUPPRESSION, THE PLAYER'S SIDE. A round that cracks past a man without touching him still
            // tells him where it came from and how close it was. Anything inside two metres of the
            // line of flight ducks and loses its aim for a moment.
            foreach (var o in enemies)
            {
                if (o == null || o.hp <= 0f || o.team == TeamPlayer || !o.t.gameObject.activeSelf) continue;
                var toE = o.t.position + Vector3.up * 1.2f - origin;
                float along = Vector3.Dot(toE, mdir);
                if (along <= 0f || along > 120f) continue;
                if ((toE - mdir * along).magnitude < 2f) o.suppT = 1.6f;
            }
            if (got)
            {
            var e = EnemyFrom(hit.collider.transform, enemies);
            if (e != null && e.team == TeamPlayer) e = null;
            if (e != null && e.hp > 0)
            {
                bool head = hit.collider.gameObject.name == "Head";
                // PLAYTEST: the round did not care how far it had flown. Old: e.hp -= head ? 100f : w.dmg;
                // A head stays a head at any distance, so only the body takes the curve; a rifle head
                // shot at seventy metres that stopped killing would read as a broken gun, not as range.
                float dmg = head ? 100f : w.dmg * DmgMul(curW, hit.distance);
                e.hp -= dmg; e.flash = 0.08f; e.alert = true; Flinch(e, dir);
                // THE MAN HE SHOT REACTS LIKE A MAN WHO HAS BEEN SHOT. The player's round is applied
                // right here and never goes through HitBot, so it skipped every reaction the enemies'
                // own fire gets: the man did not turn toward the shooter, did not learn where it came
                // from, never broke for cover from being hit, and said nothing. He does all of it now,
                // and the flinch above is the half of it that was already there.
                // PLAYTEST: new - the same fields HitBot sets for a squad round, applied to the player's.
                e.wantCover = true;
                e.hitFrom = cam.position;
                e.shotAtT = Time.time;
                e.aware = Mathf.Max(e.aware, 0.85f);
                e.react = Mathf.Max(e.react, 0.12f);
                e.lookAt = cam.position;
                if (e.hp > 0) Say(e, voicePain, 0.8f, 1.2f);
                if (Sfx.I != null) Sfx.I.Hit(head ? 1 : 0, e.hp <= 0);
                dmgNums.Add(new DmgNum { p = hit.point, v = dmg, t = 0.9f, head = head ? 1f : 0f });
                if (e.h != null && e.hp > 0) e.h.Play(Human.A.Hit); hitMarkerT = 0.18f; hitKill = false; PlayFx(cHit, 0.9f); BloodBurst(hit.point, dir, e.hp <= 0); BloodDecal(hit.point, hit.normal); shotsHit++;
                Buzz(e.hp <= 0 ? 34 : (head ? 20 : 12));
                // a headshot is worth the same beat a kill is, whether or not it kills
                if (head) HitStop();
                if (FpsSettings.blood > 0) { if (e.h != null) Human.Bloody(e.h.visual, 0.34f); else Human.Bloody(e.t, 0.34f); }
                if (e.hp <= 0)
                {
                    kills++; matchKills++; if (Campaign.Running) stageKills++; streak++; if (streak > bestStreak) bestStreak = streak; hitKill = true; teamKills[TeamPlayer]++; LastKillAt = Time.time; Say(e, voiceDeath, 1f, 0f); Progress.AddKill(false); HitStop();
                    if (Mission.Cur.kind == Scenario.Assault && ObjectiveKills >= Mission.Cur.kills) ObjectiveDone();
                    if (Sfx.I != null) { if (kills % 5 == 0) Sfx.I.Streak(); else if (kills % 3 == 0) Sfx.I.Reward(0.5f); }
                    if (e.h != null) { e.h.Die(); e.col.enabled = false; e.hcol.enabled = false; } else e.t.gameObject.SetActive(false);
                    FeedAdd(PlayerTag(), FoeName(e), head, true);
                    // this is the player's own shot - the shooter is known here, it is not inferred
                    // from a missing one - so the taunt belongs to this path and to nothing else
                    if (e.team == TeamRival) CommanderVoice.Say(CommanderVoice.Line.TauntKill);
                }
            }
            if (e == null) AddHole(hit.point, hit.normal);
            if (e == null)
            {
                var bk = BrkFrom(hit.collider.transform);
                if (bk != null && !bk.broken) { bk.hp--; if (bk.hp <= 0) Shatter(bk, hit.point); }
                // and the demolition system gets the same round: a door leaf, a lamp head, a window
                // frame, anything registered. What it breaks falls where it lands and stays there.
                if (PerfOverlay.DestructionOn) Blackout.Destruction.BlackoutDemolition.Hit(hit, w.dmg, 3f, gameObject);
            }
            Spark(hit.point + hit.normal * 0.02f);
            if (e == null) SpawnPuff(hit.point, 1, new Color(0.50f, 0.46f, 0.42f));
            if (e == null) HitFx(hit);
            }
            AddTracer(origin, end);
        }
        lastShotT = Time.time;
    }

    // ---------------------------------------------------------------- impact marks and blood
    // Bullet holes and blood stay where they land. Pool caps: 400 holes, 160 blood marks; after that the oldest is reused.
    readonly List<Transform> holes = new List<Transform>(), bloods = new List<Transform>(); int holeI, bloodI;
    Mesh discMesh, blobMesh;
    class Gib { public Transform t; public Vector3 v; public float life; }
    readonly List<Gib> gibPool = new List<Gib>();
    Mesh gibMesh;
    // Sixteen cubes per hit, each with its own mesh, collider and renderer, is what made the frame
    // drop in a firefight. The cubes are made once and go back to the pool.
    Gib GibFor()
    {
        for (int i = 0; i < gibPool.Count; i++) if (gibPool[i].life <= 0f) return gibPool[i];
        if (gibPool.Count >= 64) return gibPool[0];
        if (gibMesh == null)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gibMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
        }
        var go = new GameObject("Gib");
        var mf = go.AddComponent<MeshFilter>(); mf.sharedMesh = gibMesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = matRed; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.SetActive(false);
        var g = new Gib { t = go.transform, life = 0f };
        gibPool.Add(g);
        return g;
    }
    readonly List<Gib> gibs = new List<Gib>();

    // ---- grenades, breakables and debris
    class Gren { public Transform t; public Vector3 v; public float fuse; public int bounces; }
    readonly List<Gren> grenades = new List<Gren>();
    int grenCount = 3; const int GrenMax = 3; float grenCd; bool grenPressed;
    float shakeT, shakeAmp;
    Material matBrick, matGren; AudioClip cBeep;
    AudioClip[] cBoom, cBoomSmall; AudioClip cCallContact, cCallReload, cCallGrenade, cCallFire, cCallDown, cCallMove, cCallCover, cCallKill;
    class Brk { public Transform t; public List<Transform> parts = new List<Transform>(); public int kind, hp; public bool broken; public BoxCollider col; }
    readonly List<Brk> brks = new List<Brk>();
    class Deb { public Transform t; public Rigidbody rb; public float life; }
    readonly List<Deb> debs = new List<Deb>();
    class Puff { public Transform t; public float life, max; public Vector3 v; public Vector3 s0; }
    readonly List<Puff> puffs = new List<Puff>();
    readonly HashSet<Transform> burntCars = new HashSet<Transform>();
    System.Random markRng = new System.Random(5);

    Mesh MakeDisc(int n, float r, float jitter, int seed)
    {
        var rnd = new System.Random(seed);
        var v = new List<Vector3>(); var t = new List<int>(); var nr = new List<Vector3>();
        v.Add(Vector3.zero); nr.Add(Vector3.back);
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n, rr = r * (1f - jitter + jitter * 2f * (float)rnd.NextDouble());
            v.Add(new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr, 0)); nr.Add(Vector3.back);
        }
        for (int i = 0; i < n; i++) { int a = 1 + i, b = 1 + (i + 1) % n; t.Add(0); t.Add(a); t.Add(b); t.Add(0); t.Add(b); t.Add(a); }
        var m = new Mesh(); m.SetVertices(v); m.SetNormals(nr); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
    }

    Transform MakeMark(Mesh m, Material mat)
    {
        var g = new GameObject("Mark");
        g.AddComponent<MeshFilter>().sharedMesh = m;
        var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        return g.transform;
    }

    // 0 concrete, 1 metal, 2 wood, 3 dirt: the surface decides the sparks, the dust colour and the sound.
    int SurfaceOf(RaycastHit h)
    {
        var t = h.collider != null ? h.collider.transform : null;
        string n = t != null ? t.name : "";
        if (n.StartsWith("Car")) return 1;
        var r = h.collider != null ? h.collider.GetComponent<Renderer>() : null;
        var m = r != null ? r.sharedMaterial : null;
        if (m != null)
        {
            if (m == matCrate) return 2;
            if (m == matDark || m == matGun || m == matGren) return 1;
        }
        if (n.Contains("Crate") || n.Contains("Wood") || n.Contains("Plank")) return 2;
        if (n.Contains("Dirt") || n.Contains("Sand") || n.Contains("Ground")) return 3;
        return 0;
    }

    // The brass lands on whatever is under the player. It uses the same classifier the bullet impacts
    // use, folded onto the three surfaces the casing pack ships: 0 asphalt, 1 metal, 2 wood. Dirt and
    // sand have no casing take, so they fall to asphalt rather than going silent.
    int GroundSurface()
    {
        RaycastHit gh;
        if (!Physics.Raycast(cc.transform.position + Vector3.up * 0.15f, Vector3.down, out gh, 2.4f, NavMask, QueryTriggerInteraction.Ignore)) return 0;
        int s = SurfaceOf(gh);
        return s > 2 ? 0 : s;
    }

    void HitFx(RaycastHit h)
    {
        int s = SurfaceOf(h);
        if (Vfx.Ready) Vfx.Impact(h.point, h.normal, s);
        if (Sfx.I != null)
        {
            Sfx.I.Impact(s);
            if (s == 1 && UnityEngine.Random.value < 0.4f) Sfx.I.Ricochet();
        }
    }

    void AddHole(Vector3 p, Vector3 n)
    {
        if (discMesh == null) { discMesh = MakeDisc(10, 1f, 0.35f, 3); blobMesh = MakeDisc(14, 1f, 0.55f, 9); }
        Transform root;
        if (holes.Count < 400)
        {
            root = new GameObject("Hole").transform;
            var chip = MakeMark(discMesh, matDark); chip.SetParent(root, false); chip.localScale = Vector3.one * 0.075f; chip.localPosition = Vector3.zero;
            var core = MakeMark(discMesh, matGun); core.SetParent(root, false); core.localScale = Vector3.one * 0.028f; core.localPosition = new Vector3(0, 0, -0.004f);
            holes.Add(root);
        }
        else { root = holes[holeI]; holeI = (holeI + 1) % holes.Count; }
        root.position = p + n * 0.012f;
        root.rotation = Quaternion.LookRotation(-n, Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up) * Quaternion.Euler(0, 0, markRng.Next(360));
    }

    void AddBlood(Vector3 p, Vector3 n, float size)
    {
        if (FpsSettings.blood == 0) return;
        if (discMesh == null) { discMesh = MakeDisc(10, 1f, 0.35f, 3); blobMesh = MakeDisc(14, 1f, 0.55f, 9); }
        for (int k = 0; k < 3; k++)
        {
            Transform t;
            if (bloods.Count < 160) { t = MakeMark(blobMesh, matRed); t.GetComponent<Renderer>().sharedMaterial = matRed; bloods.Add(t); }
            else { t = bloods[bloodI]; bloodI = (bloodI + 1) % bloods.Count; }
            float sz = size * (k == 0 ? 1f : 0.35f + 0.25f * (float)markRng.NextDouble());
            Vector3 off = k == 0 ? Vector3.zero : Quaternion.LookRotation(n) * new Vector3((float)markRng.NextDouble() - 0.5f, (float)markRng.NextDouble() - 0.5f, 0) * size * 2.2f;
            t.position = p + off + n * (0.014f + 0.002f * k);
            t.rotation = Quaternion.LookRotation(-n, Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up) * Quaternion.Euler(0, 0, markRng.Next(360));
            t.localScale = new Vector3(sz, sz * (0.6f + 0.5f * (float)markRng.NextDouble()), 1f);
        }
    }

    void BloodBurst(Vector3 p, Vector3 dir, bool kill)
    {
        if (FpsSettings.blood == 0) return;
        int n = FpsSettings.blood == 1 ? (kill ? 8 : 4) : (kill ? 16 : 7);
        for (int i = 0; i < n; i++)
        {
            var g = GibFor();
            if (g == null) break;
            g.t.gameObject.SetActive(true);
            g.t.position = p; g.t.localScale = Vector3.one * (0.03f + 0.04f * (float)markRng.NextDouble());
            var v = dir * (1.5f + 3f * (float)markRng.NextDouble()) + new Vector3((float)markRng.NextDouble() - 0.5f, 0.2f + (float)markRng.NextDouble(), (float)markRng.NextDouble() - 0.5f) * 2.5f;
            g.v = v; g.life = 1.6f;
            gibs.Add(g);
        }
        // splash on the surface behind the target
        RaycastHit h;
        if (FpsSettings.blood == 2 && Physics.Raycast(p, dir, out h, 4f, NavMask, QueryTriggerInteraction.Ignore)) AddBlood(h.point, h.normal, kill ? 0.3f : 0.18f);
        if (FpsSettings.blood == 2 && kill && Physics.Raycast(p, Vector3.down, out h, 4f, NavMask, QueryTriggerInteraction.Ignore)) AddBlood(h.point, h.normal, 0.55f);
    }

    void UpdateGibs(float dt)
    {
        for (int i = gibs.Count - 1; i >= 0; i--)
        {
            var g = gibs[i]; g.life -= dt; g.v += Vector3.down * 9.8f * dt;
            Vector3 np = g.t.position + g.v * dt; RaycastHit h;
            if (Physics.Linecast(g.t.position, np, out h, NavMask, QueryTriggerInteraction.Ignore))
            {
                AddBlood(h.point, h.normal, 0.05f + 0.07f * (float)markRng.NextDouble());
                g.life = 0f; g.t.gameObject.SetActive(false); gibs.RemoveAt(i); continue;
            }
            g.t.position = np;
            if (g.life <= 0) { g.t.gameObject.SetActive(false); gibs.RemoveAt(i); }
        }
    }

    // ---------------------------------------------------------------- breakables
    void BuildBreakables()
    {
        var w = Level.Waypoints;
        if (w == null || w.Count == 0) return;
        int step = Mathf.Max(1, w.Count / 34), made = 0;
        for (int i = 0; i < w.Count && made < 30; i += step)
        {
            var baseP = w[i];
            RaycastHit h;
            if (!Physics.Raycast(baseP + Vector3.up * 3.5f, Vector3.down, out h, 9f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (Vector3.Distance(h.point, Level.PlayerStart) < 7f) continue;
            var off = new Vector3(Mathf.Cos(i * 1.7f), 0f, Mathf.Sin(i * 1.7f)) * 1.7f;
            var pos = h.point + off;
            if (Physics.CheckBox(pos + Vector3.up * 1.0f, new Vector3(0.55f, 1.0f, 0.55f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (made % 3 == 2) MakeCrate(pos, i * 37f); else MakeBrickPillar(pos, i * 53f);
            made++;
        }
    }

    void MakeBrickPillar(Vector3 pos, float yaw)
    {
        var holder = new GameObject("BreakBrick").transform;
        holder.position = pos; holder.rotation = Quaternion.Euler(0f, yaw % 360f, 0f);
        var b = new Brk { t = holder, kind = 0, hp = 6 };
        for (int r = 0; r < 7; r++)
            for (int c = 0; c < 3; c++)
            {
                float jit = (r % 2) * 0.055f;
                var brick = PartM(holder, new Vector3(-0.19f + c * 0.19f + jit, 0.085f + r * 0.172f, 0f), new Vector3(0.178f, 0.163f, 0.16f), matBrick);
                brick.gameObject.name = "Brick";
                b.parts.Add(brick);
            }
        var col = holder.gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.61f, 0f); col.size = new Vector3(0.62f, 1.25f, 0.22f);
        b.col = col; brks.Add(b);
    }

    void MakeCrate(Vector3 pos, float yaw)
    {
        var holder = new GameObject("BreakCrate").transform;
        holder.position = pos; holder.rotation = Quaternion.Euler(0f, yaw % 360f, 0f);
        var b = new Brk { t = holder, kind = 1, hp = 4 };
        const float S = 0.5f;
        b.parts.Add(PartM(holder, new Vector3(0f, S * 2f, 0f), new Vector3(S * 2f, 0.05f, S * 2f), matCrate));
        b.parts.Add(PartM(holder, new Vector3(0f, 0.03f, 0f), new Vector3(S * 2f, 0.05f, S * 2f), matCrate));
        b.parts.Add(PartM(holder, new Vector3(0f, S, S), new Vector3(S * 2f, S * 2f, 0.05f), matCrate));
        b.parts.Add(PartM(holder, new Vector3(0f, S, -S), new Vector3(S * 2f, S * 2f, 0.05f), matCrate));
        b.parts.Add(PartM(holder, new Vector3(S, S, 0f), new Vector3(0.05f, S * 2f, S * 2f), matCrate));
        b.parts.Add(PartM(holder, new Vector3(-S, S, 0f), new Vector3(0.05f, S * 2f, S * 2f), matCrate));
        var col = holder.gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, S, 0f); col.size = new Vector3(S * 2f, S * 2f, S * 2f);
        b.col = col;
        // The crate is the one prop in the map with a ready-made shard set, so it breaks into the
        // pack's six real pieces instead of the six flat plates this used to fall into. It is
        // deliberately not added to brks: two break systems on one prop break it twice, once with
        // plates and once with shards, in the same frame.
        var dh = holder.gameObject.AddComponent<Blackout.Destruction.BlackoutHealth>();
        dh.maxHealth = 60f;
        var df = holder.gameObject.AddComponent<Blackout.Destruction.BlackoutFracture>();
        df.shardResourceFolder = "Blackout/Shards/Crate";
        df.shardsPerBreak = 6;
        df.impulse = 2.4f;
    }

    Brk BrkFrom(Transform hit)
    {
        var r = hit;
        while (r != null && !r.name.StartsWith("Break")) r = r.parent;
        if (r == null) return null;
        foreach (var b in brks) if (b.t == r) return b;
        return null;
    }

    // ---------------------------------------------------------------- grenades and explosions
    // The throw is three beats: the hand pulls back with the grenade, the pin comes out, the arm
    // swings forward and the grenade leaves the hand at the release frame. It used to spawn in front
    // of the camera and fly off, which read as the grenade appearing out of nowhere.
    void ThrowGrenade()
    {
        if (grenCount <= 0 || grenCd > 0f || throwT > 0f) return;
        grenCount--; grenCd = 0.9f; throwT = ThrowDur; throwPin = false;
        throwFrom = handL != null ? handL.localPosition : new Vector3(-0.06f, -0.05f, 0.36f);
    }

    void UpdateThrow(float dt)
    {
        if (throwT <= 0f) return;
        float before = 1f - throwT / ThrowDur;
        throwT -= dt;
        float p = 1f - Mathf.Max(0f, throwT) / ThrowDur;
        if (!throwPin && p >= 0.30f) { throwPin = true; PlayFx(cMagOut, 0.5f); }
        if (before < 0.52f && p >= 0.52f) ReleaseGrenade();
    }

    static float Smooth01(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    // the left hand is the free one, so it throws while the right keeps the rifle
    void ThrowPose()
    {
        if (handL == null) return;
        handL.gameObject.SetActive(true);
        float p = 1f - Mathf.Max(0f, throwT) / ThrowDur;
        var wind = new Vector3(0.26f, -0.26f, 0.10f);
        var rel = new Vector3(0.04f, -0.06f, 0.46f);
        Vector3 pos;
        float pitchHand;
        if (p < 0.32f) { float t = Smooth01(p / 0.32f); pos = Vector3.Lerp(throwFrom, wind, t); pitchHand = Mathf.Lerp(0f, -70f, t); }
        else if (p < 0.52f) { float t = Smooth01((p - 0.32f) / 0.20f); pos = Vector3.Lerp(wind, rel, t); pitchHand = Mathf.Lerp(-70f, 35f, t); }
        else { float t = Smooth01((p - 0.52f) / 0.48f); pos = Vector3.Lerp(rel, throwFrom, t); pitchHand = Mathf.Lerp(35f, 0f, t); }
        handL.localPosition = pos;
        handL.localRotation = Quaternion.Euler(pitchHand, 0f, 0f);
    }

    void ReleaseGrenade()
    {
        // the shout belongs to the throw, not to a grenade landing near him. It is the player's own
        // throw, so it is "Fire in the hole!", not the warning for one coming at him.
        SoldierVoice.Say(SoldierVoice.Line.Throw);
        Vector3 from = handL != null ? handL.position : cam.position + cam.forward * 0.45f;
        var go = new GameObject("Grenade");
        go.transform.position = from;
        // a body with a fuse and a lever, not a sphere with a box on it
        var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(go.transform, false);
        body.transform.localScale = new Vector3(0.075f, 0.042f, 0.075f);
        body.GetComponent<Renderer>().sharedMaterial = matGren;
        body.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(cap.GetComponent<Collider>());
        cap.transform.SetParent(go.transform, false);
        cap.transform.localPosition = new Vector3(0f, 0.050f, 0f);
        cap.transform.localScale = new Vector3(0.030f, 0.010f, 0.030f);
        cap.GetComponent<Renderer>().sharedMaterial = matDark;
        cap.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var lev = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(lev.GetComponent<Collider>());
        lev.transform.SetParent(go.transform, false);
        lev.transform.localPosition = new Vector3(0.012f, 0.028f, -0.030f);
        lev.transform.localScale = new Vector3(0.008f, 0.062f, 0.014f);
        lev.GetComponent<Renderer>().sharedMaterial = matDark;
        lev.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // the bottom of the body and the pin ring: two more primitives, and the thing stops reading as
        // a tin can with a stick on it. At most three are alive at once, so it costs nothing
        var foot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(foot.GetComponent<Collider>());
        foot.transform.SetParent(go.transform, false);
        foot.transform.localPosition = new Vector3(0f, -0.043f, 0f);
        foot.transform.localScale = new Vector3(0.062f, 0.006f, 0.062f);
        foot.GetComponent<Renderer>().sharedMaterial = matDark;
        foot.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(band.GetComponent<Collider>());
        band.transform.SetParent(go.transform, false);
        band.transform.localPosition = new Vector3(0f, 0.012f, 0f);
        band.transform.localScale = new Vector3(0.077f, 0.004f, 0.077f);
        band.GetComponent<Renderer>().sharedMaterial = matGun;
        band.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(ring.GetComponent<Collider>());
        ring.transform.SetParent(go.transform, false);
        ring.transform.localPosition = new Vector3(0.030f, 0.050f, 0f);
        ring.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        ring.transform.localScale = new Vector3(0.022f, 0.003f, 0.022f);
        ring.GetComponent<Renderer>().sharedMaterial = matDark;
        ring.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var v = cam.forward * 16.5f + Vector3.up * 2.9f + cc.velocity * 0.5f;
        grenades.Add(new Gren { t = go.transform, v = v, fuse = 2.9f });
        if (Sfx.I != null) Sfx.I.GrenadeThrow();
        if (sVoice != null && cCallGrenade != null) { sVoice.pitch = UnityEngine.Random.Range(0.95f, 1.05f); sVoice.PlayOneShot(cCallGrenade, 0.9f); }
    }

    void UpdateGrenades(float dt)
    {
        grenCd = Mathf.Max(0f, grenCd - dt);
        for (int i = grenades.Count - 1; i >= 0; i--)
        {
            var g = grenades[i];
            if (g.t == null) { grenades.RemoveAt(i); continue; }
            g.fuse -= dt;
            g.v += Physics.gravity * dt;
            float step = g.v.magnitude * dt;
            RaycastHit h;
            if (step > 0.002f && Physics.SphereCast(g.t.position, 0.07f, g.v.normalized, out h, step + 0.08f, ~0, QueryTriggerInteraction.Ignore))
            {
                g.t.position = h.point + h.normal * 0.075f;
                g.v = Vector3.Reflect(g.v, h.normal) * 0.36f;
                g.v *= 0.85f;
                if (g.bounces++ < 3) { PlayFx(cHit, 0.3f); Spark(h.point + h.normal * 0.05f); if (Sfx.I != null) Sfx.I.GrenadeBounce(); }
            }
            else g.t.position += g.v * dt;
            g.t.Rotate(new Vector3(260f, 180f, 340f) * dt, Space.Self);
            if (g.fuse <= 0f)
            {
                Explode(g.t.position);
                Destroy(g.t.gameObject);
                grenades.RemoveAt(i);
            }
        }
    }

    void Explode(Vector3 p)
    {
        // a grenade is heard across the yard, whichever side threw it
        HearNoise(p, 55f, 1.3f);
        if (Sfx.I != null) Sfx.I.GrenadeBoom();
        else { var bm = PickBoom(); if (bm != null) PlayFx(bm, 1.35f); }
        if (Sfx.I != null) Sfx.I.Gibs();
        if (Vfx.Ready) Vfx.Explosion(p, new Vector3(p.x, p.y - 0.15f, p.z));
        var lg = new GameObject("BoomLight");
        lg.transform.position = p + Vector3.up * 0.6f;
        var li = lg.AddComponent<Light>();
        li.type = LightType.Point; li.range = 18f; li.intensity = 16f; li.color = new Color(1f, 0.62f, 0.24f); li.shadows = LightShadows.None;
        li.shadows = LightShadows.None;
        Destroy(lg, 0.45f);
        var fb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(fb.GetComponent<Collider>());
        fb.transform.position = p;
        fb.GetComponent<Renderer>().sharedMaterial = matFx;
        fb.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        StartCoroutine(BoomFx(fb.transform, li));
        SpawnPuff(p + Vector3.up * 0.4f, 6, new Color(0.28f, 0.26f, 0.24f));
        for (int i = 0; i < 8; i++) Spark(p + UnityEngine.Random.insideUnitSphere * 0.7f);
        float d = Vector3.Distance(p, cam.position);
        shakeAmp = Mathf.Clamp01(1.5f - d / 13f) * 3.2f; shakeT = 0.5f;
        if (Sfx.I != null) Sfx.I.Blast(p, cam.position, d);
        foreach (var e in enemies)
        {
            if (e.hp <= 0 || !e.t.gameObject.activeSelf) continue;
            float de = Vector3.Distance(p, e.t.position + Vector3.up);
            if (de < 9f) HitBot(e, Mathf.Lerp(170f, 22f, de / 9f), e.t.position + Vector3.up, (e.t.position - p).normalized, null);
        }
        float dp = Vector3.Distance(p, cc.transform.position + Vector3.up);
        if (dp < 8f) Damage(Mathf.Lerp(78f, 10f, dp / 8f), p);
        foreach (var b in brks) if (!b.broken && b.t != null && Vector3.Distance(p, b.t.position) < 8.5f) Shatter(b, p);
        // the same blast reaches everything the demolition system knows about: doors, lamp heads, panes
        Blackout.Destruction.BlackoutDemolition.Blast(p, 8.5f, 6f, 90f);
        foreach (var col in Physics.OverlapSphere(p, 8.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            var r = col.transform;
            while (r.parent != null && !r.name.StartsWith("Car_")) r = r.parent;
            if (r.name.StartsWith("Car_")) CarBoom(r);
        }
    }

    System.Collections.IEnumerator BoomFx(Transform fb, Light li)
    {
        float t = 0f; const float dur = 0.5f;
        var rend = fb.GetComponent<Renderer>();
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            fb.localScale = Vector3.one * Mathf.Lerp(1.3f, 4.6f, k);
            if (li != null) li.intensity = Mathf.Lerp(16f, 0f, k);
            if (rend != null) { var c = new Color(1f, Mathf.Lerp(0.75f, 0.35f, k), Mathf.Lerp(0.35f, 0.1f, k)); rend.material.color = c; }
            yield return null;
        }
        Destroy(fb.gameObject);
    }

    // Dust and smoke: flat billboards that fade out in a fraction of a second. The old version
    // spawned metre-wide spheres at the muzzle, and that is what filled half the screen on every shot.
    void SpawnPuff(Vector3 p, int n, Color c)
    {
        bool big = n > 3;
        for (int i = 0; i < n; i++)
        {
            Vector3 o = p + UnityEngine.Random.insideUnitSphere * (big ? 0.55f : 0.05f);
            var cc = c; cc.a = big ? 0.55f : 0.40f;
            // a puff that grows to 1.5 m right in front of the camera covers the whole screen, so the
            // closer it spawns the smaller it is allowed to get
            float near = cam != null ? Mathf.Clamp(Vector3.Distance(o, cam.position) / 10f, 0.22f, 1f) : 1f;
            SpawnGlow(o, (big ? 0.45f : 0.09f) * near, (big ? 1.5f : 0.22f) * near, big ? 1.1f : 0.30f, cc, true);
        }
    }

    void Shatter(Brk b, Vector3 origin)
    {
        if (b == null || b.broken) return;
        b.broken = true;
        if (b.col != null) b.col.enabled = false;
        int n = 0;
        foreach (var part in b.parts)
        {
            if (part == null) continue;
            part.SetParent(null, true);
            var rb = part.gameObject.AddComponent<Rigidbody>();
            rb.mass = b.kind == 0 ? 3f : 1.4f;
            var dir = part.position - origin;
            if (dir.sqrMagnitude < 0.02f) dir = UnityEngine.Random.insideUnitSphere;
            rb.linearVelocity = dir.normalized * UnityEngine.Random.Range(2.5f, 7.5f) + Vector3.up * UnityEngine.Random.Range(1.5f, 5f);
            rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 9f;
            // it stays on the ground: a broken prop is not something that cleans itself up after nine
            // seconds, it is something the player can walk past later and see where it landed
            debs.Add(new Deb { t = part, rb = rb, life = 600f });
            if (++n > 40) break;
        }
        b.parts.Clear();
        // the small blast has its own takes now, and reads quieter at the same number because the new
        // ones are mid-forward rather than sub-heavy
        PickBlast(cBoomSmall, ref lastBoomSmall, 0.5f);
        SpawnPuff(origin, 4, new Color(0.52f, 0.48f, 0.43f));
    }

    // A car takes rounds like anything else: enough of them and it goes up. One shot never does it,
    // and the damage stays on that body for the rest of the match. 220 is roughly seven rifle rounds
    // or one and a half shotgun blasts, so it reads as a decision and not as a lucky hit.
    const float CarBulletHp = 220f;
    readonly Dictionary<Transform, float> carHp = new Dictionary<Transform, float>();

    void CarHit(Transform t, float dmg)
    {
        if (t == null) return;
        Transform car = t;
        while (car.parent != null && !car.name.StartsWith("Car_")) car = car.parent;
        if (!car.name.StartsWith("Car_") || burntCars.Contains(car)) return;
        float hp;
        carHp.TryGetValue(car, out hp);
        hp += dmg;
        carHp[car] = hp;
        if (hp >= CarBulletHp) { carHp.Remove(car); CarBoom(car); }
    }

    void CarBoom(Transform car)
    {
        if (car == null || burntCars.Contains(car)) return;
        burntCars.Add(car);
        var cc2 = car.GetComponent<Collider>(); if (cc2 != null) cc2.enabled = false;
        Vector3 p = car.position + Vector3.up * 0.7f;
        var lg = new GameObject("CarFire");
        lg.transform.position = p + Vector3.up * 0.9f;
        var li = lg.AddComponent<Light>();
        li.type = LightType.Point; li.range = 22f; li.intensity = 11f; li.color = new Color(1f, 0.48f, 0.14f); li.shadows = LightShadows.None;
        li.shadows = LightShadows.None;
        Destroy(lg, 7f);
        var fb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(fb.GetComponent<Collider>());
        fb.transform.position = p;
        fb.GetComponent<Renderer>().sharedMaterial = matFx;
        fb.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        StartCoroutine(BoomFx(fb.transform, li));
        { var bm = PickBoom(); if (bm != null) PlayFx(bm, 1.3f); }
        SpawnPuff(p, 8, new Color(0.2f, 0.19f, 0.18f));
        float d = Vector3.Distance(p, cam.position);
        shakeAmp = Mathf.Clamp01(1.6f - d / 15f) * 3.4f; shakeT = 0.55f;
        if (d < 9f) Damage(Mathf.Lerp(72f, 8f, d / 9f), p);
        car.Rotate(new Vector3(UnityEngine.Random.Range(-7f, 7f), 0f, UnityEngine.Random.Range(7f, 15f)), Space.World);
        car.position += Vector3.up * 0.12f;
        // the street car body is drawn by the map batch, so a marker cannot move it: drop a charred
        // wreck over it instead, so the beat reads as a burnt-out car and not an untouched one
        bool hasModel = car.GetComponentInChildren<Renderer>() != null;
        if (!hasModel)
        {
        var wreck = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(wreck.GetComponent<Collider>());
        wreck.transform.position = car.position + Vector3.up * 0.12f;
        wreck.transform.rotation = car.rotation * Quaternion.Euler(UnityEngine.Random.Range(-4f, 4f), 0f, UnityEngine.Random.Range(4f, 9f));
        wreck.transform.localScale = new Vector3(4.5f, 1.75f, 1.9f);
        wreck.GetComponent<Renderer>().sharedMaterial = matDark;
        wreck.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        debs.Add(new Deb { t = wreck.transform, rb = null, life = 60f });
        }
        for (int i = 0; i < 9; i++)
        {
            var ch = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ch.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.12f, 0.3f);
            ch.transform.position = p + UnityEngine.Random.insideUnitSphere * 0.7f;
            ch.GetComponent<Renderer>().sharedMaterial = matDark;
            var rb = ch.AddComponent<Rigidbody>(); rb.mass = 1.2f;
            rb.linearVelocity = UnityEngine.Random.insideUnitSphere * 6f + Vector3.up * 5f;
            rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 10f;
            debs.Add(new Deb { t = ch.transform, rb = rb, life = 10f });
        }
        foreach (var e in enemies)
            if (e.hp > 0 && e.t.gameObject.activeSelf && Vector3.Distance(e.t.position, p) < 7f)
                HitBot(e, 130f, e.t.position + Vector3.up, (e.t.position - p).normalized, null);
    }

    void UpdateDebris(float dt)
    {
        for (int i = debs.Count - 1; i >= 0; i--)
        {
            var d = debs[i];
            d.life -= dt;
            if (d.t == null || d.life <= 0f)
            {
                if (d.t != null) Destroy(d.t.gameObject);
                debs.RemoveAt(i);
            }
        }
        // the cap is enforced every frame, not only when something expires: broken things stay now, so
        // the list only grows
        while (debs.Count > 110) { var o = debs[0]; if (o.t != null) Destroy(o.t.gameObject); debs.RemoveAt(0); }
        for (int i = puffs.Count - 1; i >= 0; i--)
        {
            var p = puffs[i];
            if (p.t == null) { puffs.RemoveAt(i); continue; }
            p.life -= dt;
            float k = 1f - Mathf.Clamp01(p.life / p.max);
            p.t.position += p.v * dt;
            p.v *= 0.985f;
            float sc = Mathf.Lerp(1f, 2.4f, k) * (p.life < 0.5f ? Mathf.Clamp01(p.life / 0.5f) : 1f);
            p.t.localScale = p.s0 * sc;
            if (p.life <= 0f) { Destroy(p.t.gameObject); puffs.RemoveAt(i); }
        }
    }

    // ---------------------------------------------------------------- campaign
    // One tick per frame while playing. Assault is handled where the kill is scored; the other three
    // shapes are checked here.
    void MissionTick(float dt)
    {
        if (matchMode == Mode.District) DistrictTick(dt);
        var m = Mission.Cur;
        if (m.kind == Scenario.Hold)
        {
            float d = Vector2.Distance(new Vector2(cc.transform.position.x, cc.transform.position.z), new Vector2(m.point.x, m.point.z));
            objT = d <= m.radius ? objT + dt : 0f;
            if (objT >= m.holdSeconds) ObjectiveDone();
        }
        else if (m.kind == Scenario.Defend)
        {
            // with a roster that rotates, "the wave is clear" cannot mean "nobody is standing": the men
            // waiting in the reserve are not dead, and counting them as alive would stop the wave from
            // ever ending. The wave is clear when nobody is on the field AND nobody is waiting.
            int alive = 0, waiting = 0;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i].hp <= 0f) continue;
                if (enemies[i].t != null && enemies[i].t.gameObject.activeSelf) alive++; else waiting++;
            }
            if (alive == 0 && waiting == 0)
            {
                // the district has a pause between waves, and the player's own decision sets how long
                // it lasts, so the field being empty is not the same thing as the next wave starting
                if (matchMode == Mode.District && wavePrepT > 0f) return;
                objWaves++; WaveNumber = objWaves; WaveTotal = m.waves;
                Debug.Log("SOLDIER WAVE " + objWaves + "/" + m.waves);
                CommanderVoice.Say(CommanderVoice.Line.Lockdown);
                if (objWaves >= m.waves) { ObjectiveDone(); return; }
                if (matchMode == Mode.District) wavePrepT = WavePrepBase * waveDelayMul;
                else for (int i = 0; i < enemies.Count; i++) if (enemies[i].hp <= 0) ReviveEnemy(enemies[i]);
            }
        }
        else if (m.kind == Scenario.Extract)
        {
            if (cc.transform.position.x >= m.exitX) ObjectiveDone();
        }
    }

    // ---- the street police
    // Gunfire is what wakes them, not sight: a shot anywhere within hearing of the post brings them
    // running, which is what a policeman on a corner actually reacts to. The record is one shot deep
    // because that is all the behaviour needs: where the last round went off and when.
    // two knobs, one line each: how many policemen are on top of the squad, and how far they hear
    static int PoliceCount = 2;
    static float PoliceHear = 45f;
    // the squad the player fights beside, plus the police: the police are extra men, not taken out of
    // the squad, so the ally side is PerTeam + PoliceCount and the rival side is still PerTeam
    static int AllyCount { get { return PerTeam + PoliceCount; } }
    float shotT = -99f; Vector3 shotPos;
    // when the player last took a round, and where it came from: the squad answers it for 3 s
    float squadHitAt = -99f; Vector3 squadHitFrom;
    // the nearest live grenade, worked out once a frame for the whole field, and the last time anyone
    // shouted about one
    Vector3 nadeHot; float nadeHotFuse; float nadeCallAt;
    void ShotHeard(Vector3 p) { shotT = Time.time; shotPos = p; }

    void PoliceTick(float dt)
    {
        bool heard = Time.time - shotT < 3f;
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e == null || !e.police || e.t == null || e.hp <= 0f || !e.t.gameObject.activeSelf) continue;
            if (heard && (shotPos - e.postPos).sqrMagnitude < PoliceHear * PoliceHear)
            {
                if (e.policeCalm > 0.5f)
                {
                    e.policeCalm = 0f;
                    Say(e, voiceShout, 0.85f, 5f);          // the callout that goes with running at it
                    Debug.Log("POLICE: " + e.t.name + " heard a shot at " + shotPos.ToString("F1") + ", leaving the post");
                }
                SteerTo(e, shotPos, 9f, dt);
            }
            else
            {
                e.policeCalm += dt;
                SteerTo(e, e.postPos, 1.2f, dt);
            }
        }
    }

    // Straight-line steering with the floor test the ally movement already uses. A policeman only
    // walks his own street, so this is enough; it is not pathfinding and does not pretend to be.
    void SteerTo(Enemy e, Vector3 p, float stopAt, float dt)
    {
        Vector3 to = p - e.t.position; to.y = 0f;
        if (to.magnitude <= stopAt) { e.cur = 0f; return; }
        Vector3 step = to.normalized * Mathf.Min(e.spd, 4.5f) * dt;
        if (HasFloor(e.t.position + step, e.t.position.y)) e.t.position += step; else { e.cur = 0f; return; }
        e.t.rotation = Quaternion.Slerp(e.t.rotation, Quaternion.LookRotation(to.normalized), Mathf.Clamp01(dt * 6f));
    }

    void Win() { if (state != St.Playing) return; matchWon = true; SetState(St.Over); }
    void Lose() { if (state != St.Playing) return; matchWon = false; SetState(St.Over); }

    // Every man standing at the wall takes the building down a little each second. Losing the building
    // is losing the match, whatever the player's own lives are doing.
    void DistrictTick(float dt)
    {
        if (state != St.Playing) return;
        if (wavePrepT > 0f)
        {
            wavePrepT = Mathf.Max(0f, wavePrepT - dt);
            if (wavePrepT <= 0f) StartWave();
        }
        // the three moments: the opening, the building half down, and the last wave
        if (decisionOpenT > 0f)
        {
            decisionOpenT -= dt;
            if (decisionOpenT <= 0f) ApplyDecision(2);          // nobody chose, so he waits
        }
        else if (decisionStage == 0 && matchT > 3f) OfferDecision(1);
        else if (decisionStage == 1 && buildingHp <= BuildingMaxHp * 0.5f) OfferDecision(2);
        else if (decisionStage == 2 && objWaves >= DistrictWaves - 1) OfferDecision(3);
        float drain = 0f, r2 = BuildingRadius * BuildingRadius;
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e == null || e.t == null || e.hp <= 0f || !e.t.gameObject.activeSelf) continue;
            if ((e.t.position - buildingPos).sqrMagnitude <= r2) drain += BuildingDrain * waveDrainMul * (1f + 0.15f * objWaves);
        }
        if (drain <= 0f) return;
        buildingHp = Mathf.Max(0f, buildingHp - drain * dt);
        if (buildingHp <= 0f) { Debug.Log("DISTRICT: the building fell on wave " + objWaves); Lose(); }
    }

    void OfferDecision(int stage)
    {
        decisionStage = stage; decisionOpenT = DecisionWindow; decisionPick = -1;
        decisionTitle = stage == 1 ? "الموجة جاية، تعمل إيه؟"
                      : stage == 2 ? "العمارة نصها راح، تعمل إيه؟"
                      : "دي آخر موجة، تعمل إيه؟";
        Debug.Log("DISTRICT: decision " + stage + " offered");
    }

    // 0 attack, 1 fall back, 2 wait. Each one moves all three levers, so no choice is a free upgrade:
    // attacking brings the wave early and angrier at the building, falling back buys time but the wave
    // arrives stronger, waiting keeps the timing and slows how fast the building is worn down.
    void ApplyDecision(int pick)
    {
        if (decisionOpenT <= 0f && decisionPick >= 0) return;
        decisionPick = Mathf.Clamp(pick, 0, 2); decisionOpenT = 0f;
        if (decisionPick == 0) { waveDelayMul = 0.45f; waveHpMul = 0.90f; waveDrainMul = 1.15f; decisionTag = "اهجم"; }
        else if (decisionPick == 1) { waveDelayMul = 1.60f; waveHpMul = 1.10f; waveDrainMul = 0.85f; decisionTag = "انسحب"; }
        else { waveDelayMul = 1.15f; waveHpMul = 1f; waveDrainMul = 0.70f; decisionTag = "استنى"; }
        // the police read the same order: attacking takes them forward with him, falling back puts
        // them on the building, waiting leaves them on their corner
        for (int i = 0; i < enemies.Count; i++)
        {
            var pe = enemies[i];
            if (pe == null || !pe.police) continue;
            if (decisionPick == 0) pe.postPos = cc != null ? cc.transform.position : pe.postPos;
            else if (decisionPick == 1) pe.postPos = buildingPos;
        }
        Debug.Log("DISTRICT: decision " + decisionStage + " = " + decisionTag + " (prep x" + waveDelayMul + ", hp x" + waveHpMul + ", drain x" + waveDrainMul + ")");
    }

    // The next wave arrives: same roster, harder to put down, and the player's choice spent.
    void StartWave()
    {
        float tough = (1f + 0.25f * objWaves) * waveHpMul;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i].hp <= 0f) ReviveEnemy(enemies[i]);
            if (enemies[i].hp > 0f) enemies[i].hp = enemies[i].maxHp * tough;
        }
        Debug.Log("DISTRICT: wave " + objWaves + "/" + DistrictWaves + " starts, hp x" + tough.ToString("F2") + ", after " + decisionTag);
        waveDelayMul = 1f; waveHpMul = 1f; waveDrainMul = 1f;
    }

    // An objective is done. In the campaign that closes one sub-stage and opens the next, with its own
    // weapon and its own checkpoint; only the third one closes the chapter. Every other mode wins here,
    // which is exactly what it did before stages existed.
    void ObjectiveDone()
    {
        if (state != St.Playing) return;
        // the squad says it took the objective, on the event, before the screen moves on
        SoldierVoice.Say(SoldierVoice.Line.Secured);
        // the stage that is running closes with the objective it was hung on
        StoryObjectiveDone();
        if (!Campaign.Running) { Win(); return; }
        if (Campaign.Advance())
        {
            objT = 0f; objWaves = 0; stageKills = 0;
            // a new sub-stage is a new fight: the men the last one put down are back, otherwise an
            // assault sub-stage that follows a defend one has nobody left to shoot and can never end
            for (int i = 0; i < enemies.Count; i++) if (enemies[i].hp <= 0f) ReviveEnemy(enemies[i]);
            ApplyStageWeapon();
            var st = Campaign.Current;
            Debug.Log("CAMPAIGN: now " + Campaign.Title() + ", " + st.objective);
            if (!string.IsNullOrEmpty(st.moment))
                Blackout.Cinematics.CutscenePlayer.PlayMoment(Campaign.Active.id, st.moment);
            // the new sub-stage's own stage, started after its opening moment so the moment's line is not
            // talked over. Same id scheme: chapter * 100 + sub-stage + 1.
            StoryStart(Campaign.Index * 100 + Campaign.StageIndex + 1);
            return;
        }
        // the chapter's last sub-stage: its ending scene, then the next chapter on its own map
        string chId = Campaign.Active.id;
        if (!Blackout.Cinematics.CutscenePlayer.PlayEnding(chId, ChapterOver)) ChapterOver();
    }

    // the chapter's ending scene is done: reload onto the next chapter's map, or finish the story
    void ChapterOver()
    {
        int next = Campaign.Finish();
        if (next < 0) { Win(); return; }
        int nextMap = Campaign.MapOf(next);
        if (nextMap < 0) { Win(); return; }
        Level.Index = nextMap;
        // the spawn split is cached in statics and the map is built at boot, so a chapter transition
        // reloads the scene the same way the map picker does
        metroSpawns.Clear(); streetSpawns.Clear();
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    // the sub-stage's own gun, handed over without the swap button
    void ApplyStageWeapon()
    {
        int w = Mathf.Clamp(Campaign.Current.weapon, 0, wpns.Length - 1);
        if (w == curW) return;
        ammoW[curW] = ammo; resW[curW] = reserve;
        curW = w; ammo = ammoW[w]; reserve = resW[w]; mag = wpns[w].mag;
        BuildWeaponModel(w); drawT = 0f;
        Debug.Log("CAMPAIGN: weapon " + w + " for this sub-stage");
    }

    // ---------------------------------------------------------------- fx
    readonly List<Tracer> tracerPool = new List<Tracer>();
    LineRenderer TracerFor()
    {
        for (int i = 0; i < tracerPool.Count; i++) if (tracerPool[i].life <= 0f) return tracerPool[i].lr;
        if (tracerPool.Count >= 24) return tracerPool[0].lr;
        var go = new GameObject("Tracer");
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.startWidth = 0.018f; lr.endWidth = 0.004f;
        lr.textureMode = LineTextureMode.Stretch;
        lr.numCapVertices = 0;
        lr.sharedMaterial = matTracer != null ? matTracer : matFx;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.SetActive(false);
        tracerPool.Add(new Tracer { lr = lr, life = 0f });
        return lr;
    }
    void AddTracer(Vector3 a, Vector3 b, float w = 0.018f, float life = 0.045f)
    {
        var lr = TracerFor();
        if (lr == null) return;
        lr.startWidth = w; lr.endWidth = w * 0.25f;
        lr.gameObject.SetActive(true);
        lr.SetPosition(0, a); lr.SetPosition(1, b);
        for (int i = 0; i < tracerPool.Count; i++) if (tracerPool[i].lr == lr) { tracerPool[i].life = life; tracers.Add(tracerPool[i]); break; }
    }

    void Spark(Vector3 p)
    {
        SpawnGlow(p, 0.06f, 0.16f, 0.085f, new Color(1f, 0.86f, 0.5f, 0.95f), false);
    }

    void UpdateFx(float dt)
    {
        for (int i = tracers.Count - 1; i >= 0; i--)
        {
            tracers[i].life -= dt;
            if (tracers[i].life <= 0) { tracers[i].lr.gameObject.SetActive(false); tracers.RemoveAt(i); }
        }
        for (int i = glows.Count - 1; i >= 0; i--)
        {
            var g = glows[i];
            if (g.t == null) { glows.RemoveAt(i); continue; }
            g.life -= dt;
            float k = 1f - Mathf.Clamp01(g.life / Mathf.Max(g.max, 0.001f));
            g.t.localScale = Vector3.one * Mathf.Lerp(g.s0, g.s1, k);
            if (cam != null) g.t.rotation = Quaternion.LookRotation(-cam.forward);
            if (g.m != null) { var cc = g.c; cc.a = g.c.a * (1f - k); g.m.color = cc; }
            if (g.life <= 0f)
            {
                g.t.gameObject.SetActive(false);
                glows.RemoveAt(i);
            }
        }
    }

    // ---------------------------------------------------------------- HUD
    // ================================================================ UI
    static readonly Color Accent = new Color(0.84f, 0.12f, 0.16f);
    static readonly Color Accent2 = new Color(1f, 0.30f, 0.22f);
    static readonly Color Panel = new Color(0.045f, 0.045f, 0.05f, 0.95f);
    // INTERFACE CONTRAST was a slider nothing read. The interface draws its text in four inks, so the
    // setting is applied at those four and nowhere else: above 1 they are pushed away from the
    // background, below 1 they are pulled toward it.
    static Color Contrasted(Color c)
    {
        float k = FpsSettings.contrast;
        if (Mathf.Approximately(k, 1f)) return c;
        return new Color(Mathf.Clamp01(0.5f + (c.r - 0.5f) * k), Mathf.Clamp01(0.5f + (c.g - 0.5f) * k),
                         Mathf.Clamp01(0.5f + (c.b - 0.5f) * k), c.a);
    }

    static Color Ink { get { return Contrasted(new Color(0.92f, 0.95f, 1f, 1f)); } }
    // ---------------------------------------------------------------- crimson look
    // The approved menu art: near-black glass, one red accent, slanted buttons, small centred type.
    // Everything below is drawn from primitives so it scales to any phone instead of stretching a picture.
    static readonly Color CRed = new Color(0.78f, 0.09f, 0.12f);
    static Color CRedHot { get { return Contrasted(new Color(0.96f, 0.18f, 0.16f)); } }
    static Color CInk { get { return Contrasted(new Color(0.94f, 0.95f, 0.97f)); } }
    static Color CDim { get { return Contrasted(new Color(1f, 1f, 1f, 0.52f)); } }
    static readonly Color CSlab = new Color(0.035f, 0.035f, 0.042f, 0.88f);

    static Matrix4x4 ShearAround(float k, Vector2 c)
    {
        var sh = Matrix4x4.identity; sh.m01 = k;
        return Matrix4x4.TRS(new Vector3(c.x, c.y, 0), Quaternion.identity, Vector3.one) * sh *
               Matrix4x4.TRS(new Vector3(-c.x, -c.y, 0), Quaternion.identity, Vector3.one);
    }

    void ParaFill(Rect r, float k, Color c)
    {
        if (k == 0f) { Fill(r, c); return; }
        var m = GUI.matrix;
        GUI.matrix = ShearAround(k, r.center) * GUI.matrix;
        Fill(r, c);
        GUI.matrix = m;
    }

    void Divider(float cx, float y, float w, float th, Color c) { Fill(new Rect(cx - w * 0.5f, y, w, th), c); }

    // the background the Unity splash is set to, so the engine's frame and the game's first frame are
    // one continuous black instead of two different darks
    static readonly Color SplashBg = new Color(0.018f, 0.020f, 0.026f);

    // How wide the mark plus the word really is. The old label rect was a guess (h * 7) and the style
    // clips, so on a wide screen the last letter was cut off - the chopped edge. Measuring it lets the
    // word be centred and means it can never be clipped.
    // The wordmark is the art from Assets/Branding -> Assets/Resources/Blackout (class Bk loads it):
    // the mark, the word and the NIGHT OPERATIONS line, drawn as one picture so the splash and the
    // launcher icon cannot drift apart. If the texture is missing the old drawn mark is the fallback,
    // so a bad import cannot leave the splash blank.
    float LogoW(float h)
    {
        Bk.Load();
        if (Bk.word != null) return h * 0.62f * (Bk.word.width / (float)Bk.word.height);
        int sz = Mathf.RoundToInt(h * 0.40f);
        var st = new GUIStyle(sBig); st.fontSize = sz;
        return h * 0.62f + st.CalcSize(new GUIContent("BLACKOUT")).x;
    }

    void Logo(float x, float y, float h)
    {
        BlackoutDiag.StepLog("logo enter");
        Bk.Load();
        if (Bk.word != null)
        {
            float w = LogoW(h), hh = h * 0.62f;
            var o = GUI.color; GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x, y + h * 0.05f, w, hh), Bk.word, ScaleMode.ScaleToFit, true);
            GUI.color = o;
            return;
        }
        ParaFill(new Rect(x, y + h * 0.10f, h * 0.42f, h * 0.42f), 0.55f, CRedHot);
        Txt(new Rect(x + h * 0.62f, y, h * 14f, h * 0.55f), "BLACKOUT", sBig, Mathf.RoundToInt(h * 0.40f), CInk, TextAnchor.MiddleLeft);
    }

    // One brand moment, used by the boot screen and by the splash. The mark, the word, the tagline
    // under it and the bar under that all hang off one centre and the word's measured width, so
    // nothing drifts out of line and nothing runs off the edge of a 20:9 phone.
    // word=false draws the same block without the wordmark: the bar, the tagline and the centre it
    // all hangs off, and nothing else. The boot screen and the splash use that, because the engine's
    // own splash has already put the wordmark on the screen before the game's first frame, and a
    // second one a second later is the logo drawn twice.
    void Brand(float cx, float cy, float k, bool tagline, bool word = true)
    {
        float W = Screen.width, H = Screen.height;
        float h = Mathf.Min(H * 0.250f, W * 0.100f);
        float w = word ? LogoW(h) : Mathf.Min(W * 0.62f, h * 4.6f);
        float wordH = word ? h * 0.62f : 0f;
        float tagH = tagline ? H * 0.055f : 0f;
        float gap = tagline ? H * 0.030f : H * 0.045f;
        float bh = Mathf.Max(4f, H * 0.005f);
        float top = cy - (wordH + tagH + gap + bh) * 0.5f;
        if (word) Logo(cx - w * 0.5f, top, h);
        float y = top + wordH;
        if (tagline)
        {
            string tag = booting && !string.IsNullOrEmpty(bootStage) ? bootStage : Loc.T("hud.preparing");
            Txt(new Rect(cx - W * 0.45f, y, W * 0.9f, tagH), tag, sSmall,
                FS(0.030f), new Color(1f, 1f, 1f, 0.60f), TextAnchor.MiddleCenter);
            y += tagH + gap;
        }
        float bx = cx - w * 0.5f;
        RBox(new Rect(bx, y, w, bh), new Color(1f, 1f, 1f, 0.16f), bh * 0.5f);
        if (k > 0.001f) RBox(new Rect(bx, y, w * Mathf.Clamp01(k), bh), CRedHot, bh * 0.5f);
        else
        {
            // no progress to show, so the bar moves anyway: a short segment running the track. A still
            // bar on a still screen is exactly what he read as a hang.
            const float seg = 0.24f;
            float ph = Mathf.Repeat(Time.unscaledTime * 0.55f, 1f);
            RBox(new Rect(bx + w * ph * (1f - seg), y, w * seg, bh), CRedHot, bh * 0.5f);
        }
    }

    // dimmed game view + the red edge slashes of the approved art
    // Every menu screen draws its frame through here. It used to be the crimson glass: two red
    // slanted slashes and a near black wash. The frame is now the bf3 one - the live backdrop, a
    // heavy scrim, a gradient behind the column and two hairlines - so one call flips every screen
    // at once instead of the menus drifting apart one at a time.
    // A layer number says nothing on a screenshot, so the mask is written out as names.
    static string MaskText(int mask)
    {
        var sb = new System.Text.StringBuilder();
        int unnamed = 0;
        for (int i = 0; i < 32; i++)
        {
            if ((mask & (1 << i)) == 0) continue;
            string n = LayerMask.LayerToName(i);
            if (string.IsNullOrEmpty(n)) { unnamed++; continue; }
            if (sb.Length > 0) sb.Append('+');
            sb.Append(i).Append(':').Append(n);
        }
        if (unnamed > 0) { if (sb.Length > 0) sb.Append('+'); sb.Append("unnamed x").Append(unnamed); }
        if (sb.Length == 0) sb.Append("NOTHING");
        return sb.ToString();
    }

    static string PathOf(Transform t)
    {
        string s = t.name;
        while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }

    // Every camera in the scene, what it would draw and what it is aimed at, said once at the only
    // moment it can be said. A second camera over the game camera, an empty mask or a leftover target
    // texture reads on the phone as a world that is not there while the touch and the sound still
    // work, so the whole dump goes to the file and not only to the log the phone cannot show.
    void DumpCameras()
    {
        var cams = Camera.allCameras;
        var main = Camera.main;
        var sb = new System.Text.StringBuilder();
        sb.Append("CAMDUMP count=").Append(cams.Length)
          .Append(" main=").Append(main != null ? PathOf(main.transform) : "NONE");
        int live = 0;
        Camera top = null;
        for (int i = 0; i < cams.Length; i++)
        {
            var cc2 = cams[i];
            if (cc2.enabled && cc2.targetTexture == null)
            {
                live++;
                if (top == null || cc2.depth >= top.depth) top = cc2;
            }
            sb.Append("\nCAM ").Append(PathOf(cc2.transform))
              .Append(" tag=").Append(cc2.tag)
              .Append(" isMain=").Append(cc2 == main)
              .Append(" en=").Append(cc2.enabled)
              .Append(" d=").Append(cc2.depth.ToString("0.##"))
              .Append(" mask=").Append(cc2.cullingMask)
              .Append(" layers=").Append(MaskText(cc2.cullingMask))
              .Append(" clr=").Append(cc2.clearFlags)
              .Append(" tt=").Append(cc2.targetTexture != null ? cc2.targetTexture.name : "none")
              .Append(" disp=").Append(cc2.targetDisplay)
              .Append(" rect=").Append(cc2.rect)
              .Append(" near=").Append(cc2.nearClipPlane.ToString("0.##"))
              .Append(" far=").Append(cc2.farClipPlane.ToString("0.##"))
              .Append(" hdr=").Append(cc2.allowHDR)
              .Append(" msaa=").Append(cc2.allowMSAA);
        }
        // the verdict: exactly one camera drawing the screen, it is the one the player was built
        // with, and its mask still carries the body layer. Whether the body is actually drawn depends
        // on the cut, which is reported next to it.
        bool ok = live == 1 && top != null && camComp != null && top == camComp
                  && top.cullingMask != 0
                  && (top.cullingMask & (1 << PlayerBody.BodyLayer)) != 0;
        sb.Append("\nCAMDUMP VERDICT live=").Append(live)
          .Append(" top=").Append(top != null ? PathOf(top.transform) : "NONE")
          .Append(" ok=").Append(ok)
          .Append(" cut=").Append(PlayerBody.CutOk)
          .Append(" bodyLayer=").Append(PlayerBody.BodyLayer);
        Debug.Log(sb.ToString());
        try
        {
            // ONE line, and short enough to read on a 576 wide screen: the whole dump above goes to
            // the log, but the log never leaves the phone, and a line the panel truncates is a line
            // nobody reads.
            var m = main != null ? main : camComp;
            BlackoutDiag.FileNote("CAMDUMP ok=" + (ok ? 1 : 0) + " live=" + live
                                  + " cams=" + cams.Length
                                  + " main=" + (m != null ? PathOf(m.transform) : "NONE")
                                  + " mask=" + (m != null ? m.cullingMask.ToString() : "-")
                                  + " far=" + (m != null ? Mathf.RoundToInt(m.farClipPlane).ToString() : "-")
                                  + " hdr=" + (m != null && m.allowHDR ? 1 : 0)
                                  + " tt=" + (m != null && m.targetTexture != null ? "yes" : "none")
                                  + " body=" + (m != null && (m.cullingMask & (1 << PlayerBody.BodyLayer)) != 0 ? 1 : 0)
                                  + " cut=" + (PlayerBody.CutOk ? 1 : 0));
        }
        catch (Exception) { }
    }

    void CrimsonBack(float dim)
    {
        B3Back(dim);
    }

    bool ParaBtn(Rect r, string label, bool primary, bool chevron)
    {
        var e = Event.current; int id = 3000 + (int)(r.x * 7 + r.y * 13);
        bool inside = r.Contains(e.mousePosition), click = false;
        if (TapDownIn(r)) { pressId = id; click = true; e.Use(); }
        if (TapReleased && pressId == id) pressId = 0;
        bool down = pressId == id;
        bool hot = inside && !primary;
        // flat. The bf3 frame has no slanted slabs and no second colour: a hairline edge, a near
        // black body, and one faint bar on the row that is lit or under the thumb.
        const float k = 0f;
        Color edge = primary ? new Color(B3Sel.r, B3Sel.g, B3Sel.b, 0.80f)
                   : hot ? new Color(1f, 1f, 1f, 0.40f)
                   : new Color(1f, 1f, 1f, 0.15f);
        Color body = primary ? new Color(0.09f, 0.10f, 0.12f, down ? 0.70f : 0.55f)
                   : hot ? new Color(0.09f, 0.10f, 0.12f, 0.55f)
                   : (down ? new Color(0.07f, 0.075f, 0.085f, 0.62f) : new Color(0.035f, 0.038f, 0.045f, 0.45f));
        ParaFill(r, k, edge);
        float b = Mathf.Max(1.5f, r.height * 0.045f);
        ParaFill(new Rect(r.x + b, r.y + b, r.width - 2f * b, r.height - 2f * b), k, body);
        if (primary || hot) ParaFill(new Rect(r.x + b * 1.6f, r.y + r.height * 0.16f, Mathf.Max(2, r.width * 0.018f), r.height * 0.68f), 0f, B3Sel);
        Color tc = primary ? B3Ink : (hot ? B3Ink : new Color(1f, 1f, 1f, 0.70f));
        Txt(new Rect(r.x + r.height * 0.22f, r.y, r.width - (chevron ? r.height * 0.7f : 0f) - r.height * 0.22f, r.height),
            Loc.Arabic ? label : label.ToUpperInvariant(), sMid, FS(primary ? 0.042f : 0.032f), tc,
            Loc.Arabic ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
        if (chevron)
        {
            float ch = r.height * 0.44f, cx0 = r.xMax - r.height * 0.62f, cy0 = r.center.y;
            var mm = GUI.matrix;
            GUIUtility.RotateAroundPivot(-45f, new Vector2(cx0, cy0));
            Fill(new Rect(cx0, cy0 - ch * 0.5f, Mathf.Max(2, ch * 0.16f), ch), hot ? CRedHot : new Color(1f, 1f, 1f, 0.6f));
            GUI.matrix = mm;
            GUIUtility.RotateAroundPivot(45f, new Vector2(cx0, cy0));
            Fill(new Rect(cx0, cy0 - ch * 0.5f, Mathf.Max(2, ch * 0.16f), ch), hot ? CRedHot : new Color(1f, 1f, 1f, 0.6f));
            GUI.matrix = mm;
        }
        if (click) PlayUi();
        return click;
    }

    void PlayerCard(float x, float y, float w, float h)
    {
        RBox(new Rect(x, y, w, h), new Color(0.03f, 0.03f, 0.035f, 0.88f), 3);
        Fill(new Rect(x, y, Mathf.Max(2, h * 0.045f), h), CRedHot);
        float a = h * 0.66f;
        RBox(new Rect(x + h * 0.28f, y + h * 0.17f, a, a), new Color(0.13f, 0.13f, 0.15f, 1f), 3);
        var av = new Color(0.62f, 0.63f, 0.66f, 0.9f);
        RBox(new Rect(x + h * 0.28f + a * 0.34f, y + h * 0.17f + a * 0.16f, a * 0.32f, a * 0.30f), av, a * 0.16f);
        RBox(new Rect(x + h * 0.28f + a * 0.18f, y + h * 0.17f + a * 0.52f, a * 0.64f, a * 0.34f), av, a * 0.12f);
        Txt(new Rect(x + h * 1.15f, y + h * 0.10f, w - h * 1.25f, h * 0.46f), "SOSTA", sMid, FS(0.028f), CInk, TextAnchor.MiddleLeft);
        Txt(new Rect(x + h * 1.15f, y + h * 0.52f, w - h * 1.25f, h * 0.38f), Loc.T("menu.kills") + " " + kills, sSmall, FS(0.020f), CDim, TextAnchor.MiddleLeft);
    }
    Texture2D vigTex;
    int pressId; int activeSlider;
    // height of one settings row, set while the settings panel draws. The video tab is the densest
    // screen in the game (16 rows), so its rows are the shortest and a fixed label size overflows
    // into the row below, which is what he saw as text squashed onto itself. Anything drawn in a row
    // asks RowFont() instead of a fixed size.
    float uiRowH;
    int RowFont()
    {
        int sz = FS(0.032f);
        if (uiRowH > 0f) sz = Mathf.Min(sz, Mathf.RoundToInt(uiRowH * 0.58f));
        return Mathf.Max(10, sz);
    }

    void Styles()
    {
        if (sBig != null) return;
        sBig = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        sMid = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        sSmall = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft };
        sBig.normal.textColor = sMid.normal.textColor = sSmall.normal.textColor = Color.white;
        // after all three exist: ApplyFont only reaches the ones already built, so calling it between
        // them left the two smaller styles on the engine's default face
        ApplyFont();
        // Arabic at these sizes wrapped inside its own row and drew over the line below, which is what
        // he described as text squashed onto itself on the settings panel. One line, clipped, never
        // wrapped, and no synthetic bold: a fake bold smears the joins at phone sizes.
        foreach (var st2 in new[] { sBig, sMid, sSmall })
        {
            st2.wordWrap = false;
            st2.clipping = TextClipping.Clip;
            st2.richText = false;
            if (Loc.Arabic) st2.fontStyle = FontStyle.Normal;
        }
        StartCoroutine(WarmFontAtlas());
        StartCoroutine(WarmShaders());
    }

    // how many things the interface drew this frame: the HUD is IMGUI, and every label and every icon is
    // its own draw. It is counted here because it is half of the draw-call question and nobody could
    // answer it from the code before.
    public static int GuiDraws { get; private set; }        // what this frame has drawn so far
    public static int GuiDrawsLast { get; private set; }    // what the last finished frame drew
    static int guiDrawsFrame = -1;
    void CountGui()
    {
        if (guiDrawsFrame == Time.frameCount) return;
        GuiDrawsLast = GuiDraws;
        GuiDraws = 0;
        guiDrawsFrame = Time.frameCount;
    }

    void Fill(Rect r, Color c) { CountGui(); GuiDraws++; var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = o; }
    void RBox(Rect r, Color c, float rad) { GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0, c, Vector4.zero, new Vector4(rad, rad, rad, rad)); }
    void Icon(Rect r, string n, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, FpsIcons.Get(n), ScaleMode.ScaleToFit, true); GUI.color = o; }
    // A GUIStyle carries its font size, and assigning fontSize marks that style dirty and asks the
    // dynamic font atlas for the cut again. Txt used to do it on the three shared styles on every
    // call, so a menu column drawn at six sizes asked the atlas for six cuts on every frame, and on a
    // weak phone the first frame of the menu spends seconds building them - a tap that lands in that
    // window is simply lost. Each size gets its own style once here, and its fontSize is never
    // written a second time. Colour and alignment still change per call: neither touches the atlas.
    Dictionary<GUIStyle, Dictionary<int, GUIStyle>> styleAtSize;
    GUIStyle AtSize(GUIStyle st, int size)
    {
        if (styleAtSize == null) styleAtSize = new Dictionary<GUIStyle, Dictionary<int, GUIStyle>>();
        Dictionary<int, GUIStyle> bySize;
        if (!styleAtSize.TryGetValue(st, out bySize) || bySize == null)
        {
            bySize = new Dictionary<int, GUIStyle>();
            styleAtSize[st] = bySize;
        }
        GUIStyle at;
        if (bySize.TryGetValue(size, out at) && at != null) return at;
        at = new GUIStyle(st);
        at.fontSize = size;
        bySize[size] = at;
        return at;
    }
    void Txt(Rect r, string s, GUIStyle st, int size, Color c, TextAnchor a)
    {
        CountGui(); GuiDraws++;
        var u = AtSize(st, size);
        u.alignment = a; var o = u.normal.textColor; u.normal.textColor = c; GUI.Label(r, s, u); u.normal.textColor = o;
    }

    // The sizes the front end asks for, so their cuts exist before the first menu frame is drawn. The
    // logo splash is already on screen for 1.5 seconds with nothing to press, which is where this
    // belongs. A size added later that is not in this list still works; it just pays its own atlas
    // cost on the frame it first draws.
    static readonly float[] UiSizes = { 0.0115f, 0.014f, 0.016f, 0.017f, 0.018f, 0.019f, 0.02f, 0.021f,
        0.022f, 0.023f, 0.024f, 0.026f, 0.028f, 0.03f, 0.032f, 0.034f, 0.036f, 0.038f, 0.04f, 0.042f,
        0.048f, 0.05f, 0.055f, 0.056f, 0.06f, 0.065f, 0.068f, 0.075f };
    // EVERY WORD THE SETTINGS SCREEN DRAWS, AS KEYS. The warm-up below only ever asked the font for digits
    // and a handful of letters, so the first frame of the settings screen requested every other glyph in its
    // labels one at a time, and a dynamic font rebuilds its whole atlas for each new glyph: that is the
    // 16284 ms hitch in his log. Resolved through Loc, so the Arabic values are warmed too.
    static readonly string[] SettingsWarmKeys =
    {
        " FPS", "2x MSAA", "4x MSAA", "ADS SENSITIVITY", "ANTI-ALIASING", "ARABIC",
        "AUTO", "AUTO AIM", "BALANCED", "BATTERY", "BLOOD", "BLOOM",
        "BOY", "BRIGHTNESS", "BUTTON POSITION  X", "BUTTON POSITION  Y", "BUTTON SIDE", "BUTTON SIZE",
        "CAMERA", "COLOR GRADE", "COLOUR BLIND MODE", "CROSS", "CROSSHAIR", "CURRENT",
        "DEUTAN", "DIFFICULTY", "DOT", "DYNAMIC", "EASY", "ENGLISH",
        "FAST", "FONT SIZE", "FRAME RATE", "GIRL", "HARD", "HIGH",
        "HIT DIRECTION", "HUD SIZE", "IDEAL", "INTERFACE CONTRAST", "INVERT VERTICAL LOOK", "LANGUAGE",
        "LARGE", "LEFT HAND", "LOOK SENSITIVITY", "LOW", "MEDIUM", "MINIMAP SIZE",
        "MOVEMENT FEEL", "NEW", "NORMAL", "OFF", "ON", "PERF",
        "PERFORMANCE MODE", "PERFORMANCE TEST", "PROTAN", "QUALITY PRESET", "RESOLUTION SCALE", "RIGHT HAND",
        "RUN 8 SECOND TEST", "SAME AS GAME", "SCREEN SHAKE", "SEND", "SHADOWS", "SHARE THE LOG",
        "SHOW FPS COUNTER", "SMALL", "SOLDIER VOICE", "SUBTITLE LANGUAGE", "SUBTITLES", "TOUCH SENSITIVITY",
        "TRITAN", "ULTRA", "VIBRATION", "VIEW DISTANCE", "VIGNETTE + HIT EFFECTS", "WEAPON ANIM",
        "YOUR PHONE", "avg", "custom", "lowest", "measuring...", "settings.hint.access",
        "settings.hint.audio", "settings.hint.controls", "settings.hint.gameplay", "settings.hint.lang", "settings.hint.video", "settings.reset",
        "settings.title",
    };

    IEnumerator WarmFontAtlas()
    {
        yield return null; yield return null;
        Font f = sSmall != null ? sSmall.font : null;
        if (f == null) yield break;
        const string latin = "BLACKOUT 0123456789 /:-%.,";
        const string arabic = "بلاك أوت ٠١٢٣٤٥٦٧٨٩";
        int n = 0;
        foreach (float k in UiSizes)
        {
            int px = FS(k);
            f.RequestCharactersInTexture(latin, px, FontStyle.Normal);
            if (Loc.Arabic) f.RequestCharactersInTexture(arabic, px, FontStyle.Normal);
            if (++n % 2 == 0) yield return null;    // never one long frame: two sizes, then breathe
        }
        Debug.Log("FONT: warmed " + UiSizes.Length + " sizes for " + f.name);
        // the settings labels, at the sizes that screen draws them: one request per size is one atlas
        // rebuild per size instead of one per glyph, and it happens behind the loading screen
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < SettingsWarmKeys.Length; i++) sb.Append(Loc.L(SettingsWarmKeys[i])).Append(' ');
        string words = sb.ToString();
        float[] sizes = { 0.065f, 0.032f, 0.028f, 0.023f, 0.021f, 0.020f, 0.019f, 0.018f, 0.017f };
        for (int i = 0; i < sizes.Length; i++)
        {
            f.RequestCharactersInTexture(words, FS(sizes[i]), FontStyle.Normal);
            yield return null;
        }
        Debug.Log("FONT: warmed the settings labels, " + words.Length + " chars at " + sizes.Length + " sizes");
    }

    // Shaders are compiled the first time a material is drawn, and the first frame of a match draws
    // every material in the level at once. On a Vulkan phone that is a multi-second stall that looks
    // exactly like a hang, and it is the first thing that happens after the start tap. So each
    // material is drawn once here, behind the logo splash, into an 8x8 texture nobody sees.
    // It covers the variants this setup asks for and not every variant the match will ask for, so it
    // is a guess that costs nothing rather than a fix.
    List<Material> GatherWarmMaterials()
    {
        var mats = new List<Material>();
        try
        {
            var seen = new HashSet<int>();
            var rs = Resources.FindObjectsOfTypeAll<Renderer>();
            for (int i = 0; i < rs.Length; i++)
            {
                var r = rs[i];
                if (r == null) continue;
                var ms = r.sharedMaterials;
                if (ms == null) continue;
                for (int j = 0; j < ms.Length; j++)
                {
                    var m = ms[j];
                    if (m == null || m.shader == null) continue;
                    if (seen.Add(m.GetInstanceID())) mats.Add(m);
                }
                if (mats.Count >= 400) break;
            }
        }
        catch (Exception ex) { BlackoutDiag.Record("WarmShaders.gather", ex); }
        return mats;
    }

    IEnumerator WarmShaders()
    {
        yield return null; yield return null;
        var mats = GatherWarmMaterials();
        if (mats.Count == 0) { Debug.Log("WARM: no materials to warm"); yield break; }

        GameObject camGo = null, quad = null;
        RenderTexture rt = null;
        Camera cam = null;
        Renderer qr = null;
        try
        {
            camGo = new GameObject("WarmCam");
            cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;
            cam.orthographicSize = 1f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 10f;
            cam.cullingMask = 1 << 30;
            camGo.transform.position = new Vector3(0f, 0f, -3f);
            rt = RenderTexture.GetTemporary(8, 8, 16);
            cam.targetTexture = rt;
            quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.layer = 30;
            var col = quad.GetComponent<Collider>();
            if (col != null) Destroy(col);
            qr = quad.GetComponent<Renderer>();
        }
        catch (Exception ex) { BlackoutDiag.Record("WarmShaders.setup", ex); cam = null; }

        int done = 0;
        if (cam != null && qr != null)
        {
            for (int i = 0; i < mats.Count; i++)
            {
                var m = mats[i];
                if (m == null) continue;
                try { qr.sharedMaterial = m; cam.Render(); done++; }
                catch (Exception ex) { BlackoutDiag.Record("WarmShaders.render", ex); }
                yield return null;                          // one material a frame: six in one frame on
                                                            // Vulkan is a second of frozen picture
            }
        }

        if (quad != null) Destroy(quad);
        if (camGo != null) Destroy(camGo);
        if (rt != null) RenderTexture.ReleaseTemporary(rt);
        Debug.Log("WARM: drew " + done + " of " + mats.Count + " materials once behind the splash");
    }
    // arabic reads larger than latin at the same pixel size, so it gets a slightly smaller cut of the
    // same row instead of crowding the control beside it
    // FONT SIZE was a slider nothing read. It is applied here, which is the one place every screen in
    // the game asks for a text size, so the row moves all of them and not a single label.
    int FS(float f) { return Mathf.Max(10, Mathf.RoundToInt(Screen.height * f * (Loc.Arabic ? 0.90f : 1f) * FpsSettings.fontScale)); }

    bool UiBtn(Rect r, string label, string icon, bool accent)
    {
        var e = Event.current; int id = 1000 + (int)(r.x * 7 + r.y * 13);
        bool inside = r.Contains(e.mousePosition), click = false;
        if (TapDownIn(r)) { pressId = id; click = true; e.Use(); }
        if (TapReleased && pressId == id) pressId = 0;
        bool down = pressId == id;
        Color bg = accent ? (down ? Accent * 0.8f : Accent) : (down ? new Color(0.3f, 0.34f, 0.4f, 1f) : new Color(0.14f, 0.17f, 0.21f, 1f));
        bg.a = 1f;
        RBox(r, bg, r.height * 0.22f);
        float ih = r.height * 0.56f; Color ic = accent ? new Color(0.08f, 0.08f, 0.1f) : Ink;
        float x = r.x + r.height * 0.28f;
        if (icon != null) { Icon(new Rect(x, r.y + (r.height - ih) / 2, ih, ih), icon, ic); x += ih + r.height * 0.2f; }
        if (!string.IsNullOrEmpty(label)) Txt(new Rect(x, r.y, r.xMax - x, r.height), label, sMid, FS(0.042f), ic, TextAnchor.MiddleLeft);
        if (click) PlayUi();
        return click;
    }

    int Seg(Rect r, string[] labels, int sel)
    {
        var e = Event.current; int n = labels.Length; float w = r.width / n; int res = sel;
        RBox(r, new Color(0.11f, 0.13f, 0.17f, 1f), r.height * 0.22f);
        for (int i = 0; i < n; i++)
        {
            int col = Loc.Arabic ? n - 1 - i : i;
            var cr = new Rect(r.x + col * w + 3, r.y + 3, w - 6, r.height - 6);
            bool on = i == sel;
            if (on) RBox(cr, Accent, cr.height * 0.2f);
            Txt(cr, labels[i], sMid, RowFont(), on ? new Color(0.99f, 0.99f, 1f) : Ink, TextAnchor.MiddleCenter);
            if (TapDownIn(cr)) { res = i; e.Use(); PlayUi(); }
        }
        return res;
    }

    // returns true on release; value updates while dragging
    bool Slider(Rect r, ref float v, float min, float max, int id, string valText)
    {
        var e = Event.current; bool released = false;
        bool rt = Loc.Arabic;
        float pad = r.height * 0.5f, lw = r.height * 1.9f;
        // the readout sits on the far side of the track: left in arabic, right otherwise
        var lr = rt ? new Rect(r.x, r.y, lw, r.height) : new Rect(r.xMax - lw, r.y, lw, r.height);
        var tr = new Rect(rt ? r.x + lw + pad * 0.2f : r.x + pad, r.y + r.height * 0.4f, r.width - lw - pad * 1.4f, r.height * 0.2f);
        var hit = new Rect(tr.x - pad, r.y, tr.width + pad * 2, r.height);
        if (TapDownIn(hit)) { activeSlider = id; e.Use(); }
        if (activeSlider == id && (e.type == EventType.MouseDrag || e.type == EventType.MouseDown || tapHeld))
        {
            Vector2 cur = tapHeld ? PointerPosUi : e.mousePosition;
            float t = Mathf.Clamp01((ToUi(cur).x - tr.x) / tr.width);
            v = Mathf.Lerp(min, max, rt ? 1f - t : t); e.Use();
        }
        if (TapReleased && activeSlider == id) { activeSlider = 0; released = true; e.Use(); }
        float f = Mathf.InverseLerp(min, max, v);
        RBox(tr, new Color(0.18f, 0.21f, 0.26f, 1f), tr.height / 2);
        // arabic fills from the right, the same direction the tabs and options read
        RBox(new Rect(rt ? tr.xMax - tr.width * f : tr.x, tr.y, tr.width * f, tr.height), Accent, tr.height / 2);
        float kr = r.height * 0.34f, kx = rt ? tr.xMax - tr.width * f : tr.x + tr.width * f;
        RBox(new Rect(kx - kr, r.y + r.height / 2 - kr, kr * 2, kr * 2), Ink, kr);
        Txt(lr, valText, sMid, RowFont(), Ink, TextAnchor.MiddleLeft);
        if (released) PlayUi();
        return released;
    }

    void Dim(float a) { Fill(ScreenRect(), new Color(0.01f, 0.02f, 0.04f, a)); }

    // The edge of the screen is not the edge of what can be seen: a punch hole camera at the top and
    // a gesture bar at the bottom sit over the corners the interface uses. Every rectangle in the
    // interface is written in full screen coordinates and drawn through one scale and offset, and
    // touch positions go through the same transform, so a button is always where it looks.
    float guiSc = 1f; Vector2 guiOff = Vector2.zero;

    void UpdateSafeArea()
    {
        var sa = Screen.safeArea;
        float W = Mathf.Max(1f, Screen.width), H = Mathf.Max(1f, Screen.height);
        float sw = sa.width > 1f ? Mathf.Min(sa.width, W) : W, sh = sa.height > 1f ? Mathf.Min(sa.height, H) : H;
        guiSc = Mathf.Clamp(Mathf.Min(sw / W, sh / H), 0.6f, 1f);
        float x0 = sa.width > 1f ? Mathf.Clamp(sa.x, 0f, W - sw) : 0f;
        float y0 = sa.height > 1f ? Mathf.Clamp(H - (sa.y + sh), 0f, H - sh) : 0f;
        guiOff = new Vector2(x0 + (sw - W * guiSc) * 0.5f, y0 + (sh - H * guiSc) * 0.5f);
        ProbeSafe = "SA " + Mathf.RoundToInt(sa.x) + "," + Mathf.RoundToInt(sa.y) + " "
                  + Mathf.RoundToInt(sa.width) + "x" + Mathf.RoundToInt(sa.height)
                  + " of " + Mathf.RoundToInt(W) + "x" + Mathf.RoundToInt(H)
                  + " s" + guiSc.ToString("F3");
    }

    Vector2 ToUi(Vector2 p) { return new Vector2((p.x - guiOff.x) / guiSc, (p.y - guiOff.y) / guiSc); }

    // What the safe area came back as, for the probe: if it is the whole screen then the interface is
    // not being inset at all and the band at the edge has some other cause.
    public static string ProbeSafe = "-";

    // The panel's three switches. Each of them can take the picture away on its own, so the next run
    // turns them off one at a time from the phone itself, with no new build and no log viewer: the
    // menu backdrop, the post processing stack, and the game's own post pass.
    static PostFX postRef;
    public static bool PostFxOn { get { return postRef != null && postRef.enabled; } }
    public static bool NightFxOn { get { return NightFX.EffectiveOn; } }
    public static void ToggleNightFx()
    {
        NightFX.ToggleAB();
        BlackoutDiag.FileNote("PANEL nightfx " + (NightFX.EffectiveOn ? "on" : "off") + " tier=" + NightFX.Tier);
    }
    public static void TogglePostFx()
    {
        if (postRef == null) { BlackoutDiag.FileNote("PANEL postfx no camera"); return; }
        postRef.enabled = !postRef.enabled;
        BlackoutDiag.FileNote("PANEL postfx " + (postRef.enabled ? "on" : "off"));
    }
    public static string ProbeFx
    {
        get
        {
            return "FX night " + (NightFX.EffectiveOn ? "on" : "off")
                 + " post " + (PostFxOn ? "on" : "off")
                 + " bg " + (MenuBackdrop.Live ? "on" : "off");
        }
    }
    // one camera, the one the picture is meant to come from, and the four values that would stop it
    public static string ProbeCam
    {
        get
        {
            var c = Camera.main;
            if (c == null) return "CAM NONE";
            return "CAM " + c.name + " mask " + c.cullingMask + " far " + Mathf.RoundToInt(c.farClipPlane)
                   + " hdr " + (c.allowHDR ? "on" : "off") + " tt " + (c.targetTexture != null ? "yes" : "none");
        }
    }

    // The whole screen in the coordinates the interface is written in. Everything above is scaled
    // into the safe area, so a plain 0,0,W,H stops at the notch and whatever draws behind the
    // interface - the camera's own picture - shows through the strip beside it. Backgrounds, washes,
    // fades and the letterbox use this; buttons and type stay inside the safe area.
    Rect ScreenRect()
    {
        float s = guiSc > 0.0001f ? guiSc : 1f;
        return new Rect(-guiOff.x / s - 1f, -guiOff.y / s - 1f,
                        Screen.width / s + 2f, Screen.height / s + 2f);
    }

    // An exception in the middle of a draw pass leaves the rest of the frame unpainted, including the
    // probe's own panel, and does it again next frame: on screen that is a frozen picture. Caught here
    // so the panel still draws and the reason is on it.
    void OnGUI()
    {
        BlackoutDiag.GuiTick();
        // The panel is drawn once, at the end of the body. It used to be drawn here as well, so every
        // frame carried two panels with the numbers of two different moments, one over the other, and
        // the lower one could not be read. A body that hangs still leaves the last finished panel on
        // the screen, because that pass ended and drew it.
        bool threw = false;
        try { OnGUIBody(); }
        catch (Exception ex) { threw = true; BlackoutDiag.Record("OnGUI", ex); }
        // the panel is drawn outside the guarded body, so a throw in the body still leaves the numbers
        // on screen: they are the only channel that reaches us from his phone
        if (threw)
        {
            try { BlackoutProbe.End(state.ToString()); }
            catch (Exception e2) { Debug.LogError("DIAG: the probe itself threw " + e2.Message); }
        }
        // the counter only moves when a frame actually finished: a frozen picture keeps printing
        // playf0 lines with later timestamps, which is the difference between a stuck thread and a
        // thread that is running fine while the picture never arrives
        if (state == St.Playing && playFrames >= 0 && playFrames < 3) playFrames++;
    }

    void OnGUIBody()
    {
        BlackoutDiag.StepLog("gui enter " + state);
        bool paint = Event.current != null && Event.current.type == EventType.Repaint;
        float tGui = BlackoutDiag.NowMs;
        Styles();
        if (paint) { BlackoutDiag.Span("styles", BlackoutDiag.NowMs - tGui); tGui = BlackoutDiag.NowMs; }
        uiRowH = 0f;
        UpdateSafeArea();
        if (paint) { BlackoutDiag.Span("safe_area", BlackoutDiag.NowMs - tGui); tGui = BlackoutDiag.NowMs; }
        PollTapEvent();
        if (paint) { BlackoutDiag.Span("poll_tap", BlackoutDiag.NowMs - tGui); tGui = BlackoutDiag.NowMs; }
        BlackoutProbe.Begin();
        GUI.matrix = Matrix4x4.TRS(new Vector3(guiOff.x, guiOff.y, 0f), Quaternion.identity, new Vector3(guiSc, guiSc, 1f));
        // the boot screen owns the screen while it is up: the drawn splash stays as the fallback for
        // a boot that could not build the screen at all
        if (booting) { if (loadScreen == null) { Fill(ScreenRect(), SplashBg); Brand(Screen.width * 0.5f, Screen.height * 0.5f, 0f, true, false); } BlackoutProbe.End(state.ToString()); return; }
        float W = Screen.width, H = Screen.height;
        if (error != null)
        {
            Fill(ScreenRect(), Color.black);
            Txt(new Rect(20, 20, W - 40, H - 40), Version + " BOOT ERROR\n" + error, sSmall, FS(0.028f), new Color(1, 0.3f, 0.3f), TextAnchor.UpperLeft);
            // the panel draws here too: a boot that failed is exactly when its numbers are wanted, and
            // the pass guard means this can never put a second panel over the first
            BlackoutProbe.End(state.ToString());
            return;
        }
        if (cc == null)
        {
            // The boot screen and the splash are the same brand moment: one wordmark, one centre,
            // the tagline and the bar hanging off the word's own measured width. Two different marks
            // a second apart is what reads as the logo drawn twice.
            Fill(ScreenRect(), SplashBg);
            Brand(W * 0.5f, H * 0.5f, (Time.realtimeSinceStartup * 0.6f) % 1f, true, false);
            BlackoutProbe.End(state.ToString());
            return;
        }
        // the hud belongs to the match only: drawing it behind a menu left the move stick, the ammo
        // block and the map button poking out of the corners of every screen. 4e6f7d7 replaced this
        // line with the deploy screen instead of adding to it, so a match drew no hud, no stick and
        // no buttons at all - while the touch hit-test in Update kept working underneath, which is
        // exactly what "the buttons work but I cannot see them" was.
        if (!Blackout.Cinematics.CinemaHooks.Active && state == St.Playing) DrawHudThemed();
        if (state == St.Playing && dead) DrawDeploy();
        switch (state)
        {
            case St.Splash: DrawSplash(); break;
            case St.Title: BlackoutDiag.Step(60, "draw title"); DrawFrontStart(); break;
            case St.Menu: BlackoutDiag.Step(61, "draw menu"); if (!Bf4MenuShown) DrawFrontMenu(); break;
            case St.Intro: DrawIntro(); break;
            case St.IntroVideo: DrawLaunchIntro(); break;
            case St.Customize: BlackoutDiag.Step(62, "draw chars"); DrawCharsel(); break;
            case St.Paused: DrawPause(); break;
            case St.Settings: BlackoutDiag.Step(63, "draw settings"); DrawSettings(); break;
            case St.Credits: DrawCredits(); break;
            case St.Map: DrawFullMap(); break;
            case St.MapPick: DrawMapPick(); break;
            case St.Loadout: DrawLoadout(); break;
            case St.Over: DrawOver(); break;
        }
        // the walk sequences feed the same subtitle bar, so they need it drawn too or their lines have
        // nowhere to go
        if (Blackout.Cinematics.CinemaHooks.Active || Blackout.Cinematics.WalkDirector.Active) DrawCineSub();
        DrawStorySub();
        // A start that failed is drawn here, not only on the probe: a press that threw must not look
        // like a press that did nothing, and the probe can be off. The step, the exception and the first
        // lines of the message stay on the screen until the next attempt.
        if (!string.IsNullOrEmpty(BlackoutDiag.StartFail))
            Txt(new Rect(W * 0.04f, H * 0.66f, W * 0.92f, H * 0.26f), BlackoutDiag.StartFail,
                sSmall, FS(0.016f), new Color(1f, 0.28f, 0.24f), TextAnchor.UpperLeft);
        Beat("gui");
        BlackoutDiag.StepLog("gui drawn " + state);
        if (BlackoutProbe.Show && (state == St.Menu || state == St.Title || state == St.Splash)) DrawTapDiag();
        BlackoutProbe.End(state.ToString());
    }

    // the end of a match: what happened, the two numbers that decided it, and the way out
    void DrawOver()
    {
        float W = Screen.width, H = Screen.height;
        CrimsonBack(0.80f);
        Txt(new Rect(0, H * 0.20f, W, H * 0.11f), Loc.T(matchWon ? "match.win" : "match.lose"), sBig, FS(0.075f), matchWon ? CInk : CRedHot, TextAnchor.MiddleCenter);
        Txt(new Rect(0, H * 0.315f, W, H * 0.05f), Loc.T(matchWon ? "match.win.sub" : "match.lose.sub"), sSmall, FS(0.023f), CDim, TextAnchor.MiddleCenter);
        Divider(W * 0.5f, H * 0.395f, W * 0.026f, Mathf.Max(2, H * 0.005f), CRedHot);
        Txt(new Rect(0, H * 0.43f, W, H * 0.045f), HudObjectiveLine(), sSmall, FS(0.024f), CDim, TextAnchor.MiddleCenter);
        int accPct = shotsFired > 0 ? Mathf.RoundToInt(100f * shotsHit / shotsFired) : 0;
        int tMin = Mathf.FloorToInt(matchT / 60f), tSec = Mathf.FloorToInt(matchT - tMin * 60f);
        string statLine = (Loc.Arabic ? "قتلات " : "KILLS ") + matchKills
            + (Loc.Arabic ? "   ·   دقة " : "   ·   ACC ") + accPct + "%"
            + (Loc.Arabic ? "   ·   أطول سلسلة " : "   ·   BEST STREAK ") + bestStreak
            + (Loc.Arabic ? "   ·   الوقت " : "   ·   TIME ") + tMin + ":" + tSec.ToString("00");
        Txt(new Rect(0, H * 0.545f, W, H * 0.045f), statLine, sSmall, FS(0.022f), CInk, TextAnchor.MiddleCenter);
        Txt(new Rect(0, H * 0.49f, W, H * 0.045f), Loc.F("hud.points", Progress.points), sMid, FS(0.028f), CInk, TextAnchor.MiddleCenter);
        float bw = W * 0.34f, bh = H * 0.082f, gap = bh * 1.24f, x = W * 0.5f - bw * 0.5f, y = H * 0.60f;
        if (ParaBtn(new Rect(x, y, bw, bh), Loc.T("match.again"), true, true)) StartGame();
        if (ParaBtn(new Rect(x, y + gap, bw, bh), Loc.T("match.quit"), false, true)) LeaveMatchToMenu();
    }

    // ---------------------------------------------------------------- HUD
    // ---------------------------------------------------------------- sniper scope
    // A scope is a black surround with a round hole in it, a reticle, and range marks. The surround is
    // one generated texture: a square whose alpha is zero inside the circle and one outside, drawn
    // large enough that its opaque ring covers the screen corners.
    Texture2D scopeTex;
    Texture2D MakeScope()
    {
        int n = 256;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                t.SetPixel(x, y, new Color(0f, 0f, 0f, d < 0.86f ? 0f : Mathf.Clamp01((d - 0.86f) / 0.14f)));
            }
        t.Apply();
        return t;
    }

    void DrawScope(float W, float H, float k)
    {
        if (scopeTex == null) scopeTex = MakeScope();
        float s = Mathf.Min(W, H) * 2.1f;
        var o = GUI.color; GUI.color = new Color(1f, 1f, 1f, k);
        GUI.DrawTexture(new Rect((W - s) * 0.5f, (H - s) * 0.5f, s, s), scopeTex);
        GUI.color = o;
        float cx = W * 0.5f, cy = H * 0.5f, mn = Mathf.Min(W, H);
        float th = Mathf.Max(1f, H * 0.0016f), gap = mn * 0.02f, len = mn * 0.40f;
        Color rc = new Color(0.05f, 0.05f, 0.05f, 0.95f * k);
        Fill(new Rect(cx - gap - len, cy - th * 0.5f, len, th), rc);
        Fill(new Rect(cx + gap, cy - th * 0.5f, len, th), rc);
        Fill(new Rect(cx - th * 0.5f, cy - gap - len, th, len), rc);
        Fill(new Rect(cx - th * 0.5f, cy + gap, th, len), rc);
        Fill(new Rect(cx - th, cy - th, th * 2f, th * 2f), rc);
        for (int i = 1; i <= 4; i++)
        {
            float off = gap + i * mn * 0.028f, w2 = th * 2.2f;
            Fill(new Rect(cx - off - w2 * 0.5f, cy - w2 * 0.5f, w2, w2), rc);
            Fill(new Rect(cx + off - w2 * 0.5f, cy - w2 * 0.5f, w2, w2), rc);
        }
    }

    void DrawHud()
    {
        float W = Screen.width, H = Screen.height;
        if (FpsSettings.vignette) { if (vigTex == null) vigTex = MakeVignette(); var o = GUI.color; GUI.color = new Color(1, 1, 1, 0.55f); GUI.DrawTexture(ScreenRect(), vigTex); GUI.color = o; }
        // crosshair reacts to spread
        float cx = W / 2, cy = H / 2, gap = H * 0.008f + spread * H * 0.011f, len = H * 0.018f, th = Mathf.Max(2, H * 0.003f);
        // with a scope on, the crosshair goes away and the scope takes over
        float scopeK = attScope ? Mathf.Clamp01((adsT - 0.5f) * 2f) : 0f;
        float ca = (1f - 0.5f * adsT) * (1f - scopeK); Color ch = new Color(1, 1, 1, 0.9f * ca);
        Fill(new Rect(cx - gap - len, cy - th / 2, len, th), ch); Fill(new Rect(cx + gap, cy - th / 2, len, th), ch);
        Fill(new Rect(cx - th / 2, cy - gap - len, th, len), ch); Fill(new Rect(cx - th / 2, cy + gap, th, len), ch);
        Fill(new Rect(cx - th / 2, cy - th / 2, th, th), ch);
        if (scopeK > 0.01f) DrawScope(W, H, scopeK);
        if (hitMarkerT > 0)
        {
            Color hm = hitKill ? new Color(1, 0.2f, 0.2f, 1) : Color.white; float a = hitMarkerT / 0.18f; hm.a = a;
            var m = GUI.matrix; GUIUtility.RotateAroundPivot(45f, new Vector2(cx, cy));
            // a kill is the same four ticks, a third larger and with a second, wider set outside
            // them, so the hit that took him off the field does not look like the fifth round of the
            // burst that did it
            // PLAYTEST: new - the kill marker used to be the same four ticks as a body hit in red;
            // 1.35x with an outer set is a first guess
            float g = H * 0.022f, l = H * 0.018f;
            if (hitKill) { g *= 1.35f; l *= 1.35f; }
            Fill(new Rect(cx - g - l, cy - th / 2, l, th), hm); Fill(new Rect(cx + g, cy - th / 2, l, th), hm);
            Fill(new Rect(cx - th / 2, cy - g - l, th, l), hm); Fill(new Rect(cx - th / 2, cy + g, th, l), hm);
            if (hitKill)
            {
                float g2 = g + l + H * 0.012f, l2 = l * 0.85f;
                Fill(new Rect(cx - g2 - l2, cy - th / 2, l2, th), hm); Fill(new Rect(cx + g2, cy - th / 2, l2, th), hm);
                Fill(new Rect(cx - th / 2, cy - g2 - l2, th, l2), hm); Fill(new Rect(cx - th / 2, cy + g2, th, l2), hm);
            }
            GUI.matrix = m;
        }
        // damage numbers: world position lifted a little so they clear the body
        var camc = cam != null ? cam.GetComponent<Camera>() : null;
        if (camc != null)
            for (int i = 0; i < dmgNums.Count; i++)
            {
                var dn = dmgNums[i];
                Vector3 sp = camc.WorldToScreenPoint(dn.p + Vector3.up * 0.18f);
                if (sp.z <= 0.2f) continue;
                float a = Mathf.Clamp01(dn.t / 0.45f);
                float sc = dn.head > 0.5f ? 0.042f : 0.034f;
                Color dc = dn.head > 0.5f ? new Color(1f, 0.82f, 0.25f, a) : new Color(1f, 1f, 1f, a * 0.92f);
                float w2 = W * 0.16f, h2 = H * 0.05f;
                Txt(new Rect(sp.x - w2 / 2f, H - sp.y - h2 / 2f, w2, h2), Mathf.RoundToInt(dn.v).ToString() + (dn.head > 0.5f ? "!" : ""), sBig, FS(sc), dc, TextAnchor.MiddleCenter);
            }
        // A MAN ON THE GROUND IS MARKED. The thin bar over him is his bleedout, and it goes from blue
        // to amber to red as it runs out. The green bar above it is the revive, and it only appears
        // while the player is holding the button, so the work he has done is visible and so is the
        // work he loses by letting go.
        if (camc != null)
            foreach (var o in enemies)
            {
                if (!o.downed || !o.t.gameObject.activeSelf) continue;
                Vector3 sp = camc.WorldToScreenPoint(o.t.position + Vector3.up * 0.85f);
                if (sp.z <= 0.2f) continue;
                float by = H - sp.y;
                float bw = Mathf.Max(60f, H * 0.12f), bh = Mathf.Max(4f, H * 0.008f);
                float bx = sp.x - bw * 0.5f;
                // a story mission has no clock on him, so it draws no bleedout bar at all: a marker,
                // and the revive bar while the player is holding
                if (BleedoutOn)
                {
                    float left = Mathf.Clamp01(o.downT / BleedoutSecs);
                    Color tc = left > 0.5f ? new Color(0.55f, 0.85f, 1f, 0.95f)
                              : left > 0.22f ? new Color(1f, 0.82f, 0.3f, 0.95f)
                              : new Color(1f, 0.35f, 0.3f, 0.95f);
                    Fill(new Rect(bx, by, bw, bh), new Color(0f, 0f, 0f, 0.55f));
                    Fill(new Rect(bx, by, bw * left, bh), tc);
                    // the pulses, so the clock is counted and not just a smear of colour
                    for (int i = 1; i < RevivePulses; i++)
                        Fill(new Rect(bx + bw * i / RevivePulses, by, Mathf.Max(1f, H * 0.0015f), bh), new Color(0f, 0f, 0f, 0.85f));
                }
                else
                {
                    float mk = Mathf.Max(4f, H * 0.008f);
                    Fill(new Rect(sp.x - mk, by, mk * 2f, mk), new Color(0.4f, 0.95f, 0.45f, 0.85f));
                }
                float rk = Mathf.Clamp01(o.reviveProg / (RevivePulses * RevivePulseSecs));
                if (rk > 0f)
                {
                    Fill(new Rect(bx, by - bh * 1.7f, bw, bh), new Color(0f, 0f, 0f, 0.6f));
                    Fill(new Rect(bx, by - bh * 1.7f, bw * rk, bh), new Color(0.4f, 0.95f, 0.45f, 1f));
                }
            }
        if (hurtT > 0f)
        {
            // squared falloff over the length of this particular hit, scaled by how hard it was, so a
            // rifle round and a sniper round do not look the same on the screen. The vignette setting
            // still means something: off is weaker, not identical.
            float hk = Mathf.Clamp01(hurtT / Mathf.Max(hurtDur, 0.001f));
            float hAl = hk * hk * (0.22f + 0.38f * hurtAmt);
            if (!FpsSettings.vignette) hAl *= 0.45f;
            Fill(ScreenRect(), new Color(0.8f, 0f, 0f, hAl));
        }

        // blood vignette: a red edge that stays while health is low and pulses faster as it drops
        if (!dead && health > 0f && health < 40f)
        {
            float lowv = Mathf.Clamp01((40f - health) / 40f);
            float pl = 0.55f + 0.45f * Mathf.Sin(Time.time * (2.2f + lowv * 3.5f));
            float al = lowv * (0.28f + 0.32f * pl);
            if (vigTex == null) vigTex = MakeVignette();
            var o3 = GUI.color; GUI.color = new Color(1f, 0.14f, 0.12f, al);
            GUI.DrawTexture(ScreenRect(), vigTex); GUI.color = o3;
        }

        // hit direction: a red bar on the ring around the crosshair, pointing at whoever shot him
        if (hitDirT > 0f)
        {
            float ha = Mathf.Clamp01(hitDirT / 1.4f);
            var m1 = GUI.matrix;
            var cen = new Vector2(W * 0.5f, H * 0.5f);
            GUIUtility.RotateAroundPivot(hitDirDeg, cen);
            float rad = H * 0.235f, bw = W * 0.085f, bh = H * 0.010f;
            RBox(new Rect(cen.x - bw * 0.5f, cen.y - rad - bh * 0.5f, bw, bh), new Color(0.95f, 0.14f, 0.11f, 0.9f * ha), bh * 0.5f);
            GUI.matrix = m1;
        }

        // bottom-right block: ammo and health together, sitting in the strip under the action
        // buttons so the thumb never covers them, which is where BF4 puts the pair
        float ax2 = W * 0.895f;
        // THE NAME THE MODEL ACTUALLY IS. The HUD read MP5A3 while the hands held the ready-made AK, because
        // the slot's name comes from the game's own catalogue and the viewmodel is the model's rifle.
        Txt(new Rect(W * 0.55f, H * 0.843f, W * 0.30f, H * 0.030f), HudWeaponName(), sSmall, FS(0.024f), new Color(1, 1, 1, 0.7f), TextAnchor.MiddleRight);
        if (curW == 4) Txt(new Rect(W * 0.55f, H * 0.905f, ax2 - W * 0.55f, H * 0.070f), Loc.T("hud.knife"), sBig, FS(0.048f), CInk, TextAnchor.MiddleRight);
        else if (reloadT > 0) Txt(new Rect(W * 0.55f, H * 0.905f, ax2 - W * 0.55f, H * 0.070f), Loc.T("hud.reloading"), sBig, FS(0.048f), CRedHot, TextAnchor.MiddleRight);
        else
        {
            // the loaded rounds read as one number, the reserve as a thin red line beside it
            float apulse = 0.62f + 0.38f * Mathf.Sin(Time.time * 9f);
            Color acol = ammo <= LowAmmo() ? new Color(1f, 0.32f, 0.24f, apulse) : CInk;
            Txt(new Rect(W * 0.735f, H * 0.898f, W * 0.160f, H * 0.078f), ammo.ToString(), sBig, FS(0.068f), acol, TextAnchor.MiddleRight);
            Txt(new Rect(W * 0.900f, H * 0.905f, W * 0.09f, H * 0.050f), "| " + reserve, sMid, FS(0.028f), new Color(CRedHot.r, CRedHot.g, CRedHot.b, 0.9f), TextAnchor.MiddleLeft);
        }
        // health meter on the ammo's left, its number in the label above the bar
        float hbw = W * 0.115f, hbh = H * 0.013f, hbx = W * 0.615f;
        Txt(new Rect(hbx, H * 0.862f, hbw, H * 0.026f), Loc.F("hud.health", Mathf.CeilToInt(health)), sSmall, FS(0.018f), new Color(1, 1, 1, 0.6f), TextAnchor.MiddleLeft);
        RBox(new Rect(hbx, H * 0.892f, hbw, hbh), new Color(0, 0, 0, 0.55f), hbh / 2);
        RBox(new Rect(hbx, H * 0.892f, Mathf.Max(hbh, hbw * Mathf.Clamp01(health / 100f)), hbh), health > 35 ? new Color(0.86f, 0.13f, 0.15f) : new Color(1f, 0.36f, 0.28f), hbh / 2);
        Icon(new Rect(W * 0.520f, H * 0.882f, H * 0.030f, H * 0.030f), "grenade", grenCount > 0 ? new Color(0.85f, 0.92f, 0.75f) : new Color(1, 1, 1, 0.25f));
        Txt(new Rect(W * 0.556f, H * 0.877f, W * 0.07f, H * 0.036f), "x" + grenCount, sSmall, FS(0.024f), grenCount > 0 ? Color.white : new Color(1, 1, 1, 0.35f), TextAnchor.MiddleLeft);

        // squad score
        int a0 = Alive(TeamPlayer), a1 = Alive(TeamRival);
        float tw = W * 0.40f, tx0 = W * 0.5f - tw * 0.5f, ty0 = H * 0.030f, th0 = H * 0.075f, hgap = W * 0.004f;
        RBox(new Rect(tx0, ty0, tw * 0.5f - hgap, th0), new Color(0.09f, 0.015f, 0.02f, 0.74f), th0 * 0.16f);
        Fill(new Rect(tx0 + 10, ty0 + th0 - Mathf.Max(2f, H * 0.0035f), tw * 0.5f - hgap - 20, Mathf.Max(2f, H * 0.0035f)), CRedHot);
        RBox(new Rect(tx0 + tw * 0.5f + hgap, ty0, tw * 0.5f - hgap, th0), new Color(0.015f, 0.017f, 0.022f, 0.74f), th0 * 0.16f);
        Txt(new Rect(tx0, ty0, tw * 0.5f - hgap, th0 * 0.62f), Loc.F("hud.metro", teamKills[TeamPlayer]), sBig, FS(0.040f), Color.white, TextAnchor.MiddleCenter);
        Txt(new Rect(tx0, ty0 + th0 * 0.58f, tw * 0.5f - hgap, th0 * 0.40f), a0 + " / " + AllyCount + " ALIVE", sSmall, FS(0.019f), new Color(1, 1, 1, 0.75f), TextAnchor.MiddleCenter);
        Txt(new Rect(tx0 + tw * 0.5f + hgap, ty0, tw * 0.5f - hgap, th0 * 0.62f), Loc.F("hud.street", teamKills[TeamRival]), sBig, FS(0.040f), Color.white, TextAnchor.MiddleCenter);
        Txt(new Rect(tx0 + tw * 0.5f + hgap, ty0 + th0 * 0.58f, tw * 0.5f - hgap, th0 * 0.40f), a1 + " / " + PerTeam + " ALIVE", sSmall, FS(0.019f), new Color(1, 1, 1, 0.75f), TextAnchor.MiddleCenter);

        // kill feed, top right and under the pause and map buttons so the text is never behind them
        DrawKillFeed(W, H);

        // stamina, low centre: the left column belongs to the stick and the minimap block
        if (stamina < 0.999f) { float sw = W * 0.13f; Fill(new Rect(W * 0.30f, H * 0.955f, sw, H * 0.008f), new Color(1, 1, 1, 0.15f)); Fill(new Rect(W * 0.30f, H * 0.955f, sw * stamina, H * 0.008f), staminaLock ? new Color(1, 0.4f, 0.3f) : Accent); }

        // minimap block, bottom left: the objective, the compass and the map, which is how BF4
        // keeps them, and it leaves the top left free for the match text
        // top left now: the bottom left belongs to the floating move stick, and every time a thumb
        // landed there the stick disc sat on top of the map
        float mmS = H * 0.22f, mmX = W * 0.025f, mmY = H * 0.24f;
        // one quiet grey line with the stage name. The OBJECTIVE label in the accent colour plus the
        // wave and life counters read as a developer overlay, and those counters already live in the
        // team bar at the top.
        Txt(new Rect(mmX, mmY - H * 0.088f, mmS * 2.6f, H * 0.024f), Mission.Name(), sSmall, FS(0.016f), new Color(0.62f, 0.62f, 0.64f, 0.85f), TextAnchor.MiddleLeft);
        Compass(new Rect(mmX, mmY - H * 0.040f, mmS, H * 0.028f));
        DrawMiniMap(new Rect(mmX, mmY, mmS, mmS));

        // temporary ground readout, first fifteen seconds of a match only
        if (DevHud && groundDbgT > 0f && groundDbgN > 0)
        {
            for (int i = 0; i < groundDbgN; i++)
                Txt(new Rect(W * 0.02f, H * 0.20f + i * H * 0.022f, W * 0.6f, H * 0.022f), groundDbg[i], sSmall, FS(0.016f), new Color(1f, 0.95f, 0.4f, 0.85f), TextAnchor.MiddleLeft);
            Txt(new Rect(W * 0.02f, H * 0.20f - H * 0.024f, W * 0.6f, H * 0.022f), "GROUND CHECK (temporary, 15 s)", sSmall, FS(0.016f), new Color(1f, 0.6f, 0.3f, 0.9f), TextAnchor.MiddleLeft);
        }

        // fps overlay
        if (FpsSettings.showFps)
        {
            int cap = FpsSettings.fpsCap; bool ok = avgFps >= cap * 0.92f;
            if (DevHud)
            {
                Txt(new Rect(W * 0.35f, H * 0.950f, W * 0.30f, H * 0.035f), Mathf.RoundToInt(avgFps) + " FPS  |  cap " + cap + "  |  low " + Mathf.RoundToInt(lowFps), sSmall, FS(0.022f), ok ? new Color(0.5f, 1f, 0.55f) : new Color(1f, 0.75f, 0.3f), TextAnchor.MiddleCenter);
                // WHICH WEAPON AND WHERE IT SITS. If he says "the MP5 is too far forward" this line has the
                // numbers to move it in one line instead of a whole tuning build.
                if (handsRig != null)
                    Txt(new Rect(W * 0.30f, H * 0.918f, W * 0.40f, H * 0.030f), HudWeaponName() + "  " + handsRig.MountInfo,
                        sSmall, FS(0.018f), new Color(0.75f, 0.9f, 1f, 0.9f), TextAnchor.MiddleCenter);
            }
            if (DevHud && holdWarn.Length > 0) Txt(new Rect(W * 0.2f, H * 0.115f, W * 0.6f, H * 0.04f), holdWarn, sSmall, FS(0.024f), new Color(1f, 0.75f, 0.3f), TextAnchor.MiddleCenter);
        }
        if (DevHud) Txt(new Rect(W * 0.012f, H * 0.008f, W * 0.6f, H * 0.03f), Version, sSmall, FS(0.02f), new Color(1, 1, 1, 0.35f), TextAnchor.MiddleLeft);

        DrawTouchControls();
        if (dead)
        {
            Dim(0.6f);
            Txt(new Rect(0, H * 0.4f, W, H * 0.2f), Loc.T("hud.died"), sBig, FS(0.12f), new Color(1, 0.35f, 0.3f), TextAnchor.MiddleCenter);
        }
    }

    Texture2D MakeVignette()
    {
        int n = 128; var t = new Texture2D(n, n, TextureFormat.RGBA32, false); t.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = (x / (n - 1f) - 0.5f) * 2f, dy = (y / (n - 1f) - 0.5f) * 2f; float d = Mathf.Sqrt(dx * dx * 0.6f + dy * dy);
                float a = Mathf.SmoothStep(0.55f, 1.35f, d);
                t.SetPixel(x, y, new Color(0, 0, 0, a * 0.85f));
            }
        t.Apply(); return t;
    }

    void DrawTouchControls()
    {
        float H = Screen.height;
        // floating stick
        float R = H * 0.10f;
        // the stick is drawn only while a thumb is on it: the resting disc was eating a quarter of the
        // screen and telling the player nothing the thumb does not already know
        if (moveFinger >= 0)
        {
            Vector2 o = moveOrigin;
            RBox(new Rect(o.x - R, o.y - R, R * 2, R * 2), new Color(1, 1, 1, 0.13f), R);
            Vector2 k = o + new Vector2(moveVec.x, -moveVec.y) * R; float kr = R * 0.42f;
            RBox(new Rect(k.x - kr, k.y - kr, kr * 2, kr * 2), new Color(1, 1, 1, 0.5f), kr);
            if (sprinting) Icon(new Rect(o.x - R * 0.3f, o.y - R * 1.45f, R * 0.6f, R * 0.6f), "sprint", Accent);
        }
        string[] ic = { "fire", "aim", "jump", "crouch", "reload", "swap", "pause", "fire", "info", "grenade", "door", "leanl", "leanr" };
        for (int b = 0; b < NBtn; b++)
        {
            if (!OnHud(b)) continue;   // the map opens from the pause menu; one fire disc is enough
            if ((Btn)b == Btn.Open && focusDoor == null && NearestDowned(2.6f) == null) continue;
            float r; var c = BtnCenter(b, out r);
            bool on = btnFinger[b] >= 0 || (b == (int)Btn.Aim && adsTarget > 0.5f) || (b == (int)Btn.Crouch && crouchToggle) || (b == (int)Btn.Reload && reloadT > 0f);
            // style 2: a filled dark disc with a thin light rim, which is the option he picked
            float rim = Mathf.Max(2f, r * 0.055f);
            RBox(new Rect(c.x - r, c.y - r, r * 2, r * 2), on ? new Color(Accent2.r, Accent2.g, Accent2.b, 0.75f) : new Color(1f, 1f, 1f, 0.30f), r);
            float rin = r - rim;
            RBox(new Rect(c.x - rin, c.y - rin, rin * 2, rin * 2), on ? new Color(Accent.r, Accent.g, Accent.b, 0.88f) : new Color(0.045f, 0.052f, 0.065f, 0.80f), rin);
            float ir = r * (b == (int)Btn.Fire || b == (int)Btn.FireL ? 1.1f : 1.2f);
            Icon(new Rect(c.x - ir / 2f * 1.0f, c.y - ir / 2f, ir, ir), b == (int)Btn.Map ? "controls" : ic[b], on ? Color.white : new Color(1, 1, 1, 0.85f));
            string lb = BtnLabel(b);
            if (lb != null)
                Txt(new Rect(c.x - r * 1.7f, c.y + r + r * 0.05f, r * 3.4f, r * 0.62f), lb, sSmall, FS(0.019f), new Color(1f, 1f, 1f, 0.75f), TextAnchor.UpperCenter);
        }
    }

    // ---------------------------------------------------------------- map
    static readonly Color[] MapCol = {
        new Color(0.41f, 0.38f, 0.31f, 1f),   // 0 building mass
        new Color(0.29f, 0.27f, 0.24f, 1f),   // 1 paved alley
        new Color(0.34f, 0.31f, 0.26f, 1f),   // 2 covered hall / room
        new Color(0.47f, 0.44f, 0.36f, 1f),   // 3 passage / stairs
        new Color(0.23f, 0.20f, 0.17f, 1f),   // 4 tracks
        new Color(0.26f, 0.24f, 0.20f, 1f),   // 5 plaza
        new Color(0.24f, 0.42f, 0.31f, 1f),   // 6 a stall
        new Color(0.77f, 0.69f, 0.47f, 1f),  // 7 a shop you can walk into
        new Color(0.57f, 0.49f, 0.38f, 1f),  // 8 a roof
        new Color(0.13f, 0.27f, 0.35f, 1f) }; // 9 the sea

    void DrawMapLayer(bool under, Vector2 center, float s, bool labels)
    {
        foreach (var m in Level.Map)
        {
            if (m.under != under && !m.both) continue;
            if (m.floor > 0) continue;      // upper floors belong to the minimap, not to the ground plan
            float x0 = (m.x0 - center.x) * s, x1 = (m.x1 - center.x) * s, y0 = -(m.z1 - center.y) * s, y1 = -(m.z0 - center.y) * s;
            Fill(new Rect(x0, y0, x1 - x0, y1 - y0), MapCol[m.kind]);
            // the blocks get a lit edge, the way a printed map draws building outlines
            if (m.kind == 0) Fill(new Rect(x0, y0, x1 - x0, Mathf.Max(1f, s * 0.12f)), new Color(0.46f, 0.49f, 0.56f, 1f));
        }
        if (labels)
            foreach (var m in Level.Map)
            {
                if (m.label == null || (m.under != under && !m.both) || m.floor > 0) continue;
                float x0 = (m.x0 - center.x) * s, x1 = (m.x1 - center.x) * s, y0 = -(m.z1 - center.y) * s, y1 = -(m.z0 - center.y) * s;
                Txt(new Rect(x0 - 60, (y0 + y1) / 2f - FS(0.02f), x1 - x0 + 120, FS(0.04f)), m.label, sMid, FS(0.024f), Ink, TextAnchor.MiddleCenter);
            }
    }

    // A compass strip over the minimap: the letters ride with the yaw, so north is where it is.
    void Compass(Rect r)
    {
        RBox(r, new Color(0, 0, 0, 0.42f), r.height * 0.2f);
        float span = 120f;
        string[] names = { "N", "E", "S", "W" };
        for (int deg = 0; deg < 360; deg += 15)
        {
            float dd = Mathf.DeltaAngle(yaw, deg);
            if (Mathf.Abs(dd) > span * 0.5f) continue;
            float x = r.x + r.width * 0.5f + (dd / span) * r.width;
            bool card = deg % 90 == 0;
            Fill(new Rect(x, r.yMax - r.height * (card ? 0.34f : 0.20f), Mathf.Max(1f, r.width * 0.004f), r.height * (card ? 0.32f : 0.18f)), new Color(1, 1, 1, card ? 0.55f : 0.3f));
            if (card) Txt(new Rect(x - r.width * 0.09f, r.y, r.width * 0.18f, r.height * 0.72f), names[deg / 90], sSmall, FS(0.019f), new Color(1, 1, 1, 0.9f), TextAnchor.MiddleCenter);
        }
        Fill(new Rect(r.x + r.width * 0.5f - Mathf.Max(1f, r.width * 0.003f), r.y, Mathf.Max(2f, r.width * 0.006f), r.height), Accent);
    }

    void DrawFullMap()
    {
        float W = Screen.width, H = Screen.height;
        Dim(0.88f);
        if (UiBtn(new Rect(W * 0.03f, H * 0.04f, H * 0.11f, H * 0.11f), "", "back", false)) SetState(St.Playing);
        Txt(new Rect(W * 0.03f + H * 0.14f, H * 0.04f, W * 0.5f, H * 0.11f), Loc.T("map.title"), sBig, FS(0.075f), Ink, TextAnchor.MiddleLeft);
        Txt(new Rect(W * 0.3f, H * 0.04f, W * 0.67f, H * 0.11f), Loc.F("map.objective", matchKills, WinKills, lives), sMid, FS(0.036f), Accent, TextAnchor.MiddleRight);
        var pp = cc.transform.position; bool under = pp.y < -1.2f;
        int panels = Level.HasUnderground ? 2 : 1;
        float ph = H * 0.74f, pw = Level.HasUnderground ? W * 0.455f : W * 0.70f, top = H * 0.18f;
        float px0 = Level.HasUnderground ? W * 0.03f : (W - pw) * 0.5f;
        for (int i = 0; i < panels; i++)
        {
            bool u = i == 1; var rr = new Rect(px0 + i * (pw + W * 0.03f), top, pw, ph);
            RBox(rr, new Color(0.03f, 0.04f, 0.06f, 1f), 12);
            Txt(new Rect(rr.x + 10, rr.y + 4, pw, FS(0.04f)), !Level.HasUnderground ? Level.Name : u ? Loc.T("map.underground.full") : Loc.T("map.street.full"), sMid, FS(0.03f), new Color(1, 1, 1, 0.7f), TextAnchor.MiddleLeft);
            Vector2 c = !Level.HasUnderground ? new Vector2(0, 0) : u ? new Vector2(0, -22) : new Vector2(0, 5);
            float zr = !Level.HasUnderground ? 78f : u ? 82f : 150f, xr = !Level.HasUnderground ? 78f : u ? 96f : 142f;
            float s = Mathf.Min((ph - FS(0.06f)) / zr, pw / xr);
            GUI.BeginGroup(rr);
            var g0 = new Rect(rr.width / 2f, rr.height / 2f + FS(0.02f), 1, 1);
            GUI.BeginGroup(g0);
            DrawMapLayer(u, c, s, true);
            if (u == under)
            {
                var m = GUI.matrix; var pm = new Vector2((pp.x - c.x) * s, -(pp.z - c.y) * s);
                GUIUtility.RotateAroundPivot(yaw, pm);
                float ms = H * 0.06f; Icon(new Rect(pm.x - ms / 2, pm.y - ms / 2, ms, ms), "arrow", new Color(1f, 0.9f, 0.2f));
                GUI.matrix = m;
            }
            GUI.EndGroup(); GUI.EndGroup();
        }
        Txt(new Rect(W * 0.03f, H * 0.93f, W * 0.94f, H * 0.05f), Loc.T("map.hint"), sSmall, FS(0.026f), new Color(1, 1, 1, 0.6f), TextAnchor.MiddleLeft);
    }

    // ---------------------------------------------------------------- screens
    // the approved look: black panel, red slashes, heavy slanted headers
    void Slash(Rect r, float lean)
    {
        var m = GUI.matrix;
        GUIUtility.RotateAroundPivot(lean, new Vector2(r.x, r.y));
        Fill(r, new Color(Accent.r, Accent.g, Accent.b, 0.92f));
        GUI.matrix = m;
    }

    // The boot flow he picked: this logo splash for a second and a half, then one TAP TO START
    // screen, then the menu. The intro clip plays before this screen (LaunchIntroBegin); the splash is
    // also what the player lands on when the clip does not start.
    float splashT0 = -1f;
    void DrawSplash()
    {
        float W = Screen.width, H = Screen.height;
        if (splashT0 < 0f) splashT0 = Time.unscaledTime;
        Fill(ScreenRect(), SplashBg);
        float k = Mathf.Clamp01((Time.unscaledTime - splashT0) / 1.5f);
        // one mark, centred by its measured width, with the tagline and the bar on that same centre
        Brand(W * 0.5f, H * 0.5f, k, true, false);
        if (Time.unscaledTime - splashT0 >= 1.5f) SetState(St.Title);
    }

    void DrawTitle()
    {
        float W = Screen.width, H = Screen.height;
        bool rtl = Loc.Arabic;
        B3Back(0.45f);
        Logo(W * 0.055f, H * 0.070f, H * 0.130f);
        float pulse = 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 1.5f));
        // one action on this screen, said once, in the same thin capitals as the column
        Txt(new Rect(W * 0.055f, H * 0.840f, W * 0.85f, H * 0.045f), Loc.T("start.tap"), sSmall, FS(0.030f),
            new Color(B3Ink.r, B3Ink.g, B3Ink.b, 0.42f + 0.58f * pulse), rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
        if (DevHud) Txt(new Rect(W * 0.055f, H * 0.930f, W * 0.8f, H * 0.035f), Version + "   |   " + FpsSettings.maxHz + " Hz", sSmall, FS(0.019f), B3Dim, TextAnchor.MiddleLeft);
        if (TapAnywhere()) { PlayUi(); SetState(St.Menu); }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) SetState(St.Menu);
    }

    // ============================================================ BF3 MENU SKIN
    // He asked for the frame to read like Battlefield 3: one dark moving shot behind, thin white
    // capitals in a column down one side, and a single faint colour on the row under the thumb.
    // Nothing here draws a coloured box. The frame is the backdrop plus a scrim, and the rows are type.
    static readonly Color B3Ink = new Color(0.95f, 0.96f, 0.97f, 1f);
    static readonly Color B3Dim = new Color(1f, 1f, 1f, 0.38f);
    static readonly Color B3Sel = new Color(0.62f, 0.71f, 0.80f, 1f);
    int menuHover;

    // The dark frame: the live menu backdrop, a heavy scrim over it, and a gradient behind the column
    // so the type has something to sit on. No hairlines, no red slashes, no slabs.
    void B3Back(float dim)
    {
        float H = Screen.height;
        // The clip and the wash go to the edge of the screen, not the edge of the safe area. The
        // camera behind them draws the whole screen, so anything the interface leaves uncovered
        // shows the game view moving in a band along the notch, which is what he saw.
        var full = ScreenRect();
        float tBack = BlackoutDiag.NowMs;
        bool video = MenuBackdrop.Draw(full, dim);
        BlackoutDiag.StepLog("b3back video " + (video ? "on" : "off"));
        BlackoutDiag.Span("b3back_video", BlackoutDiag.NowMs - tBack);
        tBack = BlackoutDiag.NowMs;
        if (!video) Dim(dim);
        Fill(full, new Color(0.02f, 0.02f, 0.025f, 0.40f));
        // The scrim behind the column used to run to full strength and then stop at 0.62 of the width,
        // which left a hard vertical edge there: on the phone it read as the picture starting again
        // beside itself. It runs the whole width now, darkest behind the type and back to nothing at
        // the far edge, so there is no edge to see anywhere.
        int n = 24;
        float bw = full.width / n;
        for (int i = 0; i < n; i++)
        {
            float t = (i + 1) / (float)n;
            float a = 0.55f * t * t;
            if (t > 0.72f) a *= (1f - t) / 0.28f;
            var r = Loc.Arabic ? new Rect(full.xMax - bw * (i + 1), full.y, bw + 1, full.height)
                               : new Rect(full.x + bw * i, full.y, bw + 1, full.height);
            Fill(r, new Color(0.01f, 0.01f, 0.015f, a));
        }
        BlackoutDiag.Span("b3back_scrim", BlackoutDiag.NowMs - tBack);
        // The two hairlines that used to sit at 3.5% and 96.5% of the height are gone. On a phone they
        // are two one pixel bright lines across the whole picture with no frame to belong to, which is
        // what he measured as a brightness jump from 22 to 79 at y 60 and y 1020.
    }

    // One row of the column: thin capitals, no box, and a single faint bar on the lit row.
    bool B3Row(Rect r, string label, bool sel, bool big)
    {
        var e = Event.current; int id = 5000 + Mathf.RoundToInt(r.y * 11f);
        bool inside = r.Contains(e.mousePosition), click = false;
        if (TapDownIn(r)) { pressId = id; click = true; e.Use(); }
        if (TapReleased && pressId == id) pressId = 0;
        if (inside) menuHover = id;
        // pressId was written by every row and read by none, so a row looked exactly the same under
        // the thumb as it did idle. It is read here: the bar goes to full ink while the press is held.
        bool down = pressId == id;
        bool on = sel || down || menuHover == id;
        float bar = Mathf.Max(2f, r.height * 0.09f);
        if (on)
        {
            Fill(Loc.Arabic ? new Rect(r.xMax - bar, r.y + r.height * 0.14f, bar, r.height * 0.72f)
                            : new Rect(r.x - bar * 2f, r.y + r.height * 0.14f, bar, r.height * 0.72f),
                 down ? B3Ink : B3Sel);
        }
        // the lit row is a size bigger and full ink, the rest step back. On a phone the size step is the
        // cue that survives a video: 38% white on the same size as its neighbours does not read as
        // "this one is selected", it reads as slightly dimmer type.
        int px = big ? FS(0.060f) : (sel ? FS(0.044f) : FS(0.034f));
        Txt(r, Loc.Arabic ? label : label.ToUpperInvariant(), sSmall, px,
            on ? B3Ink : new Color(1f, 1f, 1f, 0.30f), Loc.Arabic ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
        if (click) PlayUi();
        return click;
    }

    void DrawMenu()
    {
        float W = Screen.width, H = Screen.height;
        bool rtl = Loc.Arabic;
        menuHover = 0;      // nothing is hovered until a row says so, this frame
        B3Back(0.55f);
        Logo(W * 0.055f, H * 0.070f, H * 0.105f);
        Txt(new Rect(W * 0.055f, H * 0.170f, W * 0.85f, H * 0.035f), Loc.T("menu.title"), sSmall, FS(0.023f), B3Dim,
            rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
        // one column, fixed rows, the start at the top of it: the same place on every screen size
        float colW = W * 0.52f, rowH = H * 0.060f;
        float x = rtl ? W - W * 0.075f - colW : W * 0.075f;
        float y = H * 0.300f;
        if (B3Row(new Rect(x, y, colW, rowH * 1.30f), Loc.T("menu.play"), true, true)) PlayCampaign();
        y += rowH * 1.30f + rowH * 0.60f;
        if (B3Row(new Rect(x, y, colW, rowH), "طور الحي", false, false)) { matchMode = Mode.District; StartGame(); }
        y += rowH * 1.18f;
        if (B3Row(new Rect(x, y, colW, rowH), Loc.T("menu.loadout"), false, false)) SetState(St.Loadout);
        y += rowH * 1.18f;
        if (B3Row(new Rect(x, y, colW, rowH), Loc.T("menu.settings"), false, false)) { settingsFrom = St.Menu; SetState(St.Settings); }
        y += rowH * 1.18f;
        if (B3Row(new Rect(x, y, colW, rowH), Loc.T("menu.about"), false, false)) SetState(St.Credits);
    }
    void DrawPause()
    {
        float W = Screen.width, H = Screen.height;
        bool rtl = Loc.Arabic;
        B3Back(0.70f);
        Txt(new Rect(W * 0.075f, H * 0.090f, W * 0.85f, H * 0.055f), Loc.T("pause.title"), sSmall, FS(0.028f), B3Ink,
            rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
        Txt(new Rect(W * 0.075f, H * 0.140f, W * 0.85f, H * 0.035f), Loc.T("pause.sub"), sSmall, FS(0.019f), B3Dim,
            rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
        float colW = W * 0.52f, rowH = H * 0.060f;
        float x = rtl ? W - W * 0.075f - colW : W * 0.075f;
        float y = H * 0.300f;
        if (B3Row(new Rect(x, y, colW, rowH * 1.25f), Loc.T("pause.resume"), true, true))
        {
            pausedByUser = false;
            HLog("RESUME pressed, state was " + state + ", timeScale " + Time.timeScale.ToString("F2"));
            SetState(St.Playing);
        }
        y += rowH * 1.25f + rowH * 0.55f;
        if (B3Row(new Rect(x, y, colW, rowH), Loc.T("pause.restart"), false, false)) StartGame();
        y += rowH * 1.18f;
        if (B3Row(new Rect(x, y, colW, rowH), Loc.T("settings.title"), false, false)) { settingsFrom = St.Paused; SetState(St.Settings); }
        y += rowH * 1.18f;
        if (B3Row(new Rect(x, y, colW, rowH), Loc.T("pause.map"), false, false)) SetState(St.Map);
        y += rowH * 1.18f;
        if (B3Row(new Rect(x, y, colW, rowH), Loc.T("pause.quit"), false, false)) LeaveMatchToMenu();
        // the A/B switch for the lighting: same camera, same frame, the night stack off and then on,
        // so two screenshots differ in nothing but the light. A development tool, so a build does not
        // draw it: DevHud is false there.
        if (DevHud && NightFX.Active && ParaBtn(new Rect(W * 0.860f, H * 0.035f, W * 0.105f, H * 0.070f),
                "A/B  FX " + (NightFX.ABOff ? "OFF" : "ON"), false, false))
        {
            NightFX.ToggleAB(); ApplyPost(); ApplyEnhance();
        }
    }

    // THE CAMPAIGN LIST: the six story maps, in story order, under the city they are in. It used to be
    // every map in Maps.All in a three-column grid, which read as a list of levels rather than as a
    // progression. A map that is not built to Raml Station's standard yet still draws, with the tag on
    // it, so the shape of the campaign is visible before it is finished; it does not open, because a
    // chapter that opens on a map below the standard reads as broken rather than as unfinished.
    void DrawMapPick()
    {
        float W = Screen.width, H = Screen.height;
        CrimsonBack(0.82f);
        if (UiBtn(new Rect(W * 0.03f, H * 0.04f, H * 0.11f, H * 0.11f), "", "back", false)) SetState(St.Menu);
        Txt(new Rect(0, H * 0.045f, W, H * 0.08f), Loc.T("menu.map"), sBig, FS(0.055f), CInk, TextAnchor.MiddleCenter);
        Txt(new Rect(0, H * 0.125f, W, H * 0.05f), Loc.F("map.pick.campaign", Maps.CampaignCount), sSmall, FS(0.021f), CDim, TextAnchor.MiddleCenter);

        float x = W * 0.06f, w = W * 0.88f;
        float headH = H * 0.040f, rowH = H * 0.082f, gap = H * 0.012f;
        float y = H * 0.205f;
        string city = null;
        for (int k = 0; k < Maps.CampaignCount; k++)
        {
            var e = Maps.Campaign[k];
            if (e.city != city)
            {
                city = e.city;
                Txt(new Rect(x, y, w, headH), Loc.T(city), sSmall, FS(0.026f), CRedHot, TextAnchor.MiddleLeft);
                y += headH;
            }
            int i = e.map;
            bool opens = e.ready && i >= 0;
            string label = CampaignName(k);
            if (!opens) label = label + "   ·   " + Loc.T("map.notready");
            var rect = new Rect(x, y, w, rowH);
            if (opens)
            {
                if (ParaBtn(rect, label, i == Level.Index, false)) PickMap(i);
            }
            else
            {
                // drawn, not tappable: no button at all, just the row in dim ink, so nothing about it
                // can be pressed or look live
                Txt(rect, label, sSmall, FS(0.030f), new Color(1, 1, 1, 0.38f), TextAnchor.MiddleCenter);
            }
            y += rowH + gap;
        }
    }

    // The boot screen's words for the map it is loading, keyed by the map's code name, so the same line
    // reads in arabic on the phone. A map that has no line yet keeps its code name and its english
    // tagline instead of drawing a key, so adding a map to Maps.All is still one entry.
    static string MapName(int i)
    {
        string k = "map." + Maps.All[i].name.ToLowerInvariant();
        return Loc.Has(k) ? Loc.T(k) : Maps.All[i].name;
    }

    static string MapTagline(int i)
    {
        string k = "map." + Maps.All[i].name.ToLowerInvariant() + ".tag";
        return Loc.Has(k) ? Loc.T(k) : Maps.All[i].tagline;
    }

    // The campaign list's words: the entry names its own strings key, so Raml Station can be called the
    // place the story gives it while the map it plays on keeps its own name in Maps.All.
    static string CampaignName(int k)
    {
        var e = Maps.Campaign[Mathf.Clamp(k, 0, Maps.CampaignCount - 1)];
        if (Loc.Has(e.title)) return Loc.T(e.title);
        return Maps.All[Mathf.Clamp(e.map, 0, Maps.All.Length - 1)].name;
    }

    static string CampaignTagline(int k)
    {
        var e = Maps.Campaign[Mathf.Clamp(k, 0, Maps.CampaignCount - 1)];
        string key = e.title + ".tag";
        if (Loc.Has(key)) return Loc.T(key);
        return Maps.All[Mathf.Clamp(e.map, 0, Maps.All.Length - 1)].tagline;
    }

    void PickMap(int i)
    {
        if (i == Level.Index) { SetState(St.Menu); return; }
        Level.Index = i;
        // the spawn split is cached in statics, so it has to be emptied: without this the new map
        // would spawn soldiers where the old one did
        metroSpawns.Clear(); streetSpawns.Clear();
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    void DrawCredits()
    {
        float W = Screen.width, H = Screen.height;
        Dim(0.93f);
        if (UiBtn(new Rect(W * 0.03f, H * 0.04f, H * 0.11f, H * 0.11f), "", "back", false)) SetState(St.Menu);
        Txt(new Rect(W * 0.03f + H * 0.14f, H * 0.04f, W * 0.5f, H * 0.11f), Loc.T("credits.title"), sBig, FS(0.075f), Ink, TextAnchor.MiddleLeft);
        // The three lines that carry a licence obligation sit at the top of the screen, not in the
        // middle of the block: the block runs past the bottom of a phone screen, and an attribution
        // that has to be scrolled to find is not an attribution.
        string t = "Used under licence, credit required:\n"
                   + "  ACR viewmodel: FP Arms by bumstrum, ACR rifle by doomsentinel, rig and animations by Cransh (CC BY)\n"
                   + "  \"Commando Team\" by Gregoire Lourme, OpenGameArt, CC BY-SA 3.0 (music_waves)\n"
                   + "  \"Bullet_Flyby_2.wav\" by kMoon, freesound.org/s/90782/, CC BY 3.0\n"
                   + "  \"Berretta 9mm Quick Reload & Single Cock.wav\" by Paul368, freesound.org/s/169194/, CC BY 4.0\n\n"
                   + "Textures: ambientCG (CC0): Tiles138, Tiles074, Concrete034, Concrete047A, Concrete031, PaintedPlaster017,\nPlaster003, Bricks105, Asphalt031, DiamondPlate009.  https://ambientcg.com\nNight sky: Poly Haven HDRI 'Moonless Golf' (CC0).  https://polyhaven.com\n\n" +
                   "Models (CC0, by Quaternius): Universal Base Characters, Universal Animation Library, Ultimate Gun Pack, Realistic Car Pack, Downtown City MegaKit (buildings).  https://quaternius.com\n\nGun and reload sounds: OpenGameArt CC0 (Free Firearm Sound Library and reload packs).\nGrenade, ricochet, impact and movement sounds: Warfork free soundpacks, CC0, Team Forbidden LLC.\nMusic, scene beds: 'Brute Force' by vitalezzz (CC0), 'Hardwar' by cinameng (CC0), 'Bass 140' by Fupi (CC0), all OpenGameArt; 'Commando Team' by Gregoire Lourme, OpenGameArt, CC BY-SA 3.0, used under that licence.\nMenu music: 'Bass 140' by Fupi (CC0, OpenGameArt), the one track the menu plays.\nKept in the repository, unused: 'War Theme' by Spring Spring, 'The Final Battle' by skrjablin,\n'Epic March Loop' by Eldritch Grim (all CC0), and the owner's own recording bg_music.ogg.\nBackground music and sprint sound: the owner's own recordings.\n\nPlanned, not yet in this build: AK model by adeniky (CGTrader, free licence, credit required),\nPoly Haven CC0 props, CC0 audio.\nSquad voice set: generated in house, fifteen English lines, no third-party audio; distant\nstreet voices from qubodup's field recordings, CC0.\n\nCommander voice, 26 lines: synthetic, generated with Piper (https://github.com/rhasspy/piper), MIT Licence.\nVoice model: en_GB-alba-medium, trained on the Alba speech corpus by Cassia Valentini-Botinhao and Junichi Yamagishi, University of Edinburgh, licensed CC BY 4.0 (https://datashare.ed.ac.uk/handle/10283/3270).\n\n" +
                   "Sound effects from Freesound (full licence text ships as Resources/SFX_CREDITS.txt):\n"
                   + "  \"Bullet_Flyby_2.wav\" by kMoon, freesound.org/s/90782/, CC BY 3.0\n"
                   + "  \"Berretta 9mm Quick Reload & Single Cock.wav\" by Paul368, freesound.org/s/169194/, CC BY 4.0\n"
                   + "  Rifle shot by LilMati, machine gun by pgi, footsteps by audioninja001 - all CC0.\nSquad voice fills by TyrantTim (\"I'm hit!\", the hit grunt) and qubodup (\"Fire in the hole!\") - CC0.\n"
                   + "  Explosion and small-blast takes: unfa, FusionWolf3740, deleted_user_1887925, Deganoth - all CC0.\n\n"
                   + "Level layout: reference prototype, to be replaced with an original design before any release.\n\nMade with Unity.";
        Txt(new Rect(W * 0.06f, H * 0.2f, W * 0.88f, H * 0.7f), t, sSmall, FS(0.03f), Ink, TextAnchor.UpperLeft);
    }

    // Points, the record behind them, and one card per skin: what it costs, whether it is owned and
    // whether it is the one being worn. Buying and wearing happen on the same tap.
    void DrawSkins(Rect pr)
    {
        float W = Screen.width, H = Screen.height;
        Txt(new Rect(pr.x + W * 0.03f, pr.y + H * 0.155f, W * 0.45f, H * 0.065f), Loc.F("hud.points", Progress.points), sBig, FS(0.048f), CRedHot, TextAnchor.MiddleLeft);
        Txt(new Rect(pr.x + W * 0.03f, pr.y + H * 0.222f, W * 0.85f, H * 0.045f),
            Loc.F("credits.stats", Progress.kills, Progress.headshots, Progress.rounds), sSmall, FS(0.024f), new Color(1, 1, 1, 0.55f), TextAnchor.MiddleLeft);
        int n = Progress.Skins.Length;
        float gap = W * 0.012f, x0 = pr.x + W * 0.03f, y = pr.y + H * 0.30f;
        float cw = (pr.width - W * 0.06f - gap * (n - 1)) / n, ch = H * 0.40f;
        for (int i = 0; i < n; i++)
        {
            var card = new Rect(x0 + i * (cw + gap), y, cw, ch);
            bool owned = Progress.Owned(i), eq = Progress.equipped == i;
            RBox(card, new Color(0.015f, 0.017f, 0.022f, 0.55f), 10);
            if (eq) Fill(new Rect(card.x + 10, card.yMax + 6, card.width - 20, Mathf.Max(3f, H * 0.004f)), CRedHot);
            var sg = Progress.Skins[i].gun; var sc = Progress.Skins[i].cloth;
            Fill(new Rect(card.x + 12, card.y + 12, card.width - 24, ch * 0.36f), new Color(sg.r, sg.g, sg.b, 1f));
            Fill(new Rect(card.x + 12, card.y + 12 + ch * 0.36f, card.width - 24, ch * 0.16f), new Color(sc.r, sc.g, sc.b, 1f));
            Txt(new Rect(card.x + 8, card.y + ch * 0.58f, card.width - 16, H * 0.045f), Loc.T("skin.n" + i), sMid, FS(0.030f), Ink, TextAnchor.MiddleCenter);
            string state = eq ? Loc.T("skin.inuse") : owned ? Loc.T("skin.tap") : (Progress.points >= Progress.Skins[i].cost ? Loc.F("skin.unlockfor", Progress.Skins[i].cost) : Loc.F("skin.need", Progress.Skins[i].cost));
            Txt(new Rect(card.x + 8, card.y + ch * 0.68f, card.width - 16, H * 0.038f), state, sSmall, FS(0.021f), eq ? CRedHot : new Color(1, 1, 1, 0.6f), TextAnchor.MiddleCenter);
            if (UiBtn(new Rect(card.x + 10, card.y + ch * 0.78f, card.width - 20, H * 0.075f), eq ? Loc.T("skin.inuse") : owned ? Loc.T("skin.wear") : Loc.T("skin.unlock"), null, !eq && (owned || Progress.points >= Progress.Skins[i].cost)))
            {
                if (owned) Progress.Equip(i);
                else if (Progress.Buy(i)) Progress.Equip(i);
                if (Progress.equipped == i && curW >= 0 && curW < wpns.Length) BuildWeaponModel(curW);
            }
        }
        Txt(new Rect(pr.x + W * 0.03f, pr.yMax - H * 0.075f, pr.width - W * 0.06f, H * 0.05f),
            Loc.T("credits.note"),
            sSmall, FS(0.022f), new Color(1, 1, 1, 0.45f), TextAnchor.MiddleLeft);
    }


    // The grid's scroll position, whether a finger is on it, where the press landed, which card it
    // landed on, and which weapon the scroll was last placed for. Static because the screen is redrawn
    // from a switch every frame and keeps no state of its own.
    static float loScroll;
    static bool loDrag;
    static Vector2 loDownAt;
    static int loDownCard = -1;
    static int loSelShown = -1;

    void DrawLoadout()
    {
        float W = Screen.width, H = Screen.height;
        Dim(0.86f);
        var pr = new Rect(W * 0.05f, H * 0.04f, W * 0.9f, H * 0.92f); RBox(pr, new Color(0.028f, 0.028f, 0.034f, 0.95f), 6); Fill(new Rect(pr.x, pr.y, pr.width, Mathf.Max(2, H * 0.005f)), CRedHot);
        if (UiBtn(new Rect(pr.x + 14, pr.y + 14, H * 0.1f, H * 0.1f), "", "back", false)) { SaveAtt(); SetState(St.Menu); }
        Txt(new Rect(pr.x + H * 0.14f, pr.y + 14, W * 0.5f, H * 0.1f), Loc.T("menu.loadout"), sBig, FS(0.065f), Ink, TextAnchor.MiddleLeft);
        // two pages: the weapon cards, and the skins the points buy
        float tbw = W * 0.105f, tbh = H * 0.085f, tbx = pr.xMax - tbw * 2f - 16, tby = pr.y + 16;
        if (UiBtn(new Rect(tbx, tby, tbw, tbh), Loc.T("menu.weapons"), null, loadoutTab == 0)) loadoutTab = 0;
        if (UiBtn(new Rect(tbx + tbw + 8, tby, tbw, tbh), Loc.T("menu.skins"), null, loadoutTab == 1)) loadoutTab = 1;
        if (loadoutTab == 1) { DrawSkins(pr); return; }
        Txt(new Rect(pr.x + W * 0.5f, pr.y + 14, pr.width - W * 0.55f, H * 0.1f), Loc.T("loadout.hint"), sSmall, FS(0.026f), new Color(1, 1, 1, 0.55f), TextAnchor.MiddleRight);
        float lx = pr.x + W * 0.03f, rh = H * 0.082f, y = pr.y + H * 0.15f;

        // ---------------------------------------------------------------- the cards
        // Seventeen weapons do not fit a row. A three-column grid scrolls in the space on the left, and
        // the selected weapon's card is held at full size on the right, so the thing he is choosing is
        // always the biggest thing on the screen.
        // built from Update, not from inside the gui pass: a camera render cannot be issued from here
        int nc = wpns.Length;
        // the campaign shows the mission's weapon as the one in his hands, because that is what the match
        // will hand him; the other modes show the pack and the card he last picked
        int selW = InCampaign ? ModeWeapon() : curW;
        var ev = Event.current;

        float bandTop = y;
        float bandH = H * 0.400f;
        float bigW = W * 0.240f;
        var big = new Rect(pr.xMax - W * 0.030f - bigW, bandTop, bigW, bandH);
        float gridX = lx;
        float gridW = big.x - W * 0.025f - gridX;

        const int cols = 3;
        float gapX = W * 0.010f, gapY = H * 0.022f;
        float cardW = (gridW - gapX * (cols - 1)) / cols;
        // two rows visible; the height is capped by the width so a tall screen cannot turn the cards
        // into columns. On landscape the band is the limit and the cap never bites.
        float cardH = Mathf.Min((bandH - gapY) / 2f, cardW * 0.62f);
        int rows = (nc + cols - 1) / cols;
        float contentH = rows * cardH + (rows - 1) * gapY;
        float maxScroll = Mathf.Max(0f, contentH - bandH);
        var view = new Rect(gridX, bandTop, gridW, bandH);

        // When the selection changes, or when the screen opens on a weapon that is below the fold, the
        // grid moves so that card is visible. Nothing else moves it: a scroll he did by hand is his.
        if (loSelShown != selW)
        {
            loSelShown = selW;
            float rowTop = (selW / cols) * (cardH + gapY);
            if (rowTop < loScroll) loScroll = rowTop;
            else if (rowTop + cardH > loScroll + bandH) loScroll = rowTop + cardH - bandH;
        }
        loScroll = Mathf.Clamp(loScroll, 0f, maxScroll);

        // A press on the grid starts a scroll. A press that never moves is a tap on the card under it,
        // and that is the one thing about this screen that had to change: a grid you can drag cannot
        // also select on press, or every scroll would also pick a weapon.
        if (ev.type == EventType.MouseDown && view.Contains(ev.mousePosition))
        {
            loDrag = true;
            loDownAt = ev.mousePosition;
            float mx = ev.mousePosition.x - view.x, my = ev.mousePosition.y - view.y + loScroll;
            int col = Mathf.FloorToInt(mx / (cardW + gapX)), row = Mathf.FloorToInt(my / (cardH + gapY));
            float inX = mx - col * (cardW + gapX), inY = my - row * (cardH + gapY);
            int idx = row * cols + col;
            loDownCard = (col >= 0 && col < cols && row >= 0 && idx >= 0 && idx < nc && inX <= cardW && inY <= cardH) ? idx : -1;
        }
        if (loDrag && ev.type == EventType.MouseDrag)
        {
            loScroll = Mathf.Clamp(loScroll - ev.delta.y, 0f, maxScroll);
            ev.Use();
        }
        if (ev.type == EventType.MouseUp && loDrag)
        {
            loDrag = false;
            bool tap = (ev.mousePosition - loDownAt).sqrMagnitude < 36f;
            // snap to a row, so a card is never left half-cut at rest
            float step = cardH + gapY;
            loScroll = Mathf.Clamp(Mathf.Round(loScroll / step) * step, 0f, maxScroll);
            if (tap && loDownCard >= 0 && !InCampaign)
            {
                if (loDownCard != curW) { curW = loDownCard; PlayerPrefs.SetInt("bl_weapon", loDownCard); }
                ev.Use(); PlayUi();
            }
            loDownCard = -1;
        }

        // the grid, clipped to its window so a half-scrolled row does not draw over the attachments
        GUI.BeginGroup(view);
        for (int i = 0; i < nc; i++)
        {
            int col = i % cols, row = i / cols;
            var card = new Rect(col * (cardW + gapX), row * (cardH + gapY) - loScroll, cardW, cardH);
            if (card.yMax < 0f || card.y > bandH) continue;
            LoCard(card, i, i == selW);
        }
        GUI.EndGroup();

        // ---------------------------------------------------------------- the selected weapon
        LoBigCard(big, selW);

        y = bandTop + bandH + H * 0.020f;
        y += rh * 0.3f;
        Txt(new Rect(lx, y, pr.width, rh * 0.6f), Loc.T("loadout.attach"), sMid, FS(0.03f), Accent, TextAnchor.MiddleLeft);
        y += rh * 0.85f;
        string[] an = { "SCOPE   tighter aim zoom", "EXTENDED MAG   +50% rounds", "SUPPRESSOR   quieter, tighter spread", "GRIP   less recoil" };
        bool[] av = { attScope, attMag, attSup, attGrip };
        for (int i = 0; i < 4; i++)
        {
            if (UiBtn(new Rect(lx, y, pr.width - W * 0.06f, rh * 0.72f), an[i], "", av[i]))
            {
                av[i] = !av[i];
                if (i == 0) attScope = av[0]; else if (i == 1) attMag = av[1]; else if (i == 2) attSup = av[2]; else attGrip = av[3];
                ApplyAttachments(); SaveAtt(); PlayUi();
            }
            y += rh * 0.8f;
        }
    }

    // One card in the grid. The drawing is the row's own card, unchanged: the same glass panel, the same
    // render plate, the same corner ticks, the same two lines. Only its box is smaller.
    void LoCard(Rect card, int i, bool sel)
    {
        float H = Screen.height;
        float bth = Mathf.Max(2f, H * 0.0035f);
        float bl = Mathf.Min(card.width, card.height) * 0.17f;

        if (sel)
        {
            RBox(new Rect(card.x - 5, card.y - 5, card.width + 10, card.height + 10), new Color(CRedHot.r, CRedHot.g, CRedHot.b, 0.16f), 12);
            Fill(new Rect(card.x + 10, card.yMax + 6, card.width - 20, Mathf.Max(3f, H * 0.004f)), CRedHot);
        }
        RBox(card, new Color(0.015f, 0.017f, 0.022f, 0.42f), 10);
        if (!sel) RBox(new Rect(card.x + 10, card.y + 10, card.width - 20, card.height * 0.60f), new Color(0.012f, 0.012f, 0.018f, 0.85f), 10);

        var tex = LoadoutCards.Tex(i);
        if (tex != null)
        {
            var keep = GUI.color; GUI.color = Color.white;
            GUI.DrawTexture(new Rect(card.x + 12, card.y + 14, card.width - 24, card.height * 0.52f), tex, ScaleMode.ScaleToFit, true);
            GUI.color = keep;
        }

        var bc = sel ? CRedHot : new Color(CRedHot.r, CRedHot.g, CRedHot.b, 0.40f);
        Fill(new Rect(card.x, card.y, bl, bth), bc); Fill(new Rect(card.x, card.y, bth, bl), bc);
        Fill(new Rect(card.xMax - bl, card.y, bl, bth), bc); Fill(new Rect(card.xMax - bth, card.y, bth, bl), bc);
        Fill(new Rect(card.x, card.yMax - bth, bl, bth), bc); Fill(new Rect(card.x, card.yMax - bl, bth, bl), bc);
        Fill(new Rect(card.xMax - bl, card.yMax - bth, bl, bth), bc); Fill(new Rect(card.xMax - bth, card.yMax - bl, bth, bl), bc);

        Txt(new Rect(card.x + 12, card.y + card.height * 0.615f, card.width - 24, card.height * 0.15f), wpns[i].name, sMid, FS(0.030f), sel ? CInk : new Color(1f, 1f, 1f, 0.80f), TextAnchor.MiddleLeft);
        Txt(new Rect(card.x + 12, card.y + card.height * 0.775f, card.width - 24, card.height * 0.14f), LoStatLine(i), sSmall, FS(0.021f), new Color(1f, 1f, 1f, 0.52f), TextAnchor.MiddleLeft);
    }

    // The selected weapon, at the size the row used to give it: the render spills past the card's top
    // edge so the glass never tints it, and the thin red bar and the glow are the same ones as before.
    void LoBigCard(Rect card, int i)
    {
        float H = Screen.height;
        float bth = Mathf.Max(2f, H * 0.0035f);
        float bl = Mathf.Min(card.width, card.height) * 0.17f;

        RBox(new Rect(card.x - 6, card.y - 6, card.width + 12, card.height + 12), new Color(CRedHot.r, CRedHot.g, CRedHot.b, 0.16f), 13);
        RBox(card, new Color(0.015f, 0.017f, 0.022f, 0.42f), 10);

        var tex = LoadoutCards.Tex(i);
        if (tex != null)
        {
            var keep = GUI.color; GUI.color = Color.white;
            GUI.DrawTexture(new Rect(card.x - card.width * 0.06f, card.y - card.height * 0.14f, card.width * 1.12f, card.height * 0.62f), tex, ScaleMode.ScaleToFit, true);
            GUI.color = keep;
        }

        Fill(new Rect(card.x, card.y, bl, bth), CRedHot); Fill(new Rect(card.x, card.y, bth, bl), CRedHot);
        Fill(new Rect(card.xMax - bl, card.y, bl, bth), CRedHot); Fill(new Rect(card.xMax - bth, card.y, bth, bl), CRedHot);
        Fill(new Rect(card.x, card.yMax - bth, bl, bth), CRedHot); Fill(new Rect(card.x, card.yMax - bl, bth, bl), CRedHot);
        Fill(new Rect(card.xMax - bl, card.yMax - bth, bl, bth), CRedHot); Fill(new Rect(card.xMax - bth, card.yMax - bl, bth, bl), CRedHot);
        Fill(new Rect(card.x + 12, card.yMax + 7, card.width - 24, Mathf.Max(3f, H * 0.004f)), CRedHot);

        Txt(new Rect(card.x + 14, card.y + card.height * 0.660f, card.width - 28, card.height * 0.12f), wpns[i].name, sMid, FS(0.040f), CInk, TextAnchor.MiddleLeft);
        Txt(new Rect(card.x + 14, card.y + card.height * 0.790f, card.width - 28, card.height * 0.10f), LoStatLine(i), sSmall, FS(0.026f), new Color(1f, 1f, 1f, 0.58f), TextAnchor.MiddleLeft);
    }

    // The two numbers the row has always shown, in the same words: the knife has no damage line.
    string LoStatLine(int i)
    {
        return i == 4 ? Loc.L("MELEE") : "DMG " + Mathf.RoundToInt(wpns[i].dmg) + "   MAG " + wpns[i].mag;
    }


    void LeaveSettings()
    {
        FpsSettings.Save();
        if (settingsFrom == St.Paused) pausedByUser = false;
        HLog("SETTINGS close, from " + settingsFrom + ", going to " + (settingsFrom == St.Paused ? St.Playing : settingsFrom));
        SetState(settingsFrom == St.Paused ? St.Playing : settingsFrom);
    }

    // The steps file the game writes lives in Android/data/<package>, which Android 11 and later hide from
    // every other app: he cannot open it and he has no PC. The system share sheet can carry it, needs no
    // permission, and puts it in a chat in two taps.
    void ShareLog()
    {
        string body = BlackoutDiag.Tail(1200);
        HLog("LOG: share " + body.Length + " chars");
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var intent = new AndroidJavaObject("android.content.Intent"))
            {
                intent.Call<AndroidJavaObject>("setAction", "android.intent.action.SEND");
                intent.Call<AndroidJavaObject>("setType", "text/plain");
                intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.SUBJECT", "BLACKOUT log " + FrontVersion);
                intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", body);
                using (var jp = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var act = jp.GetStatic<AndroidJavaObject>("currentActivity"))
                    act.Call("startActivity", intent);
            }
        }
        catch (Exception e) { HLog("LOG: share failed " + e.Message); }
#endif
    }

    // the name under the ammo: the model's own weapon while the ready-made model is the viewmodel
    string HudWeaponName()
    {
        return HandsRig.RigTestMode ? "AK-74M" : wpns[curW].name;
    }

    void DrawSettings()
    {
        float W = Screen.width, H = Screen.height;
        Dim(settingsFrom == St.Title ? 0.82f : 0.9f);
        var pr = new Rect(W * 0.05f, H * 0.04f, W * 0.9f, H * 0.92f); RBox(pr, new Color(0.028f, 0.028f, 0.034f, 0.95f), 6); Fill(new Rect(pr.x, pr.y, pr.width, Mathf.Max(2, H * 0.005f)), CRedHot);
        // Leaving settings. Two ways out, and from inside a match it goes back to the game rather than
        // to the pause screen, which is what "the back button does not return" was about: it returned
        // one step and the step behind it was the pause menu.
        if (UiBtn(new Rect(pr.x + 14, pr.y + 14, H * 0.19f, H * 0.1f), "BACK", "back", false)) LeaveSettings();
        if (Input.GetKeyDown(KeyCode.Escape)) LeaveSettings();
        Txt(new Rect(pr.x + H * 0.14f, pr.y + 14, W * 0.4f, H * 0.1f), Loc.T("settings.title"), sBig, FS(0.065f), Ink, TextAnchor.MiddleLeft);
        string[] tn = { "CONTROLS", "VIDEO", "AUDIO", "GAMEPLAY", "ACCESS", "LANGUAGE" };
        // One solid icon per tab, so the six are told apart by shape before the words are read. The
        // button is drawn empty and the icon and the label are placed inside it, which keeps the
        // approved button styling untouched.
        string[] ti = { "sliders", "screen", "speaker", "target", "eye", "globe" };
        float tw = W * 0.112f, th = H * 0.095f;
        for (int i = 0; i < tn.Length; i++)
        {
            int tc2 = Loc.Arabic ? i : tn.Length - 1 - i;
            var tr = new Rect(pr.xMax - (tc2 + 1) * (tw + 6), pr.y + 16, tw, th);
            bool on = tab == i;
            if (ParaBtn(tr, "", on, false)) tab = i;
            float isz = th * 0.44f;
            var itint = on ? new Color(0.07f, 0.02f, 0.03f) : CInk;
            MenuIcon(new Rect(tr.x + th * 0.20f, tr.y + (th - isz) * 0.5f, isz, isz), ti[i], itint);
            Txt(new Rect(tr.x + th * 0.20f + isz, tr.y, tr.width - th * 0.34f - isz, th), Loc.L(tn[i]),
                sSmall, FS(0.023f), itint, TextAnchor.MiddleLeft);
        }

        float lx = pr.x + W * 0.03f, cx = pr.x + W * 0.31f, cw = pr.width - W * 0.35f;
        float y0 = pr.y + H * 0.15f, yEnd = pr.yMax - H * 0.125f;
        int need = tab == 0 ? 13 : tab == 1 ? (FpsSettings.WeaponAnimIdeal ? 18 : 17) : tab == 2 ? 6 : tab == 3 ? 9 : tab == 4 ? 6 : 3;
        float rh = Mathf.Min(H * 0.082f, (yEnd - y0) / (need * (Loc.Arabic ? 1.26f : 1.14f)));
        uiRowH = rh;
        float y = y0;
        bool changed = false;

        // ---------------------------------------------------------- controls (first: what a phone player changes most)
        if (tab == 0)
        {
            // CAMERA: the three look-speed sliders are the first thing a phone player changes, and he
            // could not find them sitting among eleven identical rows, so they get a header and the top
            Fill(new Rect(lx, y + rh * 0.16f, Mathf.Max(3f, W * 0.005f), rh * 0.66f), Accent);
            Txt(new Rect(lx + W * 0.016f, y, pr.width * 0.55f, rh), Loc.L("CAMERA"), sMid, FS(0.032f), Accent, TextAnchor.MiddleLeft);
            y += rh * 0.92f;

            Row(lx, y, Loc.L("LOOK SENSITIVITY")); float se = FpsSettings.sens;
            if (Slider(new Rect(cx, y, cw, rh * 0.8f), ref se, 0.3f, 2.5f, 31, se.ToString("0.00") + "x")) changed = true;
            FpsSettings.sens = se; y += rh * 1.14f;

            Row(lx, y, Loc.L("ADS SENSITIVITY")); float ad = FpsSettings.adsSens;
            if (Slider(new Rect(cx, y, cw, rh * 0.8f), ref ad, 0.3f, 2f, 33, ad.ToString("0.00") + "x")) changed = true;
            FpsSettings.adsSens = ad; y += rh * 1.14f;

            Row(lx, y, Loc.L("TOUCH SENSITIVITY")); float tc = FpsSettings.touchSens;
            if (Slider(new Rect(cx, y, cw, rh * 0.8f), ref tc, 0.3f, 2f, 34, tc.ToString("0.00") + "x")) changed = true;
            FpsSettings.touchSens = tc; y += rh * 1.14f;

            Row(lx, y, Loc.L("INVERT VERTICAL LOOK")); int iv = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("OFF"), Loc.L("ON") }, FpsSettings.invertY ? 1 : 0);
            if ((iv == 1) != FpsSettings.invertY) { FpsSettings.invertY = iv == 1; changed = true; }
            y += rh * 1.14f;

            // the two feels side by side in one build, so he can walk a lap, switch, and walk it again
            Row(lx, y, Loc.L("MOVEMENT FEEL")); int mf = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("CURRENT"), Loc.L("NEW") }, FpsSettings.motionFeel);
            if (mf != FpsSettings.motionFeel) { FpsSettings.motionFeel = mf; changed = true; }
            y += rh * 1.14f;

            Row(lx, y, Loc.L("BUTTON SIZE")); float hs = FpsSettings.hud;
            if (Slider(new Rect(cx, y, cw, rh * 0.8f), ref hs, 0.7f, 1.4f, 32, Mathf.RoundToInt(hs * 100) + "%")) changed = true;
            FpsSettings.hud = hs; y += rh * 1.14f;

            Row(lx, y, Loc.L("BUTTON SIDE")); int hl = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("RIGHT HAND"), Loc.L("LEFT HAND") }, FpsSettings.hudLayout);
            if (hl != FpsSettings.hudLayout) { FpsSettings.hudLayout = hl; changed = true; }
            y += rh * 1.14f;

            Row(lx, y, Loc.L("BUTTON POSITION  X")); float ox = FpsSettings.hudOffX;
            if (Slider(new Rect(cx, y, cw, rh * 0.8f), ref ox, -0.08f, 0.08f, 35, (ox >= 0f ? "+" : "") + Mathf.RoundToInt(ox * 100f) + "%")) changed = true;
            FpsSettings.hudOffX = ox; y += rh * 1.14f;

            Row(lx, y, Loc.L("BUTTON POSITION  Y")); float oy = FpsSettings.hudOffY;
            if (Slider(new Rect(cx, y, cw, rh * 0.8f), ref oy, -0.08f, 0.08f, 36, (oy >= 0f ? "+" : "") + Mathf.RoundToInt(oy * 100f) + "%")) changed = true;
            FpsSettings.hudOffY = oy; y += rh * 1.14f;

            Row(lx, y, Loc.L("AUTO AIM")); int aa = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("OFF"), Loc.L("LOW"), Loc.L("HIGH") }, FpsSettings.autoAim);
            if (aa != FpsSettings.autoAim) { FpsSettings.autoAim = aa; changed = true; } y += rh * 1.14f;

            Row(lx, y, Loc.L("VIBRATION")); int vb = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("OFF"), Loc.L("ON") }, FpsSettings.vibration);
            if (vb != FpsSettings.vibration) { FpsSettings.vibration = vb; changed = true; } y += rh * 1.14f;

            Txt(new Rect(lx, y, pr.width - W * 0.06f, rh), Loc.T("settings.hint.controls"), sSmall, FS(0.026f), new Color(1, 1, 1, 0.6f), TextAnchor.UpperLeft);
        }
        // ---------------------------------------------------------- video
        else if (tab == 1)
        {
            Row(lx, y, Loc.L("QUALITY PRESET")); int ps = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("LOW"), Loc.L("MEDIUM"), Loc.L("HIGH"), Loc.L("ULTRA") }, FpsSettings.preset > 3 ? -1 : FpsSettings.preset);
            if (ps != (FpsSettings.preset > 3 ? -1 : FpsSettings.preset) && ps >= 0) { FpsSettings.ApplyPreset(ps); FpsSettings.Apply(); FpsSettings.ApplyResolution(); ApplyPost(); changed = true; ResetStats(); }
            if (FpsSettings.preset > 3) Txt(new Rect(cx + cw + 4, y, W * 0.1f, rh * 0.8f), Loc.L("custom"), sSmall, FS(0.024f), Accent, TextAnchor.MiddleLeft);
            y += rh * 1.14f;

            Row(lx, y, Loc.L("PERFORMANCE MODE"));
            int pm = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("PERF"), Loc.L("BALANCED"), Loc.L("BATTERY"), Loc.L("AUTO") }, FpsSettings.perfMode);
            if (pm != FpsSettings.perfMode && pm >= 0) { FpsSettings.perfMode = pm; FpsSettings.ApplyPerfMode(); FpsSettings.Apply(); FpsSettings.ApplyResolution(); changed = true; ResetStats(); }
            y += rh * 1.14f;

            Row(lx, y, Loc.L("BRIGHTNESS")); float br = FpsSettings.brightness;
            if (Slider(new Rect(cx, y, cw, rh * 0.8f), ref br, 0.7f, 1.5f, 43, Mathf.RoundToInt(br * 100) + "%")) { changed = true; ApplyPost(); }
            FpsSettings.brightness = br; y += rh * 1.14f;

            Row(lx, y, Loc.L("FIELD OF VIEW")); float fv = FpsSettings.fov;
            if (Slider(new Rect(cx, y, cw, rh * 0.8f), ref fv, 55f, 75f, 71, Mathf.RoundToInt(fv) + "\u00B0")) { FpsSettings.fov = Mathf.Round(fv); changed = true; }
            y += rh * 1.14f;

            Row(lx, y, Loc.L("BLOOM")); int blm = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("OFF"), Loc.L("LOW"), Loc.L("HIGH") }, FpsSettings.bloom);
            if (blm != FpsSettings.bloom) { FpsSettings.bloom = blm; ApplyPost(); changed = true; } y += rh * 1.14f;

            Row(lx, y, Loc.L("COLOR GRADE")); int grd = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("OFF"), Loc.L("ON") }, FpsSettings.grade ? 1 : 0);
            if ((grd == 1) != FpsSettings.grade) { FpsSettings.grade = grd == 1; ApplyPost(); changed = true; } y += rh * 1.14f;

            Row(lx, y, Loc.L("VIEW DISTANCE")); float vd = FpsSettings.viewDist;
            if (Slider(new Rect(cx, y, cw, rh * 0.8f), ref vd, 60f, 260f, 44, Mathf.RoundToInt(vd) + " m")) { FpsSettings.viewDist = Mathf.Round(vd / 10f) * 10f; ApplyViewDist(); changed = true; }
            y += rh * 1.14f;

            Row(lx, y, Loc.L("SHOW FPS COUNTER")); int sf = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("OFF"), Loc.L("ON") }, FpsSettings.showFps ? 1 : 0);
            if ((sf == 1) != FpsSettings.showFps) { FpsSettings.showFps = sf == 1; changed = true; }
            y += rh * 1.14f;

            Row(lx, y, Loc.L("FRAME RATE")); var capL = new List<string>(); foreach (int c in FpsSettings.caps) capL.Add(c + Loc.L(" FPS"));
            int ci = Mathf.Max(0, FpsSettings.caps.IndexOf(FpsSettings.fpsCap)); int cn = Seg(new Rect(cx, y, cw, rh * 0.8f), capL.ToArray(), ci);
            if (cn != ci) { FpsSettings.fpsCap = FpsSettings.caps[cn]; FpsSettings.Apply(); changed = true; ResetStats(); }
            y += rh * 1.14f;

            Row(lx, y, Loc.L("RESOLUTION SCALE")); float rs = FpsSettings.resScale * 100f;
            bool rel = Slider(new Rect(cx, y, cw, rh * 0.8f), ref rs, 50f, 100f, 11, Mathf.RoundToInt(rs) + "%");
            if (Mathf.Abs(rs / 100f - FpsSettings.resScale) > 0.001f) { FpsSettings.resScale = Mathf.Round(rs) / 100f; FpsSettings.preset = 4; changed = true; }
            if (rel) { FpsSettings.ApplyResolution(); ResetStats(); }
            y += rh * 1.14f;

            Row(lx, y, Loc.L("SHADOWS")); int sh = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("OFF"), Loc.L("LOW"), Loc.L("MEDIUM"), Loc.L("HIGH") }, FpsSettings.shadows);
            if (sh != FpsSettings.shadows) { FpsSettings.shadows = sh; FpsSettings.preset = 4; FpsSettings.Apply(); changed = true; ResetStats(); }
            y += rh * 1.14f;

            Row(lx, y, Loc.L("ANTI-ALIASING")); int[] mv = { 0, 2, 4 }; int mi = FpsSettings.msaa == 4 ? 2 : (FpsSettings.msaa == 2 ? 1 : 0);
            int mn = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("OFF"), Loc.L("2x MSAA"), Loc.L("4x MSAA") }, mi);
            if (mn != mi) { FpsSettings.msaa = mv[mn]; FpsSettings.preset = 4; FpsSettings.Apply(); changed = true; ResetStats(); }
            y += rh * 1.14f;

            // WEAPON ANIM. FAST is the shipped movement. IDEAL is the authored pair for the pistol,
            // and the row only exists once those clips are actually in the build: a switch that turns
            // on nothing is worse than no switch, so a build without them simply does not offer it.
            if (FpsSettings.WeaponAnimIdeal)
            {
                Row(lx, y, Loc.L("WEAPON ANIM")); int wa = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("FAST"), Loc.L("IDEAL") }, FpsSettings.weaponAnim);
                if (wa != FpsSettings.weaponAnim) { FpsSettings.weaponAnim = wa; changed = true; }
                y += rh * 1.14f;
            }

            Row(lx, y, Loc.L("VIGNETTE + HIT EFFECTS")); int vg = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("OFF"), Loc.L("ON") }, FpsSettings.vignette ? 1 : 0);
            if ((vg == 1) != FpsSettings.vignette) { FpsSettings.vignette = vg == 1; FpsSettings.preset = 4; changed = true; }
            y += rh * 1.14f;

            // the device, what the game decided for it, and what it actually measured - the last part
            // is the one worth a screenshot, because it is the only number that comes from his phone
            Row(lx, y, Loc.L("YOUR PHONE")); Txt(new Rect(cx, y, cw, rh * 0.8f),
                FpsSettings.DeviceLine() + "  ->  " + new[] { Loc.L("LOW"), Loc.L("MEDIUM"), Loc.L("HIGH"), Loc.L("ULTRA") }[FpsSettings.AutoPreset()] +
                "\nMEASURED  " + Mathf.RoundToInt(avgFps) + " fps  |  low " + Mathf.RoundToInt(lowFps) +
                "  |  scale " + Mathf.RoundToInt(FpsSettings.resScale * 100f) + "%  |  preset " + FpsSettings.preset +
                "  |  shadows " + QualitySettings.shadowDistance + " m",
                sSmall, FS(0.022f), new Color(1, 1, 1, 0.6f), TextAnchor.MiddleLeft);
            y += rh * 1.14f;

            Row(lx, y, Loc.L("PERFORMANCE TEST"));
            if (!ptOn && UiBtn(new Rect(cx, y, cw * 0.45f, rh * 0.8f), Loc.L("RUN 8 SECOND TEST"), "play", false)) { ptOn = true; ptT = 8f; ptSum = 0f; ptN = 0; ptMin = 999f; }
            if (ptOn)
            {
                float inst = 1f / Mathf.Max(1e-4f, Time.unscaledDeltaTime);
                ptSum += inst; ptN++; if (inst < ptMin) ptMin = inst; ptT -= Time.unscaledDeltaTime;
                if (ptT <= 0f) ptOn = false;
            }
            if (ptN > 0)
                Txt(new Rect(cx + cw * 0.47f, y, cw * 0.53f, rh * 0.8f), (ptOn ? Loc.L("measuring...") + " " : "") + Loc.L("avg") + " " + (ptSum / ptN).ToString("0") + "   " + Loc.L("lowest") + " " + ptMin.ToString("0"), sSmall, FS(0.022f), ptOn ? Accent : Ink, TextAnchor.MiddleLeft);
            y += rh * 1.14f;

            Txt(new Rect(lx, y, pr.width - W * 0.06f, rh * 0.8f), FpsSettings.maxHz + " Hz   |   " + Mathf.RoundToInt(avgFps) + " fps   /   low " + Mathf.RoundToInt(lowFps), sSmall, FS(0.026f), new Color(1, 1, 1, 0.7f), TextAnchor.UpperLeft);
            Txt(new Rect(lx, y + rh * 0.8f, pr.width - W * 0.06f, rh * 1.6f), Loc.T("settings.hint.video") + (holdWarn.Length > 0 ? "\n" + holdWarn : ""), sSmall, FS(0.026f), new Color(1, 1, 1, 0.6f), TextAnchor.UpperLeft);
        }
        // ---------------------------------------------------------- audio
        else if (tab == 2)
        {
            string[] nm = { "MASTER", "EFFECTS", "MUSIC", "VOICE", "FOOTSTEPS" };
            for (int i = 0; i < 5; i++)
            {
                float v = i == 0 ? FpsSettings.master : i == 1 ? FpsSettings.fx : i == 2 ? FpsSettings.music : i == 3 ? FpsSettings.voice : FpsSettings.footsteps;
                Row(lx, y, Loc.L(nm[i]));
                bool rel = Slider(new Rect(cx, y, cw - H * 0.12f, rh * 0.8f), ref v, 0f, 1f, 21 + i, Mathf.RoundToInt(v * 100) + "%");
                if (i == 0) FpsSettings.master = v; else if (i == 1) FpsSettings.fx = v; else if (i == 2) FpsSettings.music = v;
                else if (i == 3) FpsSettings.voice = v; else FpsSettings.footsteps = v;
                ApplyVolumes();
                if (rel) { PlayTest(i > 3 ? 1 : i); changed = true; }
                if (UiBtn(new Rect(cx + cw - H * 0.1f, y, H * 0.1f, rh * 0.8f), "", "sound", false)) PlayTest(i > 3 ? 1 : i);
                y += rh * 1.14f;
            }
            Txt(new Rect(lx, y, pr.width - W * 0.06f, rh * 2f), Loc.T("settings.hint.audio"), sSmall, FS(0.026f), new Color(1, 1, 1, 0.6f), TextAnchor.UpperLeft);
        }
        // ---------------------------------------------------------- gameplay
        else if (tab == 3)
        {
            Row(lx, y, Loc.L("DIFFICULTY")); int df = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("EASY"), Loc.L("NORMAL"), Loc.L("HARD") }, FpsSettings.difficulty);
            if (df != FpsSettings.difficulty) { FpsSettings.difficulty = df; changed = true; } y += rh * 1.14f;
            Row(lx, y, Loc.L("BLOOD")); int bl = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("OFF"), Loc.L("LOW"), Loc.L("HIGH") }, FpsSettings.blood);
            if (bl != FpsSettings.blood) { FpsSettings.blood = bl; changed = true; } y += rh * 1.14f;
            Row(lx, y, Loc.L("SCREEN SHAKE")); int sk = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("OFF"), Loc.L("LOW"), Loc.L("HIGH") }, FpsSettings.shake);
            if (sk != FpsSettings.shake) { FpsSettings.shake = sk; changed = true; } y += rh * 1.14f;
            Row(lx, y, Loc.L("HIT DIRECTION")); int hd = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("OFF"), Loc.L("ON") }, FpsSettings.showHitDir ? 1 : 0);
            if ((hd == 1) != FpsSettings.showHitDir) { FpsSettings.showHitDir = hd == 1; changed = true; } y += rh * 1.14f;
            Row(lx, y, Loc.L("HUD SIZE")); int hz = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("SMALL"), Loc.L("MEDIUM"), Loc.L("LARGE") }, FpsSettings.hudSize);
            if (hz != FpsSettings.hudSize) { FpsSettings.hudSize = hz; changed = true; } y += rh * 1.14f;
            if (HudStyleRow(lx, y, cx, cw, rh)) changed = true; y += rh * 1.14f;
            Row(lx, y, Loc.L("SOLDIER VOICE")); int sv = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("BOY"), Loc.L("GIRL") }, FpsSettings.soldierVoice);
            if (sv != FpsSettings.soldierVoice) { FpsSettings.soldierVoice = sv; SoldierVoice.Apply(); changed = true; } y += rh * 1.14f;
            Row(lx, y, Loc.L("MINIMAP SIZE")); int mm = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("SMALL"), Loc.L("MEDIUM"), Loc.L("LARGE") }, FpsSettings.minimap);
            if (mm != FpsSettings.minimap) { FpsSettings.minimap = mm; changed = true; } y += rh * 1.14f;
            Row(lx, y, Loc.L("CROSSHAIR")); int cr = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("DOT"), Loc.L("CROSS"), Loc.L("DYNAMIC") }, FpsSettings.crosshair);
            if (cr != FpsSettings.crosshair) { FpsSettings.crosshair = cr; changed = true; } y += rh * 1.14f;
            Txt(new Rect(lx, y, pr.width - W * 0.06f, rh), Loc.T("settings.hint.gameplay"), sSmall, FS(0.026f), new Color(1, 1, 1, 0.6f), TextAnchor.UpperLeft);
        }
        // ---------------------------------------------------------- access
        else if (tab == 4)
        {
            // COLOUR BLIND MODE is not drawn: the switch was there and nothing in the game read it, so it
            // changed a number and no pixel. A real one is a filter over the whole frame, which is a job
            // of its own; until then the row is gone rather than looking live.
            Row(lx, y, Loc.L("FONT SIZE")); float fs2 = FpsSettings.fontScale;
            if (Slider(new Rect(cx, y, cw, rh * 0.8f), ref fs2, 0.8f, 1.5f, 41, Mathf.RoundToInt(fs2 * 100) + "%")) changed = true;
            FpsSettings.fontScale = fs2; y += rh * 1.14f;
            Row(lx, y, Loc.L("INTERFACE CONTRAST")); float ct2 = FpsSettings.contrast;
            if (Slider(new Rect(cx, y, cw, rh * 0.8f), ref ct2, 0.7f, 1.4f, 42, Mathf.RoundToInt(ct2 * 100) + "%")) changed = true;
            FpsSettings.contrast = ct2; y += rh * 1.14f;
            Row(lx, y, Loc.L("SUBTITLES")); int sb = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("OFF"), Loc.L("ON") }, FpsSettings.subtitles);
            if (sb != FpsSettings.subtitles) { FpsSettings.subtitles = sb; changed = true; } y += rh * 1.14f;
            // SEND THE LOG. Android 11 hides Android/data/<package> from every other app, so the steps
            // file the game writes cannot be reached with a file manager and the player has no PC. This
            // hands the tail of it to the system share sheet: no permission, no path to find, and it
            // lands in whatever chat he picks.
            Row(lx, y, Loc.L("SHARE THE LOG"));
            if (ParaBtn(new Rect(cx, y, cw, rh * 0.8f), Loc.L("SEND"), false, false)) ShareLog();
            y += rh * 1.14f;
            Txt(new Rect(lx, y, pr.width - W * 0.06f, rh), Loc.T("settings.hint.access"), sSmall, FS(0.026f), new Color(1, 1, 1, 0.6f), TextAnchor.UpperLeft);
        }
        // ---------------------------------------------------------- language
        else if (tab == 5)
        {
            Row(lx, y, Loc.L("LANGUAGE")); int lg = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("ENGLISH"), Loc.L("ARABIC") }, FpsSettings.language);
            if (lg != FpsSettings.language) { FpsSettings.language = lg; changed = true; ApplyFont(); } y += rh * 1.14f;
            Row(lx, y, Loc.L("SUBTITLE LANGUAGE")); int sl = Seg(new Rect(cx, y, cw, rh * 0.8f), new[] { Loc.L("SAME AS GAME"), Loc.L("ENGLISH"), Loc.L("ARABIC") }, FpsSettings.subtitleLang);
            if (sl != FpsSettings.subtitleLang) { FpsSettings.subtitleLang = sl; changed = true; } y += rh * 1.14f;
            Txt(new Rect(lx, y, pr.width - W * 0.06f, rh * 2f), Loc.T("settings.hint.lang"), sSmall, FS(0.026f), new Color(1, 1, 1, 0.6f), TextAnchor.UpperLeft);
        }
        if (UiBtn(new Rect(pr.xMax - W * 0.30f, pr.yMax - H * 0.11f, W * 0.26f, H * 0.085f), Loc.T("settings.reset"), "restart", false))
        {
            FpsSettings.ResetAll(); FpsSettings.Apply(); FpsSettings.ApplyResolution(); ApplyViewDist(); ApplyPost(); ResetStats(); changed = true;
        }
        if (changed) FpsSettings.Save();
    }

    // Arabic gets its own bundled font; the labels themselves come from the strings file.
    // Arabic keeps the arabic face; every other language gets the condensed latin one the menus are
    // laid out for. Barlow Condensed is OFL, so it ships inside the APK (Assets/Resources/Fonts).
    void ApplyFont()
    {
        Font f;
        if (Loc.Arabic)
        {
            f = Resources.Load<Font>("Fonts/NotoNaskhArabic");
            if (f == null) f = Resources.Load<Font>("Fonts/Tajawal-Regular");
        }
        else f = Resources.Load<Font>("Fonts/BarlowCondensed-Medium");
        if (f == null) { Debug.LogWarning("LOC: menu font missing"); return; }
        if (sBig != null) sBig.font = f;
        if (sMid != null) sMid.font = f;
        if (sSmall != null) sSmall.font = f;
        // every cached cut was copied from the old face: drop them and let the new one be cut again
        if (styleAtSize != null) styleAtSize.Clear();
    }

    void Row(float x, float y, string label) { Txt(new Rect(x, y, Screen.width * (Loc.Arabic ? 0.305f : 0.26f), Screen.height * 0.066f), label, sMid, RowFont(), Ink, TextAnchor.MiddleLeft); }
}
