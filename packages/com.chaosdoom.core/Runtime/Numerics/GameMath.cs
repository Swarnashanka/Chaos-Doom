#nullable enable
using System;

namespace ChaosDoom.Core.Numerics
{
    /// <summary>
    /// Small, allocation-free math helpers shared by client and server.
    /// Kept independent of UnityEngine so the same rules run headless.
    /// </summary>
    public static class GameMath
    {
        public static float Clamp(float value, float min, float max)
        {
            if (min > max)
            {
                throw new ArgumentException("min must be <= max", nameof(min));
            }

            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static float Clamp01(float value) => Clamp(value, 0f, 1f);

        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);

        public static float InverseLerp(float a, float b, float value)
        {
            float delta = b - a;
            return MathF.Abs(delta) < 1e-6f ? 0f : Clamp01((value - a) / delta);
        }

        public static float Remap(float value, float inMin, float inMax, float outMin, float outMax)
            => Lerp(outMin, outMax, InverseLerp(inMin, inMax, value));

        public static float MoveTowards(float current, float target, float maxDelta)
        {
            float delta = target - current;
            if (MathF.Abs(delta) <= maxDelta) return target;
            return current + MathF.Sign(delta) * maxDelta;
        }

        public static bool Approximately(float a, float b, float tolerance = 1e-4f)
            => MathF.Abs(a - b) <= tolerance;

        public static float PercentOf(float value, float percent) => value * (percent / 100f);
    }
}
