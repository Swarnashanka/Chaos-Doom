#nullable enable
using System;

namespace ChaosDoom.Core.Simulation
{
    /// <summary>
    /// Offline bot skill tiers. Every tier uses the same deterministic rules and
    /// only changes aim error, cadence and engagement ranges, so matches stay
    /// reproducible from the seed and input log.
    /// </summary>
    public enum BotDifficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2
    }

    /// <summary>
    /// Immutable tuning for one <see cref="BotDifficulty"/>. Exposed so tools and
    /// tests can explain difficulty differences without inspecting inputs.
    /// </summary>
    public readonly struct BotProfile
    {
        public BotDifficulty Difficulty { get; }
        public float AimWobbleDegrees { get; }
        public int BurstPeriodTicks { get; }
        public int BurstActiveTicks { get; }
        public int RepositionWindowTicks { get; }
        public float PreferredRangeFactor { get; }
        public float MoveScale { get; }
        public float StrafeScale { get; }
        public int Ability1PeriodTicks { get; }
        public int Ability2PeriodTicks { get; }
        public int UltimatePeriodTicks { get; }
        public float AbilityRange { get; }
        public float PickupRange { get; }
        public float HealthPickupRange { get; }

        private BotProfile(
            BotDifficulty difficulty,
            float aimWobbleDegrees,
            int burstPeriodTicks,
            int burstActiveTicks,
            int repositionWindowTicks,
            float preferredRangeFactor,
            float moveScale,
            float strafeScale,
            int ability1PeriodTicks,
            int ability2PeriodTicks,
            int ultimatePeriodTicks,
            float abilityRange,
            float pickupRange,
            float healthPickupRange)
        {
            Difficulty = difficulty;
            AimWobbleDegrees = aimWobbleDegrees;
            BurstPeriodTicks = burstPeriodTicks;
            BurstActiveTicks = burstActiveTicks;
            RepositionWindowTicks = repositionWindowTicks;
            PreferredRangeFactor = preferredRangeFactor;
            MoveScale = moveScale;
            StrafeScale = strafeScale;
            Ability1PeriodTicks = ability1PeriodTicks;
            Ability2PeriodTicks = ability2PeriodTicks;
            UltimatePeriodTicks = ultimatePeriodTicks;
            AbilityRange = abilityRange;
            PickupRange = pickupRange;
            HealthPickupRange = healthPickupRange;
        }

        public static BotProfile For(BotDifficulty difficulty)
        {
            return difficulty switch
            {
                BotDifficulty.Easy => new BotProfile(
                    BotDifficulty.Easy,
                    aimWobbleDegrees: 5.0f,
                    burstPeriodTicks: 56,
                    burstActiveTicks: 16,
                    repositionWindowTicks: 36,
                    preferredRangeFactor: 0.6f,
                    moveScale: 0.95f,
                    strafeScale: 0.9f,
                    ability1PeriodTicks: 85,
                    ability2PeriodTicks: 120,
                    ultimatePeriodTicks: 100,
                    abilityRange: 21f,
                    pickupRange: 14f,
                    healthPickupRange: 22f),
                BotDifficulty.Hard => new BotProfile(
                    BotDifficulty.Hard,
                    aimWobbleDegrees: 2.5f,
                    burstPeriodTicks: 58,
                    burstActiveTicks: 15,
                    repositionWindowTicks: 26,
                    preferredRangeFactor: 0.52f,
                    moveScale: 1f,
                    strafeScale: 1.05f,
                    ability1PeriodTicks: 70,
                    ability2PeriodTicks: 100,
                    ultimatePeriodTicks: 82,
                    abilityRange: 24f,
                    pickupRange: 18f,
                    healthPickupRange: 24f),
                _ => new BotProfile(
                    BotDifficulty.Normal,
                    aimWobbleDegrees: 3.0f,
                    burstPeriodTicks: 60,
                    burstActiveTicks: 14,
                    repositionWindowTicks: 30,
                    preferredRangeFactor: 0.55f,
                    moveScale: 1f,
                    strafeScale: 1f,
                    ability1PeriodTicks: 75,
                    ability2PeriodTicks: 110,
                    ultimatePeriodTicks: 90,
                    abilityRange: 22f,
                    pickupRange: 16f,
                    healthPickupRange: 22f)
            };
        }

        public string DisplayName => Difficulty switch
        {
            BotDifficulty.Easy => "EASY",
            BotDifficulty.Hard => "HARD",
            _ => "NORMAL"
        };

        public string Describe => Difficulty switch
        {
            BotDifficulty.Easy =>
                "Slower reactions, wider aim spread and fewer shots. Good for learning the arena.",
            BotDifficulty.Hard =>
                "Faster bursts, tighter aim and quicker ability use. Best for practiced players.",
            _ =>
                "Balanced aim, ability cadence and movement. The default solo experience."
        };

        public static bool TryParseId(int value, out BotDifficulty difficulty)
        {
            if (value < (int)BotDifficulty.Easy || value > (int)BotDifficulty.Hard)
            {
                difficulty = BotDifficulty.Normal;
                return false;
            }

            difficulty = (BotDifficulty)value;
            return true;
        }

        public static BotDifficulty Clamp(int value)
        {
            if (value < (int)BotDifficulty.Easy) return BotDifficulty.Easy;
            if (value > (int)BotDifficulty.Hard) return BotDifficulty.Hard;
            return (BotDifficulty)value;
        }
    }
}
