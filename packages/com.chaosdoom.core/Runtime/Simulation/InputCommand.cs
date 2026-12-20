#nullable enable
using System;

namespace ChaosDoom.Core.Simulation
{
    /// <summary>
    /// One tick of player intent. This is the only thing the client sends to the
    /// server; the server simulates from it. Values are clamped so a malformed
    /// packet can never inject out-of-bounds movement.
    /// </summary>
    public readonly struct InputCommand
    {
        public int CombatantId { get; }
        public float MoveX { get; }
        public float MoveZ { get; }
        public float YawDegrees { get; }
        public float PitchDegrees { get; }

        public bool Jump { get; }
        public bool Jetpack { get; }
        public bool Fire { get; }
        public bool Reload { get; }
        public bool Ability1 { get; }
        public bool Ability2 { get; }
        public bool Ultimate { get; }

        /// <summary>Request one Rift Fist attack. The simulation advances the combo.</summary>
        public bool Melee { get; }

        /// <summary>Toggle primary/sidearm. Edge-detected by the simulation.</summary>
        public bool Swap { get; }

        public InputCommand(
            int combatantId,
            float moveX,
            float moveZ,
            float yawDegrees,
            float pitchDegrees,
            bool jump = false,
            bool jetpack = false,
            bool fire = false,
            bool reload = false,
            bool ability1 = false,
            bool ability2 = false,
            bool ultimate = false,
            bool melee = false,
            bool swap = false)
        {
            if (combatantId < 0) throw new ArgumentOutOfRangeException(nameof(combatantId));
            if (float.IsNaN(yawDegrees) || float.IsInfinity(yawDegrees))
            {
                throw new ArgumentOutOfRangeException(nameof(yawDegrees));
            }

            CombatantId = combatantId;
            MoveX = Math.Clamp(moveX, -1f, 1f);
            MoveZ = Math.Clamp(moveZ, -1f, 1f);
            YawDegrees = NormalizeYaw(yawDegrees);
            PitchDegrees = Math.Clamp(pitchDegrees, -89f, 89f);

            Jump = jump;
            Jetpack = jetpack;
            Fire = fire;
            Reload = reload;
            Ability1 = ability1;
            Ability2 = ability2;
            Ultimate = ultimate;
            Melee = melee;
            Swap = swap;
        }

        /// <summary>Stationary input used for disconnected players and tests.</summary>
        public static InputCommand Idle(int combatantId, float yawDegrees = 0f)
            => new InputCommand(combatantId, 0f, 0f, yawDegrees, 0f);

        public static float NormalizeYaw(float degrees)
        {
            float wrapped = degrees % 360f;
            if (wrapped < 0f) wrapped += 360f;
            return wrapped;
        }
    }
}
