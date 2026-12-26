#nullable enable
using System;
using ChaosDoom.Core.Numerics;

namespace ChaosDoom.Core.Simulation
{
    /// <summary>Map pickup types (GDD 02 §3.3).</summary>
    public enum PickupKind
    {
        Ammo = 0,
        Health = 1,
        Fuel = 2
    }

    /// <summary>
    /// A deterministic map pickup. When collected it disappears for its respawn
    /// timer (Ammo 25 s, Health 20 s, Fuel 18 s). Every spawn is locked for a
    /// short window so pickups cannot be contested the instant they appear.
    /// </summary>
    public sealed class PickupState
    {
        public int Id { get; }
        public PickupKind Kind { get; }
        public Vec3 Position { get; }
        public float Radius { get; }
        public float RespawnSeconds { get; }
        public float LockSeconds { get; }

        /// <summary>True while the pickup exists on the field (even if still locked).</summary>
        public bool IsAvailable { get; internal set; } = true;

        /// <summary>Seconds until the pickup can be collected after (re)spawning.</summary>
        public float LockRemaining { get; internal set; }

        /// <summary>Seconds until a collected pickup respawns (0 while available).</summary>
        public float RespawnRemaining { get; internal set; }

        public bool IsLocked => IsAvailable && LockRemaining > 0f;
        public bool CanCollect => IsAvailable && LockRemaining <= 0f;

        public PickupState(int id, PickupKind kind, Vec3 position, float radius = 1.4f, float lockSeconds = 2f)
        {
            if (id < 0) throw new ArgumentOutOfRangeException(nameof(id));
            if (radius <= 0f) throw new ArgumentOutOfRangeException(nameof(radius));
            if (lockSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(lockSeconds));

            Id = id;
            Kind = kind;
            Position = position;
            Radius = radius;
            LockSeconds = lockSeconds;
            RespawnSeconds = RespawnSecondsFor(kind);
            LockRemaining = lockSeconds;
            IsAvailable = true;
            RespawnRemaining = 0f;
        }

        public static float RespawnSecondsFor(PickupKind kind) => kind switch
        {
            PickupKind.Ammo => 25f,
            PickupKind.Health => 20f,
            PickupKind.Fuel => 18f,
            _ => 25f
        };

        public static float HealthRestore => 50f;
        public static float FuelRestore => 50f;
    }
}
