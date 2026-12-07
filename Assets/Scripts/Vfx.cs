using System.Collections.Generic;
using UnityEngine;

// Explosions, bullet impacts and debris, built at runtime from generated meshes and textures.
// Nothing here loads a file, so the asset and licence list does not grow by a single byte.
public class Vfx : MonoBehaviour
{
    static Vfx inst;

    Transform cam;
    Material matAdd, matAlpha, matSolid;
    Mesh quad, cubeMesh;
    Texture2D texRing, texBlob, texSpark;

    class Item
    {
        public Transform t;
        public Renderer r;
        public Material m;
        public Vector3 v;
        public float grav, life, max, s0, s1, a0, spin;
        public int kind;
        public bool billboard, fadeOut, ring;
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
    }

    // ---------- public effects ----------

    // static entry points: the game asks for an effect without holding a reference to this object
    public static void Explosion(Vector3 p, Vector3 ground) { if (inst != null) inst.ExplosionAt(p, ground); }
    public static void Impact(Vector3 p, Vector3 n, int surface) { if (inst != null) inst.ImpactAt(p, n, surface); }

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

        for (int i = 0; i < 16; i++)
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

        for (int i = 0; i < 22; i++)
        {
            var s = Take(matAlpha, texBlob, true, 1);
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

        for (int i = 0; i < 34; i++)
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

        for (int i = 0; i < 24; i++)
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
        }
    }

    // surface: 0 concrete, 1 metal, 2 wood, 3 dirt
    void ImpactAt(Vector3 p, Vector3 n, int surface)
    {
        if (!Ready) return;
        int sparks = surface == 1 ? 12 : (surface == 0 ? 4 : 1);
        Color sparkCol = surface == 1 ? new Color(1f, 0.86f, 0.55f, 1f) : new Color(1f, 0.72f, 0.42f, 1f);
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
        }
        Color dust = surface == 2 ? new Color(0.52f, 0.38f, 0.24f) : (surface == 3 ? new Color(0.55f, 0.46f, 0.33f) : new Color(0.66f, 0.63f, 0.58f));
        for (int i = 0; i < 3; i++)
        {
            var d = Take(matAlpha, texBlob, true, 1);
            if (d == null) break;
            d.t.position = p + n * 0.06f + Random.insideUnitSphere * 0.06f;
            d.t.localScale = Vector3.one * 0.08f;
            d.s0 = 0.08f; d.s1 = Random.Range(0.3f, 0.5f);
            d.life = Random.Range(0.3f, 0.6f); d.max = d.life;
            d.v = (n * Random.Range(0.4f, 1.2f) + Random.insideUnitSphere * 0.5f);
            d.grav = 0.2f; d.a0 = 0.5f;
            dust.a = 0.5f; d.m.color = dust;
        }
        for (int i = 0; i < 2; i++)
        {
            var ch = Take(matSolid, null, false, 4);
            if (ch == null) break;
            ch.t.position = p + n * 0.04f;
            ch.t.rotation = Random.rotation;
            ch.t.localScale = Vector3.one * Random.Range(0.015f, 0.035f);
            ch.life = Random.Range(0.4f, 0.8f); ch.max = ch.life;
            ch.v = n * Random.Range(1.6f, 3.4f) + Random.insideUnitSphere * 1.2f;
            ch.grav = -12f; ch.spin = Random.Range(300f, 800f);
        }
    }

    // A short-lived puff of smoke that drifts up: thrown grenade trail and barrel smoke.
    public void Wisp(Vector3 p, float size, float life, Color c)
    {
        if (!Ready) return;
        var s = Take(matAlpha, texBlob, true, 1);
        if (s == null) return;
        s.t.position = p; s.t.localScale = Vector3.one * size;
        s.s0 = size; s.s1 = size * 2.2f;
        s.life = life; s.max = life;
        s.v = Vector3.up * 0.35f; s.grav = 0.1f; s.a0 = c.a;
        s.m.color = c;
    }

    // ---------- machinery ----------

    // kind: 0 additive blob, 1 alpha blob, 2 additive spark, 3 ring, 4 solid chunk
    Item Take(Material src, Texture2D tex, bool billboard, int kind)
    {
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
            it.v += Vector3.up * it.grav * dt;
            it.t.position += it.v * dt;
            if (it.spin > 0f) it.t.Rotate(new Vector3(it.spin, it.spin * 0.7f, it.spin * 0.4f) * dt, Space.Self);
            if (it.ring)
            {
                it.t.localScale = Vector3.one * Mathf.Lerp(it.s0, it.s1, Mathf.Sqrt(k));
            }
            else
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
