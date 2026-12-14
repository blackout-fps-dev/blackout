// BLACKOUT - the particle set, built in code, budgeted for a phone.
// Rain, dust motes, embers, smoke curl, sparks, cloth dust, blood.
// No asset dependency: the sprites are generated at runtime, so nothing can go missing in a build.
// Every system is pooled: nothing is instantiated during play.
//
// Usage:
//   BlackoutVfx.Sparks(pos, normal);
//   BlackoutVfx.ClothDust(pos, normal);
//   BlackoutVfx.Blood(pos, dir);
//   BlackoutVfx.Smoke(pos, dir);
//   BlackoutVfx.SetRain(1f);          // 0..1, follows the camera
//   BlackoutVfx.SetDustMotes(0.55f);  // 0..1, follows the camera
//   BlackoutVfx.SetEmbers(0.25f);     // 0..1, follows the camera

using System.Collections.Generic;
using UnityEngine;

namespace Blackout.Vfx
{
    public sealed class BlackoutVfx : MonoBehaviour
    {
        public static BlackoutVfx Instance { get; private set; }

        enum Kind { Sparks, ClothDust, Blood, Smoke, Rain, DustMotes, Embers }

        sealed class Pool
        {
            public ParticleSystem[] systems;
            public int next;
        }

        readonly Dictionary<Kind, Pool> _pools = new Dictionary<Kind, Pool>();
        Material _additive, _alpha;
        Transform _cam;
        ParticleSystem _rain, _motes, _embers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("BLACKOUT_Vfx");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            go.AddComponent<BlackoutVfx>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildMaterials();
            _pools[Kind.Sparks] = NewPool(Kind.Sparks, 6);
            _pools[Kind.ClothDust] = NewPool(Kind.ClothDust, 6);
            _pools[Kind.Blood] = NewPool(Kind.Blood, 6);
            _pools[Kind.Smoke] = NewPool(Kind.Smoke, 6);
            _rain = NewAmbient(Kind.Rain);
            _motes = NewAmbient(Kind.DustMotes);
            _embers = NewAmbient(Kind.Embers);
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            _cam = cam.transform;
            Follow(_rain, _cam, new Vector3(0f, 9f, 0f));
            Follow(_motes, _cam, Vector3.zero);
            Follow(_embers, _cam, new Vector3(0f, 1.2f, 0f));
        }

        static void Follow(ParticleSystem ps, Transform t, Vector3 offset)
        {
            if (ps == null) return;
            ps.transform.position = t.position + t.rotation * offset;
        }

        // ------------------------------------------------------------------ public API
        public static void Sparks(Vector3 pos, Vector3 normal) { Play(Kind.Sparks, pos, normal); }
        public static void ClothDust(Vector3 pos, Vector3 normal) { Play(Kind.ClothDust, pos, normal); }
        public static void Blood(Vector3 pos, Vector3 dir) { Play(Kind.Blood, pos, dir); }
        public static void Smoke(Vector3 pos, Vector3 dir) { Play(Kind.Smoke, pos, dir); }

        public static void SetRain(float amount) { Ambient(Kind.Rain, amount); }
        public static void SetDustMotes(float amount) { Ambient(Kind.DustMotes, amount); }
        public static void SetEmbers(float amount) { Ambient(Kind.Embers, amount); }

        static void Play(Kind k, Vector3 pos, Vector3 dir)
        {
            if (Instance == null) return;
            Pool p;
            if (!Instance._pools.TryGetValue(k, out p)) return;
            var ps = p.systems[p.next];
            p.next = (p.next + 1) % p.systems.Length;
            var t = ps.transform;
            t.position = pos;
            t.rotation = Quaternion.LookRotation(dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.up);
            ps.Clear();
            ps.Play();
        }

