#nullable enable
using System;
using ChaosDoom.Core.Numerics;

namespace ChaosDoom.Core.Matchmaking
{
    /// <summary>
    /// Match quality score from docs/08. Higher is better; accept at 0.65.
    /// Teams are matched only if the score clears the threshold.
    /// </summary>
    public static class MatchQuality
    {
        public const float AcceptThreshold = 0.65f;
        public const float MmrDifferenceDivisor = 400f;
        public const float LatencyDivisor = 400f;
        public const float PartySpreadDivisor = 800f;

        public static float Score(
            float averageMmrDifference,
            float maxLatencyMs,
            float partyMmrSpread,
            float waitTimePenalty = 0f)
        {
            if (averageMmrDifference < 0f) throw new ArgumentOutOfRangeException(nameof(averageMmrDifference));
            if (maxLatencyMs < 0f) throw new ArgumentOutOfRangeException(nameof(maxLatencyMs));
            if (partyMmrSpread < 0f) throw new ArgumentOutOfRangeException(nameof(partyMmrSpread));
            if (waitTimePenalty < 0f) throw new ArgumentOutOfRangeException(nameof(waitTimePenalty));

            return 1f
                - averageMmrDifference / MmrDifferenceDivisor
                - maxLatencyMs / LatencyDivisor
                - partyMmrSpread / PartySpreadDivisor
                - waitTimePenalty;
        }

        public static bool IsAcceptable(
            float averageMmrDifference,
            float maxLatencyMs,
            float partyMmrSpread,
            float waitTimePenalty = 0f)
        {
            return Score(averageMmrDifference, maxLatencyMs, partyMmrSpread, waitTimePenalty) >= AcceptThreshold;
        }

        /// <summary>Skill window expands with wait time: +50 MMR every 5 s, capped at 400.</summary>
        public static int ExpandedSkillWindow(float waitSeconds, int baseWindow = 100, int expansionPerStep = 50, float stepSeconds = 5f, int maxWindow = 400)
        {
            if (waitSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(waitSeconds));
            if (baseWindow < 0) throw new ArgumentOutOfRangeException(nameof(baseWindow));
            if (expansionPerStep < 0) throw new ArgumentOutOfRangeException(nameof(expansionPerStep));
            if (stepSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(stepSeconds));
            if (maxWindow < baseWindow) throw new ArgumentOutOfRangeException(nameof(maxWindow));

            int steps = (int)MathF.Floor(waitSeconds / stepSeconds);
            return (int)GameMath.Clamp(baseWindow + steps * expansionPerStep, baseWindow, maxWindow);
        }
    }
}
