// BLACKOUT - one decal set per surface type.
using System;
using UnityEngine;

namespace Blackout.Destruction
{
    [Serializable]
    public class ImpactEntry
    {
        public SurfaceType surface = SurfaceType.Default;
        public Material[] decals;
        [Tooltip("World size of one decal in metres.")]
        public float size = 0.16f;
        public GameObject particles;
        public AudioClip clip;
    }

    [CreateAssetMenu(fileName = "ImpactSet", menuName = "Blackout/Impact Set")]
    public class BlackoutImpactSet : ScriptableObject
    {
        public ImpactEntry[] entries = new ImpactEntry[0];

        public ImpactEntry Find(SurfaceType s)
        {
            if (entries == null) return null;
            for (int i = 0; i < entries.Length; i++)
                if (entries[i] != null && entries[i].surface == s) return entries[i];
            for (int i = 0; i < entries.Length; i++)
                if (entries[i] != null && entries[i].surface == SurfaceType.Default) return entries[i];
            return null;
        }
    }
}
