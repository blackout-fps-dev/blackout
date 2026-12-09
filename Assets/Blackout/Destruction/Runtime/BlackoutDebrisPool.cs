// BLACKOUT - pooled fracture debris. Hard cap, settle-and-freeze, despawn after a while.
using UnityEngine;
using UnityEngine.Rendering;

namespace Blackout.Destruction
{
    [DisallowMultipleComponent]
    public class BlackoutDebrisPool : MonoBehaviour
    {
        public static BlackoutDebrisPool Instance { get; private set; }

        [Header("Budget")]
        [Tooltip("Take the cap from BlackoutDestructionSettings (12 / 24 / 48 per tier).")]
        public bool useTierBudget = true;
        [Tooltip("Hard cap on live pieces when useTierBudget is off. The oldest piece is recycled when full.")]
        public int capacity = 24;
        [Tooltip("Seconds a piece lives before it despawns.")]
        public float lifetime = 7f;
        [Tooltip("Seconds a piece has to be almost still before physics is turned off.")]
        public float settleTime = 1.2f;
        public float settleSpeed = 0.25f;
        public float despawnTime = 0.4f;

        class Piece
        {
            public GameObject go;
            public Transform t;
            public MeshFilter mf;
            public MeshRenderer mr;
            public Rigidbody rb;
            public BoxCollider bc;
            public Vector3 baseScale;
            public float born;
            public float settle;
            public float life;
            public float dieAt;
            public bool busy;
            public bool dying;
        }

        Piece[] _pieces;
        int _cursor;

        void Awake()
        {
            Instance = this;
            if (useTierBudget) capacity = BlackoutDestructionSettings.ShardBudget;
            Build();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Build()
        {
            _pieces = new Piece[Mathf.Max(1, capacity)];
            for (int i = 0; i < _pieces.Length; i++)
            {
                var go = new GameObject("Debris_" + i);
                go.transform.SetParent(transform, false);
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 4f;
                rb.interpolation = RigidbodyInterpolation.None;
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                var bc = go.AddComponent<BoxCollider>();
                go.SetActive(false);
                _pieces[i] = new Piece { go = go, t = go.transform, mf = mf, mr = mr, rb = rb, bc = bc };
            }
        }

        public static void Spawn(Mesh mesh, Material material, Vector3 position, Quaternion rotation,
                                 Vector3 scale, Vector3 velocity, Vector3 angular, float life = -1f)
        {
            if (Instance != null) Instance.SpawnPiece(mesh, material, position, rotation, scale, velocity, angular, life);
        }

        void SpawnPiece(Mesh mesh, Material material, Vector3 position, Quaternion rotation,
                        Vector3 scale, Vector3 velocity, Vector3 angular, float life)
        {
            if (mesh == null) return;
            var p = GetFree();

            p.go.SetActive(false);
            p.mf.sharedMesh = mesh;
            p.mr.sharedMaterial = material;
            p.t.position = position;
            p.t.rotation = rotation;
            p.t.localScale = scale;
            p.baseScale = scale;

            var b = mesh.bounds;
            p.bc.center = b.center;
            p.bc.size = Vector3.Max(b.size, Vector3.one * 0.02f);
            p.bc.enabled = true;

            p.rb.isKinematic = false;
            p.rb.velocity = velocity;
            p.rb.angularVelocity = angular;

            p.born = Time.time;
            p.settle = 0f;
            p.life = life > 0f ? life : lifetime;
            p.dying = false;
            p.busy = true;

            p.go.SetActive(true);
            p.rb.WakeUp();
        }

        Piece GetFree()
        {
            for (int i = 0; i < _pieces.Length; i++)
            {
                int idx = (_cursor + i) % _pieces.Length;
                if (!_pieces[idx].busy)
                {
                    _cursor = (idx + 1) % _pieces.Length;
                    return _pieces[idx];
                }
            }
            var oldest = _pieces[_cursor];
            _cursor = (_cursor + 1) % _pieces.Length;
            return oldest;
        }

        void Update()
        {
            float now = Time.time;
            for (int i = 0; i < _pieces.Length; i++)
            {
                var p = _pieces[i];
                if (!p.busy) continue;

                if (p.dying)
                {
                    float k = Mathf.Clamp01(1f - (now - p.dieAt) / Mathf.Max(0.01f, despawnTime));
                    p.t.localScale = p.baseScale * k;
                    if (k <= 0.01f)
                    {
                        p.busy = false;
                        p.go.SetActive(false);
                    }
                    continue;
                }

                if (!p.rb.isKinematic)
                {
                    if (p.rb.velocity.sqrMagnitude < settleSpeed * settleSpeed) p.settle += Time.deltaTime;
                    else p.settle = 0f;
                    if (p.settle >= settleTime) p.rb.isKinematic = true;
                }

                if (now - p.born >= p.life)
                {
                    p.dying = true;
                    p.dieAt = now;
                    p.rb.isKinematic = true;
                    p.bc.enabled = false;
                }
            }
        }
    }
}
