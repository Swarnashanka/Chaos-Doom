#nullable enable
using System;

namespace ChaosDoom.Core.Movement
{
    public enum MovementState
    {
        Grounded,
        Airborne,
        Jetpack,
        Sliding,
        WallClimb,
        Dodging,
        Staggered,
        Dead
    }

    /// <summary>Movement formulas shared by the client prediction and server simulation.</summary>
    public static class MovementMath
    {
        /// <summary>Peak height of a ballistic jump: v^2 / (2g).</summary>
        public static float JumpHeight(float jumpVelocity, float gravity)
        {
            if (jumpVelocity < 0f) throw new ArgumentOutOfRangeException(nameof(jumpVelocity));
            if (gravity <= 0f) throw new ArgumentOutOfRangeException(nameof(gravity));
            return (jumpVelocity * jumpVelocity) / (2f * gravity);
        }

        /// <summary>Total airtime of a ballistic jump: 2v / g.</summary>
        public static float JumpAirtime(float jumpVelocity, float gravity)
        {
            if (jumpVelocity < 0f) throw new ArgumentOutOfRangeException(nameof(jumpVelocity));
            if (gravity <= 0f) throw new ArgumentOutOfRangeException(nameof(gravity));
            return (2f * jumpVelocity) / gravity;
        }

        public static float JetpackNetAcceleration(float thrust, float gravity) => thrust - gravity;

        /// <summary>Upper bound on distance moved in one tick, used by anti-cheat.</summary>
        public static float MaxStepDistance(float speed, float tickSeconds, float tolerance = 1.25f)
        {
            if (speed < 0f) throw new ArgumentOutOfRangeException(nameof(speed));
            if (tickSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(tickSeconds));
            if (tolerance < 1f) throw new ArgumentOutOfRangeException(nameof(tolerance));
            return speed * tickSeconds * tolerance;
        }

        /// <summary>Dodge average speed over its duration.</summary>
        public static float DodgeSpeed(float distance, float durationSeconds)
        {
            if (distance < 0f) throw new ArgumentOutOfRangeException(nameof(distance));
            if (durationSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(durationSeconds));
            return distance / durationSeconds;
        }

        /// <summary>Horizontal drift available during a dive or air dash.</summary>
        public static float AirDrift(float horizontalSpeed, float airControlMultiplier, float seconds)
        {
            if (horizontalSpeed < 0f) throw new ArgumentOutOfRangeException(nameof(horizontalSpeed));
            if (airControlMultiplier < 0f) throw new ArgumentOutOfRangeException(nameof(airControlMultiplier));
            if (seconds < 0f) throw new ArgumentOutOfRangeException(nameof(seconds));
            return horizontalSpeed * airControlMultiplier * seconds;
        }
    }
}
