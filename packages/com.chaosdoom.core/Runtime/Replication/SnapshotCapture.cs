#nullable enable
using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Simulation;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Replication
{
    /// <summary>
    /// Reads the authoritative simulation into a transfer snapshot. This is the
    /// only place that knows how <c>CombatantState</c> maps to wire fields, so the
    /// simulation itself stays free of serialization concerns.
    /// </summary>
    public static class SnapshotCapture
    {
        public static MatchSnapshot From(MatchSimulation simulation)
        {
            if (simulation is null) throw new System.ArgumentNullException(nameof(simulation));

            var snapshot = new MatchSnapshot
            {
                Tick = simulation.TickCount,
                TeamAScore = simulation.Match.TeamAScore,
                TeamBScore = simulation.Match.TeamBScore,
                RemainingSeconds = simulation.Match.RemainingSeconds,
                IsOver = simulation.Match.IsOver
            };

            for (int i = 0; i < simulation.Combatants.Count; i++)
            {
                snapshot.Combatants.Add(From(simulation.Combatants[i]));
            }

            for (int i = 0; i < simulation.Zones.Count; i++)
            {
                snapshot.Zones.Add(From(simulation.Zones[i]));
            }

            return snapshot;
        }

        private static ZoneSnapshot From(ZoneState zone)
        {
            var snapshot = new ZoneSnapshot
            {
                Id = zone.Id,
                OwnerId = zone.OwnerId,
                Team = zone.Team,
                SourceAbilityId = zone.SourceAbilityId,
                Center = zone.Center,
                Radius = zone.Radius,
                RemainingSeconds = zone.RemainingSeconds,
                PulseIntervalSeconds = zone.PulseIntervalSeconds,
                SecondsUntilPulse = zone.SecondsUntilPulse,
                PulseCount = zone.PulseCount
            };

            for (int i = 0; i < zone.Effects.Count; i++)
            {
                snapshot.Effects.Add(zone.Effects[i]);
            }

            return snapshot;
        }

        public static CombatantSnapshot From(CombatantState combatant)
        {
            if (combatant is null) throw new System.ArgumentNullException(nameof(combatant));

            var snapshot = new CombatantSnapshot
            {
                Id = combatant.Id,
                Team = combatant.Team,
                Position = combatant.Position,
                YawDegrees = combatant.YawDegrees,
                PitchDegrees = combatant.PitchDegrees,
                Health = combatant.Health.CurrentHealth,
                Shield = combatant.TotalShield,
                Ammo = combatant.Weapon.Ammo,
                IsReloading = combatant.Weapon.IsReloading,
                ReloadRemaining = combatant.Weapon.ReloadRemaining,
                ActiveWeaponSlot = combatant.ActiveWeaponSlot,
                ActiveWeaponId = combatant.Weapon.WeaponId,
                SwapRemaining = combatant.SwapRemaining,
                MeleeCooldownRemaining = combatant.MeleeCooldownRemaining,
                MeleeComboStep = combatant.MeleeComboStep,
                MeleeAttackCount = combatant.MeleeAttackCount,
                IsAlive = combatant.IsAlive,
                Kills = combatant.Kills,
                Deaths = combatant.Deaths,
                UltimateNormalized = combatant.NormalizedUltimate,
                JetpackNormalized = combatant.Jetpack.NormalizedFuel,
                IsGrounded = combatant.IsGrounded,
                ProtectionRemaining = combatant.ProtectionRemaining,
                RespawnRemaining = combatant.RespawnRemaining
            };

            for (int i = 0; i < combatant.Statuses.Active.Count; i++)
            {
                ActiveStatusEffect active = combatant.Statuses.Active[i];
                snapshot.Statuses.Add(new StatusSnapshot
                {
                    Kind = active.Kind,
                    Magnitude = active.Magnitude,
                    RemainingSeconds = active.RemainingSeconds,
                    SourceId = active.SourceId
                });
            }

            AddAbility(snapshot, AbilitySlot.Ability1, combatant.Abilities.Ability1);
            AddAbility(snapshot, AbilitySlot.Ability2, combatant.Abilities.Ability2);
            AddAbility(snapshot, AbilitySlot.Ultimate, combatant.Abilities.Ultimate);
            return snapshot;
        }

        private static void AddAbility(CombatantSnapshot snapshot, AbilitySlot slot, AbilityState? state)
        {
            if (state is null) return;

            snapshot.Abilities.Add(new AbilitySnapshot
            {
                Slot = slot,
                Charges = state.Charges,
                NormalizedCharge = state.NormalizedCharge
            });
        }
    }
}
