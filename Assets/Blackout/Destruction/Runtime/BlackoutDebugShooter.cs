// BLACKOUT - test only: click to shoot, so the destruction can be checked without the weapon code.
// Remove or disable it in the real scene.
using UnityEngine;

namespace Blackout.Destruction
{
    public class BlackoutDebugShooter : MonoBehaviour
    {
        public float damage = 25f;
        public float impulse = 3f;
        public float shotsPerSecond = 8f;
        public float range = 120f;
        public Camera viewCamera;

        float _next;

        void Update()
        {
            if (!Input.GetMouseButton(0)) return;
            if (Time.time < _next) return;
            _next = Time.time + 1f / Mathf.Max(0.1f, shotsPerSecond);

            var cam = viewCamera != null ? viewCamera : Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            RaycastHit hit;
            if (Physics.Raycast(ray, out hit, range))
                BlackoutDamage.Apply(hit, damage, impulse, gameObject);
        }
    }
}
