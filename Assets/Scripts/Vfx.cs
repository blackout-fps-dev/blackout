using System.Collections.Generic;
using UnityEngine;

// Explosions, bullet impacts and debris, built at runtime from generated meshes.
// THE SMOKE AND DUST ARE PHOTOGRAPHS, not generated puffs: four CC0 smoke textures are loaded from
// Resources/Vfx and tinted per surface, because a generated blob reads as a bubble next to real
// smoke. Their source and licence are recorded in Assets/Resources/Vfx/CREDITS_VFX.txt and in
// ASSETS.md. Every one of them falls back to the generated puff if the file is missing, so a bad
// import cannot leave an effect blank.
public class Vfx : MonoBehaviour
{
    static Vfx inst;

    Transform cam;
    Material matAdd, matAlpha, matSolid;
    Mesh quad, cubeMesh;
    Texture2D texRing, texBlob, texSpark, texHole, texPuff, texSmoke, texDust;

    // A phone cannot pay for an unbounded effect list: past this many live pieces the oldest one
    // that is not a bullet hole is given back, so a long firefight cannot grind the frame rate
    // down to nothing.
    const int MaxLive = 240;

    // The level's particle budget, from the quality table: every burst keeps its shape and spawns
    // fewer pieces of it. Never zero, so a low setting still shows a hit landing.
    static int N(int authored) { return Mathf.Max(1, Mathf.RoundToInt(authored * FpsSettings.particleBudget)); }

    // One light for every muzzle flash in the scene, moved to whichever fired last. Ten men firing
    // used to mean ten lights, which is the one thing a phone renderer cannot do.
    Light flashLight;

    class Item
    {
        public Transform t;
        public Renderer r;
        public Material m;
        public Vector3 v;
        public float grav, life, max, s0, s1, a0, spin;
        public int kind;
        public bool billboard, fadeOut, ring;
        // a chunk that lands instead of sinking through the road, and a bullet hole that stays
        // put on the wall it was fired into
        public float floorY; public float bounce; public bool decal; public bool keepScale;
    }

    readonly List<Item> live = new List<Item>();
    readonly List<Item> pool = new List<Item>();

    public static void Init(Transform camera, Material additive, Material alpha, Material solid)
    {
        if (inst != null) return;
        var go = new GameObject("Vfx");
        inst = go.AddComponent<Vfx>();
        inst.cam = camera;
        inst.matAdd = additive;
        inst.matAlpha = alpha;
        inst.matSolid = solid;
        inst.Build();
    }

    public static bool Ready { get { return inst != null; } }

    void Build()
    {
        quad = QuadMesh();
        var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cubeMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
        Destroy(tmp);
        texRing = RingTex(96);
        texBlob = BlobTex(64);
        texSpark = SparkTex(32);
        texHole = HoleTex(48);
        texPuff = PuffTex(64);
        // photographed smoke, tinted at use: 1 and 2 for explosion and grenade smoke, 3 and 4 for
        // the smaller impact dust, so the two never look like the same sprite twice in a row
        texSmoke = LoadTex("Vfx/smoke_white1") ?? PuffTex(96);
        texDust = LoadTex("Vfx/smoke_white3") ?? PuffTex(96);
        var lg = new GameObject("VfxFlash");
        lg.transform.SetParent(transform, false);
        flashLight = lg.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.range = 10f;
        flashLight.color = new Color(1f, 0.87f, 0.62f);
        flashLight.intensity = 0f;
        flashLight.shadows = LightShadows.None;
    }

    // A photographed texture if the file is in Resources, the generated one if it is not. Resources
    // rather than StreamingAssets so the build keeps it inside the same bundle the effects already
    // live in, and so nothing here depends on a path existing on the device.
    static Texture2D LoadTex(string res)
    {
        try { return Resources.Load<Texture2D>(res); } catch { return null; }
    }

    // ---------- public effects ----------

