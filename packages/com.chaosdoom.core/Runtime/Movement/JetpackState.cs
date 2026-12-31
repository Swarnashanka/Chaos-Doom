#nullable enable
using System;

namespace ChaosDoom.Core.Movement
{
    /// <summary>
    /// Jetpack fuel simulation. 100 fuel, 50/s thrust (two seconds of full
    /// burn, so nobody can stay airborne forever), ground regen after 0.8 s,
    /// air regen after 1.5 s. All values are constructor-injected so tuning can
    /// live in remote config.
    /// </summary>
    public sealed class JetpackState
    {
        public float Capacity { get; }
        public float Fuel { get; private set; }
        public float ConsumptionPerSecond { get; }
        public float GroundRegenPerSecond { get; }
        public float AirRegenPerSecond { get; }
        public float GroundRegenDelaySeconds { get; }
        public float AirRegenDelaySeconds { get; }
        public bool IsThrusting { get; private set; }
        public bool IsEmpty => Fuel <= 0f;
        public float NormalizedFuel => Capacity <= 0f ? 0f : Fuel / Capacity;

        /// <summary>Seconds since the last thrust tick; drives regen delay after snapshots.</summary>
        public float SecondsSinceThrust => _secondsSinceThrust;

        private float _secondsSinceThrust;

        public JetpackState(
            float capacity = 100f,
            float consumptionPerSecond = 50f,
            float groundRegenPerSecond = 14f,
            float airRegenPerSecond = 5f,
            float groundRegenDelaySeconds = 0.8f,
            float airRegenDelaySeconds = 1.5f,
            float startingFuel = -1f)
        {
            if (capacity <= 0f) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (consumptionPerSecond <= 0f) throw new ArgumentOutOfRangeException(nameof(consumptionPerSecond));
            if (groundRegenPerSecond < 0f) throw new ArgumentOutOfRangeException(nameof(groundRegenPerSecond));
            if (airRegenPerSecond < 0f) throw new ArgumentOutOfRangeException(nameof(airRegenPerSecond));
            if (groundRegenDelaySeconds < 0f) throw new ArgumentOutOfRangeException(nameof(groundRegenDelaySeconds));
            if (airRegenDelaySeconds < 0f) throw new ArgumentOutOfRangeException(nameof(airRegenDelaySeconds));

            Capacity = capacity;
            Fuel = startingFuel < 0f ? capacity : MathF.Min(startingFuel, capacity);
            ConsumptionPerSecond = consumptionPerSecond;
            GroundRegenPerSecond = groundRegenPerSecond;
            AirRegenPerSecond = airRegenPerSecond;
            GroundRegenDelaySeconds = groundRegenDelaySeconds;
            AirRegenDelaySeconds = airRegenDelaySeconds;
        }

        /// <summary>
        /// Advances one simulation tick. Returns true when thrust was applied.
        /// Thrust is only possible while fuel remains.
        /// </summary>
        public bool Tick(float deltaTime, bool thrustRequested, bool grounded)
        {
            if (deltaTime < 0f) throw new ArgumentOutOfRangeException(nameof(deltaTime));

            IsThrusting = false;

            if (thrustRequested && Fuel > 0f)
            {
                Fuel = MathF.Max(0f, Fuel - ConsumptionPerSecond * deltaTime);
                _secondsSinceThrust = 0f;
                IsThrusting = true;
                return true;
            }

            _secondsSinceThrust += deltaTime;
            float delay = grounded ? GroundRegenDelaySeconds : AirRegenDelaySeconds;
            if (Fuel < Capacity)
            {
                float regenSeconds = _secondsSinceThrust - delay;
                if (regenSeconds > 0f)
                {
                    float regen = grounded ? GroundRegenPerSecond : AirRegenPerSecond;
                    Fuel = MathF.Min(Capacity, Fuel + regen * regenSeconds);
                }
            }

            return false;
        }

        /// <summary>Refills fuel, e.g. on respawn or a pick-up.</summary>
        public void Refill(float amount)
        {
            if (amount < 0f) throw new ArgumentOutOfRangeException(nameof(amount));
            Fuel = MathF.Min(Capacity, Fuel + amount);
        }

        public void Reset() => Fuel = Capacity;

        /// <summary>
        /// Restores replicated prediction state from an authoritative snapshot.
        /// </summary>
        public void Restore(float fuel, float secondsSinceThrust)
        {
            if (float.IsNaN(secondsSinceThrust) || float.IsInfinity(secondsSinceThrust) || secondsSinceThrust < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(secondsSinceThrust));
            }

            Fuel = Math.Clamp(fuel, 0f, Capacity);
            _secondsSinceThrust = secondsSinceThrust;
            IsThrusting = false;
        }
    }
}
