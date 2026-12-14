using UnityEngine;
using Blackout.Atmosphere;
using Blackout.Vfx;

// ============================================================ ATMOSPHERE -> WEATHER
// The atmosphere preset already carries how much rain, dust and ember the chapter wants, so the two
// graphics drops are joined here and nowhere else: one preset, one switch, and the weather follows it.
// Nothing runs while BlackoutAtmosphere.Enabled is false, which it is until the sky question is
// settled: this game's own sky (FpsGame.Sky) already writes the ambient, the fog and the skybox per
// map, and a preset on top of it would be a second writer on the same RenderSettings.
static class BlackoutEnvGlue
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        BlackoutAtmosphere.OnPresetApplied += Push;
        // a preset that was applied before this hook existed still reaches the weather
        if (BlackoutAtmosphere.Instance != null) Push(BlackoutAtmosphere.Instance.Current);
    }

    static void Push(SkyPreset p)
    {
        BlackoutVfx.SetRain(p.rain);
        BlackoutVfx.SetDustMotes(p.dust);
        BlackoutVfx.SetEmbers(p.embers);
        Debug.Log("ATMOS weather rain " + p.rain.ToString("F2") + " dust " + p.dust.ToString("F2")
                  + " embers " + p.embers.ToString("F2"));
    }
}
