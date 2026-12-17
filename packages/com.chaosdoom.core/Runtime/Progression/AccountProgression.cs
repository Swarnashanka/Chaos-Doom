#nullable enable
using System;

namespace ChaosDoom.Core.Progression
{
    /// <summary>Snapshot of account level progress for a total XP value.</summary>
    public readonly struct AccountProgress
    {
        public int Level { get; }
        public long XpIntoLevel { get; }
        public long XpForNextLevel { get; }

        public bool IsMaxLevel => Level >= AccountProgression.MaxLevel && XpForNextLevel == 0;
        public float LevelProgress01 => XpForNextLevel <= 0 ? 1f : (float)XpIntoLevel / XpForNextLevel;

        public AccountProgress(int level, long xpIntoLevel, long xpForNextLevel)
        {
            Level = level;
            XpIntoLevel = xpIntoLevel;
            XpForNextLevel = xpForNextLevel;
        }

        public override string ToString() =>
            IsMaxLevel ? $"Level {Level} (max)" : $"Level {Level} ({XpIntoLevel}/{XpForNextLevel} XP)";
    }

    /// <summary>
    /// Account level curve. XP_to_next(L) = 200 + 30 * (L - 1), levels 1–100.
    /// Total XP to level 100 = 165,330.
    /// </summary>
    public static class AccountProgression
    {
        public const int MaxLevel = 100;
        public const int BaseXp = 200;
        public const int XpPerLevel = 30;

        public static int XpToNext(int level)
        {
            if (level < 1) throw new ArgumentOutOfRangeException(nameof(level));
            if (level >= MaxLevel) return 0;
            return BaseXp + XpPerLevel * (level - 1);
        }

        /// <summary>Total XP required to reach <paramref name="level"/> from level 1.</summary>
        public static long TotalXpToReach(int level)
        {
            if (level < 1) throw new ArgumentOutOfRangeException(nameof(level));
            long total = 0;
            int capped = Math.Min(level, MaxLevel);
            for (int current = 1; current < capped; current++)
            {
                total += XpToNext(current);
            }

            return total;
        }

        public static AccountProgress FromTotalXp(long totalXp)
        {
            if (totalXp < 0) throw new ArgumentOutOfRangeException(nameof(totalXp));

            long remaining = totalXp;
            int level = 1;

            while (level < MaxLevel)
            {
                int need = XpToNext(level);
                if (remaining < need) break;
                remaining -= need;
                level++;
            }

            if (level >= MaxLevel)
            {
                return new AccountProgress(MaxLevel, 0, 0);
            }

            return new AccountProgress(level, remaining, XpToNext(level));
        }
    }

    /// <summary>Hero and weapon mastery share the same 1–20 shape with different costs.</summary>
    public static class MasteryProgression
    {
        public const int MaxLevel = 20;

        public static int HeroXpToNext(int level)
        {
            if (level < 1) throw new ArgumentOutOfRangeException(nameof(level));
            if (level >= MaxLevel) return 0;
            return 400 + 200 * (level - 1);
        }

        public static int WeaponXpToNext(int level)
        {
            if (level < 1) throw new ArgumentOutOfRangeException(nameof(level));
            if (level >= MaxLevel) return 0;
            return 500 + 250 * (level - 1);
        }

        /// <summary>Hero XP to reach level 20 = 41,800.</summary>
        public static long HeroTotalToMax() => SumToMax(HeroXpToNext);

        /// <summary>Weapon XP to reach level 20 = 52,250.</summary>
        public static long WeaponTotalToMax() => SumToMax(WeaponXpToNext);

        private static long SumToMax(Func<int, int> xpToNext)
        {
            long total = 0;
            for (int level = 1; level < MaxLevel; level++)
            {
                total += xpToNext(level);
            }

            return total;
        }
    }

    /// <summary>Snapshot of Chaos Pass progress.</summary>
    public readonly struct ChaosPassProgress
    {
        public int Tier { get; }
        public long XpIntoCurrentTier { get; }
        public long XpIntoPass { get; }

        public bool IsComplete => Tier >= ChaosPass.TierCount;
        public int TiersRemaining => IsComplete ? 0 : ChaosPass.TierCount - Tier;
        public float TierProgress01 => IsComplete ? 1f : (float)XpIntoCurrentTier / ChaosPass.XpPerTier;

        public ChaosPassProgress(int tier, long xpIntoCurrentTier, long xpIntoPass)
        {
            Tier = tier;
            XpIntoCurrentTier = xpIntoCurrentTier;
            XpIntoPass = xpIntoPass;
        }
    }

    /// <summary>Chaos Pass: 50 tiers, 2,500 XP per tier, 125,000 XP total.</summary>
    public static class ChaosPass
    {
        public const int TierCount = 50;
        public const int XpPerTier = 2500;
        public const long TotalXp = (long)TierCount * XpPerTier;

        public static ChaosPassProgress FromXp(long xp)
        {
            if (xp < 0) throw new ArgumentOutOfRangeException(nameof(xp));

            long clamped = Math.Min(xp, TotalXp);
            int tier = (int)(clamped / XpPerTier);
            long intoTier = clamped - (long)tier * XpPerTier;

            if (tier >= TierCount)
            {
                return new ChaosPassProgress(TierCount, 0, TotalXp);
            }

            return new ChaosPassProgress(tier, intoTier, clamped);
        }

        public static int TiersFromXp(long xp)
        {
            if (xp < 0) throw new ArgumentOutOfRangeException(nameof(xp));
            return (int)Math.Min(TierCount, xp / XpPerTier);
        }

        public static long XpForNextTier(long xp)
        {
            if (xp < 0) throw new ArgumentOutOfRangeException(nameof(xp));
            if (xp >= TotalXp) return 0;
            return ((xp / XpPerTier) + 1) * XpPerTier - xp;
        }
    }
}
