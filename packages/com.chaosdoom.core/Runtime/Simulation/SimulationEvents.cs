#nullable enable
namespace ChaosDoom.Core.Simulation
{
    /// <summary>Damage applied this tick, for UI, telemetry, and replay.</summary>
    public readonly struct DamageEvent
    {
        public int AttackerId { get; }
        public int VictimId { get; }
        public float Amount { get; }
        public float VictimHealthAfter { get; }

        public DamageEvent(int attackerId, int victimId, float amount, float victimHealthAfter)
        {
            AttackerId = attackerId;
            VictimId = victimId;
            Amount = amount;
            VictimHealthAfter = victimHealthAfter;
        }
    }

    /// <summary>A confirmed kill. Environmental kills report a killer of -1.</summary>
    public readonly struct KillEvent
    {
        public int KillerId { get; }
        public int VictimId { get; }
        public int ScoringTeam { get; }
        public bool Environmental { get; }

        public KillEvent(int killerId, int victimId, int scoringTeam, bool environmental)
        {
            KillerId = killerId;
            VictimId = victimId;
            ScoringTeam = scoringTeam;
            Environmental = environmental;
        }
    }

    public readonly struct RespawnEvent
    {
        public int CombatantId { get; }
        public float X { get; }
        public float Y { get; }
        public float Z { get; }

        public RespawnEvent(int combatantId, float x, float y, float z)
        {
            CombatantId = combatantId;
            X = x;
            Y = y;
            Z = z;
        }
    }

    /// <summary>A resolved ability cast, for UI, telemetry, and replay.</summary>
    public readonly struct AbilityCastEvent
    {
        public int CasterId { get; }
        public string AbilityId { get; }
        public int Slot { get; }
        public int PrimaryTargetId { get; }
        public bool IsUltimate { get; }

        public AbilityCastEvent(int casterId, string abilityId, int slot, int primaryTargetId, bool isUltimate)
        {
            CasterId = casterId;
            AbilityId = abilityId;
            Slot = slot;
            PrimaryTargetId = primaryTargetId;
            IsUltimate = isUltimate;
        }
    }

    /// <summary>Why an ability press did not turn into a cast.</summary>
    public enum AbilityCastFailure
    {
        Cooldown = 0,
        UltimateNotCharged = 1,
        RequiresAirborne = 2,
        NoTarget = 3,
        InvalidTarget = 4,
        Stunned = 5,
        Silenced = 6,
        OutOfRange = 7,
        NoLineOfSight = 8
    }

    /// <summary>
    /// A rejected ability press. Lets the HUD tell the player why nothing
    /// happened (still charging, no target in range, stunned, and so on)
    /// instead of silently dropping the input.
    /// </summary>
    public readonly struct AbilityCastFailedEvent
    {
        public int CasterId { get; }
        public string AbilityId { get; }
        public int Slot { get; }
        public AbilityCastFailure Reason { get; }

        public AbilityCastFailedEvent(int casterId, string abilityId, int slot, AbilityCastFailure reason)
        {
            CasterId = casterId;
            AbilityId = abilityId;
            Slot = slot;
            Reason = reason;
        }
    }

    /// <summary>
    /// A round left the barrel. Emitted for hits and misses so the presentation
    /// layer can draw the muzzle flash and tracer; <see cref="TargetId"/> is -1
    /// on a miss.
    /// </summary>
    public readonly struct ShotFiredEvent
    {
        public int AttackerId { get; }
        public string WeaponId { get; }
        public int TargetId { get; }
        public bool Hit { get; }

        public ShotFiredEvent(int attackerId, string weaponId, int targetId, bool hit)
        {
            AttackerId = attackerId;
            WeaponId = weaponId;
            TargetId = targetId;
            Hit = hit;
        }
    }

    /// <summary>A Rift Fist swing. <see cref="Step"/> is 1..3 for the light combo.</summary>
    public readonly struct MeleeAttackEvent
    {
        public int AttackerId { get; }
        public int Step { get; }
        public int TargetId { get; }
        public bool Hit { get; }

        public MeleeAttackEvent(int attackerId, int step, int targetId, bool hit)
        {
            AttackerId = attackerId;
            Step = step;
            TargetId = targetId;
            Hit = hit;
        }
    }

    /// <summary>The combatant raised the other firearm slot.</summary>
    public readonly struct WeaponSwappedEvent
    {
        public int CombatantId { get; }
        public WeaponSlot Slot { get; }

        public WeaponSwappedEvent(int combatantId, WeaponSlot slot)
        {
            CombatantId = combatantId;
            Slot = slot;
        }
    }
}
