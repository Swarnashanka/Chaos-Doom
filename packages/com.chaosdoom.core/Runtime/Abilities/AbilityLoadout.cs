#nullable enable
using System;

namespace ChaosDoom.Core.Abilities
{
    /// <summary>
    /// Runtime state for one equipped ability: its immutable spec plus mutable
    /// charge/cooldown state. The server owns this; the client mirrors it for UI.
    /// </summary>
    public sealed class AbilityState
    {
        public AbilitySpec Spec { get; }
        public CooldownState Cooldown { get; }

        public bool IsReady => Cooldown.IsReady;
        public int Charges => Cooldown.Charges;
        public float NormalizedCharge => Cooldown.NormalizedCharge;

        public AbilityState(AbilitySpec spec)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            Cooldown = new CooldownState(spec.CooldownSeconds, spec.MaxCharges);
        }

        public bool TryUse() => Cooldown.TryUse();

        public void Refund() => Cooldown.Refund();

        public void Tick(float deltaTime) => Cooldown.Tick(deltaTime);

        public void Reset() => Cooldown.Reset();
    }

    /// <summary>
    /// The three ability slots for one combatant. Missing slots are allowed so
    /// the same type serves heroes, bots, and test dummies.
    /// </summary>
    public sealed class AbilityLoadout
    {
        public AbilityState? Ability1 { get; }
        public AbilityState? Ability2 { get; }
        public AbilityState? Ultimate { get; }

        public AbilityLoadout(AbilitySpec? ability1 = null, AbilitySpec? ability2 = null, AbilitySpec? ultimate = null)
        {
            if (ability1 is not null) Ability1 = new AbilityState(ability1);
            if (ability2 is not null) Ability2 = new AbilityState(ability2);
            if (ultimate is not null) Ultimate = new AbilityState(ultimate);
        }

        public AbilityState? Get(AbilitySlot slot) => slot switch
        {
            AbilitySlot.Ability1 => Ability1,
            AbilitySlot.Ability2 => Ability2,
            AbilitySlot.Ultimate => Ultimate,
            _ => null
        };

        public void Tick(float deltaTime)
        {
            Ability1?.Tick(deltaTime);
            Ability2?.Tick(deltaTime);
            Ultimate?.Tick(deltaTime);
        }

        public void Reset()
        {
            Ability1?.Reset();
            Ability2?.Reset();
            Ultimate?.Reset();
        }
    }
}
