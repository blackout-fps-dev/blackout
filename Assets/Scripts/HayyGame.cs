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
        public bool dead, inside;
        public int lane, node;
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
        I = this;
        Application.targetFrameRate = 60;
        HayyMap.Build();
        BuildLighting();
        BuildPlayer();
        BuildBreaches();
        ApplyRenderSettings();
        Debug.Log("HAYY ready: breaches=" + breaches.Count + " playerStart=" + player.position.ToString("F1"));
        Ready = true;
    }

    void BuildLighting()
    {
        var moon = new GameObject("Moon").AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.62f, 0.70f, 0.95f);
        moon.intensity = 0.55f;
        moon.shadows = LightShadows.Soft;
        moon.transform.rotation = Quaternion.Euler(46f, 214f, 0f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.10f, 0.11f, 0.16f);
        RenderSettings.ambientEquatorColor = new Color(0.10f, 0.08f, 0.09f);
        RenderSettings.ambientGroundColor = new Color(0.06f, 0.05f, 0.05f);
    }

    void ApplyRenderSettings()
    {
        var sky = Resources.Load<Material>("FpsMats/Sky");
        if (sky != null) RenderSettings.skybox = sky;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.07f, 0.05f, 0.06f);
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
        vm.localPosition = new Vector3(0.19f, -0.17f, 0.40f);
        vm.localRotation = Quaternion.Euler(2f, -7f, 0f);
        vmHome = vm.localPosition;
        Part(vm, new Vector3(0.062f, 0.075f, 0.34f), new Vector3(0f, 0f, 0.02f), gunMat);      // receiver
        Part(vm, new Vector3(0.032f, 0.032f, 0.30f), new Vector3(0f, 0.012f, 0.30f), gunMat);   // barrel
        Part(vm, new Vector3(0.05f, 0.14f, 0.07f), new Vector3(0f, -0.10f, 0.03f), gunMat);     // magazine
        Part(vm, new Vector3(0.045f, 0.09f, 0.06f), new Vector3(0f, -0.07f, -0.12f), gunMat);   // grip
        Part(vm, new Vector3(0.05f, 0.055f, 0.16f), new Vector3(0f, -0.01f, -0.24f), gunMat);   // stock
        Part(vm, new Vector3(0.012f, 0.022f, 0.012f), new Vector3(0f, 0.055f, 0.26f), gunMat);  // front sight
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
            int n = Mathf.Max(2, Mathf.RoundToInt(size.y / 0.55f));
            for (int i = 0; i < n; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = "Plank" + i;
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(go.transform, false);
                p.transform.localScale = new Vector3(size.x + 0.12f, size.y / n * 0.82f, size.z * 0.94f);
                p.transform.localPosition = new Vector3(0f, -size.y * 0.5f + size.y / n * (i + 0.5f), 0f);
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
            int cap = 4 + wave / 2;
            if (cap > 8) cap = 8;
            if (queued > 0 && spawnT <= 0f && alive < cap) SpawnOne();
            if (queued <= 0 && alive <= 0) WaveCleared();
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
        if (firing && fireCd <= 0f && reloadT <= 0f) Shoot();
    }

    void Shoot()
    {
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
    void SpawnOne()
    {
        queued--;
        spawnT = Mathf.Max(0.35f, 1.6f - wave * 0.08f);
        var lane = HayyMap.Lanes[Random.Range(0, HayyMap.Lanes.Count)];
        var start = lane.path[0] + new Vector3(Random.Range(-2.5f, 2.5f), 0f, Random.Range(-2.5f, 2.5f));
        var e = new Enemy();
        e.lane = HayyMap.Lanes.IndexOf(lane);
        e.node = 1;
        e.insidePoint = lane.inside;
        e.speed = 2.5f + wave * 0.13f;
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
    }

    float GroundAt(Vector3 p)
    {
        RaycastHit hit;
        if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out hit, 8f, ~0, QueryTriggerInteraction.Ignore)) return hit.point.y;
        return p.y;
    }

    void TickEnemies(float dt)
    {
        alive = 0;
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            if (e.dead)
            {
                e.deadT += dt;
                if (e.h != null) e.h.Tick(dt);
                if (e.deadT > 6f) e.t.gameObject.SetActive(false);
                continue;
            }
            alive++;
            if (e.h != null) e.h.Tick(dt);
            var lane = HayyMap.Lanes[e.lane];

            if (!e.inside)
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
                        HitBarricade(lane.key, 11f);
                        Vector3 mz = e.t.position + Vector3.up * 1.4f + (lane.breach - e.t.position).normalized * 0.4f;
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
                    if (e.shootCd <= 0f && Los(e))
                    {
                        e.shootCd = Mathf.Max(0.75f, 2.3f - wave * 0.14f);
                        if (e.h != null) e.h.Play(Human.A.Shoot);
                        EnemyShoot(e);
                    }
                }
            }

            // stay on the floor without measuring the renderer: a ray from above the head
            float gy = GroundAt(e.t.position);
            e.gy = Mathf.Lerp(e.gy, gy, 1f - Mathf.Exp(-12f * dt));
            e.t.position = new Vector3(e.t.position.x, e.gy, e.t.position.z);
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

    bool Los(Enemy e)
    {
        Vector3 a = e.t.position + Vector3.up * 1.45f;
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
        Vector3 a = e.t.position + Vector3.up * 1.45f;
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
        spawnT = 0.4f;
        stateT = 0f;
        Debug.Log("HAYY wave " + wave + " start, enemies=" + queued);
    }

    void WaveCleared()
    {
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
            e.t.position = new Vector3(4.5f + (i % 3) * 1.9f, 0f, 5f - (i / 3) * 3.4f - (i % 3) * 1.2f);
            e.gy = e.t.position.y;
        }
        Debug.Log("HAYY capture squad spawned: " + enemies.Count);
    }

    public Vector3 CapEnemy(int i)
    {
        foreach (var e in enemies) if (!e.dead && e.t.gameObject.activeSelf) return e.t.position;
        return Vector3.zero;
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
                if (state == St.Intro) { state = St.Break; stateT = BreakSeconds; continue; }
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
        if (Input.GetKey(KeyCode.Return)) { if (state == St.Intro) { state = St.Break; stateT = BreakSeconds; } }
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
            Ar("فاضل") + " " + (queued + alive), sSmall, Mathf.RoundToInt(15f * s), new Color(0.92f, 0.92f, 0.95f));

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
        if (PressedScreen() || Input.GetKeyDown(KeyCode.Return)) { state = St.Break; stateT = BreakSeconds; }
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
