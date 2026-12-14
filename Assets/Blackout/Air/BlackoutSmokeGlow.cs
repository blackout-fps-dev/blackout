// BLACKOUT - smoke lit from inside by the nearest fire.
// Feeds the Blackout/SmokeLit particle shader with one fire position per frame.
// Cost: effectively free (a few ALU in the particle shader, no extra draw calls).
using UnityEngine;

namespace Blackout.Air
{
    public sealed class BlackoutSmokeGlow : MonoBehaviour
    {
        public Transform[] fires;
        public Color fireColor = new Color(1f, 0.45f, 0.12f, 1f);
        public float range = 6f;

        static readonly int FirePosId = Shader.PropertyToID("_FirePos");
        static readonly int FireColorId = Shader.PropertyToID("_FireColor");
        static readonly int FireRangeId = Shader.PropertyToID("_FireRange");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (cam.GetComponent<BlackoutSmokeGlow>() == null)
                cam.gameObject.AddComponent<BlackoutSmokeGlow>();
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;

            Transform best = null;
            float bestD = float.MaxValue;
            if (fires != null)
            {
                for (int i = 0; i < fires.Length; i++)
                {
                    if (fires[i] == null) continue;
                    float d = (fires[i].position - cam.transform.position).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = fires[i]; }
                }
            }

            if (best == null)
            {
                Shader.SetGlobalVector(FirePosId, new Vector4(0f, -1000f, 0f, 0f));
                Shader.SetGlobalVector(FireColorId, Vector4.zero);
            }
            else
            {
                Shader.SetGlobalVector(FirePosId, best.position);
                Shader.SetGlobalVector(FireColorId, fireColor);
            }
            Shader.SetGlobalFloat(FireRangeId, range);
        }
    }
}
