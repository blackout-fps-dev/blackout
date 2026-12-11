// BLACKOUT - the demolition system.
//
// One place where anything in the game is told that it can be broken, and one rule for what happens
// when it is: the thing falls where the player is standing and stays there. It is never hidden and it
// is never despawned. A lamp head comes off its post, a door leaf comes off its hinge, and both are
// still lying on the ground when the player walks back past them a minute later.
//
// The three levels the user asked for sit on the same entry point, and nothing above changes this file:
//   level 1  a door, a lamp head, a window pane, a crate      Make(go, hp, BreakStyle.Drop)
//   level 2  a wall chunk                                    the same call, more health, a heavier piece
//   level 3  a whole building                                the same call on each pre-cut piece
//
// Cost: a piece costs physics only while it is moving. After half a second of stillness it is frozen
// kinematic and costs one draw call, which is why a street full of broken things stays cheap.
using System.Collections.Generic;
using UnityEngine;

namespace Blackout.Destruction
{
    public enum BreakStyle
    {
        Drop,     // leaves its place and falls: a lamp head, a sign, a shutter
        Topple,   // pivots over from where it was fixed: a door leaf, a post
        Shatter   // its own pieces come apart and fall
    }

    // Anything with one of these on it is breakable, by a round or by a blast.
    [DisallowMultipleComponent]
    public class BlackoutBreakable : MonoBehaviour, IDamageable
    {
        [Tooltip("Damage it takes before it comes down.")]
        public float maxHealth = 60f;
        [Tooltip("Leave at 0 to start full.")]
        public float health = 0f;
        public BreakStyle style = BreakStyle.Drop;
        [Tooltip("How hard the piece is pushed away from the hit.")]
        public float impulse = 1.4f;
        public float spin = 4f;
        [Tooltip("Set when the object has no renderer of its own (a lamp head is only a collider): " +
                 "the falling piece is a box of rubbleSize in this material.")]
        public Material rubbleMaterial;
        public Vector3 rubbleSize = new Vector3(0.3f, 0.3f, 0.3f);
        public AudioClip breakClip;
        [Tooltip("Seconds the rubble stays on the ground. 0 keeps it for the rest of the match.")]
        public float rubbleLife = 0f;

        // set by whoever registered it, for the things that are more than a mesh: a lamp head has to
        // take the light out with it, a door leaf has to tell its hinge to stop swinging
        public System.Action onBreak;

        bool broken;
        public bool Broken { get { return broken; } }

        void Awake()
        {
            if (health <= 0f) health = maxHealth;
        }

        void OnEnable() { BlackoutDemolition.Add(this); }
        void OnDisable() { BlackoutDemolition.Remove(this); }

        // the pack's damage interface, so a hit that already routes through BlackoutDamage reaches here
        public void ApplyDamage(DamageInfo info)
        {
            TakeHit(info.point, info.normal, info.amount, info.impulse);
        }

        public void TakeHit(Vector3 point, Vector3 normal, float amount, float force)
        {
            if (broken) return;
            health -= amount;
            if (health > 0f) return;
            Break(point, force);
        }

        public void Break(Vector3 point, float force)
        {
            if (broken) return;
            broken = true;
            // a door's hinge, a lamp's post: whatever was driving this thing stops before it falls
            transform.SendMessageUpwards("OnBreakableDestroyed", SendMessageOptions.DontRequireReceiver);
            if (onBreak != null) { try { onBreak(); } catch (System.Exception e) { Debug.LogWarning("[Blackout] break hook: " + e.Message); } }
            if (breakClip != null) AudioSource.PlayClipAtPoint(breakClip, transform.position, 0.85f);
            BlackoutRubble.Drop(this, point, force);
        }
    }

    // The rubble. Whatever breaks becomes a body, falls, lands, freezes where it landed and stays.
    public static class BlackoutRubble
    {
        // how many broken things are allowed to lie around. Past this the oldest piece that has already
        // come to rest is removed, because a phone has a draw call budget even for things on the floor.
        public const int Cap = 96;

        class Body
        {
            public Transform t;
            public Rigidbody rb;
            public float born;
            public float still;
            public float life;
            public bool frozen;
        }

        static readonly List<Body> live = new List<Body>();
        static Mesh unitBox;
        static GameObject ticker;

        public static int Count { get { return live.Count; } }
        public static int Frozen { get { int n = 0; for (int i = 0; i < live.Count; i++) if (live[i].frozen) n++; return n; } }

