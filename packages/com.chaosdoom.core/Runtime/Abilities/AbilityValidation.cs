#nullable enable
using System;

namespace ChaosDoom.Core.Abilities
{
    public enum AbilityCastResult
    {
        Allowed = 0,
        Stunned = 1,
        Silenced = 2,
        OutOfRange = 3,
        NoLineOfSight = 4,
        InvalidTarget = 5,
        OnCooldown = 6
    }

    /// <summary>All server-side inputs needed to validate a single cast.</summary>
    public readonly struct AbilityCastContext
    {
        public float Distance { get; }
        public bool HasLineOfSight { get; }
        public bool IsSilenced { get; }
        public bool IsStunned { get; }
        public bool TargetValid { get; }

        public AbilityCastContext(
            float distance,
            bool hasLineOfSight,
            bool isSilenced = false,
            bool isStunned = false,
            bool targetValid = true)
        {
            Distance = distance;
            HasLineOfSight = hasLineOfSight;
            IsSilenced = isSilenced;
            IsStunned = isStunned;
            TargetValid = targetValid;
        }
    }

    public static class AbilityValidator
    {
        /// <summary>
        /// Validates a cast in a fixed order so reject reasons are deterministic.
        /// Cooldown is checked separately by <see cref="CooldownState"/>.
        /// </summary>
        public static AbilityCastResult Validate(in AbilityCastContext context, float maxRange)
        {
            if (maxRange <= 0f) throw new ArgumentOutOfRangeException(nameof(maxRange));

            if (context.IsStunned) return AbilityCastResult.Stunned;
            if (context.IsSilenced) return AbilityCastResult.Silenced;
            if (!context.TargetValid) return AbilityCastResult.InvalidTarget;
            if (context.Distance < 0f || context.Distance > maxRange) return AbilityCastResult.OutOfRange;
            if (!context.HasLineOfSight) return AbilityCastResult.NoLineOfSight;
            return AbilityCastResult.Allowed;
        }
    }

    /// <summary>
    /// Charge-based cooldown used by abilities and grenades. Supports multiple
    /// charges that refill one at a time.
    /// </summary>
    public sealed class CooldownState
    {
        public float CooldownSeconds { get; }
        public int MaxCharges { get; }
        public int Charges { get; private set; }
        public float RechargeRemaining { get; private set; }

        public bool IsReady => Charges > 0;
        public float NormalizedCharge => MaxCharges <= 0 ? 0f : (float)Charges / MaxCharges;

        public CooldownState(float cooldownSeconds, int maxCharges = 1, int startingCharges = -1)
        {
            if (cooldownSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(cooldownSeconds));
            if (maxCharges < 1) throw new ArgumentOutOfRangeException(nameof(maxCharges));

            CooldownSeconds = cooldownSeconds;
            MaxCharges = maxCharges;
            Charges = startingCharges < 0 ? maxCharges : Math.Min(startingCharges, maxCharges);
        }

        public bool TryUse()
        {
            if (Charges <= 0) return false;

            Charges--;
            if (RechargeRemaining <= 0f && Charges < MaxCharges)
            {
                RechargeRemaining = CooldownSeconds;
            }

            return true;
        }

        /// <summary>Refunds a rejected cast so the player is not punished for a network rejection.</summary>
        public void Refund()
        {
            if (Charges < MaxCharges) Charges++;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f) throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (Charges >= MaxCharges) return;

            RechargeRemaining -= deltaTime;
            while (RechargeRemaining <= 0f && Charges < MaxCharges)
            {
                Charges++;
                if (Charges < MaxCharges)
                {
                    RechargeRemaining += CooldownSeconds;
                }
                else
                {
                    RechargeRemaining = 0f;
                }
            }
        }

        public void Reset()
        {
            Charges = MaxCharges;
            RechargeRemaining = 0f;
        }
    }
}
