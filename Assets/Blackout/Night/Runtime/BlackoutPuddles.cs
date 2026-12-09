// BLACKOUT - puddles left by a short rain.
// Fixed number of flat quads with the puddle material: no reflections inside
// them, only the lamp specular. They fade out after the rain, so nothing piles up.
using System.Collections.Generic;
using UnityEngine;

namespace Blackout.Night
{
    public class BlackoutPuddles : MonoBehaviour
    {
        public Transform follow;
        public float radius = 14f;
        public Vector2 sizeRange = new Vector2(0.9f, 3.2f);

        readonly List<Transform> _puddles = new List<Transform>();
        readonly List<MeshRenderer> _rends = new List<MeshRenderer>();
        readonly List<MaterialPropertyBlock> _blocks = new List<MaterialPropertyBlock>();

        public void Spawn()
        {
            Clear();
            int n = BlackoutNightSettings.PuddleBudget;
            Vector3 at = follow != null ? follow.position : transform.position;
            Material mat = BlackoutNightMaterials.Puddle;

            for (int i = 0; i < n; i++)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "Puddle_" + i;
                Collider c = go.GetComponent<Collider>();
                if (c != null) Destroy(c);
                go.transform.SetParent(transform, false);

                Vector2 p = Random.insideUnitCircle * radius;
                float s = Random.Range(sizeRange.x, sizeRange.y);
                go.transform.position = new Vector3(at.x + p.x, GroundY(at) + 0.012f, at.z + p.y);
                go.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
                go.transform.localScale = new Vector3(s, s * Random.Range(0.55f, 1.1f), 1f);

                MeshRenderer r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

                MaterialPropertyBlock b = new MaterialPropertyBlock();
                b.SetColor("_Color", new Color(1f, 1f, 1f, 0f));
                r.SetPropertyBlock(b);

                _puddles.Add(go.transform);
                _rends.Add(r);
                _blocks.Add(b);
            }
        }

        float GroundY(Vector3 at)
        {
            RaycastHit hit;
            if (Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out hit, 12f)) return hit.point.y;
            return 0f;
        }

        public void SetAlpha(float a)
        {
            float alpha = Mathf.Clamp01(a);
            for (int i = 0; i < _rends.Count; i++)
            {
                if (_rends[i] == null) continue;
                _blocks[i].SetColor("_Color", new Color(1f, 1f, 1f, alpha));
                _rends[i].SetPropertyBlock(_blocks[i]);
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _puddles.Count; i++)
                if (_puddles[i] != null) Destroy(_puddles[i].gameObject);
            _puddles.Clear();
            _rends.Clear();
            _blocks.Clear();
        }
    }
}
