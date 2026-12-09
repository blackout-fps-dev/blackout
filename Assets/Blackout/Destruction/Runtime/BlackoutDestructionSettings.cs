// BLACKOUT - one place for the destruction budget per quality tier.
// 12 / 24 / 48 live shards, 48 / 96 / 144 live decals. Six shards per broken object,
// so tier 1 keeps 2 objects broken at once, tier 2 four, tier 3 eight.
namespace Blackout.Destruction
{
    public enum DestructionTier { Low = 0, Medium = 1, High = 2 }

    public static class BlackoutDestructionSettings
    {
        public static DestructionTier Tier = DestructionTier.Medium;

        public static int ShardBudget
        {
            get
            {
                switch (Tier)
                {
                    case DestructionTier.Low: return 12;
                    case DestructionTier.High: return 48;
                    default: return 24;
                }
            }
        }

        public static int DecalBudget
        {
            get
            {
                switch (Tier)
                {
                    case DestructionTier.Low: return 48;
                    case DestructionTier.High: return 144;
                    default: return 96;
                }
            }
        }
    }
}
