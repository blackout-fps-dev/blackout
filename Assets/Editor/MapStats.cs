using UnityEngine;

// Every map already prints its own cost when it is built - "LEVEL CORNICHE: spawns= waypoints= rects=
// drawgroups= verts= tris= colliders= lights=" - but that line is written at runtime, on the phone, into
// logcat, so a build log never contains it and nobody can compare two maps without a device in hand.
//
// This builds each map once inside the editor, on the build machine, so the same numbers land in the CI
// log where they can be read next to the apk they belong to. Nothing here changes the game: the map is
// built, its numbers are logged by MapKit.End, and the whole thing is thrown away again. A map that
// throws is reported and skipped, never allowed to fail the build.
public static class MapStats
{
    public static void Dump()
    {
        int ok = 0, failed = 0;
        float t0 = Time.realtimeSinceStartup;
        for (int i = 0; i < Maps.All.Length; i++)
        {
            var info = Maps.All[i];
            GameObject go = null;
            float t1 = Time.realtimeSinceStartup;
            try
            {
                go = info.build();
                float ms = (Time.realtimeSinceStartup - t1) * 1000f;
                var b = info.walkable();
                Debug.Log("MAPSTAT " + info.name + " index=" + i + " build_ms=" + ms.ToString("F0")
                    + " start=" + info.start().x.ToString("F1") + "," + info.start().y.ToString("F1") + "," + info.start().z.ToString("F1")
                    + " yaw=" + info.yaw().ToString("F0") + " killY=" + info.killY.ToString("F1")
                    + " walkable=" + b.size.x.ToString("F0") + "x" + b.size.y.ToString("F0") + "x" + b.size.z.ToString("F0")
                    + " doors=" + MapKit.Doors.Count + " covers=" + MapKit.Covers.Count + " lamps=" + MapKit.Lamps.Count);
                ok++;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("MAPSTAT " + info.name + " index=" + i + " FAILED: " + e.GetType().Name + ": " + e.Message);
                failed++;
            }
            finally
            {
                if (go != null) UnityEngine.Object.DestroyImmediate(go);
            }
        }
        Debug.Log("MAPSTAT done maps=" + Maps.All.Length + " ok=" + ok + " failed=" + failed
            + " total_ms=" + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("F0"));
    }
}