        static void Ambient(Kind k, float amount)
        {
            if (Instance == null) return;
            ParticleSystem ps = k == Kind.Rain ? Instance._rain : (k == Kind.DustMotes ? Instance._motes : Instance._embers);
            if (ps == null) return;
            amount = Mathf.Clamp01(amount);
            var em = ps.emission;
            em.enabled = amount > 0.001f;
            float baseRate = k == Kind.Rain ? 260f : (k == Kind.DustMotes ? 30f : 14f);
            em.rateOverTime = baseRate * amount;
            if (amount > 0.001f && !ps.isPlaying) ps.Play();
            if (amount <= 0.001f) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        // ------------------------------------------------------------------ materials + sprites
        void BuildMaterials()
        {
            var soft = MakeSoftDot(64);
            var streak = MakeStreak(32, 128);
            var additiveShader = Shader.Find("Particles/Standard Unlit");
            if (additiveShader == null) additiveShader = Shader.Find("Sprites/Default");
            _additive = new Material(additiveShader) { name = "BLACKOUT_Vfx_Additive", hideFlags = HideFlags.DontSave };
            _additive.mainTexture = soft;
            SetBlend(_additive, true);
            _alpha = new Material(additiveShader) { name = "BLACKOUT_Vfx_Alpha", hideFlags = HideFlags.DontSave };
            _alpha.mainTexture = soft;
            SetBlend(_alpha, false);
            _rainTex = streak;
        }

        Texture2D _rainTex;

        static void SetBlend(Material m, bool additive)
        {
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.renderQueue = 3000;
        }

        static Texture2D MakeSoftDot(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D MakeStreak(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = Mathf.Abs((x - (w - 1) * 0.5f) / ((w - 1) * 0.5f));
                    float a = Mathf.Clamp01(1f - fx * fx);
                    float fy = Mathf.Sin(Mathf.PI * y / Mathf.Max(1, h - 1));
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a * (0.35f + 0.65f * fy)) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        // ------------------------------------------------------------------ systems
        Pool NewPool(Kind k, int n)
        {
            var p = new Pool { systems = new ParticleSystem[n] };
            for (int i = 0; i < n; i++)
            {
                var ps = MakeSystem(k);
                ps.transform.SetParent(transform, false);
                ps.gameObject.SetActive(true);
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                p.systems[i] = ps;
            }
            return p;
        }

        ParticleSystem NewAmbient(Kind k)
        {
            var ps = MakeSystem(k);
            ps.transform.SetParent(transform, false);
            var main = ps.main; main.loop = true;
            ps.Play();
            var em = ps.emission; em.enabled = false;
            return ps;
        }

        ParticleSystem MakeSystem(Kind k)
        {
            var go = new GameObject("vfx_" + k);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            var em = ps.emission;
            var sh = ps.shape;
            var r = go.GetComponent<ParticleSystemRenderer>();
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 2000;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            switch (k)
            {
                case Kind.Sparks:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(3.0f, 7.5f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
                    main.startColor = new Color(1.00f, 0.78f, 0.42f, 1f);
                    main.gravityModifier = 1.4f;
                    main.maxParticles = 24;
                    em.rateOverTime = 0f;
                    em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)14) });
                    sh.shapeType = ParticleSystemShapeType.Cone;
                    sh.angle = 38f; sh.radius = 0.02f;
                    r.material = _additive;
                    r.renderMode = ParticleSystemRenderMode.Stretch;
                    r.velocityScale = 0.03f; r.lengthScale = 1.6f;
                    break;

                case Kind.ClothDust:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.6f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
                    main.startColor = new Color(0.52f, 0.47f, 0.40f, 0.55f);
                    main.gravityModifier = -0.05f;
                    main.maxParticles = 16;
                    em.rateOverTime = 0f;
                    em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)8) });
                    sh.shapeType = ParticleSystemShapeType.Hemisphere;
                    sh.radius = 0.05f;
                    r.material = _alpha;
                    r.renderMode = ParticleSystemRenderMode.Billboard;
                    break;

                case Kind.Blood:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.4f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
                    main.startColor = new Color(0.42f, 0.03f, 0.03f, 0.9f);
                    main.gravityModifier = 1.1f;
                    main.maxParticles = 20;
                    em.rateOverTime = 0f;
                    em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)12) });
                    sh.shapeType = ParticleSystemShapeType.Cone;
                    sh.angle = 22f; sh.radius = 0.02f;
                    r.material = _alpha;
                    r.renderMode = ParticleSystemRenderMode.Billboard;
                    break;

                case Kind.Smoke:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.8f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.26f);
                    main.startColor = new Color(0.42f, 0.42f, 0.44f, 0.35f);
                    main.gravityModifier = -0.12f;
                    main.maxParticles = 24;
                    em.rateOverTime = 0f;
                    em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)7) });
                    sh.shapeType = ParticleSystemShapeType.Cone;
                    sh.angle = 18f; sh.radius = 0.03f;
                    var sz = ps.sizeOverLifetime; sz.enabled = true;
                    sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(1f, 1.6f)));
                    var col = ps.colorOverLifetime; col.enabled = true;
                    col.color = FadeGradient(new Color(0.42f, 0.42f, 0.44f, 0.38f));
                    r.material = _alpha;
                    r.renderMode = ParticleSystemRenderMode.Billboard;
                    break;

                case Kind.Rain:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(14f, 19f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.02f);
                    main.startColor = new Color(0.62f, 0.72f, 0.82f, 0.35f);
                    main.gravityModifier = 0.35f;
                    main.maxParticles = 900;
                    em.rateOverTime = 260f;
                    sh.shapeType = ParticleSystemShapeType.Box;
                    sh.scale = new Vector3(22f, 0.2f, 22f);
                    var rot = ps.rotationOverLifetime; rot.enabled = false;
                    r.material = _alpha;
                    // the rain sprite goes on the material, not on the renderer: a ParticleSystemRenderer
                    // has no mainTexture, and this one line was the whole of the first graphics build's
                    // failure. r.material above is this renderer's own instance of the alpha material.
                    r.material.mainTexture = _rainTex;
                    r.renderMode = ParticleSystemRenderMode.Stretch;
                    r.velocityScale = 0.02f; r.lengthScale = 3.2f;
                    break;

                case Kind.DustMotes:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 9f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.18f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.022f);
                    main.startColor = new Color(0.78f, 0.74f, 0.62f, 0.30f);
                    main.gravityModifier = -0.004f;
                    main.maxParticles = 400;
                    em.rateOverTime = 30f;
                    sh.shapeType = ParticleSystemShapeType.Box;
                    sh.scale = new Vector3(16f, 6f, 16f);
                    r.material = _additive;
                    r.renderMode = ParticleSystemRenderMode.Billboard;
                    break;

                default: // Embers
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.4f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.9f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.028f);
                    main.startColor = new Color(1.00f, 0.46f, 0.12f, 1f);
                    main.gravityModifier = -0.09f;
                    main.maxParticles = 160;
                    em.rateOverTime = 14f;
                    sh.shapeType = ParticleSystemShapeType.Box;
                    sh.scale = new Vector3(6f, 0.4f, 6f);
                    r.material = _additive;
                    r.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
            }
            return ps;
        }

        static ParticleSystem.MinMaxGradient FadeGradient(Color c)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                new[] { new GradientAlphaKey(c.a, 0f), new GradientAlphaKey(c.a * 0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }
    }
}
