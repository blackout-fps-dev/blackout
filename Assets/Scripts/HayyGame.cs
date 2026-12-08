using System.Collections.Generic;
using UnityEngine;

// A hit target on a soldier: the body capsule or the head sphere, pointing back at the enemy that
// owns it. Kept as its own component so a raycast can answer "who did I hit" in one lookup.
public class HayyHit : MonoBehaviour
{
    public HayyGame.Enemy e;
    public bool head;
}

// "الحي" - the neighbourhood. A defence mode: one street, one building, nine waves.
//
// The player does not attack anything. He holds a building: four ways in, each one can be boarded up
// between waves with what the kills pay for, and the waves get sharper every time. The story lands on
// waves 3, 6 and 9 as text on screen, never as a cutscene.
//
// Everything is built at run time: the map by HayyMap, the soldiers by Models.Human, the HUD by OnGUI.
// No scene asset, no prefab, nothing imported for this mode.
public class HayyGame : MonoBehaviour
{
    public static bool Ready;
    public static HayyGame I;

    public enum St { Intro, Wave, Break, Story, Dead, Win }

    // ------------------------------------------------------------------ balance
    const int WaveCount = 9;
    const float BreakSeconds = 60f;
    const int MagSize = 30;
    const float ReloadTime = 1.9f;
    const float FireGap = 0.11f;
    const float BodyDamage = 30f;
    const float HeadDamage = 100f;
    const float BarricadeHp = 260f;

    // ------------------------------------------------------------------ the player
    Transform player;
    CharacterController cc;
    Camera cam;
    float yaw = HayyMap.PlayerYaw, pitch = 0f;
    float vy;
    float hp = 100f, maxHp = 100f;
    int mag = MagSize, reserve = 150;
    float fireCd, reloadT, hurtT, muzzleT;
    float lastShotT = -99f;
    float firstFrameT = -1f;
    int spawnedTotal, spawnedThisWave;
    bool capFiring;
    float playT = -1f;
    float bootSeconds;
    Light muzzleLight;
    int kills;
    int points;

    // ------------------------------------------------------------------ the mode
    St state = St.Intro;
    float stateT;
    int wave;                 // 0 while the first wave has not started, 1..9 during play
    int queued;               // still to walk in this wave
    float spawnT;
    int alive;
    int storyShown;           // how many story beats have been played
    int storyIndex;           // which beat is on screen now
    float storyFade;
    readonly List<Enemy> enemies = new List<Enemy>();

    class Barricade
    {
        public string key;
        public Transform root;
        public BoxCollider box;
        public float hp = BarricadeHp;
        public bool broken;
        public readonly List<GameObject> planks = new List<GameObject>();
    }
    readonly Dictionary<string, Barricade> breaches = new Dictionary<string, Barricade>();

    public class Enemy
    {
        public Transform t;
        public Human h;
        public Transform head;
        public CapsuleCollider col;
        public float hp, speed, dmg, shootCd, accuracy, gy, deadT, flash;
        // perception, ported from the ai branch: how sure he is that somebody is out there, where the
        // last thing he heard came from, and when he last had eyes on the player
        public float aware, lastSeen = 99f, hearT = -99f, hearLoud;
        public Vector3 hearPos, lastKnown;
        public bool alert;
        public float baseVisY;
        public bool dead, inside;
        public SkinnedMeshRenderer skin;   // what is drawn, which is not where the bones are
        public bool fitted;                // his drawn height has been measured once
        public float meshHang;             // how far the drawn body hangs below his own foot bone
        public bool meshDone;
        public float meshT;                // time since spawn, for re-measuring the hang once he moves
        public bool meshFinal;             // the hang was measured on the animated pose, not the rest pose
        public float lift;                 // how far the root was raised to put his boots on the road
        public int lane, node;
        // an interior man: which floor he lives on, which of that floor's three points he is walking
        // to, and the height of his floor so the tick can tell whether the player is up there with him
        public bool interior;
        public int floor, wp;
        public float floorY;
        public Vector3 insidePoint;
        public Renderer[] rs;
    }

    // ------------------------------------------------------------------ capture hooks
    public Transform CapCam { get { return cam != null ? cam.transform : null; } }
    public int CapWave { get { return wave; } }
    public int CapAlive { get { return alive; } }

    // ------------------------------------------------------------------ lifecycle
    void Awake()
    {
        float launch = Time.realtimeSinceStartup;      // counted from the app starting, scene load included
        float t0 = Time.realtimeSinceStartup;
        I = this;
        Application.targetFrameRate = 60;
        HayyMap.Build();
        float tMap = Time.realtimeSinceStartup;
        BuildLighting();
        BuildPlayer();
        BuildBreaches();
        ApplyRenderSettings();
        float t1 = Time.realtimeSinceStartup;
        Debug.Log("HAYY ready: breaches=" + breaches.Count + " playerStart=" + player.position.ToString("F1")
            + " map=" + (tMap - t0).ToString("F2") + "s rest=" + (t1 - tMap).ToString("F2")
            + "s total=" + (t1 - t0).ToString("F2") + "s since awake, sinceLaunch=" + launch.ToString("F2")
            + "s frames=" + Time.frameCount);
        Ready = true;
        firstFrameT = Time.realtimeSinceStartup;
        bootSeconds = firstFrameT;      // from the app starting, scene load included
    }

