// BLACKOUT - wet asphalt without reflections.
// Swaps the road material for the wet variant: darker albedo, smoothness pushed
// up so the street lamps throw a tight specular streak. No planar / SSR, no
// reflection probes, no extra draw calls.
using System.Collections.Generic;
using UnityEngine;

namespace Blackout.Night
{
    public class BlackoutWetGround : MonoBehaviour
    {
        public static readonly List<BlackoutWetGround> All = new List<BlackoutWetGround>();

        public Renderer target;
        public bool pavers = true;
        [Range(0f, 1f)] public float wetness = 1f;

        Material _dry;
        bool _captured;

        void Awake()
        {
            Capture();
            SetWet(wetness);
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Capture()
        {
            if (_captured) return;
            _captured = true;
            if (target == null) target = GetComponent<Renderer>();
            if (target != null) _dry = target.sharedMaterial;
        }

        public void SetWet(float w)
        {
            wetness = Mathf.Clamp01(w);
            Capture();
            if (target == null) return;
            if (wetness > 0.02f) target.sharedMaterial = pavers ? BlackoutNightMaterials.WetPavers : BlackoutNightMaterials.WetConcrete;
            else if (_dry != null) target.sharedMaterial = _dry;
        }

        public static void SetWetAll(float w)
        {
            for (int i = 0; i < All.Count; i++) if (All[i] != null) All[i].SetWet(w);
        }
    }
}
