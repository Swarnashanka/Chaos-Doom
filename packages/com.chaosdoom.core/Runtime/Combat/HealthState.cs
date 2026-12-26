#nullable enable
using System;
using ChaosDoom.Core.Numerics;

namespace ChaosDoom.Core.Combat
{
    /// <summary>
    /// Server-authoritative health with an optional shield, delayed regeneration,
    /// and death/heal/damage events. Pure C# so it also runs on the server.
    /// </summary>
    public sealed class HealthState
    {
        public float MaxHealth { get; private set; }
        public float CurrentHealth { get; private set; }
        public float CurrentShield { get; private set; }
        public float MaxShield { get; private set; }

        public float RegenDelaySeconds { get; }
        public float RegenPerSecond { get; }

        public bool IsAlive => CurrentHealth > 0f;
        public float TimeSinceDamage { get; private set; } = float.PositiveInfinity;

        public event Action<float>? Damaged;
        public event Action<float>? Healed;
        public event Action? Died;

        public HealthState(float maxHealth, float maxShield = 0f, float regenDelaySeconds = 6f, float regenPerSecond = 12f)
        {
            if (maxHealth <= 0f) throw new ArgumentOutOfRangeException(nameof(maxHealth));
            if (maxShield < 0f) throw new ArgumentOutOfRangeException(nameof(maxShield));
            if (regenDelaySeconds < 0f) throw new ArgumentOutOfRangeException(nameof(regenDelaySeconds));
            if (regenPerSecond < 0f) throw new ArgumentOutOfRangeException(nameof(regenPerSecond));

            MaxHealth = maxHealth;
            CurrentHealth = maxHealth;
            MaxShield = maxShield;
            CurrentShield = maxShield;
            RegenDelaySeconds = regenDelaySeconds;
            RegenPerSecond = regenPerSecond;
        }

        /// <summary>
        /// Applies damage to shield first, then health. Returns the amount of
        /// health actually removed. Damage while dead is ignored.
        /// </summary>
        public float ApplyDamage(float amount)
        {
            if (amount < 0f) throw new ArgumentOutOfRangeException(nameof(amount));
            if (!IsAlive || amount <= 0f) return 0f;

            float remaining = amount;
            if (CurrentShield > 0f)
            {
                float absorbed = MathF.Min(CurrentShield, remaining);
                CurrentShield -= absorbed;
                remaining -= absorbed;
            }

            float healthRemoved = MathF.Min(CurrentHealth, remaining);
            CurrentHealth -= healthRemoved;
            TimeSinceDamage = 0f;
            Damaged?.Invoke(healthRemoved);

            if (CurrentHealth <= 0f)
            {
                CurrentHealth = 0f;
                Died?.Invoke();
            }

            return healthRemoved;
        }

        public void AddShield(float amount)
        {
            if (amount < 0f) throw new ArgumentOutOfRangeException(nameof(amount));
            CurrentShield = MathF.Min(MaxShield, CurrentShield + amount);
        }

        /// <summary>
        /// Removes the whole shield pool immediately. Used by Rift Fist heavy
        /// strikes, which break shields instead of chipping them down.
        /// </summary>
        public void BreakShield() => CurrentShield = 0f;

        public float Heal(float amount)
        {
            if (amount < 0f) throw new ArgumentOutOfRangeException(nameof(amount));
            if (!IsAlive || amount <= 0f) return 0f;

            float healed = MathF.Min(amount, MaxHealth - CurrentHealth);
            if (healed <= 0f) return 0f;

            CurrentHealth += healed;
            Healed?.Invoke(healed);
            return healed;
        }

        /// <summary>Ticks out-of-combat regeneration. Call once per simulation tick.</summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f) throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (!IsAlive) return;

            TimeSinceDamage += deltaTime;
            if (RegenPerSecond <= 0f || TimeSinceDamage < RegenDelaySeconds) return;
            Heal(RegenPerSecond * deltaTime);
        }

        /// <summary>Resets to full for a respawn or a new match.</summary>
        public void Reset(float? maxHealth = null)
        {
            if (maxHealth.HasValue)
            {
                if (maxHealth.Value <= 0f) throw new ArgumentOutOfRangeException(nameof(maxHealth));
                MaxHealth = maxHealth.Value;
            }

            CurrentHealth = MaxHealth;
            CurrentShield = MaxShield;
            TimeSinceDamage = float.PositiveInfinity;
        }

        public void SetMaxHealth(float maxHealth, bool healToFull = true)
        {
            if (maxHealth <= 0f) throw new ArgumentOutOfRangeException(nameof(maxHealth));
            MaxHealth = maxHealth;
            CurrentHealth = healToFull ? maxHealth : MathF.Min(CurrentHealth, maxHealth);
        }
    }
}
