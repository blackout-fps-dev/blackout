// BLACKOUT - night look budget per quality tier. One place to change numbers.
// Same tier enum style as BlackoutDestructionSettings so the map builder can set both.
namespace Blackout.Night
{
    public enum NightTier { Low = 0, Medium = 1, High = 2 }

    public static class BlackoutNightSettings
    {
        public static NightTier Tier = NightTier.Medium;

        // ---- two-temperature lighting
        // real lamps = actual Light components, pooled and reassigned to the nearest
        // anchors. This is the only item that costs per-pixel work.
        public static int RealLampBudget
        {
            get
            {
                switch (Tier) { case NightTier.Low: return 4; case NightTier.High: return 12; default: return 8; }
            }
        }

        // pixel light cap handed to QualitySettings. Anything above this is vertex-lit.
        public static int PixelLightCap
        {
            get
            {
                switch (Tier) { case NightTier.Low: return 4; case NightTier.High: return 8; default: return 6; }
            }
        }

        // emissive window / shop quads. Baked into 2 combined meshes, no lights.
        public static int WindowGlowBudget
        {
            get
            {
                switch (Tier) { case NightTier.Low: return 24; case NightTier.High: return 96; default: return 48; }
            }
        }

        // ---- wet ground
        public static float WetSmoothnessBoost
        {
            get
            {
                switch (Tier) { case NightTier.Low: return 0.75f; case NightTier.High: return 1.0f; default: return 0.9f; }
            }
        }

        public static int PuddleBudget
        {
            get
            {
                switch (Tier) { case NightTier.Low: return 6; case NightTier.High: return 28; default: return 14; }
            }
        }

        // ---- bloom (values are deliberately conservative: glow must not hurt aiming)
        public static float BloomIntensity
        {
            get
            {
                switch (Tier) { case NightTier.Low: return 0.40f; case NightTier.High: return 0.75f; default: return 0.55f; }
            }
        }

        public static float BloomThreshold
        {
            get
            {
                switch (Tier) { case NightTier.Low: return 1.00f; case NightTier.High: return 0.80f; default: return 0.90f; }
            }
        }

        // 3 / 4 / 5 blur levels. Fewer levels = cheaper and tighter glow.
        public static int BloomDiffusion
        {
            get
            {
                switch (Tier) { case NightTier.Low: return 3; case NightTier.High: return 5; default: return 4; }
            }
        }

        // ---- sea fog (one full screen pass, cost independent of city size)
        public static float SeaFogDensity
        {
            get
            {
                switch (Tier) { case NightTier.Low: return 0.40f; case NightTier.High: return 0.75f; default: return 0.55f; }
            }
        }

        public static float SeaFogHeight
        {
            get
            {
                switch (Tier) { case NightTier.Low: return 4.0f; case NightTier.High: return 8.0f; default: return 6.0f; }
            }
        }

        // ---- rain / puddles
        public static int RainParticleRate
        {
            get
            {
                switch (Tier) { case NightTier.Low: return 220; case NightTier.High: return 900; default: return 500; }
            }
        }

        // ---- sea. Low tier goes to a still surface: if the scrolling water ever
        // costs more than a fraction of a millisecond on the low tier, set
        // WaterMode to Still for every tier and the corniche loses only the motion.
        public static WaterMode WaterMode
        {
            get { return Tier == NightTier.Low ? WaterMode.Still : WaterMode.Scroll; }
        }

        public static float WaterSmoothness
        {
            get
            {
                switch (Tier) { case NightTier.Low: return 0.78f; case NightTier.High: return 0.90f; default: return 0.86f; }
            }
        }

        public static bool RainEnabled { get { return Tier != NightTier.Low; } }
        public static bool BreezeEnabled { get { return true; } }
    }
}
