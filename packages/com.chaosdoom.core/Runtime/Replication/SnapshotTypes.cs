#nullable enable
using System;
using System.Collections.Generic;
using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Simulation;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Replication
{
    /// <summary>
    /// Wire-friendly view of one active status effect. Source IDs are carried so
    /// stacking rules can be reconstructed exactly; they are not needed for
    /// rendering but they are needed for a faithful replay.
    /// </summary>
    public sealed class StatusSnapshot
    {
        public StatusEffectKind Kind { get; set; }
        public float Magnitude { get; set; }
        public float RemainingSeconds { get; set; }
        public string SourceId { get; set; } = string.Empty;

        public StatusSnapshot Clone() => new StatusSnapshot
        {
            Kind = Kind,
            Magnitude = Magnitude,
            RemainingSeconds = RemainingSeconds,
            SourceId = SourceId
        };
    }

    /// <summary>Cooldown state for one ability slot.</summary>
    public sealed class AbilitySnapshot
    {
        public AbilitySlot Slot { get; set; }
        public int Charges { get; set; }
        public float NormalizedCharge { get; set; }

        public AbilitySnapshot Clone() => new AbilitySnapshot
        {
            Slot = Slot,
            Charges = Charges,
            NormalizedCharge = NormalizedCharge
        };
    }

    /// <summary>
    /// Wire-friendly view of one active zone. Zones are match-level entities, so
    /// they travel beside the combatant list rather than inside it. Effects are
    /// carried so a spectator or a late joiner can render the correct school of
    /// magic without re-reading the ability catalog.
    /// </summary>
    public sealed class ZoneSnapshot
    {
        public int Id { get; set; }
        public int OwnerId { get; set; }
        public int Team { get; set; }
        public string SourceAbilityId { get; set; } = string.Empty;
        public Vec3 Center { get; set; }
        public float Radius { get; set; }
        public float RemainingSeconds { get; set; }
        public float PulseIntervalSeconds { get; set; }
        public float SecondsUntilPulse { get; set; }
        public int PulseCount { get; set; }
        public List<AbilityEffect> Effects { get; set; } = new();

        public ZoneSnapshot Clone()
        {
            var copy = new ZoneSnapshot
            {
                Id = Id,
                OwnerId = OwnerId,
                Team = Team,
                SourceAbilityId = SourceAbilityId,
                Center = Center,
                Radius = Radius,
                RemainingSeconds = RemainingSeconds,
                PulseIntervalSeconds = PulseIntervalSeconds,
                SecondsUntilPulse = SecondsUntilPulse,
                PulseCount = PulseCount,
                Effects = new List<AbilityEffect>(Effects.Count)
            };

            for (int i = 0; i < Effects.Count; i++) copy.Effects.Add(Effects[i]);
            return copy;
        }
    }

    /// <summary>Wire view of a live explosive round or thrown grenade.</summary>
    public sealed class ProjectileSnapshot
    {
        public int Id { get; set; }
        public ProjectileKind Kind { get; set; }
        public string SourceId { get; set; } = string.Empty;
        public int OwnerId { get; set; }
        public int Team { get; set; }
        public Vec3 Position { get; set; }
        public Vec3 Velocity { get; set; }
        public float Radius { get; set; }
        public float RemainingRange { get; set; }
        public float FuseRemaining { get; set; }
        public bool Landed { get; set; }
        public bool Stuck { get; set; }
        public int StuckTargetId { get; set; } = -1;
        public Vec3 ConeDirection { get; set; } = new Vec3(0f, 0f, 1f);

        public ProjectileSnapshot Clone() => new ProjectileSnapshot
        {
            Id = Id,
            Kind = Kind,
            SourceId = SourceId,
            OwnerId = OwnerId,
            Team = Team,
            Position = Position,
            Velocity = Velocity,
            Radius = Radius,
            RemainingRange = RemainingRange,
            FuseRemaining = FuseRemaining,
            Landed = Landed,
            Stuck = Stuck,
            StuckTargetId = StuckTargetId,
            ConeDirection = ConeDirection
        };
    }

    /// <summary>Wire view of one map pickup and its respawn / spawn-lock timers.</summary>
    public sealed class PickupSnapshot
    {
        public int Id { get; set; }
        public PickupKind Kind { get; set; }
        public Vec3 Position { get; set; }
        public float Radius { get; set; }
        public bool IsAvailable { get; set; }
        public bool IsLocked { get; set; }
        public float LockRemaining { get; set; }
        public float RespawnRemaining { get; set; }

        public bool CanCollect => IsAvailable && !IsLocked;

        public PickupSnapshot Clone() => new PickupSnapshot
        {
            Id = Id,
            Kind = Kind,
            Position = Position,
            Radius = Radius,
            IsAvailable = IsAvailable,
            IsLocked = IsLocked,
            LockRemaining = LockRemaining,
            RespawnRemaining = RespawnRemaining
        };
    }

    /// <summary>
    /// One combatant's replicated state. This is a transfer object, not the
    /// authoritative state: it can be encoded, delta-compressed, and applied to a
    /// baseline without exposing mutable internals of <c>CombatantState</c>.
    /// </summary>
    public sealed class CombatantSnapshot
    {
        public int Id { get; set; }
        public int Team { get; set; }

        public Vec3 Position { get; set; }
        public Vec3 Velocity { get; set; }
        public float YawDegrees { get; set; }
        public float PitchDegrees { get; set; }

        public float Health { get; set; }
        public float Shield { get; set; }
        public int Ammo { get; set; }
        public bool IsReloading { get; set; }
        public float ReloadRemaining { get; set; }

        public WeaponSlot ActiveWeaponSlot { get; set; }
        public string ActiveWeaponId { get; set; } = string.Empty;
        public float SwapRemaining { get; set; }
        public float MeleeCooldownRemaining { get; set; }
        public int MeleeComboStep { get; set; }
        public int MeleeAttackCount { get; set; }

        // Rift Fist heavy strike / air slam and grenade kit.
        public float HeavyCooldownRemaining { get; set; }
        public float AirSlamCooldownRemaining { get; set; }
        public bool IsAirSlamming { get; set; }
        public int HeavyAttackCount { get; set; }
        public int AirSlamCount { get; set; }
        public GrenadeKind GrenadeKind { get; set; }
        public int Grenades { get; set; } = GrenadeRules.MaxGrenades;
        public float GrenadeCooldownRemaining { get; set; }
        public float GrenadeChargeSeconds { get; set; }
        public bool IsCookingGrenade { get; set; }

        public bool IsAlive { get; set; }
        public int Kills { get; set; }
        public int Deaths { get; set; }

        public float UltimateNormalized { get; set; }
        public float JetpackNormalized { get; set; }
        public float JetpackSecondsSinceThrust { get; set; }
        public bool IsGrounded { get; set; }
        public float ProtectionRemaining { get; set; }
        public float RespawnRemaining { get; set; }

        public List<StatusSnapshot> Statuses { get; set; } = new();
        public List<AbilitySnapshot> Abilities { get; set; } = new();

        public CombatantSnapshot Clone()
        {
            var copy = new CombatantSnapshot
            {
                Id = Id,
                Team = Team,
                Position = Position,
                Velocity = Velocity,
                YawDegrees = YawDegrees,
                PitchDegrees = PitchDegrees,
                Health = Health,
                Shield = Shield,
                Ammo = Ammo,
                IsReloading = IsReloading,
                ReloadRemaining = ReloadRemaining,
                ActiveWeaponSlot = ActiveWeaponSlot,
                ActiveWeaponId = ActiveWeaponId,
                SwapRemaining = SwapRemaining,
                MeleeCooldownRemaining = MeleeCooldownRemaining,
                MeleeComboStep = MeleeComboStep,
                MeleeAttackCount = MeleeAttackCount,
                HeavyCooldownRemaining = HeavyCooldownRemaining,
                AirSlamCooldownRemaining = AirSlamCooldownRemaining,
                IsAirSlamming = IsAirSlamming,
                HeavyAttackCount = HeavyAttackCount,
                AirSlamCount = AirSlamCount,
                GrenadeKind = GrenadeKind,
                Grenades = Grenades,
                GrenadeCooldownRemaining = GrenadeCooldownRemaining,
                GrenadeChargeSeconds = GrenadeChargeSeconds,
                IsCookingGrenade = IsCookingGrenade,
                IsAlive = IsAlive,
                Kills = Kills,
                Deaths = Deaths,
                UltimateNormalized = UltimateNormalized,
                JetpackNormalized = JetpackNormalized,
                JetpackSecondsSinceThrust = JetpackSecondsSinceThrust,
                IsGrounded = IsGrounded,
                ProtectionRemaining = ProtectionRemaining,
                RespawnRemaining = RespawnRemaining,
                Statuses = new List<StatusSnapshot>(Statuses.Count),
                Abilities = new List<AbilitySnapshot>(Abilities.Count)
            };

            for (int i = 0; i < Statuses.Count; i++) copy.Statuses.Add(Statuses[i].Clone());
            for (int i = 0; i < Abilities.Count; i++) copy.Abilities.Add(Abilities[i].Clone());
            return copy;
        }
    }

    /// <summary>
    /// Complete replicated state for one simulation tick. Snapshot ticks are the
    /// authority version; a client only applies a delta whose baseline tick it
    /// already holds.
    /// </summary>
    public sealed class MatchSnapshot
    {
        public int Tick { get; set; }
        public int TeamAScore { get; set; }
        public int TeamBScore { get; set; }
        public float RemainingSeconds { get; set; }
        public bool IsOver { get; set; }
        public List<CombatantSnapshot> Combatants { get; set; } = new();
        public List<ZoneSnapshot> Zones { get; set; } = new();
        public List<ProjectileSnapshot> Projectiles { get; set; } = new();
        public List<PickupSnapshot> Pickups { get; set; } = new();

        public MatchSnapshot Clone()
        {
            var copy = new MatchSnapshot
            {
                Tick = Tick,
                TeamAScore = TeamAScore,
                TeamBScore = TeamBScore,
                RemainingSeconds = RemainingSeconds,
                IsOver = IsOver,
                Combatants = new List<CombatantSnapshot>(Combatants.Count),
                Zones = new List<ZoneSnapshot>(Zones.Count),
                Projectiles = new List<ProjectileSnapshot>(Projectiles.Count),
                Pickups = new List<PickupSnapshot>(Pickups.Count)
            };

            for (int i = 0; i < Combatants.Count; i++) copy.Combatants.Add(Combatants[i].Clone());
            for (int i = 0; i < Zones.Count; i++) copy.Zones.Add(Zones[i].Clone());
            for (int i = 0; i < Projectiles.Count; i++) copy.Projectiles.Add(Projectiles[i].Clone());
            for (int i = 0; i < Pickups.Count; i++) copy.Pickups.Add(Pickups[i].Clone());
            return copy;
        }

        public CombatantSnapshot? Find(int combatantId)
        {
            for (int i = 0; i < Combatants.Count; i++)
            {
                if (Combatants[i].Id == combatantId) return Combatants[i];
            }

            return null;
        }
    }

    /// <summary>Fields a delta can omit. Bit N maps to one field group.</summary>
    [Flags]
    public enum SnapshotField : uint
    {
        None = 0,
        Position = 1u << 0,
        Yaw = 1u << 1,
        Pitch = 1u << 2,
        Health = 1u << 3,
        Shield = 1u << 4,
        Ammo = 1u << 5,
        Reload = 1u << 6,
        Alive = 1u << 7,
        Kills = 1u << 8,
        Deaths = 1u << 9,
        Ultimate = 1u << 10,
        Jetpack = 1u << 11,
        Grounded = 1u << 12,
        Protection = 1u << 13,
        Respawn = 1u << 14,
        Statuses = 1u << 15,
        Abilities = 1u << 16,
        Weapon = 1u << 17,
        Swap = 1u << 18,
        Melee = 1u << 19,
        Heavy = 1u << 20,
        Grenade = 1u << 21,
        Velocity = 1u << 22,

        /// <summary>Sentinel bit: the combatant left the match.</summary>
        Removed = 1u << 23,

        /// <summary>Every field bit, excluding <see cref="Removed"/>.</summary>
        All = Removed - 1u
    }

    /// <summary>One changed (or removed) combatant inside a delta.</summary>
    public sealed class CombatantDelta
    {
        public int Id { get; set; }
        public SnapshotField Changed { get; set; }
        public bool Removed { get; set; }

        /// <summary>Full combatant state; only fields flagged in <see cref="Changed"/> are read.</summary>
        public CombatantSnapshot? Value { get; set; }
    }

    /// <summary>
    /// Difference between two snapshots. The receiver must already hold the
    /// baseline tick; otherwise it requests a keyframe.
    /// </summary>
    public sealed class MatchSnapshotDelta
    {
        public int BaselineTick { get; set; }
        public int Tick { get; set; }
        public int TeamAScore { get; set; }
        public int TeamBScore { get; set; }
        public float RemainingSeconds { get; set; }
        public bool IsOver { get; set; }
        public List<CombatantDelta> Changes { get; set; } = new();

        /// <summary>
        /// True when the zone list differs from the baseline. When false the
        /// receiver keeps its existing zones and no zone bytes travel this tick.
        /// </summary>
        public bool ZonesChanged { get; set; }
        public List<ZoneSnapshot> Zones { get; set; } = new();

        /// <summary>True when the live projectile/grenade list differs from the baseline.</summary>
        public bool ProjectilesChanged { get; set; }
        public List<ProjectileSnapshot> Projectiles { get; set; } = new();

        /// <summary>True when the pickup list or any pickup timer differs from the baseline.</summary>
        public bool PickupsChanged { get; set; }
        public List<PickupSnapshot> Pickups { get; set; } = new();
    }
}