        static void EnsureTicker()
        {
            if (ticker != null) return;
            ticker = new GameObject("BlackoutRubble");
            Object.DontDestroyOnLoad(ticker);
            ticker.AddComponent<BlackoutRubbleTicker>();
        }

        // the one cube every box piece is cut from: 24 vertices, 12 triangles, shared by all of them
        static Mesh UnitBox()
        {
            if (unitBox != null) return unitBox;
            var m = new Mesh();
            m.name = "UnitBox";
            var v = new Vector3[24];
            var n = new Vector3[24];
            var t = new int[36];
            Vector3[] c = { new Vector3(-0.5f,-0.5f,-0.5f), new Vector3(0.5f,-0.5f,-0.5f), new Vector3(0.5f,0.5f,-0.5f), new Vector3(-0.5f,0.5f,-0.5f),
                            new Vector3(-0.5f,-0.5f,0.5f), new Vector3(0.5f,-0.5f,0.5f), new Vector3(0.5f,0.5f,0.5f), new Vector3(-0.5f,0.5f,0.5f) };
            int[][] f = { new int[]{0,3,2,1}, new int[]{4,5,6,7}, new int[]{0,4,7,3}, new int[]{1,2,6,5}, new int[]{0,1,5,4}, new int[]{3,7,6,2} };
            Vector3[] fn = { Vector3.back, Vector3.forward, Vector3.left, Vector3.right, Vector3.down, Vector3.up };
            for (int i = 0; i < 6; i++)
            {
                for (int k = 0; k < 4; k++) { v[i * 4 + k] = c[f[i][k]]; n[i * 4 + k] = fn[i]; }
                int b = i * 4;
                t[i * 6 + 0] = b; t[i * 6 + 1] = b + 1; t[i * 6 + 2] = b + 2;
                t[i * 6 + 3] = b; t[i * 6 + 4] = b + 2; t[i * 6 + 5] = b + 3;
            }
            m.vertices = v; m.normals = n; m.triangles = t;
            m.RecalculateBounds();
            unitBox = m;
            return m;
        }

        public static void Drop(BlackoutBreakable b, Vector3 point, float force)
        {
            if (b == null) return;
            EnsureTicker();

            Vector3 away = b.transform.position - point;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) { away = Random.insideUnitSphere; away.y = 0f; }
            if (away.sqrMagnitude < 1e-4f) away = Vector3.forward;
            away.Normalize();

            GameObject go;
            if (b.rubbleMaterial != null)
            {
                // the object was only a collider marker (a lamp head is drawn by the batched map mesh), so
                // the piece that falls is a box of its own size in its own material
                go = new GameObject("Rubble_" + b.name);
                go.transform.position = b.transform.position;
                go.transform.rotation = b.transform.rotation;
                go.transform.localScale = b.rubbleSize;
                go.AddComponent<MeshFilter>().sharedMesh = UnitBox();
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = b.rubbleMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                mr.receiveShadows = false;
                var bc = go.AddComponent<BoxCollider>();
                bc.size = Vector3.one;
                b.gameObject.SetActive(false);
            }
            else
            {
                // the thing itself falls: off the hinge, off the wall, off whatever held it
                go = b.gameObject;
                go.transform.SetParent(null, true);
            }

            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.mass = 3f;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            rb.useGravity = true;
            rb.isKinematic = false;
            rb.linearVelocity = b.style == BreakStyle.Topple
                ? away * 1.6f + Vector3.up * 0.1f
                : away * Mathf.Max(0.6f, force * 0.35f) + Vector3.up * 0.35f;
            rb.angularVelocity = Random.insideUnitSphere * b.spin;

            live.Add(new Body { t = go.transform, rb = rb, born = Time.time, life = b.rubbleLife });
            Trim();
        }

        // an explosion: everything breakable inside the radius takes damage with distance falloff and
        // is pushed away from the centre
        public static int Blast(Vector3 centre, float radius, float force, float damage)
        {
            if (radius <= 0f) return 0;
            var hits = Physics.OverlapSphere(centre, radius, ~0, QueryTriggerInteraction.Ignore);
            int n = 0;
            var seen = new HashSet<BlackoutBreakable>();
            for (int i = 0; i < hits.Length; i++)
            {
                var c = hits[i];
                if (c == null) continue;
                var b = c.GetComponentInParent<BlackoutBreakable>();
                if (b == null || b.Broken || !seen.Add(b)) continue;
                Vector3 closest = c.ClosestPoint(centre);
                float falloff = Mathf.Clamp01(1f - Vector3.Distance(closest, centre) / radius);
                if (falloff <= 0f) continue;
                b.TakeHit(closest, (closest - centre).normalized, damage * falloff, force * falloff);
                n++;
            }
            return n;
        }