    // static entry points: the game asks for an effect without holding a reference to this object
    public static void Explosion(Vector3 p, Vector3 ground) { if (inst != null) inst.ExplosionAt(p, ground); }
    public static void Impact(Vector3 p, Vector3 n, int surface) { if (inst != null) inst.ImpactAt(p, n, surface); }
    // A muzzle flash is two crossed additive quads at the barrel and the one shared flash light, so
    // the wall lights up for a frame the way a real Light does without paying for a Light per shot.
    public static void Muzzle(Vector3 pos, Vector3 dir, float scale) { if (inst != null) inst.MuzzleAt(pos, dir, scale); }
    // A round in the air: one stretched additive bar, pooled, faded over its life.
    public static void Tracer(Vector3 from, Vector3 to, float width, float life) { if (inst != null) inst.TracerAt(from, to, width, life); }

    // Grenade: shockwave ring, fireball, smoke column, shrapnel, sparks.
    void ExplosionAt(Vector3 p, Vector3 ground)
    {
        if (!Ready) return;

        var ring = Take(matAdd, texRing, false, 3);
        if (ring != null)
        {
            ring.t.position = ground + Vector3.up * 0.08f;
            ring.t.rotation = Quaternion.Euler(90f, 0f, 0f);
            ring.t.localScale = Vector3.one * 0.6f;
            ring.s0 = 0.6f; ring.s1 = 13f; ring.life = 0.38f; ring.max = 0.38f;
            ring.v = Vector3.zero; ring.grav = 0f; ring.a0 = 0.75f;
            ring.m.color = new Color(1f, 0.93f, 0.82f, 0.75f);
            ring.billboard = false; ring.ring = true;
        }

        // one white-hot flash: the fireball blobs read as fire, this is the light of it
        {
            var fl = Take(matAdd, texBlob, true, 0);
            if (fl != null)
            {
                fl.t.position = p + Vector3.up * 0.3f;
                fl.s0 = 1.4f; fl.s1 = 5.2f;
                fl.life = 0.1f; fl.max = 0.1f;
                fl.v = Vector3.zero; fl.grav = 0f; fl.a0 = 0.95f;
                fl.m.color = new Color(1f, 0.96f, 0.86f, 0.95f);
            }
        }
        if (flashLight != null)
        {
            flashLight.transform.position = p + Vector3.up * 0.4f;
            flashLight.intensity = 9f;
        }

        // the dust that the blast pushes out along the ground, wider and slower than the shockwave
        for (int i = 0; i < 2; i++)
        {
            var dr = Take(matAlpha, texRing, false, 6);
            if (dr == null) break;
            dr.t.position = ground + Vector3.up * (0.12f + i * 0.06f);
            dr.t.rotation = Quaternion.Euler(90f, 0f, 0f);
            dr.t.localScale = Vector3.one * 1f;
            dr.s0 = 1f; dr.s1 = Random.Range(7f, 11f);
            dr.life = Random.Range(0.6f, 0.95f); dr.max = dr.life;
            dr.v = Vector3.zero; dr.grav = 0f; dr.a0 = 0.34f;
            dr.ring = true; dr.billboard = false;
            dr.m.color = new Color(0.62f, 0.58f, 0.5f, 0.34f);
        }

        for (int i = 0; i < N(16); i++)
        {
            var f = Take(matAdd, texBlob, true, 0);
            if (f == null) break;
            Vector3 d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.8f + 0.25f;
            f.t.position = p + d * Random.Range(0.1f, 0.9f);
            f.t.localScale = Vector3.one * 0.5f;
            f.s0 = Random.Range(0.5f, 0.9f); f.s1 = Random.Range(1.6f, 2.6f);
            f.life = Random.Range(0.22f, 0.42f); f.max = f.life;
            f.v = d * Random.Range(2.5f, 7f); f.grav = -1.5f; f.a0 = 0.85f;
            f.m.color = new Color(1f, Random.Range(0.55f, 0.78f), 0.22f, 0.85f);
        }

        for (int i = 0; i < N(22); i++)
        {
            var s = Take(matAlpha, texSmoke, true, 9);
            if (s == null) break;
            Vector3 d = Random.insideUnitSphere; d.y = Mathf.Abs(d.y) + 0.3f;
            s.t.position = p + d * Random.Range(0.2f, 1.4f);
            s.t.localScale = Vector3.one * 1f;
            s.s0 = Random.Range(0.9f, 1.6f); s.s1 = Random.Range(3.2f, 5.4f);
            s.life = Random.Range(1.5f, 2.8f); s.max = s.life;
            s.v = d * Random.Range(0.8f, 2.4f) + Vector3.up * Random.Range(0.6f, 1.6f);
            s.grav = 0.25f; s.a0 = 0.55f;
            float g = Random.Range(0.16f, 0.30f);
            s.m.color = new Color(g, g * 0.96f, g * 0.92f, 0.55f);
        }

        for (int i = 0; i < N(34); i++)
        {
            var sp = Take(matAdd, texSpark, true, 2);
            if (sp == null) break;
            Vector3 d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) + 0.15f;
            sp.t.position = p + Vector3.up * 0.3f;
            sp.t.localScale = Vector3.one * 0.14f;
            sp.s0 = 0.14f; sp.s1 = 0.03f;
            sp.life = Random.Range(0.35f, 0.85f); sp.max = sp.life;
            sp.v = d * Random.Range(7f, 19f); sp.grav = -12f; sp.a0 = 1f;
            sp.m.color = new Color(1f, Random.Range(0.72f, 0.95f), Random.Range(0.25f, 0.5f), 1f);
        }

