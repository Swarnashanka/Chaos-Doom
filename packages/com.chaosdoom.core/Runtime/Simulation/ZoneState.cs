#nullable enable
using System;
using System.Collections.Generic;
using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Numerics;

namespace ChaosDoom.Core.Simulation
{
    /// <summary>
    /// A persistent, ground-anchored area effect created by an ability. The zone
    /// stores the caster's team so it can apply ally and enemy effects every
    /// pulse, independent of who is still alive. Zones are authoritative state:
    /// they tick with the simulation and are included in the state hash.
    /// </summary>
    public sealed class ZoneState
    {
        public int Id { get; }
        public int OwnerId { get; }
        public int Team { get; }
        public string SourceAbilityId { get; }
        public Vec3 Center { get; }
        public float Radius { get; }
        public float TotalDurationSeconds { get; }
        public float RemainingSeconds { get; internal set; }
        public float PulseIntervalSeconds { get; }
        public float SecondsUntilPulse { get; internal set; }
        public int PulseCount { get; internal set; }
        public IReadOnlyList<AbilityEffect> Effects { get; }

        /// <summary>
        /// Pulses the zone can apply in total, including the cast pulse. This
        /// keeps a 10 s / 1 s zone at 10 ticks of damage instead of 11.
        /// </summary>
        public int MaxPulses => Math.Max(1, (int)MathF.Round(TotalDurationSeconds / PulseIntervalSeconds));

        public bool Expired => RemainingSeconds <= 0f;

        internal ZoneState(
            int id,
            CombatantState owner,
            AbilitySpec spec,
            Vec3 center,
            float durationSeconds,
            float pulseIntervalSeconds)
        {
            if (owner is null) throw new ArgumentNullException(nameof(owner));
            if (spec is null) throw new ArgumentNullException(nameof(spec));
            if (durationSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(durationSeconds));
            if (pulseIntervalSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(pulseIntervalSeconds));

            Id = id;
            OwnerId = owner.Id;
            Team = owner.Team;
            SourceAbilityId = spec.Id;
            Center = center;
            Radius = spec.Radius;
            TotalDurationSeconds = durationSeconds;
            RemainingSeconds = durationSeconds;
            PulseIntervalSeconds = pulseIntervalSeconds;
            SecondsUntilPulse = pulseIntervalSeconds;
            Effects = spec.Effects;
        }

        /// <summary>
        /// Advances the zone. Returns how many pulses should be applied this tick
        /// (zero, one, or more after a long frame). The pulse at cast time is
        /// applied by <see cref="MatchSimulation"/> and is not counted here.
        /// </summary>
        internal int Tick(float deltaTime)
        {
            if (deltaTime < 0f) throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (deltaTime == 0f) return 0;

            RemainingSeconds -= deltaTime;
            SecondsUntilPulse -= deltaTime;

            if (RemainingSeconds <= 0f) return 0;

            int pulses = 0;
            while (SecondsUntilPulse <= 0f && pulses < 8 && PulseCount + pulses < MaxPulses)
            {
                pulses++;
                SecondsUntilPulse += PulseIntervalSeconds;
            }

            PulseCount += pulses;
            return pulses;
        }
    }
}
