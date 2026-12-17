#nullable enable
using System;
using System.Collections.Generic;

namespace ChaosDoom.Core.Progression
{
    public enum RankTier
    {
        Bronze = 0,
        Silver = 1,
        Gold = 2,
        Platinum = 3,
        Diamond = 4,
        Chaos = 5,
        Doom = 6
    }

    /// <summary>
    /// Ranked math: Elo-style MMR, tier/division mapping, season soft reset,
    /// and team rating. Mirrors docs/06 and docs/10.
    /// </summary>
    public static class Ranked
    {
        public const int SeasonFloorMmr = 1000;
        public const float SeasonSoftResetFactor = 0.65f;

        public static RankTier TierFromMmr(int mmr) => mmr switch
        {
            < 800 => RankTier.Bronze,
            < 1400 => RankTier.Silver,
            < 2000 => RankTier.Gold,
            < 2600 => RankTier.Platinum,
            < 3200 => RankTier.Diamond,
            < 3700 => RankTier.Chaos,
            _ => RankTier.Doom
        };

        /// <summary>Half-open MMR range [min, maxExclusive) for a tier.</summary>
        public static (int Min, int MaxExclusive) MmrRange(RankTier tier) => tier switch
        {
            RankTier.Bronze => (0, 800),
            RankTier.Silver => (800, 1400),
            RankTier.Gold => (1400, 2000),
            RankTier.Platinum => (2000, 2600),
            RankTier.Diamond => (2600, 3200),
            RankTier.Chaos => (3200, 3700),
            RankTier.Doom => (3700, int.MaxValue),
            _ => throw new ArgumentOutOfRangeException(nameof(tier))
        };

        /// <summary>Division 3 (entry) up to 1 (top). Doom has no divisions and returns 0.</summary>
        public static int DivisionFromMmr(int mmr)
        {
            RankTier tier = TierFromMmr(mmr);
            if (tier == RankTier.Doom) return 0;

            (int min, int maxExclusive) = MmrRange(tier);
            int width = maxExclusive - min;
            int band = Math.Max(1, width / 3);
            int index = (mmr - min) / band;
            if (index > 2) index = 2;
            if (index < 0) index = 0;
            return 3 - index;
        }

        /// <summary>Standard Elo expectation for the player.</summary>
        public static float ExpectedScore(int playerMmr, int opponentMmr)
        {
            return 1f / (1f + MathF.Pow(10f, (opponentMmr - playerMmr) / 400f));
        }

        public static int KFactor(int rankedMatchesPlayed, RankTier tier)
        {
            if (rankedMatchesPlayed < 0) throw new ArgumentOutOfRangeException(nameof(rankedMatchesPlayed));
            if (rankedMatchesPlayed < 20) return 32;
            return tier >= RankTier.Diamond ? 16 : 24;
        }

        /// <summary>MMR change for a single result. Actual score is 1 (win), 0.5 (draw), 0 (loss).</summary>
        public static int RatingDelta(int playerMmr, int opponentMmr, float actualScore, int kFactor)
        {
            if (actualScore < 0f || actualScore > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(actualScore), "must be between 0 and 1");
            }

            if (kFactor <= 0) throw new ArgumentOutOfRangeException(nameof(kFactor));

            float expected = ExpectedScore(playerMmr, opponentMmr);
            return (int)MathF.Round(kFactor * (actualScore - expected));
        }

        /// <summary>Convenience helper that selects K, applies the result, and floors at 0.</summary>
        public static int ApplyMatchResult(
            int playerMmr,
            int opponentMmr,
            bool won,
            int rankedMatchesPlayed,
            out int delta)
        {
            RankTier tier = TierFromMmr(playerMmr);
            int k = KFactor(rankedMatchesPlayed, tier);
            delta = RatingDelta(playerMmr, opponentMmr, won ? 1f : 0f, k);
            return Math.Max(0, playerMmr + delta);
        }

        /// <summary>Season soft reset: 1000 + (old - 1000) * 0.65.</summary>
        public static int SeasonReset(int mmr)
        {
            return (int)MathF.Round(SeasonFloorMmr + (mmr - SeasonFloorMmr) * SeasonSoftResetFactor);
        }

        /// <summary>Team rating: 60% highest player + 40% team average.</summary>
        public static int TeamRating(IReadOnlyList<int> ratings)
        {
            if (ratings == null) throw new ArgumentNullException(nameof(ratings));
            if (ratings.Count == 0) throw new ArgumentException("at least one rating is required", nameof(ratings));

            int highest = int.MinValue;
            long sum = 0;
            for (int i = 0; i < ratings.Count; i++)
            {
                int rating = ratings[i];
                if (rating > highest) highest = rating;
                sum += rating;
            }

            double average = (double)sum / ratings.Count;
            return (int)Math.Round(highest * 0.6d + average * 0.4d);
        }
    }
}
