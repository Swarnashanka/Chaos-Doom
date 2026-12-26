#nullable enable
using System;
using ChaosDoom.Core.Numerics;

namespace ChaosDoom.Core.Simulation
{
    /// <summary>World entities that travel under simulation authority.</summary>
    public enum ProjectileKind
    {
        Rocket = 0,
        LobberBomb = 1,
        FragGrenade = 2,
        FlashGrenade = 3,
        StickyGrenade = 4
    }

    /// <summary>
    /// One live explosive round or thrown grenade. Explosive weapon rounds
    /// travel in a straight line (Lobber bombs arc under gravity), may bounce a
    /// set number of times, and detonate on enemy contact, world contact when
    /// bounces run out, or when their range expires. Grenades fly a ballistic
    /// arc toward a point, then rest (or stick to a combatant for Sticky) until
    /// their fuse burns out. Deterministic state: ticked once per simulation
    /// tick and hashed.
    /// </summary>
    public sealed class ProjectileState
    {
        public int Id { get; }
        public ProjectileKind Kind { get; }
        public string SourceId { get; }
        public int OwnerId { get; }
        public int Team { get; }

        public Vec3 Position { get; internal set; }
        public Vec3 Velocity { get; internal set; }
        public float Radius { get; }

        /// <summary>Remaining travel distance (weapon rounds) before self-destructing.</summary>
        public float RemainingRange { get; internal set; }

        /// <summary>Surfaces the round can still bounce off before detonating.</summary>
        public int BouncesRemaining { get; internal set; }

        /// <summary>Seconds until detonation; negative means "no fuse" (contact detonation).</summary>
        public float FuseRemaining { get; internal set; }

        /// <summary>True once the projectile has come to rest on the world.</summary>
        public bool Landed { get; internal set; }

        /// <summary>True when attached to a combatant (Sticky grenade).</summary>
        public bool Stuck { get; internal set; }

        /// <summary>Combatant id the projectile is stuck to, or -1.</summary>
        public int StuckTargetId { get; internal set; } = -1;

        public Vec3 StuckOffset { get; internal set; }

        /// <summary>Facing used by the Flash cone at detonation time.</summary>
        public Vec3 ConeDirection { get; internal set; } = new Vec3(0f, 0f, 1f);

        public float DirectDamage { get; }
        public float SplashDamage { get; }
        public float SplashRadius { get; }
        public float SplashFalloffMin { get; }
        public float SelfDamageMultiplier { get; }
        public float Knockback { get; }
        public float SlowAmount { get; }
        public float SlowDurationSeconds { get; }

        public bool IsGrenade => Kind is ProjectileKind.FragGrenade or ProjectileKind.FlashGrenade or ProjectileKind.StickyGrenade;
        public bool IsFlash => Kind == ProjectileKind.FlashGrenade;
        public bool IsSticky => Kind == ProjectileKind.StickyGrenade;

        /// <summary>Set once the simulation has resolved the detonation this tick.</summary>
        public bool Detonated { get; internal set; }

        public ProjectileState(
            int id,
            ProjectileKind kind,
            string sourceId,
            int ownerId,
            int team,
            Vec3 position,
            Vec3 velocity,
            float remainingRange,
            int bouncesRemaining,
            float fuseRemaining,
            float directDamage,
            float splashDamage,
            float splashRadius,
            float splashFalloffMin,
            float selfDamageMultiplier,
            float knockback,
            float slowAmount = 0f,
            float slowDurationSeconds = 0f,
            float radius = 0.16f)
        {
            if (id < 0) throw new ArgumentOutOfRangeException(nameof(id));
            if (ownerId < 0) throw new ArgumentOutOfRangeException(nameof(ownerId));
            Id = id;
            Kind = kind;
            SourceId = sourceId ?? string.Empty;
            OwnerId = ownerId;
            Team = team;
            Position = position;
            Velocity = velocity;
            RemainingRange = MathF.Max(0f, remainingRange);
            BouncesRemaining = Math.Max(0, bouncesRemaining);
            FuseRemaining = fuseRemaining;
            DirectDamage = MathF.Max(0f, directDamage);
            SplashDamage = MathF.Max(0f, splashDamage);
            SplashRadius = MathF.Max(0f, splashRadius);
            SplashFalloffMin = Math.Clamp(splashFalloffMin, 0f, 1f);
            SelfDamageMultiplier = Math.Clamp(selfDamageMultiplier, 0f, 1f);
            Knockback = MathF.Max(0f, knockback);
            SlowAmount = Math.Clamp(slowAmount, 0f, 1f);
            SlowDurationSeconds = MathF.Max(0f, slowDurationSeconds);
            Radius = MathF.Max(0.01f, radius);
        }
    }
}
