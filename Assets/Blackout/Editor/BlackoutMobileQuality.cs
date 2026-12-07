using UnityEngine;
using UnityEditor;

// BLACKOUT - mobile quality presets for the Built-in Render Pipeline.
// Menu: BLACKOUT / 4. Apply Mobile Quality (Low) | (Mid) | (High)
// These set the CURRENT quality level. Switch the level in Project Settings > Quality first.
public static class BlackoutMobileQuality
{
    [MenuItem("BLACKOUT/4. Apply Mobile Quality (Low)", false, 10)]
    public static void Low() { Apply(0); }

    [MenuItem("BLACKOUT/4. Apply Mobile Quality (Mid)", false, 11)]
    public static void Mid() { Apply(1); }

    [MenuItem("BLACKOUT/4. Apply Mobile Quality (High)", false, 12)]
    public static void High() { Apply(2); }

    static void Apply(int tier)
    {
        // tier: 0 = Low, 1 = Mid, 2 = High
        QualitySettings.pixelLightCount = tier == 0 ? 1 : 2;      // real-time lights per object
        QualitySettings.shadows = tier == 0 ? ShadowQuality.HardOnly : ShadowQuality.All;
        QualitySettings.shadowResolution = tier == 0 ? ShadowResolution.Low : ShadowResolution.Medium;
        QualitySettings.shadowDistance = tier == 0 ? 18f : 25f;
        QualitySettings.shadowCascades = 1;
        QualitySettings.shadowProjection = ShadowProjection.StableFit;
        QualitySettings.antiAliasing = 0;                          // FXAA comes from the PostFX layer
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
        QualitySettings.textureQuality = tier == 0 ? 1 : 0;        // 1 = half resolution
        QualitySettings.vSyncCount = 0;
        QualitySettings.skinWeights = SkinWeights.TwoBones;
        QualitySettings.softParticles = false;
        QualitySettings.softVegetation = false;
        QualitySettings.realtimeReflectionProbes = false;
        QualitySettings.billboardsFaceCameraPosition = false;
        QualitySettings.lodBias = tier == 0 ? 0.6f : (tier == 1 ? 1.0f : 1.3f);
        QualitySettings.maximumLODLevel = tier == 0 ? 1 : 0;
        QualitySettings.particleRaycastBudget = 64;
        QualitySettings.asyncUploadTimeSlice = 2;
        QualitySettings.asyncUploadBufferSize = 4;

        Debug.Log("[BLACKOUT] Applied mobile quality tier " + tier + " (0=Low,1=Mid,2=High) to the current quality level.");
    }
}