        public static void Tick(float dt)
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i];
                if (p.t == null) { live.RemoveAt(i); continue; }
                if (p.life > 0f && Time.time - p.born > p.life)
                {
                    Object.Destroy(p.t.gameObject);
                    live.RemoveAt(i);
                    continue;
                }
                if (p.frozen) continue;
                var rb = p.rb;
                if (rb == null) { p.frozen = true; continue; }
                if (rb.linearVelocity.sqrMagnitude < 0.02f && rb.angularVelocity.sqrMagnitude < 0.09f)
                {
                    p.still += dt;
                    // come to rest: freeze it so it stops costing physics but stays exactly where it landed
                    if (p.still > 0.5f) { rb.isKinematic = true; p.frozen = true; }
                }
                else p.still = 0f;
            }
        }

        static void Trim()
        {
            while (live.Count > Cap)
            {
                int oldest = -1;
                for (int i = 0; i < live.Count; i++)
                {
                    if (!live[i].frozen) continue;
                    if (oldest < 0 || live[i].born < live[oldest].born) oldest = i;
                }
                if (oldest < 0) break;
                if (live[oldest].t != null) Object.Destroy(live[oldest].t.gameObject);
                live.RemoveAt(oldest);
            }
        }

        public static void Clear()
        {
            for (int i = 0; i < live.Count; i++)
                if (live[i].t != null) Object.Destroy(live[i].t.gameObject);
            live.Clear();
        }
    }

    class BlackoutRubbleTicker : MonoBehaviour
    {
        void Update() { BlackoutRubble.Tick(Time.deltaTime); }
    }

    // What the rest of the game talks to. One call registers a breakable, one call reports a hit, one
    // call is an explosion.
    public static class BlackoutDemolition
    {
        static readonly List<BlackoutBreakable> all = new List<BlackoutBreakable>();

        public static int Count { get { return all.Count; } }
        public static int Broken { get { int n = 0; for (int i = 0; i < all.Count; i++) if (all[i] != null && all[i].Broken) n++; return n; } }

        public static void Add(BlackoutBreakable b) { if (b != null && !all.Contains(b)) all.Add(b); }
        public static void Remove(BlackoutBreakable b) { all.Remove(b); }
        public static void Clear() { all.Clear(); }

        public static BlackoutBreakable Make(GameObject go, float hp, BreakStyle style)
        {
            if (go == null) return null;
            var b = go.GetComponent<BlackoutBreakable>();
            if (b == null) b = go.AddComponent<BlackoutBreakable>();
            b.maxHealth = hp; b.health = hp; b.style = style;
            return b;
        }

        // a lamp head: the map draws the head but nothing of it is an object, so this is a collider at
        // the head that turns into a falling box when it is shot, and takes the light out with it
        public static BlackoutBreakable MakeLamp(Vector3 head, Material mat, Vector3 size)
        {
            var go = new GameObject("LampHead");
            go.transform.position = head;
            try { go.transform.SetParent(MapKit.Root, true); } catch { }
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            var b = go.AddComponent<BlackoutBreakable>();
            b.maxHealth = 30f; b.health = 30f;
            b.style = BreakStyle.Drop;
            b.rubbleMaterial = mat;
            b.rubbleSize = size;
            b.impulse = 0.5f; b.spin = 2.5f;
            // the light goes out with the head, and the pool never puts one back on that post
            b.onBreak = () => StreetLights.Kill(head);
            return b;
        }

        // a round. Returns true when it hit something breakable, so the caller knows the prop took it.
        public static bool Hit(RaycastHit hit, float damage, float impulse, GameObject source)
        {
            if (!hit.collider) return false;
            var b = hit.collider.GetComponentInParent<BlackoutBreakable>();
            if (b == null || b.Broken) return false;
            b.TakeHit(hit.point, hit.normal, damage, impulse);
            return true;
        }

        public static int Blast(Vector3 centre, float radius, float force, float damage)
        {
            return BlackoutRubble.Blast(centre, radius, force, damage);
        }

        // one line in the capture log, so a build says whether the system is alive and how much is on
        // the ground, instead of a report that says "it should work"
        public static string Report()
        {
            return "registered=" + Count + " broken=" + Broken
                 + " rubble=" + BlackoutRubble.Count + " frozen=" + BlackoutRubble.Frozen;
        }
    }
}