    void BuildLighting()
    {
        var moon = new GameObject("Moon").AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.62f, 0.70f, 0.95f);
        moon.intensity = 0.72f;
        moon.shadows = LightShadows.Soft;
        moon.transform.rotation = Quaternion.Euler(46f, 214f, 0f);
        // night: a low blue fill instead of the dusk that made the asphalt read as daylight
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.055f, 0.065f, 0.115f);
        RenderSettings.ambientEquatorColor = new Color(0.055f, 0.05f, 0.062f);
        RenderSettings.ambientGroundColor = new Color(0.03f, 0.028f, 0.03f);
    }

    void ApplyRenderSettings()
    {
        var sky = Resources.Load<Material>("FpsMats/Sky");
        if (sky != null && sky.mainTexture != null) RenderSettings.skybox = sky;
        else Debug.LogWarning("HAYY sky: no star texture, keeping the default sky");
        // the skybox is the default reflection source, so a bright sky is also ambient light on the
        // road and the walls: that is what made the street read as dusk. Take the reflection down and
        // the same lamps read as lamps in the dark.
        RenderSettings.reflectionIntensity = 0.5f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.035f, 0.035f, 0.055f);
        RenderSettings.fogStartDistance = 34f;
        RenderSettings.fogEndDistance = 120f;
    }

    void BuildPlayer()
    {
        player = new GameObject("Player").transform;
        player.position = HayyMap.PlayerStart;
        player.gameObject.layer = 2;                     // ignore raycast: the player never shoots himself
        cc = player.gameObject.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.32f; cc.center = new Vector3(0f, 0.9f, 0f);
        cc.slopeLimit = 50f; cc.stepOffset = 0.45f;

        var camGo = new GameObject("Cam");
        camGo.transform.SetParent(player, false);
        camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
        cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 66f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 220f;
        cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.04f, 0.04f, 0.06f);
        camGo.AddComponent<AudioListener>();

        var mz = new GameObject("Muzzle");
        mz.transform.SetParent(camGo.transform, false);
        mz.transform.localPosition = new Vector3(0.22f, -0.16f, 0.45f);
        muzzleLight = mz.AddComponent<Light>();
        muzzleLight.type = LightType.Point;
        muzzleLight.range = 12f;
        muzzleLight.intensity = 0f;
        muzzleLight.color = new Color(1f, 0.86f, 0.55f);

        BuildViewmodel();
        yaw = HayyMap.PlayerYaw;
        ApplyLook();
    }

    Transform vm;
    Vector3 vmHome;
    float vmKick;

    void BuildViewmodel()
    {
        var gunMat = Resources.Load<Material>("FpsMats/Gun");
        vm = new GameObject("Viewmodel").transform;
        vm.SetParent(cam.transform, false);
        vm.localPosition = new Vector3(0.20f, -0.165f, 0.54f);
        vm.localRotation = Quaternion.Euler(2f, -7f, 0f);
        vm.localScale = Vector3.one * 0.72f;
        vmHome = vm.localPosition;
        Part(vm, new Vector3(0.062f, 0.075f, 0.34f), new Vector3(0f, 0f, 0.02f), gunMat);      // receiver
        Part(vm, new Vector3(0.032f, 0.032f, 0.30f), new Vector3(0f, 0.012f, 0.30f), gunMat);   // barrel
        Part(vm, new Vector3(0.05f, 0.14f, 0.07f), new Vector3(0f, -0.10f, 0.03f), gunMat);     // magazine
        Part(vm, new Vector3(0.045f, 0.09f, 0.06f), new Vector3(0f, -0.07f, -0.12f), gunMat);   // grip
        Part(vm, new Vector3(0.05f, 0.055f, 0.16f), new Vector3(0f, -0.01f, -0.24f), gunMat);   // stock
        Part(vm, new Vector3(0.012f, 0.022f, 0.012f), new Vector3(0f, 0.055f, 0.26f), gunMat);  // front sight
        // the gun material is glossy, and a glossy black box under a bright sky reads pale blue
        foreach (var r in vm.GetComponentsInChildren<Renderer>(true))
        {
            var mm = r.material;
            if (mm == null) continue;
            if (mm.HasProperty("_Glossiness")) mm.SetFloat("_Glossiness", 0.16f);
            if (mm.HasProperty("_Metallic")) mm.SetFloat("_Metallic", 0.1f);
            mm.color = new Color(0.13f, 0.13f, 0.14f);
        }
    }

    static void Part(Transform parent, Vector3 size, Vector3 pos, Material m)
    {
        var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.Destroy(p.GetComponent<Collider>());
        p.transform.SetParent(parent, false);
        p.transform.localScale = size;
        p.transform.localPosition = pos;
        var r = p.GetComponent<Renderer>();
        if (m != null) r.sharedMaterial = m; else r.material.color = new Color(0.09f, 0.09f, 0.1f);
    }

    void BuildBreaches()
    {
        var wood = Resources.Load<Material>("FpsMats/Wood");
        foreach (var kv in HayyMap.BreachPos)
        {
            var b = new Barricade { key = kv.Key };
            var go = new GameObject("Barricade_" + kv.Key);
            b.root = go.transform;
            var pos = kv.Value;
            var size = HayyMap.BreachSize[kv.Key];
            go.transform.position = pos;
            b.box = go.AddComponent<BoxCollider>();
            b.box.size = new Vector3(size.x + 0.1f, size.y, size.z);
            b.box.center = Vector3.zero;
            // the front door is boarded to chest height and no higher: the man behind it has to be
            // able to see the street, or the mode opens on a wall. The collider still covers the whole
            // doorway, so nothing walks through the gap above the wood.
            float top = kv.Key == "front_door" ? size.y * 0.5f : size.y;
            int n = Mathf.Max(2, Mathf.RoundToInt(top / 0.55f));
            for (int i = 0; i < n; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = "Plank" + i;
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(go.transform, false);
                p.transform.localScale = new Vector3(size.x + 0.12f, top / n * 0.82f, size.z * 0.94f);
                p.transform.localPosition = new Vector3(0f, -size.y * 0.5f + top / n * (i + 0.5f), 0f);
                p.transform.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 1f : -1f) * 3.5f);
                var r = p.GetComponent<Renderer>();
                if (wood != null) r.sharedMaterial = wood; else r.material.color = new Color(0.36f, 0.25f, 0.15f);
                b.planks.Add(p);
            }
            breaches[kv.Key] = b;
        }
        Debug.Log("HAYY breaches built: " + breaches.Count);
    }

    // ------------------------------------------------------------------ main loop
    void Update()
    {
        float dt = Time.deltaTime;
        if (state == St.Intro || state == St.Dead || state == St.Win) { ReadUi(); return; }
        if (state == St.Story)
        {
            storyFade = Mathf.Min(1f, storyFade + dt * 1.6f);
            ReadUi();
            if (PressedScreen()) EndStory();
            return;
        }

        MovePlayer(dt);
        ReadUi();
        TickWeapon(dt);
        TickBarricades(dt);
        TickEnemies(dt);

        hurtT = Mathf.Max(0f, hurtT - dt * 1.7f);
        muzzleT = Mathf.Max(0f, muzzleT - dt);
        if (muzzleLight != null) muzzleLight.intensity = muzzleT > 0f ? 3.4f : 0f;

        if (state == St.Wave)
        {
            spawnT -= dt;
            int cap = 6 + wave / 2;
            if (cap > 10) cap = 10;
            if (queued > 0 && spawnT <= 0f && StreetAlive() < cap) SpawnOne();
            if (queued <= 0 && StreetAlive() <= 0) WaveCleared();
        }
        else if (state == St.Break)
        {
            stateT -= dt;
            if (stateT <= 0f) StartWave();
        }
    }

    // ------------------------------------------------------------------ player
    void MovePlayer(float dt)
    {
        ApplyLook();
        if (cc == null || !cc.enabled) return;
        Vector2 mv = stick;
        if (mv.sqrMagnitude > 1f) mv = mv.normalized;
        Vector3 fwd = cam.transform.forward; fwd.y = 0f; fwd.Normalize();
        Vector3 dir = cam.transform.right * mv.x + fwd * mv.y;
        dir.y = 0f;
        float speed = 5.2f;
        if (cc.isGrounded && vy < 0f) vy = -2f;
        vy -= 22f * dt;
        cc.Move((dir * speed + Vector3.up * vy) * dt);
        if (vm != null)
        {
            float moving = Mathf.Clamp01(mv.magnitude);
            vmKick = Mathf.Max(0f, vmKick - dt * 0.35f);
            vm.localPosition = vmHome + new Vector3(
                Mathf.Sin(Time.time * 7.5f) * 0.008f * moving,
                Mathf.Cos(Time.time * 15f) * 0.005f * moving - vmKick * 0.25f,
                -vmKick);
            vm.localRotation = Quaternion.Euler(2f - vmKick * 90f, -7f, 0f);
        }
    }

    void ApplyLook()
    {
        if (player == null || cam == null) return;
        player.rotation = Quaternion.Euler(0f, yaw, 0f);
        cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    // ------------------------------------------------------------------ weapon
    void TickWeapon(float dt)
    {
        fireCd = Mathf.Max(0f, fireCd - dt);
        if (reloadT > 0f)
        {
            reloadT -= dt;
            if (reloadT <= 0f) FinishReload();
        }
        if ((firing || capFiring) && fireCd <= 0f && reloadT <= 0f) Shoot();
    }

    void Shoot()
    {
        lastShotT = Time.time;
        if (mag <= 0) { Reload(); return; }
        mag--;
        fireCd = FireGap;
        muzzleT = 0.05f;

        Vector3 from = cam.transform.position;
        Vector3 dir = cam.transform.forward;
        dir = Quaternion.Euler(Random.Range(-0.55f, 0.55f) + kick, Random.Range(-0.55f, 0.55f), 0f) * dir;
        RaycastHit hit;
        Vector3 to = from + dir * 200f;
        if (Physics.Raycast(from, dir, out hit, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            to = hit.point;
            var tgt = hit.collider.GetComponent<HayyHit>();
            if (tgt != null && tgt.e != null && !tgt.e.dead)
            {
                Damage(tgt.e, tgt.head ? HeadDamage : BodyDamage, hit.point);
                BulletMark(hit.point, hit.normal, true);
            }
            else BulletMark(hit.point, hit.normal, false);
        }
        Tracer(from + cam.transform.right * 0.2f - cam.transform.up * 0.1f, to, 0.045f);
        kick = Mathf.Min(1.4f, kick + 0.55f);
        kick = Mathf.Max(0f, kick - 0.5f);
        vmKick = Mathf.Min(0.06f, vmKick + 0.03f);
    }

    float kick;

    void Reload()
    {
        if (reloadT > 0f || mag >= MagSize || reserve <= 0) return;
        reloadT = ReloadTime;
    }

    void FinishReload()
    {
        int need = MagSize - mag;
        int take = Mathf.Min(need, reserve);
        mag += take; reserve -= take;
    }

    // ------------------------------------------------------------------ barricades
    void TickBarricades(float dt)
    {
        foreach (var b in breaches.Values)
        {
            if (b.broken) continue;
            int show = Mathf.CeilToInt(b.hp / BarricadeHp * b.planks.Count);
            for (int i = 0; i < b.planks.Count; i++) b.planks[i].SetActive(i < show);
        }
    }

    void HitBarricade(string key, float dmg)
    {
        Barricade b;
        if (!breaches.TryGetValue(key, out b) || b.broken) return;
        b.hp -= dmg;
        if (b.hp <= 0f)
        {
            b.broken = true;
            b.box.enabled = false;
            foreach (var p in b.planks) p.SetActive(false);
            Debug.Log("HAYY breach open: " + key);
        }
    }

    // ------------------------------------------------------------------ enemies
    // Set before a SpawnOne call to put that man inside the building on a given floor instead of on a
    // lane. SpawnOne clears it as soon as it has read it.
    int pendingInteriorFloor = -1, pendingInteriorWp;

    // The men who are already in the house when the mode starts: one per floor, in different rooms.
    // They are extra to the wave, so the street's quota is put back afterwards.
    void SpawnInterior(int floor, int wp)
    {
        int q = queued;
        pendingInteriorFloor = floor; pendingInteriorWp = wp;
        SpawnOne();
        queued = q;
        pendingInteriorFloor = -1;
    }

    void SpawnOne()
    {
        queued--;
        spawnT = Mathf.Max(0.4f, 1.15f - wave * 0.07f);
        // The opening of wave one: three men already at the front door, in the line the player is
        // looking down when the mode starts, so nobody has to wait to find out there are enemies.
        bool opening = wave == 1 && spawnedThisWave < 3;
        bool inHouse = pendingInteriorFloor >= 0;
        var lane = opening ? HayyMap.Lanes[0] : HayyMap.Lanes[Random.Range(0, HayyMap.Lanes.Count)];
        var start = inHouse
            ? HayyMap.InteriorPoints[pendingInteriorFloor][pendingInteriorWp % HayyMap.InteriorPoints[pendingInteriorFloor].Length]
            : opening
            ? new Vector3(7.6f + spawnedThisWave * 0.9f, 0f, -1.8f + spawnedThisWave * 1.8f)
            : lane.path[0] + new Vector3(Random.Range(-2.5f, 2.5f), 0f, Random.Range(-2.5f, 2.5f));
        var e = new Enemy();
        e.lane = HayyMap.Lanes.IndexOf(lane);
        e.node = opening ? lane.path.Length - 1 : 1;
        if (inHouse)
        {
            e.interior = true;
            e.floor = pendingInteriorFloor;
            e.floorY = HayyMap.FloorY(e.floor);
            e.wp = pendingInteriorWp;
            e.node = 0;
            pendingInteriorFloor = -1;
        }
        e.insidePoint = lane.inside;
        e.speed = 3.0f + wave * 0.13f;
        e.hp = 100f + wave * 9f;
        e.dmg = 6f + wave * 0.7f;
        e.accuracy = Mathf.Max(1.4f, 6.5f - wave * 0.4f);
        e.shootCd = Random.Range(0.6f, 2.2f);

        var root = new GameObject("Hayy" + enemies.Count).transform;
        root.position = new Vector3(start.x, GroundAt(start), start.z);
        e.t = root;
        try
        {
            e.h = Human.Create(root, Resources.Load<Material>("FpsMats/CharBody"), Resources.Load<Material>("FpsMats/CharEyes"),
                Resources.Load<Material>("FpsMats/CharBrow"), new Color(0.30f, 0.32f, 0.30f),
                Resources.Load<GameObject>("Models/Guns/M4A1"));
        }
        catch (System.Exception ex) { Debug.LogWarning("HAYY human: " + ex.Message); e.h = null; }

        if (e.h == null || !e.h.ok)
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(root, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.66f, 0.9f, 0.66f);
            Destroy(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().material.color = new Color(0.25f, 0.27f, 0.24f);
        }

        // the model may hang from a pivot in the middle of its body. With a rig, measure his own
        // soles; without one, fall back to the lowest pixel of whatever was built
        e.skin = e.t.GetComponentInChildren<SkinnedMeshRenderer>();
        // Off screen is where half these men are, and a culled animator freezes the skeleton while the
        // body keeps sliding along the lane. Always animate.
        var an = e.t.GetComponentInChildren<Animator>();
        if (an != null)
        {
            an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // The avatar stays. Clearing it, as the ai branch found for its own raw-curve clips, throws
            // these baked clips straight onto the bones and the men come out with their arms in the air
            // (build 48005921841): the curves are a UAL-to-Mixamo delta, and the humanoid pass is what
            // puts them back on this rig's proportions. Their sinking is a grounding problem, not a
            // pose one, and it is handled by SoldierLift below.
        }
        if (e.h != null && e.h.ok) { FitEnemyModel(e); MeasureMesh(e); }
        else
        {
            float feet = FeetOffset(root);
            if (Mathf.Abs(feet) > 0.02f)
            {
                for (int c = 0; c < root.childCount; c++)
                {
                    var ch = root.GetChild(c);
                    if (ch.name == "HeadHit") continue;
                    ch.localPosition -= new Vector3(0f, feet, 0f);
                }
                Debug.Log("HAYY feet fix: moved the body by " + (-feet).ToString("F3"));
            }
        }

        e.col = root.gameObject.AddComponent<CapsuleCollider>();
        e.col.height = 1.8f; e.col.radius = 0.3f; e.col.center = new Vector3(0f, 0.9f, 0f);
        var hit = root.gameObject.AddComponent<HayyHit>();
        hit.e = e; hit.head = false;

        var hg = new GameObject("HeadHit");
        hg.transform.SetParent(root, false);
        hg.transform.localPosition = new Vector3(0f, 1.66f, 0f);
        var hs = hg.AddComponent<SphereCollider>();
        hs.radius = 0.16f;
        var hh = hg.AddComponent<HayyHit>();
        hh.e = e; hh.head = true;

        e.rs = root.GetComponentsInChildren<Renderer>();
        enemies.Add(e);
        alive++;
        spawnedTotal++;
        spawnedThisWave++;
        if (spawnedThisWave <= 3)
            Debug.Log("HAYY spawn wave=" + wave + " n=" + spawnedThisWave + "/" + (spawnedThisWave + queued)
                + " lane=" + lane.key + " at=" + root.position.ToString("F1")
                + " fromDoor=" + Vector3.Distance(Flat(root.position), Flat(lane.breach)).ToString("F1") + "m");
    }

    // The floor under a point. The ray starts well above the head and everything that belongs to a
    // soldier is thrown away, because the first thing a ray from three metres up meets is the top of
    // the capsule of the man it was sent to measure.
    float GroundAt(Vector3 p, Transform self = null)
    {
        // The street block's own geometry is decoration, not floor: a ray sent down inside it lands on
        // a shop sign, an awning or a house floor, and the men climb onto it - they stood at 2.58 m in
        // the last build. The street it stands in for is flat, so the floor there is a number.
        if (HayyEgypt.Present)
        {
            // The street block's own geometry is decoration, not floor: a ray sent down inside it lands
            // on a shop sign, an awning or a house floor, and the men climb onto it - they stood at
            // 2.58 m in one build. Only the defence building's own slabs and its internal stairs carry
            // HayyFloor, so those are the only surfaces a man stands on. Everywhere else the street is
            // a number, zero.
            Vector3 bfrom = new Vector3(p.x, p.y + 12f, p.z);
            var bhits = Physics.RaycastAll(bfrom, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore);
            float bbest = float.NegativeInfinity;
            foreach (var h in bhits)
            {
                if (h.transform.GetComponentInParent<HayyMap.HayyFloor>() == null) continue;
                if (self != null && (h.transform == self || h.transform.IsChildOf(self))) continue;
                if (h.point.y > p.y + 3f) continue;      // the floor above, not the one he stands on
                if (h.point.y > bbest) bbest = h.point.y;
            }
            return bbest > float.NegativeInfinity ? bbest : 0f;
        }
        Vector3 from = new Vector3(p.x, p.y + 12f, p.z);
        var hits = Physics.RaycastAll(from, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        foreach (var h in hits)
        {
            if (self != null && (h.transform == self || h.transform.IsChildOf(self))) continue;
            if (h.transform.GetComponentInParent<HayyHit>() != null) continue;
            if (h.point.y > p.y + 3f) continue;      // something over his head, not the floor
            if (h.point.y > best) best = h.point.y;
        }
        return best > float.NegativeInfinity ? best : p.y;
    }

    // Zero now that both ends of the retarget are humanoid: Unity puts the clip on this rig's own
    // proportions, so the drawn body sits where the bones say it does and the measured hang is the
    // whole of the offset. The 0.65 m that used to live here was covering for the delta bake, which
    // dropped the mesh most of a metre below the foot bones.
    const float SoldierLift = 0f;

    // how far the lowest pixel of a soldier sits from his own root: the model's pivot, measured
    // instead of assumed
    static float FeetOffset(Transform root)
    {
        float minY = float.MaxValue;
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (r.bounds.min.y < minY) minY = r.bounds.min.y;
        }
        if (minY == float.MaxValue) return 0f;
        return minY - root.position.y;
    }

    // one line per check: how many are standing, and the smallest and largest gap between their feet
    // and the floor they are standing on
    public void LogGround(string tag)
    {
        int n = 0;
        float minGap = 999f, maxGap = -999f, minFeet = 999f, maxFeet = -999f, minSole = 999f, maxSole = -999f;
        foreach (var e in enemies)
        {
            if (e.dead || e.t == null || !e.t.gameObject.activeSelf) continue;
            float g = GroundAt(e.t.position, e.t);
            float gap = e.t.position.y - g;
            float feet = FeetOffset(e.t);          // lowest pixel of the mesh, after its own scale
            float sole = 999f;
            if (e.h != null && e.h.footL != null && e.h.footR != null) sole = Mathf.Min(e.h.footL.position.y, e.h.footR.position.y) - g;
            n++;
            if (gap < minGap) minGap = gap;
            if (gap > maxGap) maxGap = gap;
            if (feet < minFeet) minFeet = feet;
            if (feet > maxFeet) maxFeet = feet;
            if (sole < minSole) minSole = sole;
            if (sole > maxSole) maxSole = sole;
        }
        int awake = 0;
        foreach (var e in enemies) if (!e.dead && e.aware > 0.25f) awake++;
        if (n == 0) { Debug.Log("HAYY ground " + tag + ": soldiers=0"); return; }
        foreach (var e in enemies)
        {
            if (e.dead || e.t == null || !e.t.gameObject.activeSelf || e.h == null || e.h.footL == null) continue;
            Debug.Log("HAYY align " + tag + " foot=" + e.h.footL.position.y.ToString("F3")
                + " ground=" + GroundAt(e.t.position, e.t).ToString("F3")
                + " hang=" + e.meshHang.ToString("F3") + " lift=" + e.lift.ToString("F3")
                + " rootY=" + e.t.position.y.ToString("F3"));
            break;
        }
        Debug.Log("HAYY ground " + tag + ": soldiers=" + n
            + " rootToFloor min=" + minGap.ToString("F3") + " max=" + maxGap.ToString("F3")
            + " feetFromRoot min=" + minFeet.ToString("F3") + " max=" + maxFeet.ToString("F3")
            + " soleAboveFloor min=" + minSole.ToString("F3") + " max=" + maxSole.ToString("F3")
            + " aware=" + awake);
    }

    float groundT = 3f;

    // ------------------------------------------------------------------ perception, from the ai branch
    // A cone in front of the soldier, a range that widens once he is already looking, and a ray for
    // the line. A hit on the player himself counts as seeing him: casting to a point inside the
    // player's own capsule made his body the first thing the ray met, and no enemy ever saw him.
    bool Sees(Enemy e, Vector3 eye, Vector3 aim, float range, float halfAngleDeg)
    {
        var d = aim - eye;
        float len = d.magnitude;
        if (len > range || len < 0.05f) return false;
        var flat = aim - e.t.position; flat.y = 0f;
        if (flat.sqrMagnitude > 0.09f && Vector3.Dot(e.t.forward, flat.normalized) < Mathf.Cos(halfAngleDeg * Mathf.Deg2Rad)) return false;
        var hits = Physics.RaycastAll(eye, d / len, len, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(e.t)) continue;
            return h.collider.transform.IsChildOf(player);
        }
        return true;
    }

    // He does not need to see you to know where you are: a rifle shot or a boot on the road puts a
    // point in his head and raises how sure he is that somebody is there.
    void HearNoise(Vector3 p, float radius, float gain)
    {
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e.dead || e.t == null) continue;
            float d = Vector3.Distance(e.t.position, p);
            if (d > radius) continue;
            float k = 1f - Mathf.Clamp01(d / radius);
            e.hearPos = p; e.hearT = Time.time; e.hearLoud = Mathf.Max(e.hearLoud, k * gain);
            if (e.lastSeen > 1.2f) e.lastKnown = p;
            e.aware = Mathf.Max(e.aware, 0.22f + 0.55f * k * gain);
        }
    }

    Vector3 stepFrom; float stepT;

    void HearPlayer(float dt)
    {
        Vector3 pp = player.position;
        if (Time.time - lastShotT < 0.06f) HearNoise(pp, 48f, 1f);
        float moved = Vector3.Distance(new Vector3(pp.x, 0f, pp.z), new Vector3(stepFrom.x, 0f, stepFrom.z));
        stepT += dt;
        if (moved > 1.6f)
        {
            float sp = moved / Mathf.Max(stepT, 0.0001f);
            stepFrom = pp; stepT = 0f;
            if (sp > 2.6f) HearNoise(pp, 15f, 0.5f);
        }
        else if (stepT > 1f) { stepFrom = pp; stepT = 0f; }
    }

    // The soldier is a sourced model: its pivot, its scale and the bounds the importer reports are its
    // own business. Measure the rig instead, the span from his own soles to his head bone and where
    // those soles actually sit, which is the same two numbers for any model dropped in later.
    void FitEnemyModel(Enemy e)
    {
        var h = e.h;
        if (h == null || h.visual == null) return;
        if (h.footL == null || h.footR == null || h.headBone == null) { Debug.Log("HAYY fit " + e.t.name + ": no bones"); return; }
        // Human.Create has already scaled him to 1.82 m and stood the mesh on the root. Scaling again
        // here made a squad of two and a half metre giants, and their feet hung below the road.
        float span = h.headBone.position.y - Mathf.Min(h.footL.position.y, h.footR.position.y);
        float low = Mathf.Min(h.footL.position.y, h.footR.position.y);
        h.visual.localPosition = h.visual.localPosition + Vector3.up * ((e.t.position.y + h.sole) - low);
        e.baseVisY = h.visual.localPosition.y;
        Debug.Log("HAYY fit " + e.t.name + " span " + span.ToString("0.000") + " scale " + h.visual.localScale.y.ToString("0.000")
            + " visY " + h.visual.localPosition.y.ToString("0.000") + " foot " + low.ToString("0.000") + " root " + e.t.position.y.ToString("0.000"));
    }

    // The soldier's own animation rewrites the visual's local position every frame, so a fit done once
    // at spawn is gone by the next render. This measures his two sole bones after the animation has
    // run and moves the body so the lower of them sits on the floor he is standing on. The mesh bounds
    // are not used: the importer grows them downwards for culling, and measuring them is what put
    // soldiers a leg deep in the road in the first place.
    void FeetAlign(Enemy e, float dt)
    {
        var h = e.h;
        if (h == null || h.visual == null) return;
        float g = GroundAt(e.t.position, e.t);

        // The bones are not where the body is. This model's mesh sits most of a metre below its own
        // foot bones, so planting the bones - which is what the last three builds did - left the men
        // standing in the road up to their waists. Measure the mesh the player sees instead, in its
        // own space so there is no frame of lag, and stand that on the ground.
        // Measured once at spawn: the drawn body hangs below his own foot bones, so the bones are
        // used as the thing that moves every frame and the hang is the constant that puts the boots
        // on the road. Re-measuring the renderer's world bounds here would chase its own tail, because
        // those bounds are a frame behind the transform.
        if (e.meshDone && h.footL != null && h.footR != null)
        {
            // the hang measured at spawn was measured on the rest pose. Once the clip has moved him,
            // measure it again on the pose the player actually sees, and stop guessing.
            if (!e.meshFinal)
            {
                e.meshT += dt;
                if (e.meshT > 0.25f) MeasureHang(e);
            }
            // The correction goes on the root, not on the visual: this rig's bones are not carried by
            // the visual transform, so every nudge applied there moved nothing the player could see.
            // The movement step rewrites the root's height from the floor before this runs, so the
            // offset is re-applied every frame and cannot pile up.
            float footNow = Mathf.Min(h.footL.position.y, h.footR.position.y);
            float dm = (g + h.sole + e.meshHang + SoldierLift) - footNow;
            if (Mathf.Abs(dm) > 0.004f)
                e.t.position = new Vector3(e.t.position.x, e.t.position.y + dm, e.t.position.z);
            e.lift = e.t.position.y - g;
            return;
        }

        if (h.footL == null || h.footR == null) return;
        float low = Mathf.Min(h.footL.position.y, h.footR.position.y);
        float d = (g + h.sole) - low;
        if (Mathf.Abs(d) < 0.004f) return;
        h.visual.localPosition = h.visual.localPosition + Vector3.up * d;
    }

    // What the player actually sees, measured once from the deformed mesh. BakeMesh gives the posed
    // geometry in the renderer's own space with no render needed, which is the only way to know how
    // tall he is drawn and how far his boots hang below his ankle bones.
    void MeasureMesh(Enemy e)
    {
        var h = e.h;
        var smr = e.skin;
        if (h == null || smr == null || h.visual == null || h.footL == null || h.footR == null) return;
        if (!smr.transform.IsChildOf(h.visual)) return;
        var tmp = new Mesh();
        try
        {
            smr.BakeMesh(tmp);
            Bounds b = tmp.bounds;
            var m = smr.transform.localToWorldMatrix;
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);
                float y = m.MultiplyPoint3x4(c).y;
                if (y < low) low = y;
                if (y > high) high = y;
            }
            float drawn = high - low;
            float k = 1f;
            if (drawn > 0.2f && Mathf.Abs(drawn - 1.76f) > 0.05f) k = Mathf.Clamp(1.76f / drawn, 0.3f, 4f);
            if (Mathf.Abs(k - 1f) > 0.001f) h.visual.localScale = h.visual.localScale * k;
            float foot = Mathf.Min(h.footL.position.y, h.footR.position.y);
            e.meshHang = (foot - low) * k;
            e.meshDone = true;
            Debug.Log("HAYY mesh " + e.t.name + " drawn=" + drawn.ToString("0.000") + "m scale=" + k.ToString("0.000")
                + " hang=" + e.meshHang.ToString("0.000") + " foot=" + foot.ToString("0.000") + " low=" + low.ToString("0.000"));
        }
        catch (System.Exception ex) { Debug.LogWarning("HAYY mesh " + e.t.name + " bake failed: " + ex.Message); }
        finally { if (Application.isPlaying) Object.Destroy(tmp); else Object.DestroyImmediate(tmp); }
    }

    // The hang, measured on the body as it is drawn now that the clip is running: the lowest point of
    // the baked mesh against his own foot bone. No rescale here: the model's size was settled at spawn.
    void MeasureHang(Enemy e)
    {
        var h = e.h;
        var smr = e.skin;
        if (h == null || smr == null || h.footL == null || h.footR == null) return;
        float foot = Mathf.Min(h.footL.position.y, h.footR.position.y);
        int parts = 0;
        float low = LowestDrawn(e, foot, out parts);
        e.meshHang = foot - low;
        e.meshFinal = true;
        Debug.Log("HAYY hang " + e.t.name + " moving hang=" + e.meshHang.ToString("0.000")
            + " foot=" + foot.ToString("0.000") + " low=" + low.ToString("0.000") + " parts=" + parts);
    }

    // The lowest point of the body as it is drawn right now, across every skinned renderer. The soldier
    // carries more than one (body, vest, gear), and measuring only the first of them read the hang as
    // 0.29 m when the boots were half a metre below the foot bone - which is the knee-deep burial in
    // the last pictures. The renderer's own bounds cannot be used instead: the importer grows them
    // downwards for culling.
    float LowestDrawn(Enemy e, float fallback, out int parts)
    {
        parts = 0;
        float low = float.MaxValue;
        foreach (var smr in e.t.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (smr == null) continue;
            var tmp = new Mesh();
            try
            {
                smr.BakeMesh(tmp);
                Bounds b = tmp.bounds;
                var m = smr.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = new Vector3(
                        (i & 1) == 0 ? b.min.x : b.max.x,
                        (i & 2) == 0 ? b.min.y : b.max.y,
                        (i & 4) == 0 ? b.min.z : b.max.z);
                    float y = m.MultiplyPoint3x4(c).y;
                    if (y < low) low = y;
                }
                parts++;
            }
            catch (System.Exception ex) { Debug.LogWarning("HAYY hang bake failed: " + ex.Message); }
            finally { if (Application.isPlaying) Object.Destroy(tmp); else Object.DestroyImmediate(tmp); }
        }
        return low == float.MaxValue ? fallback : low;
    }

    // A body that has been shot lies on the road, not through it: the lowest bone of the pose, measured
    // after the animation has run, is rested on the floor.
    void GroundDead(Enemy e, float dt)
    {
        var h = e.h;
        if (h == null || h.visual == null) return;
        float low = float.MaxValue;
        if (h.headBone != null) low = Mathf.Min(low, h.headBone.position.y);
        if (h.footL != null) low = Mathf.Min(low, h.footL.position.y);
        if (h.footR != null) low = Mathf.Min(low, h.footR.position.y);
        if (low > 1e6f) return;
        float g = GroundAt(e.t.position, e.t);
        float d = (g + 0.06f + (e.meshFinal ? 0f : SoldierLift)) - low;
        if (Mathf.Abs(d) < 0.01f) return;
        h.visual.localPosition = h.visual.localPosition + Vector3.up * d;
    }

    // A man who lives inside the building. He walks his own floor's three points and shoots what he
    // can see; he never uses the outside stair and never comes down to the street. A man on a floor the
    // player is not on does not tick at all: he stands idle, which is what makes a hidden man in a room
    // upstairs cost nothing until the player opens that door.
    void TickInterior(Enemy e, float dt)
    {
        var pts = HayyMap.InteriorPoints[e.floor];
        if (Mathf.Abs(player.position.y - e.floorY) > 1.8f)
        {
            if (e.h != null) e.h.SetBase(Human.A.Idle);
            e.aware = Mathf.Max(0f, e.aware - dt * 0.1f);
            return;
        }
        var eye = EyeOf(e);
        var aim = player.position + Vector3.up * 1.1f;
        bool sees = hp > 0f && Sees(e, eye, aim, 30f, 38f);
        if (sees) { e.aware = 1f; e.lastSeen = 0f; e.alert = true; e.lastKnown = player.position; }
        if (sees)
        {
            Face(e, player.position);
            if (e.h != null) e.h.SetBase(Human.A.Aim);
            e.shootCd -= dt;
            if (e.shootCd <= 0f)
            {
                e.shootCd = Mathf.Max(0.9f, 2.3f - wave * 0.1f);
                if (e.h != null) e.h.Play(Human.A.Shoot);
                EnemyShoot(e);
            }
            return;
        }
        if (e.h != null) e.h.SetBase(Human.A.Walk);
        Vector3 target = pts[e.wp % pts.Length];
        Walk(e, target, dt);
        if (Vector3.Distance(Flat(e.t.position), Flat(target)) < 0.7f) e.wp++;
    }

    // The living men who are outside. The two who start inside the building are optional: a wave must
    // not wait on a man standing in a room the player never opened, or the mode would stall on wave 1
    // with a man upstairs nobody knows about.
    int StreetAlive()
    {
        int n = 0;
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (!e.dead && !e.interior && e.t != null) n++;
        }
        return n;
    }

    void TickEnemies(float dt)
    {
        groundT -= dt;
        if (groundT <= 0f && (state == St.Wave || state == St.Break))
        {
            groundT = 5f;
            LogGround("wave " + wave);
        }
        HearPlayer(dt);
        alive = 0;
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e.dead)
            {
                e.deadT += dt;
                if (e.h != null) e.h.Tick(dt);
                GroundDead(e, dt);
                if (e.deadT > 6f) e.t.gameObject.SetActive(false);
                continue;
            }
            alive++;
            if (e.h != null) e.h.Tick(dt);
            if (e.interior) { TickInterior(e, dt); continue; }
            var lane = HayyMap.Lanes[e.lane];

            e.lastSeen += dt;
            var eye = EyeOf(e);
            var aim = player.position + Vector3.up * 1.1f;
            bool sees = hp > 0f && Sees(e, eye, aim, e.aware > 0.4f ? 55f : 34f, e.aware > 0.4f ? 65f : 40f);
            if (sees) { e.aware = 1f; e.lastSeen = 0f; e.alert = true; e.lastKnown = player.position; }
            else { e.aware = Mathf.Max(0f, e.aware - dt * 0.1f); if (e.aware < 0.25f) e.alert = false; }

            if (!e.inside)
            {
                if (sees)
                {
                    Face(e, player.position);
                    if (e.h != null) e.h.SetBase(Human.A.Aim);
                    e.shootCd -= dt;
                    if (e.shootCd <= 0f)
                    {
                        e.shootCd = Mathf.Max(0.7f, 2.1f - wave * 0.12f);
                        if (e.h != null) e.h.Play(Human.A.Shoot);
                        EnemyShoot(e);
                    }
                }
                else
                {
                Barricade b;
                breaches.TryGetValue(lane.key, out b);
                bool sealed_ = b != null && !b.broken;
                Vector3 target = e.node < lane.path.Length ? lane.path[e.node] : lane.breach;
                float dBreach = Vector3.Distance(Flat(e.t.position), Flat(lane.breach));
                if (sealed_ && dBreach < 3.4f)
                {
                    Face(e, lane.breach);
                    if (e.h != null) e.h.SetBase(Human.A.Aim);
                    e.shootCd -= dt;
                    if (e.shootCd <= 0f)
                    {
                        e.shootCd = Random.Range(0.9f, 1.5f);
                        if (e.h != null) e.h.Play(Human.A.Shoot);
                        HitBarricade(lane.key, 8f);
                        Vector3 mz = MuzzleOf(e);
                        Tracer(mz, lane.breach + Random.insideUnitSphere * 0.35f, 0.04f);
                    }
                }
                else
                {
                    if (e.h != null) e.h.SetBase(Human.A.Walk);
                    Walk(e, target, dt);
                    if (Vector3.Distance(Flat(e.t.position), Flat(target)) < 0.9f) e.node++;
                    if (e.node >= lane.path.Length && !sealed_ && dBreach < 1.4f)
                    {
                        e.inside = true;
                        e.t.position = new Vector3(lane.inside.x, GroundAt(lane.inside), lane.inside.z);
                        e.gy = e.t.position.y;
                    }
                }
                }
            }
            else
            {
                Vector3 to = player.position - e.t.position;
                to.y = 0f;
                float d = to.magnitude;
                Face(e, player.position);
                if (d > 7f)
                {
                    if (e.h != null) e.h.SetBase(Human.A.Walk);
                    Walk(e, player.position, dt);
                }
                else
                {
                    if (e.h != null) e.h.SetBase(Human.A.Aim);
                    e.shootCd -= dt;
                    if (e.shootCd <= 0f && sees)
                    {
                        e.shootCd = Mathf.Max(0.75f, 2.3f - wave * 0.14f);
                        if (e.h != null) e.h.Play(Human.A.Shoot);
                        EnemyShoot(e);
                    }
                }
            }

            // stay on the floor without measuring the renderer: a ray from above the head
            float gy = GroundAt(e.t.position, e.t);
            e.gy = Mathf.Lerp(e.gy, gy, 1f - Mathf.Exp(-12f * dt));
            e.t.position = new Vector3(e.t.position.x, e.gy, e.t.position.z);
            FeetAlign(e, dt);          // last, after he has moved and the floor under him is known
        }
    }

    void Walk(Enemy e, Vector3 target, float dt)
    {
        Vector3 p = e.t.position;
        Vector3 to = Flat(target) - Flat(p);
        if (to.sqrMagnitude < 0.0004f) return;
        Vector3 step = to.normalized * e.speed * dt;
        if (step.magnitude > to.magnitude) step = to;
        e.t.position = p + step;
    }

    void Face(Enemy e, Vector3 at)
    {
        Vector3 to = Flat(at) - Flat(e.t.position);
        if (to.sqrMagnitude < 0.0004f) return;
        e.t.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
    }

    static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0f, v.z); }

    static Transform FindDeep(Transform t, string token)
    {
        if (t.name.ToLower().Contains(token)) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            var r = FindDeep(t.GetChild(i), token);
            if (r != null) return r;
        }
        return null;
    }

    // Where a shot leaves the man. The crown of his head is not a muzzle: that guess is what put the
    // flash above the helmet in FpsGame and what Mohamed saw with his own eyes. The hand that holds
    // the rifle is the source, and a node named Muzzle on the gun wins when the weapon carries one.
    Vector3 MuzzleOf(Enemy e)
    {
        if (e.h != null)
        {
            if (e.h.gun != null)
            {
                var m = FindDeep(e.h.gun.transform, "muzzle");
                if (m != null) return m.position;
            }
            if (e.h.handBone != null) return e.h.handBone.position + Vector3.up * 0.05f;
        }
        return e.t.position + Vector3.up * 1.3f;
    }

    // Where he sees from: the head bone, not a guessed height above the root.
    Vector3 EyeOf(Enemy e)
    {
        if (e.h != null && e.h.headBone != null) return e.h.headBone.position + Vector3.up * 0.12f;
        return e.t.position + Vector3.up * 1.55f;
    }

    bool Los(Enemy e)
    {
        Vector3 a = EyeOf(e);
        Vector3 b = player.position + Vector3.up * 1.1f;
        var hits = Physics.RaycastAll(a, (b - a).normalized, 60f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(e.t)) continue;
            if (h.collider.transform.IsChildOf(player)) return true;
            return false;
        }
        return false;
    }

    void EnemyShoot(Enemy e)
    {
        Vector3 a = MuzzleOf(e);
        Vector3 b = player.position + Vector3.up * 1.1f;
        Vector3 dir = (b - a).normalized;
        dir = Quaternion.Euler(Random.Range(-e.accuracy, e.accuracy), Random.Range(-e.accuracy, e.accuracy), 0f) * dir;
        Vector3 end = a + dir * 60f;
        var hits = Physics.RaycastAll(a, dir, 60f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(e.t)) continue;
            end = h.point;
            if (h.collider.transform.IsChildOf(player)) { Hurt(e.dmg); hurtT = 1f; }
            break;
        }
        Tracer(a, end, 0.05f);
    }

    void Damage(Enemy e, float dmg, Vector3 at)
    {
        e.hp -= dmg;
        e.flash = 0.08f;
        if (e.hp <= 0f)
        {
            e.dead = true;
            alive--;
            kills++;
            points += 1;
            if (e.h != null) e.h.Die();
            if (e.col != null) e.col.enabled = false;
            var hh = e.t.GetComponent<HayyHit>();
            if (hh != null) hh.enabled = false;
            foreach (var t in e.t.GetComponentsInChildren<Transform>()) t.gameObject.layer = 2;
        }
    }

    void Hurt(float dmg)
    {
        hp -= dmg;
        if (hp <= 0f)
        {
            hp = 0f;
            state = St.Dead;
            stateT = 0f;
        }
    }

    // ------------------------------------------------------------------ waves
    void StartWave()
    {
        wave++;
        if (wave > WaveCount) { state = St.Win; stateT = 0f; return; }
        state = St.Wave;
        queued = 6 + wave * 2;
        // The house is not empty behind the door: two men are already inside when the mode starts, one
        // in a room on the ground floor and one upstairs, both out of the wave's street quota.
        if (wave == 1) { SpawnInterior(0, 0); SpawnInterior(1, 1); }
        spawnT = 0.05f;
        stateT = 0f;
        spawnedThisWave = 0;
        Debug.Log("HAYY wave " + wave + " start: want=" + queued + " alive=" + alive + " t=" + Time.realtimeSinceStartup.ToString("F1"));
    }

    void WaveCleared()
    {
        Debug.Log("HAYY wave " + wave + " cleared: spawnedThisWave=" + spawnedThisWave + " kills=" + kills + " points=" + points
            + " t=" + Time.realtimeSinceStartup.ToString("F1"));
        points += 2;
        if (wave >= WaveCount)
        {
            state = St.Win;
            stateT = 0f;
            return;
        }
        // the story lands on the wave that was just cleared: 3, 6 and 9
        if ((wave == 3 || wave == 6) && storyShown < wave / 3)
        {
            ShowStory(wave / 3 - 1);
            return;
        }
        state = St.Break;
        stateT = BreakSeconds;
    }

    // ------------------------------------------------------------------ story
    static readonly string[][] StoryAr =
    {
        new[] { "اللاسلكي فتح لوحده.", "صوت بيقول: «لو سامعني… البناية دي مش بيت. دي محطة ترحيل.»" },
        new[] { "«اللي بيبعت الموجات عارف إنك جوّه.", "كل موجة بتتبعت عشان تطلعك من الأوضة اللي فيها الجهاز.»" },
        new[] { "«أنا اللي بعت الموجات.", "وأنا عارف إنك جوّه من أول ثانية.»", "الصوت بيقفل. الشارع سكت." }
    };
    static readonly string[][] StoryEn =
    {
        new[] { "The radio switched itself on.", "A voice: \"If you can hear me - this building is not a home. It is a relay station.\"" },
        new[] { "\"Whoever sends the waves knows you are inside.", "Every wave is meant to push you out of the room with the machine.\"" },
        new[] { "\"I sent the waves.", "I knew you were inside from the first second.\"", "The voice stops. The street goes quiet." }
    };

    void ShowStory(int index)
    {
        storyIndex = Mathf.Clamp(index, 0, StoryAr.Length - 1);
        storyShown = storyIndex + 1;
        state = St.Story;
        storyFade = 0f;
        Debug.Log("HAYY story " + (storyIndex + 1));
    }

    void EndStory()
    {
        state = St.Break;
        stateT = BreakSeconds;
        storyFade = 0f;
    }

    // ------------------------------------------------------------------ capture hooks
    public void CapPose(Vector3 pos, float yawDeg, float pitchDeg)
    {
        if (cc != null) cc.enabled = false;
        player.position = pos;
        yaw = yawDeg; pitch = pitchDeg;
        ApplyLook();
    }

    // a live wave, but standing in the street in front of the building instead of walking in from
    // the end of it: the walk-in takes fifteen seconds and a screenshot is not worth that
    public void CapSpawnNear(int n)
    {
        state = St.Wave;
        queued = n;
        for (int i = 0; i < n; i++)
        {
            SpawnOne();
            if (enemies.Count == 0) break;
            var e = enemies[enemies.Count - 1];
            e.node = HayyMap.Lanes[e.lane].path.Length - 1;
            var at = new Vector3(4.5f + (i % 3) * 1.9f, 0f, 5f - (i / 3) * 3.4f - (i % 3) * 1.2f);
            at.y = GroundAt(new Vector3(at.x, 2f, at.z));
            e.t.position = at;
            e.gy = at.y;
            e.t.rotation = Quaternion.Euler(0f, 200f, 0f);      // facing the street, so the camera sees faces
        }
        Debug.Log("HAYY capture squad spawned: " + enemies.Count);
        LogGround("capture squad");
    }

    public Vector3 CapEnemy(int i)
    {
        foreach (var e in enemies) if (!e.dead && e.t.gameObject.activeSelf) return e.t.position;
        return Vector3.zero;
    }

    // capture only: run the wave the way a player gets it, timer and all
    public void CapRealWave() { StartWave(); }

    // capture only, for the film: stand still, look where I say, and hold the trigger
    public Vector3 CapPlayerPos { get { return player.position; } }
    public void CapAim(float yawDeg, float pitchDeg) { yaw = yawDeg; pitch = pitchDeg; ApplyLook(); }
    public void CapFire(bool on) { capFiring = on; }
    public void CapClear()
    {
        foreach (var e in enemies) if (e.t != null) e.t.gameObject.SetActive(false);
        enemies.Clear();
        alive = 0; queued = 0;
    }
    public Vector3 CapEnemyPos(int i)
    {
        int n = 0;
        foreach (var e in enemies)
        {
            if (e.dead || e.t == null || !e.t.gameObject.activeSelf) continue;
            if (n++ == i) return e.t.position;
        }
        return Vector3.zero;
    }
    public bool CapAnyAlive()
    {
        foreach (var e in enemies) if (!e.dead && e.t != null && e.t.gameObject.activeSelf) return true;
        return false;
    }

    public void CapStartWave(int w)
    {
        for (int i = 0; i < w && wave < w; i++) StartWave();
    }

    public void CapBreak()
    {
        state = St.Break;
        stateT = BreakSeconds;
    }

    public void CapStory(int i) { ShowStory(i); }

    public void CapBegin()
    {
        state = St.Break;
        stateT = BreakSeconds;
        wave = 0;
    }

    // ------------------------------------------------------------------ input
    Vector2 stick;
    bool firing;
    int stickId = -1, lookId = -1, fireId = -1;
    Vector2 stickHome, lookLast;

    void ReadUi()
    {
        // touch first: the phone is the target
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            if (t.phase == TouchPhase.Began)
            {
                if (state == St.Break && ShopTap(t.position)) continue;
                if (state == St.Intro) { StartWave(); playT = Time.realtimeSinceStartup; continue; }
                if (state == St.Dead || state == St.Win) { Restart(); continue; }
                if (InCircle(t.position, FireCenter, FireRadius)) { fireId = t.fingerId; firing = true; continue; }
                if (InCircle(t.position, ReloadCenter, ReloadRadius)) { Reload(); continue; }
                if (t.position.x < Screen.width * 0.45f) { stickId = t.fingerId; stickHome = t.position; stick = Vector2.zero; }
                else { lookId = t.fingerId; lookLast = t.position; }
            }
            else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
            {
                if (t.fingerId == stickId)
                {
                    Vector2 d = (t.position - stickHome) / (Screen.height * 0.11f);
                    stick = Vector2.ClampMagnitude(d, 1f);
                }
                else if (t.fingerId == lookId)
                {
                    Vector2 d = t.position - lookLast;
                    lookLast = t.position;
                    yaw += d.x * 0.16f;
                    pitch = Mathf.Clamp(pitch - d.y * 0.13f, -78f, 78f);
                    ApplyLook();
                }
            }
            else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                if (t.fingerId == stickId) { stickId = -1; stick = Vector2.zero; }
                else if (t.fingerId == lookId) lookId = -1;
                else if (t.fingerId == fireId) { fireId = -1; firing = false; }
            }
        }
        if (Input.touchCount == 0)
        {
            stickId = -1; lookId = -1;
            if (fireId < 0) firing = false;
        }

        // keyboard and mouse, so the mode can be driven in the editor too
        float kx = 0f, kz = 0f;
        if (Input.GetKey(KeyCode.A)) kx -= 1f;
        if (Input.GetKey(KeyCode.D)) kx += 1f;
        if (Input.GetKey(KeyCode.S)) kz -= 1f;
        if (Input.GetKey(KeyCode.W)) kz += 1f;
        if (kx != 0f || kz != 0f) stick = new Vector2(kx, kz);
        if (Input.GetKey(KeyCode.R)) Reload();
        if (Input.GetKey(KeyCode.Return)) { if (state == St.Intro) { StartWave(); playT = Time.realtimeSinceStartup; } }
    }

    bool PressedScreen()
    {
        if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began) return true;
        return Input.GetMouseButtonDown(0);
    }

    static bool InCircle(Vector2 p, Vector2 c, float r)
    {
        return (p - c).sqrMagnitude <= r * r;
    }

    void Restart()
    {
        foreach (var e in enemies) if (e.t != null) Destroy(e.t.gameObject);
        enemies.Clear();
        foreach (var b in breaches.Values)
        {
            b.hp = BarricadeHp; b.broken = false; b.box.enabled = true;
            foreach (var p in b.planks) p.SetActive(true);
        }
        hp = maxHp; mag = MagSize; reserve = 150; kills = 0; points = 0;
        wave = 0; queued = 0; alive = 0; storyShown = 0; storyIndex = 0;
        player.position = HayyMap.PlayerStart;
        yaw = HayyMap.PlayerYaw; pitch = 0f;
        ApplyLook();
        state = St.Break; stateT = BreakSeconds;
    }

    // ------------------------------------------------------------------ HUD
    static Texture2D white;
    static Font font;
    static GUIStyle sTitle, sBig, sMid, sSmall, sAr;
    bool stylesReady;

    static Vector2 FireCenter { get { return new Vector2(Screen.width * 0.855f, Screen.height * 0.76f); } }
    static float FireRadius { get { return Screen.height * 0.105f; } }
    static Vector2 ReloadCenter { get { return new Vector2(Screen.width * 0.70f, Screen.height * 0.86f); } }
    static float ReloadRadius { get { return Screen.height * 0.058f; } }

    void Style()
    {
        if (stylesReady) return;
        stylesReady = true;
        if (white == null)
        {
            white = new Texture2D(1, 1);
            white.SetPixel(0, 0, Color.white);
            white.Apply();
        }
        if (font == null) font = Resources.Load<Font>("Fonts/Tajawal-Regular");
        sTitle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        sBig = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        sMid = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        sSmall = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
        sAr = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
        if (font != null) { sTitle.font = font; sBig.font = font; sMid.font = font; sSmall.font = font; sAr.font = font; }
    }

    void Fill(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, white);
        GUI.color = old;
    }

    static string Ar(string s) { return Loc.Shape(s); }

    void Label(Rect r, string text, GUIStyle st, int size, Color c)
    {
        var old = st.fontSize; var oldC = st.normal.textColor;
        st.fontSize = size; st.normal.textColor = c;
        GUI.Label(r, text, st);
        st.fontSize = old; st.normal.textColor = oldC;
    }

    void OnGUI()
    {
        Style();
        float w = Screen.width, h = Screen.height;
        float s = h / 720f;

        if (state == St.Intro) { DrawIntro(w, h, s); return; }

        // ---- crosshair
        if (state == St.Wave || state == St.Break)
        {
            float cxx = w * 0.5f, cyy = h * 0.5f;
            Fill(new Rect(cxx - 9f * s, cyy - 1f * s, 18f * s, 2f * s), new Color(1f, 1f, 1f, 0.75f));
            Fill(new Rect(cxx - 1f * s, cyy - 9f * s, 2f * s, 18f * s), new Color(1f, 1f, 1f, 0.75f));
        }

        // ---- health
        Fill(new Rect(24f * s, 24f * s, 250f * s, 26f * s), new Color(0f, 0f, 0f, 0.55f));
        Fill(new Rect(26f * s, 26f * s, 246f * s * Mathf.Clamp01(hp / maxHp), 22f * s), new Color(0.82f, 0.16f, 0.18f, 0.95f));
        Label(new Rect(24f * s, 26f * s, 250f * s, 22f * s), Mathf.CeilToInt(hp) + " / " + (int)maxHp, sMid, Mathf.RoundToInt(15f * s), Color.white);

        // ---- wave counter
        string wt = wave <= 0 ? Ar("استعد") : Ar("الموجة") + " " + wave + " / " + WaveCount;
        Fill(new Rect(w * 0.5f - 150f * s, 20f * s, 300f * s, 62f * s), new Color(0f, 0f, 0f, 0.5f));
        Label(new Rect(w * 0.5f - 150f * s, 22f * s, 300f * s, 34f * s), wt, sMid, Mathf.RoundToInt(24f * s), new Color(1f, 0.42f, 0.36f));
        Label(new Rect(w * 0.5f - 150f * s, 54f * s, 300f * s, 26f * s),
            Ar("فاضل") + " " + (queued + StreetAlive()), sSmall, Mathf.RoundToInt(15f * s), new Color(0.92f, 0.92f, 0.95f));

        // ---- points
        Fill(new Rect(w - 200f * s, 24f * s, 176f * s, 34f * s), new Color(0f, 0f, 0f, 0.5f));
        Label(new Rect(w - 200f * s, 28f * s, 176f * s, 26f * s), Ar("نقاط") + " " + points, sMid, Mathf.RoundToInt(16f * s), new Color(1f, 0.85f, 0.5f));

        // ---- ammo
        string ammo = mag + " / " + reserve;
        Fill(new Rect(w - 230f * s, h - 116f * s, 200f * s, 40f * s), new Color(0f, 0f, 0f, 0.5f));
        Label(new Rect(w - 230f * s, h - 114f * s, 200f * s, 34f * s), ammo, sMid, Mathf.RoundToInt(22f * s),
            mag > 0 ? Color.white : new Color(1f, 0.35f, 0.3f));
        if (reloadT > 0f) Label(new Rect(w - 230f * s, h - 150f * s, 200f * s, 30f * s), Ar("بيغير المخزن"), sSmall, Mathf.RoundToInt(16f * s), new Color(1f, 0.75f, 0.4f));

        // ---- fire and reload buttons
        Circle(FireCenter, FireRadius, new Color(0.86f, 0.18f, 0.16f, firing ? 0.55f : 0.34f));
        Label(new Rect(FireCenter.x - FireRadius, FireCenter.y - 14f * s, FireRadius * 2f, 28f * s), Ar("ضرب"), sMid, Mathf.RoundToInt(18f * s), Color.white);
        Circle(ReloadCenter, ReloadRadius, new Color(1f, 1f, 1f, 0.16f));
        Label(new Rect(ReloadCenter.x - ReloadRadius, ReloadCenter.y - 12f * s, ReloadRadius * 2f, 24f * s), Ar("تعبئة"), sSmall, Mathf.RoundToInt(14f * s), Color.white);

        // ---- the stick
        float sr = h * 0.11f;
        Vector2 sc = stickId >= 0 ? stickHome : new Vector2(w * 0.14f, h * 0.76f);
        Circle(sc, sr, new Color(1f, 1f, 1f, 0.09f));
        Circle(sc + stick * sr, sr * 0.42f, new Color(1f, 1f, 1f, 0.28f));

        // ---- the barricades, bottom left
        float by = h - 132f * s;
        int n = 0;
        foreach (var b in breaches.Values)
        {
            Rect r = new Rect(24f * s, by + n * 26f * s, 190f * s, 22f * s);
            Fill(r, new Color(0f, 0f, 0f, 0.45f));
            Fill(new Rect(r.x + 2f * s, r.y + 2f * s, (r.width - 4f * s) * (b.broken ? 0f : Mathf.Clamp01(b.hp / BarricadeHp)), r.height - 4f * s),
                b.broken ? new Color(0.9f, 0.2f, 0.2f, 0.9f) : new Color(0.55f, 0.75f, 0.5f, 0.9f));
            Label(r, Ar(BreachLabel(b.key)), sSmall, Mathf.RoundToInt(13f * s), Color.white);
            n++;
        }

        // ---- hurt flash
        if (hurtT > 0f) Fill(new Rect(0f, 0f, w, h), new Color(0.6f, 0.05f, 0.05f, 0.22f * hurtT));

        if (state == St.Break) DrawShop(w, h, s);
        if (state == St.Story) DrawStory(w, h, s);
        if (state == St.Dead) DrawEnd(w, h, s, Ar("انهزمت"), Ar("العمارة وقعت. اضغط لتعيد."), new Color(0.85f, 0.15f, 0.15f));
        if (state == St.Win) DrawEnd(w, h, s, Ar("صمدت"), Ar("تسع موجات. الصوت سكت. اضغط لتعيد."), new Color(0.9f, 0.75f, 0.3f));
    }

    static string BreachLabel(string key)
    {
        if (key == "front_door") return "الباب";
        if (key == "window_s") return "شباك جنوبي";
        if (key == "window_n") return "شباك شمالي";
        if (key == "back_door") return "باب خلفي";
        return key;
    }

    void Circle(Vector2 c, float r, Color col)
    {
        int seg = 20;
        for (int i = 0; i < seg; i++)
        {
            float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
            Vector2 p0 = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r;
            Vector2 p1 = c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r;
            // a filled disc out of thin vertical slices between the two edge points
            float x0 = Mathf.Min(p0.x, p1.x), x1 = Mathf.Max(p0.x, p1.x);
            float yTop = c.y - Mathf.Sqrt(Mathf.Max(0f, r * r - Mathf.Pow((x0 + x1) * 0.5f - c.x, 2f)));
            Fill(new Rect(x0, yTop, Mathf.Max(1f, x1 - x0), (c.y - yTop) * 2f), col);
        }
    }

    void DrawIntro(float w, float h, float s)
    {
        Fill(new Rect(0f, 0f, w, h), new Color(0.02f, 0.02f, 0.03f, 0.92f));
        Label(new Rect(0f, h * 0.16f, w, 80f * s), Ar("الحي"), sTitle, Mathf.RoundToInt(72f * s), new Color(0.95f, 0.25f, 0.22f));
        Label(new Rect(0f, h * 0.30f, w, 40f * s), "THE NEIGHBOURHOOD", sMid, Mathf.RoundToInt(22f * s), new Color(0.85f, 0.85f, 0.9f));
        Label(new Rect(0f, h * 0.35f, w, 26f * s), Ar("التحميل") + " " + bootSeconds.ToString("0.0") + " " + Ar("ثانية"),
            sSmall, Mathf.RoundToInt(15f * s), new Color(0.6f, 0.62f, 0.7f));
        string[] lines =
        {
            "إنت مش بتهجم. إنت بتثبت.",
            "شارع واحد، عمارة واحدة، تسع موجات.",
            "بين كل موجتين ٦٠ ثانية: سدّ فتحة، لمّ ذخيرة، ظبّط نفسك.",
            "الحكاية بتتكشف على الموجة ٣ و٦ و٩."
        };
        for (int i = 0; i < lines.Length; i++)
            Label(new Rect(0f, h * 0.40f + i * 40f * s, w, 36f * s), Ar(lines[i]), sAr, Mathf.RoundToInt(22f * s), new Color(0.9f, 0.9f, 0.94f));
        Rect btn = new Rect(w * 0.5f - 150f * s, h * 0.76f, 300f * s, 64f * s);
        Fill(btn, new Color(0.75f, 0.14f, 0.13f, 0.9f));
        Label(btn, Ar("ابدأ"), sMid, Mathf.RoundToInt(30f * s), Color.white);
        // straight into the first wave: the opening minute used to be a shop screen with nothing to
        // shoot, which reads as "there are no enemies"
        if (PressedScreen() || Input.GetKeyDown(KeyCode.Return)) { StartWave(); playT = Time.realtimeSinceStartup; }
    }

    void DrawShop(float w, float h, float s)
    {
        Rect panel = new Rect(w * 0.5f - 330f * s, h * 0.5f - 215f * s, 660f * s, 430f * s);
        Fill(panel, new Color(0.05f, 0.05f, 0.06f, 0.9f));
        Fill(new Rect(panel.x, panel.y, panel.width, 4f * s), new Color(0.85f, 0.2f, 0.18f, 0.9f));
        Label(new Rect(panel.x, panel.y + 14f * s, panel.width, 40f * s), Ar("وقت التهدئة") + "  " + Mathf.CeilToInt(stateT) + "s",
            sMid, Mathf.RoundToInt(26f * s), new Color(1f, 0.45f, 0.4f));
        Label(new Rect(panel.x, panel.y + 52f * s, panel.width, 26f * s), Ar("نقاطك") + ": " + points + "    " + Ar("قتلت") + ": " + kills,
            sSmall, Mathf.RoundToInt(16f * s), new Color(0.9f, 0.85f, 0.7f));

        string[] names = { Ar("سدّ فتحة"), Ar("خشب"), Ar("ذخيرة"), Ar("إسعاف") };
        string[] cost = { "2", "1", "1", "1" };
        string[] note = { Ar("يرجّع الفتحة المكسورة"), Ar("يقوّي أضعف سدّ"), "+60 طلقة", "+45 صحة" };
        for (int i = 0; i < 4; i++)
        {
            Rect r = ShopRect(i, w, h, s);
            bool can = points >= int.Parse(cost[i]) && CanBuy(i);
            Fill(r, can ? new Color(0.16f, 0.17f, 0.20f, 0.95f) : new Color(0.10f, 0.10f, 0.11f, 0.9f));
            Label(new Rect(r.x, r.y + 8f * s, r.width, 30f * s), names[i] + "  (" + cost[i] + ")", sMid, Mathf.RoundToInt(20f * s),
                can ? Color.white : new Color(0.6f, 0.6f, 0.62f));
            Label(new Rect(r.x, r.y + 40f * s, r.width, 24f * s), note[i], sSmall, Mathf.RoundToInt(14f * s), new Color(0.75f, 0.78f, 0.8f));
        }
        Rect go = new Rect(w * 0.5f - 160f * s, panel.y + panel.height - 76f * s, 320f * s, 56f * s);
        Fill(go, new Color(0.72f, 0.15f, 0.14f, 0.92f));
        Label(go, Ar("الموجة الجاية"), sMid, Mathf.RoundToInt(22f * s), Color.white);
    }

    Rect ShopRect(int i, float w, float h, float s)
    {
        float pw = 290f * s, ph = 74f * s;
        float x = w * 0.5f - pw - 12f * s + (i % 2) * (pw + 24f * s);
        float y = h * 0.5f - 100f * s + (i / 2) * (ph + 18f * s);
        return new Rect(x, y, pw, ph);
    }

    bool CanBuy(int i)
    {
        if (i == 0)
        {
            foreach (var b in breaches.Values) if (b.broken) return true;
            return false;
        }
        if (i == 1)
        {
            foreach (var b in breaches.Values) if (!b.broken && b.hp < BarricadeHp * 0.999f) return true;
            return false;
        }
        if (i == 2) return reserve < 300;
        return hp < maxHp;
    }

    bool ShopTap(Vector2 p)
    {
        float s = Screen.height / 720f;
        for (int i = 0; i < 4; i++)
        {
            if (ShopRect(i, Screen.width, Screen.height, s).Contains(p)) { Buy(i); return true; }
        }
        Rect go = new Rect(Screen.width * 0.5f - 160f * s, Screen.height * 0.5f - 215f * s + 430f * s - 76f * s, 320f * s, 56f * s);
        if (go.Contains(p)) { StartWave(); return true; }
        return false;
    }

    void Buy(int i)
    {
        if (!CanBuy(i)) return;
        if (i == 0)
        {
            if (points < 2) return;
            points -= 2;
            foreach (var b in breaches.Values)
                if (b.broken) { b.broken = false; b.hp = BarricadeHp; b.box.enabled = true; foreach (var p in b.planks) p.SetActive(true); break; }
        }
        else if (i == 1)
        {
            if (points < 1) return;
            points -= 1;
            Barricade weak = null;
            foreach (var b in breaches.Values) if (!b.broken && (weak == null || b.hp < weak.hp)) weak = b;
            if (weak != null) weak.hp = Mathf.Min(BarricadeHp, weak.hp + BarricadeHp * 0.45f);
        }
        else if (i == 2)
        {
            if (points < 1) return;
            points -= 1;
            reserve += 60;
        }
        else
        {
            if (points < 1) return;
            points -= 1;
            hp = Mathf.Min(maxHp, hp + 45f);
        }
        Debug.Log("HAYY buy " + i + " points=" + points);
    }

    void DrawStory(float w, float h, float s)
    {
        Fill(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, 0.82f * Mathf.Clamp01(storyFade + 0.25f)));
        var ar = StoryAr[storyIndex];
        var en = StoryEn[storyIndex];
        float y = h * 0.28f;
        for (int i = 0; i < ar.Length; i++)
        {
            Label(new Rect(0f, y, w, 44f * s), Ar(ar[i]), sAr, Mathf.RoundToInt(30f * s), new Color(0.96f, 0.93f, 0.88f));
            y += 48f * s;
        }
        y += 26f * s;
        for (int i = 0; i < en.Length; i++)
        {
            Label(new Rect(0f, y, w, 32f * s), en[i], sSmall, Mathf.RoundToInt(18f * s), new Color(0.72f, 0.74f, 0.8f));
            y += 28f * s;
        }
        Label(new Rect(0f, h * 0.82f, w, 30f * s), Ar("اضغط للتكملة"), sSmall, Mathf.RoundToInt(16f * s), new Color(0.8f, 0.8f, 0.85f));
    }

    void DrawEnd(float w, float h, float s, string title, string sub, Color col)
    {
        Fill(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, 0.78f));
        Label(new Rect(0f, h * 0.34f, w, 80f * s), title, sTitle, Mathf.RoundToInt(56f * s), col);
        Label(new Rect(0f, h * 0.50f, w, 40f * s), sub, sMid, Mathf.RoundToInt(22f * s), new Color(0.9f, 0.9f, 0.94f));
        Label(new Rect(0f, h * 0.60f, w, 34f * s), Ar("موجات") + " " + wave + "   " + Ar("قتلت") + " " + kills, sSmall,
            Mathf.RoundToInt(18f * s), new Color(0.8f, 0.8f, 0.85f));
    }

    // ------------------------------------------------------------------ tracers and marks
    static Material lineMat;
    readonly List<GameObject> marks = new List<GameObject>();

    void Tracer(Vector3 a, Vector3 b, float life)
    {
        var go = new GameObject("Tracer");
        var lr = go.AddComponent<LineRenderer>();
        if (lineMat == null)
        {
            lineMat = Resources.Load<Material>("FpsMats/Fx");
            if (lineMat == null) lineMat = new Material(Shader.Find("Standard"));
        }
        lr.material = lineMat;
        lr.positionCount = 2;
        lr.SetPosition(0, a);
        lr.SetPosition(1, b);
        lr.startWidth = 0.035f;
        lr.endWidth = 0.02f;
        lr.useWorldSpace = true;
        Destroy(go, life);
    }

    void BulletMark(Vector3 p, Vector3 n, bool onBody)
    {
        if (marks.Count > 40)
        {
            Destroy(marks[0]);
            marks.RemoveAt(0);
        }
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(q.GetComponent<Collider>());
        q.transform.position = p + n * 0.012f;
        q.transform.rotation = Quaternion.LookRotation(-n);
        q.transform.localScale = Vector3.one * 0.11f;
        var r = q.GetComponent<Renderer>();
        var src = Resources.Load<Material>(onBody ? "FpsMats/Red" : "FpsMats/Dark");
        if (src != null) r.sharedMaterial = src; else r.material.color = new Color(0.05f, 0.05f, 0.05f);
        marks.Add(q);
        Destroy(q, 25f);
    }
}
