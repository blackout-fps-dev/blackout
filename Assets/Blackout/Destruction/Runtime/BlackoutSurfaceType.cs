// BLACKOUT - surface types used by bullet impacts and fracture.
using UnityEngine;

namespace Blackout.Destruction
{
    public enum SurfaceType { Concrete, Plaster, Brick, Metal, Wood, Tile, Glass, Sand, Default }

    /// Put this on any object that needs a specific impact look.
    /// Without it the type is guessed from the material name (the M_* materials follow that naming).
    [DisallowMultipleComponent]
    public class BlackoutSurface : MonoBehaviour
    {
        public SurfaceType surface = SurfaceType.Default;

        public static SurfaceType Resolve(Collider c)
        {
            if (!c) return SurfaceType.Default;
            var s = c.GetComponentInParent<BlackoutSurface>();
            if (s != null && s.surface != SurfaceType.Default) return s.surface;

            var r = c.GetComponent<Renderer>();
            if (r == null) r = c.GetComponentInChildren<Renderer>();
            if (r == null || r.sharedMaterial == null) return SurfaceType.Default;
            return FromMaterialName(r.sharedMaterial.name);
        }

        public static SurfaceType FromMaterialName(string name)
        {
            if (string.IsNullOrEmpty(name)) return SurfaceType.Default;
            name = name.ToLowerInvariant();
            if (name.Contains("glass")) return SurfaceType.Glass;
            if (name.Contains("tile") || name.Contains("ceramic")) return SurfaceType.Tile;
            if (name.Contains("brick")) return SurfaceType.Brick;
            if (name.Contains("concrete") || name.Contains("cement") || name.Contains("block")) return SurfaceType.Concrete;
            if (name.Contains("plaster") || name.Contains("paint")) return SurfaceType.Plaster;
            if (name.Contains("metal") || name.Contains("rust") || name.Contains("shutter")) return SurfaceType.Metal;
            if (name.Contains("wood") || name.Contains("plank") || name.Contains("plywood") || name.Contains("crate")) return SurfaceType.Wood;
            if (name.Contains("sand") || name.Contains("dirt")) return SurfaceType.Sand;
            return SurfaceType.Default;
        }
    }
}