        for (int i = 0; i < N(24); i++)
        {
            var sh = Take(matSolid, null, false, 4);
            if (sh == null) break;
            sh.t.position = p + Random.insideUnitSphere * 0.4f + Vector3.up * 0.35f;
            sh.t.rotation = Random.rotation;
            sh.t.localScale = new Vector3(Random.Range(0.03f, 0.09f), Random.Range(0.03f, 0.09f), Random.Range(0.09f, 0.26f));
            sh.life = Random.Range(0.9f, 1.8f); sh.max = sh.life;
            Vector3 d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) + 0.35f;
            sh.v = d.normalized * Random.Range(8f, 17f);
            sh.grav = -16f; sh.spin = Random.Range(320f, 900f); sh.a0 = 1f;
            sh.billboard = false;
            sh.bounce = 0.4f; sh.floorY = ground.y + 0.04f;
        }
    }

    // surface: 0 concrete, 1 metal, 2 wood, 3 dirt
    void ImpactAt(Vector3 p, Vector3 n, int surface)
    {
        if (!Ready) return;
        // The hole the round made, which stays on the wall and dies on its own. Dirt swallows the
        // round, so it gets none: a black disc in a dust plume is the thing that reads as a decal.
        if (surface != 3)
        {
            var h = Take(matAlpha, texHole, false, 5);
            if (h != null)
            {
                h.t.position = p + n * 0.015f;
                h.t.rotation = Quaternion.LookRotation(n);
                float hs = Random.Range(0.055f, 0.085f);
                h.t.localScale = Vector3.one * hs;
                h.s0 = hs; h.s1 = hs;
                h.life = Random.Range(14f, 22f); h.max = h.life;
                h.v = Vector3.zero; h.grav = 0f; h.a0 = 0.85f;
                h.decal = true;
                h.m.color = new Color(0.06f, 0.055f, 0.05f, 0.85f);
            }
        }
        // the flash of the hit itself, one frame long, so the eye is told where the round landed
        {
            var fl = Take(matAdd, texBlob, true, 0);
            if (fl != null)
            {
                fl.t.position = p + n * 0.05f;
                fl.s0 = 0.10f; fl.s1 = 0.26f;
                fl.life = 0.07f; fl.max = 0.07f;
                fl.v = Vector3.zero; fl.grav = 0f; fl.a0 = 0.85f;
                fl.m.color = surface == 1 ? new Color(1f, 0.95f, 0.8f, 0.9f) : new Color(1f, 0.82f, 0.5f, 0.8f);
            }
        }
        // sparks: a metal hit throws a shower that bounces off the road, concrete a few, wood and
        // dirt almost none
        int sparks = N(surface == 1 ? 16 : (surface == 0 ? 5 : 1));
        Color sparkCol = surface == 1 ? new Color(1f, 0.92f, 0.72f, 1f) : new Color(1f, 0.72f, 0.42f, 1f);
        float sparkFloor = surface == 1 ? GroundBelow(p) : 0f;
        for (int i = 0; i < sparks; i++)
        {
            var sp = Take(matAdd, texSpark, true, 2);
            if (sp == null) break;
            sp.t.position = p + n * 0.03f;
            sp.t.localScale = Vector3.one * 0.06f;
            sp.s0 = 0.06f; sp.s1 = 0.012f;
            sp.life = Random.Range(0.16f, 0.42f); sp.max = sp.life;
            sp.v = (n * Random.Range(1.5f, 4.5f) + Random.insideUnitSphere * 3.4f);
            sp.grav = -11f; sp.a0 = 1f;
            sp.m.color = sparkCol;
            if (surface == 1) { sp.bounce = 0.45f; sp.floorY = sparkFloor; }
        }
        Color dust = surface == 2 ? new Color(0.52f, 0.38f, 0.24f) : (surface == 3 ? new Color(0.55f, 0.46f, 0.33f) : new Color(0.66f, 0.63f, 0.58f));
        int puffs = N(surface == 3 ? 5 : 3);
        for (int i = 0; i < puffs; i++)
        {
            var d = Take(matAlpha, texDust, true, 9);
            if (d == null) break;
            d.t.position = p + n * 0.06f + Random.insideUnitSphere * 0.06f;
            d.t.localScale = Vector3.one * 0.08f;
            d.s0 = 0.08f; d.s1 = Random.Range(0.3f, surface == 3 ? 0.7f : 0.5f);
            d.life = Random.Range(0.3f, 0.6f); d.max = d.life;
            d.v = (n * Random.Range(0.4f, 1.2f) + Random.insideUnitSphere * 0.5f);
            d.grav = 0.2f; d.a0 = 0.5f;
            dust.a = 0.5f; d.m.color = dust;
        }
        // chips: two on a wall, more on wood, and they land instead of sinking through the road
        int chips = N(surface == 2 ? 5 : 2);
        float chipFloor = GroundBelow(p);
        for (int i = 0; i < chips; i++)
        {
            var ch = Take(matSolid, null, false, 4);
            if (ch == null) break;
            ch.t.position = p + n * 0.04f;
            ch.t.rotation = Random.rotation;
            ch.t.localScale = new Vector3(Random.Range(0.012f, 0.03f), Random.Range(0.012f, 0.03f), Random.Range(0.02f, 0.05f));
            ch.life = Random.Range(0.6f, 1.2f); ch.max = ch.life;
            ch.v = n * Random.Range(1.6f, 3.4f) + Random.insideUnitSphere * 1.2f;
            ch.grav = -12f; ch.spin = Random.Range(300f, 800f);
            ch.bounce = 0.35f; ch.floorY = chipFloor;
        }
    }

    // The floor under a point, asked once per impact rather than every frame: a chip that lands on
    // the road is the difference between debris and debris that vanishes into the ground.
    float GroundBelow(Vector3 p)
    {
        RaycastHit h;
        if (Physics.Raycast(p + Vector3.up * 0.15f, Vector3.down, out h, 12f, ~0, QueryTriggerInteraction.Ignore)) return h.point.y;
        return p.y - 1.2f;
    }

    // A short-lived puff of smoke that drifts up: thrown grenade trail and barrel smoke.
    public void Wisp(Vector3 p, float size, float life, Color c)
    {
        if (!Ready) return;
        var s = Take(matAlpha, texSmoke, true, 1);
        if (s == null) return;
        s.t.position = p; s.t.localScale = Vector3.one * size;
        s.s0 = size; s.s1 = size * 2.2f;
        s.life = life; s.max = life;
        s.v = Vector3.up * 0.35f; s.grav = 0.1f; s.a0 = c.a;
        s.m.color = c;
    }

    void MuzzleAt(Vector3 pos, Vector3 dir, float scale)
    {
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
        dir.Normalize();
        var q = Quaternion.LookRotation(dir);
        for (int i = 0; i < 2; i++)
        {
            var f = Take(matAdd, texBlob, false, 0);
            if (f == null) break;
            f.t.position = pos + dir * 0.02f;
            f.t.rotation = q * Quaternion.Euler(0f, 0f, i == 0 ? 0f : 45f);
            f.s0 = 0.42f * scale; f.s1 = 0.16f * scale;
            f.life = 0.05f; f.max = 0.05f;
            f.v = Vector3.zero; f.grav = 0f; f.a0 = 0.95f;
            f.m.color = new Color(1f, 0.90f, 0.66f, 0.95f);
        }
        // THE SMOKE THAT LEAVES THE BARREL WITH THE FLASH. A flash with nothing behind it reads as
        // a light bulb; real muzzle smoke is a short, fast, forward-drifting puff that is gone in a
        // quarter of a second. Photographed, so it matches the rest of the smoke in the scene.
        var sm = Take(matAlpha, texDust, true, 9);
        if (sm != null)
        {
            sm.t.position = pos + dir * 0.06f;
            sm.t.localScale = Vector3.one * (0.10f * scale);
            sm.s0 = 0.10f * scale; sm.s1 = 0.34f * scale;
            sm.life = 0.26f; sm.max = 0.26f;
            sm.v = dir * 1.1f + Vector3.up * 0.25f; sm.grav = 0.2f; sm.a0 = 0.45f;
            sm.m.color = new Color(0.82f, 0.81f, 0.78f, 0.45f);
        }
        if (flashLight != null)
        {
            flashLight.transform.position = pos + dir * 0.15f;
            flashLight.intensity = 6f * scale;
        }
    }

    void TracerAt(Vector3 from, Vector3 to, float width, float life)
    {
        var d = to - from;
        float len = d.magnitude;
        if (len < 0.15f) return;
        var b = Take(matAdd, null, false, 8);          // kind 8: an additive bar
        if (b == null) return;
        b.t.position = from + d * 0.5f;
        b.t.rotation = Quaternion.LookRotation(d / len);
        b.t.localScale = new Vector3(width, width, len);
        b.s0 = 1f; b.s1 = 1f; b.life = life; b.max = life;
        b.v = Vector3.zero; b.grav = 0f; b.a0 = 0.95f;
        b.keepScale = true;
        b.m.color = new Color(1f, 0.88f, 0.58f, 0.95f);
    }

    // ---------- machinery ----------

    // kind: 0 additive blob, 1 alpha blob, 2 additive spark, 3 ring, 4 solid chunk
    Item Take(Material src, Texture2D tex, bool billboard, int kind)
    {
        // over the budget: the oldest piece that is not a bullet hole goes back to the pool, so a
        // long firefight cannot grind the frame rate down to nothing
        if (live.Count >= MaxLive)
        {
            for (int i = 0; i < live.Count; i++)
            {
                if (live[i].decal) continue;
                Give(live[i]);
                break;
            }
        }
        Item it = null;
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].kind == kind) { it = pool[i]; pool.RemoveAt(i); break; }
        }
        if (it == null)
        {
            var go = new GameObject("fx");
            go.transform.SetParent(transform, false);
            if (tex == null) go.AddComponent<MeshFilter>().sharedMesh = cubeMesh;
            else go.AddComponent<MeshFilter>().sharedMesh = quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var m = src != null ? new Material(src) : new Material(Shader.Find("Sprites/Default"));
            if (tex != null) m.mainTexture = tex;
            mr.sharedMaterial = m;
            it = new Item { t = go.transform, r = mr, m = m, kind = kind };
        }
        it.billboard = billboard;
        it.ring = false;
        it.decal = false; it.keepScale = false; it.bounce = 0f; it.floorY = 0f;
        it.t.gameObject.SetActive(true);
        it.fadeOut = true;
        it.spin = 0f;
        live.Add(it);
        return it;
    }

    void Give(Item it)
    {
        it.t.gameObject.SetActive(false);
        live.Remove(it);
        if (pool.Count < 120) pool.Add(it); else Destroy(it.t.gameObject);
    }

    void LateUpdate()
    {
        // the camera does not exist yet when the effects system is created, so it is picked up here
        if (cam == null) { var c = Camera.main; if (c != null) cam = c.transform; }
        float dt = Time.deltaTime;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            var it = live[i];
            it.life -= dt;
            if (it.life <= 0f || it.t == null) { Give(it); continue; }
            float k = 1f - Mathf.Clamp01(it.life / Mathf.Max(0.0001f, it.max));
            if (it.decal)
            {
                // a bullet hole keeps its place and its size, and only fades at the very end
                if (it.m != null)
                {
                    Color dc = it.m.color;
                    dc.a = it.a0 * Mathf.Clamp01(it.life / Mathf.Max(0.001f, it.max * 0.25f));
                    it.m.color = dc;
                }
                continue;
            }
            it.v += Vector3.up * it.grav * dt;
            it.t.position += it.v * dt;
            if (it.bounce > 0f && it.t.position.y < it.floorY)
            {
                // a chunk that lands bounces instead of sinking through the road
                it.t.position = new Vector3(it.t.position.x, it.floorY, it.t.position.z);
                it.v = new Vector3(it.v.x * 0.55f, -it.v.y * it.bounce, it.v.z * 0.55f);
                it.spin *= 0.45f;
                if (Mathf.Abs(it.v.y) < 0.6f) { it.v = Vector3.zero; it.grav = 0f; it.spin = 0f; }
            }
            if (it.spin > 0f) it.t.Rotate(new Vector3(it.spin, it.spin * 0.7f, it.spin * 0.4f) * dt, Space.Self);
            if (it.ring)
            {
                it.t.localScale = Vector3.one * Mathf.Lerp(it.s0, it.s1, Mathf.Sqrt(k));
            }
            else if (!it.keepScale)
            {
                it.t.localScale = Vector3.one * Mathf.Lerp(it.s0, it.s1, k);
                if (it.billboard && cam != null)
                    it.t.rotation = Quaternion.LookRotation(it.t.position - cam.position);
            }
            if (it.m != null)
            {
                Color c = it.m.color;
                c.a = it.a0 * (1f - k * k);
                it.m.color = c;
            }
        }
        if (flashLight != null && flashLight.intensity > 0f)
            flashLight.intensity = Mathf.Max(0f, flashLight.intensity - dt * 120f);
    }

    // ---------- generated geometry ----------

    static Mesh QuadMesh()
    {
        var m = new Mesh();
        m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        m.RecalculateNormals();
        return m;
    }

    static Texture2D NewTex(int s)
    {
        var t = new Texture2D(s, s, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }

    // soft round blob: smoke, fire, dust
    static Texture2D BlobTex(int s)
    {
        var t = NewTex(s);
        var px = new Color32[s * s];
        float c = (s - 1) * 0.5f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        t.SetPixels32(px); t.Apply();
        return t;
    }

    // thin bright ring for the shockwave
    static Texture2D RingTex(int s)
    {
        var t = NewTex(s);
        var px = new Color32[s * s];
        float c = (s - 1) * 0.5f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float band = Mathf.Exp(-Mathf.Pow((d - 0.78f) / 0.11f, 2f));
                float inner = d > 0.95f ? Mathf.Clamp01((1f - d) / 0.05f) : 1f;
                px[y * s + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(band * inner) * 255f));
            }
        t.SetPixels32(px); t.Apply();
        return t;
    }

    // A bullet hole: a dark core with a slightly ragged lip, so forty holes on one wall do not
    // read as forty copies of the same stamp.
    static Texture2D HoleTex(int s)
    {
        var t = NewTex(s);
        var px = new Color32[s * s];
        float c = (s - 1) * 0.5f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float wob = 0.72f + 0.10f * Mathf.Sin(ang * 5f) + 0.06f * Mathf.Sin(ang * 11f + 1.3f);
                float a = d < wob ? 1f : Mathf.Clamp01(1f - (d - wob) / 0.16f) * 0.55f;
                if (d > 1f) a = 0f;
                px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        t.SetPixels32(px); t.Apply();
        return t;
    }

    // Softer, lumpier blob for dust and smoke: a round blob reads as a bubble at this size.
    static Texture2D PuffTex(int s)
    {
        var t = NewTex(s);
        var px = new Color32[s * s];
        float c = (s - 1) * 0.5f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float n = 0.5f + 0.5f * Mathf.Sin(dx * 7.3f + 1.7f) * Mathf.Sin(dy * 6.1f - 0.4f);
                float a = Mathf.Clamp01(1f - d) * (0.62f + 0.38f * n);
                a = a * a * (3f - 2f * a);
                px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        t.SetPixels32(px); t.Apply();
        return t;
    }

    // tight hot dot for sparks
    static Texture2D SparkTex(int s)
    {
        var t = NewTex(s);
        var px = new Color32[s * s];
        float c = (s - 1) * 0.5f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = Mathf.Exp(-d * d * 5.5f);
                px[y * s + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        t.SetPixels32(px); t.Apply();
        return t;
    }
}
