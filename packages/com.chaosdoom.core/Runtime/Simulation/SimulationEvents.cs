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
}
