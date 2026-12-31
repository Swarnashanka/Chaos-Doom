#nullable enable
using System;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Simulation;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Movement
{
    /// <summary>
    /// Tunable movement parameters that come from the hero and match rules. A
    /// client predictor builds the same tuning from the content catalogs as the
    /// authoritative host, so both sides feed identical numbers into
    /// <see cref="CombatantMovement.Step"/>.
    /// </summary>
    public readonly struct MovementTuning
    {
        public MovementTuning(
            float baseSpeed,
            float jumpVelocity,
            float gravity,
            float jetpackAcceleration,
            float maxFallSpeed)
        {
            if (baseSpeed <= 0f) throw new ArgumentOutOfRangeException(nameof(baseSpeed));
            if (jumpVelocity < 0f) throw new ArgumentOutOfRangeException(nameof(jumpVelocity));
            if (gravity <= 0f) throw new ArgumentOutOfRangeException(nameof(gravity));
            if (jetpackAcceleration < 0f) throw new ArgumentOutOfRangeException(nameof(jetpackAcceleration));
            if (maxFallSpeed <= 0f) throw new ArgumentOutOfRangeException(nameof(maxFallSpeed));

            BaseSpeed = baseSpeed;
            JumpVelocity = jumpVelocity;
            Gravity = gravity;
            JetpackAcceleration = jetpackAcceleration;
            MaxFallSpeed = maxFallSpeed;
        }

        public float BaseSpeed { get; }
        public float JumpVelocity { get; }
        public float Gravity { get; }
        public float JetpackAcceleration { get; }
        public float MaxFallSpeed { get; }
    }

    /// <summary>Mutable kinematic state of one combatant.</summary>
    public struct MovementBody
    {
        public Vec3 Position;
        public Vec3 Velocity;
        public bool IsGrounded;

        public MovementBody(Vec3 position, Vec3 velocity, bool isGrounded)
        {
            Position = position;
            Velocity = velocity;
            IsGrounded = isGrounded;
        }
    }

    /// <summary>
    /// Deterministic movement step shared by the authoritative simulation and
    /// client-side prediction. It contains no RNG, no engine types, and no
    /// allocation, so replaying the same inputs from the same body state produces
    /// the same result on both sides.
    /// </summary>
    public static class CombatantMovement
    {
        /// <summary>
        /// Client and host tuning that shares the authoritative default gravity,
        /// jump, jetpack and fall-speed values.
        /// </summary>
        public static MovementTuning CreateTuning(float baseSpeed)
        {
            return new MovementTuning(
                baseSpeed,
                CombatantState.DefaultJumpVelocity,
                CombatantState.DefaultGravity,
                CombatantState.DefaultJetpackAcceleration,
                CombatantState.DefaultMaxFallSpeed);
        }

        public static void Step(
            float deltaTime,
            in InputCommand input,
            in MovementTuning tuning,
            ref MovementBody body,
            JetpackState jetpack,
            StatusEffectSet statuses,
            bool isAirSlamming,
            float weaponMoveSpeedMultiplier,
            WorldGrid? world)
        {
            if (deltaTime < 0f) throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (jetpack is null) throw new ArgumentNullException(nameof(jetpack));
            if (statuses is null) throw new ArgumentNullException(nameof(statuses));

            float yawRadians = input.YawDegrees * (MathF.PI / 180f);
            Vec3 forward = new Vec3(MathF.Sin(yawRadians), 0f, MathF.Cos(yawRadians));
            Vec3 right = new Vec3(MathF.Cos(yawRadians), 0f, -MathF.Sin(yawRadians));

            Vec3 wish = forward * input.MoveZ + right * input.MoveX;
            if (wish.SqrMagnitude > 1f) wish = wish.Normalized;

            bool slamming = isAirSlamming;
            float speed = slamming ? 0f : tuning.BaseSpeed * statuses.MovementMultiplier * weaponMoveSpeedMultiplier;
            float horizontalX = wish.X * speed;
            float horizontalZ = wish.Z * speed;

            bool groundedBeforeStep = body.IsGrounded;
            bool wantsThrust = !slamming && input.Jetpack && statuses.CanMove;
            bool thrusting = jetpack.Tick(deltaTime, wantsThrust, groundedBeforeStep);

            float vertical = groundedBeforeStep && body.Velocity.Y <= 0f ? 0f : body.Velocity.Y;

            if (slamming)
            {
                // Air slam: a hard downward spike with no horizontal drift.
                vertical = -tuning.MaxFallSpeed;
            }
            else
            {
                if (groundedBeforeStep && input.Jump && statuses.CanMove)
                {
                    vertical = tuning.JumpVelocity;
                }

                if (thrusting) vertical += tuning.JetpackAcceleration * deltaTime;
            }

            vertical -= tuning.Gravity * deltaTime;

            if (vertical < -tuning.MaxFallSpeed) vertical = -tuning.MaxFallSpeed;

            if (world is null)
            {
                // Original flat-plane arena: the floor is always Y = 0.
                body.Position += new Vec3(horizontalX, vertical, horizontalZ) * deltaTime;

                if (body.Position.Y <= 0f)
                {
                    body.Position = new Vec3(body.Position.X, 0f, body.Position.Z);
                    if (vertical < 0f) vertical = 0f;
                    body.IsGrounded = true;
                }
                else
                {
                    body.IsGrounded = false;
                }

                body.Velocity = new Vec3(horizontalX, vertical, horizontalZ);
                return;
            }

            float feetY = body.Position.Y;
            float stepHeight = groundedBeforeStep ? CombatantState.StepHeight : CombatantState.StepHeight * 0.45f;
            float maxStep = feetY + stepHeight;

            float x = body.Position.X;
            float z = body.Position.Z;
            float targetX = x + horizontalX * deltaTime;
            float targetZ = z + horizontalZ * deltaTime;

            // Leaving the arena rectangle is allowed: the simulation drains
            // health while the combatant is out of bounds. Only solid geometry
            // blocks the move here.
            if (!world.IsBlocked(targetX, targetZ, CombatantState.BodyRadius, feetY, maxStep, CombatantState.BodyHeight))
            {
                x = targetX;
                z = targetZ;
            }
            else
            {
                // Slide along whichever axis is still free so a wall does not
                // stop all momentum and bots do not wedge on container corners.
                float slideX = targetX;
                float slideZ = z;
                if (!world.IsBlocked(slideX, slideZ, CombatantState.BodyRadius, feetY, maxStep, CombatantState.BodyHeight))
                {
                    x = slideX;
                    z = slideZ;
                }
                else
                {
                    slideX = x;
                    slideZ = targetZ;
                    if (!world.IsBlocked(slideX, slideZ, CombatantState.BodyRadius, feetY, maxStep, CombatantState.BodyHeight))
                    {
                        x = slideX;
                        z = slideZ;
                    }
                    else
                    {
                        horizontalX = 0f;
                        horizontalZ = 0f;
                    }
                }
            }

            float support = world.SupportHeightAt(x, z, feetY, stepHeight);
            bool supportReachable = support <= maxStep;
            float newY = feetY + vertical * deltaTime;

            if (vertical > 0f)
            {
                // Crane beams, catwalks and deck undersides are real ceilings:
                // jetpack thrust stops instead of passing through them.
                float ceiling = world.CeilingHeightAt(x, z, CombatantState.BodyRadius, feetY);
                if (newY + CombatantState.BodyHeight > ceiling)
                {
                    newY = MathF.Max(feetY, ceiling - CombatantState.BodyHeight);
                    vertical = 0f;
                }
            }

            if (!supportReachable)
            {
                // The cell is solid around the feet (only possible after a
                // teleport or a spawn inside geometry): stay put instead of
                // popping onto the roof.
                newY = feetY;
                if (vertical < 0f) vertical = 0f;
                body.IsGrounded = false;
            }
            else
            {
                float snapDown = groundedBeforeStep ? stepHeight : 0.02f;
                if (vertical <= 0f && support >= feetY - snapDown)
                {
                    // Standing still, stepping up a small ledge or ramp cell, or
                    // walking down a ramp step no taller than StepHeight stays
                    // glued to the ground instead of hopping into the air.
                    newY = support;
                    vertical = 0f;
                    body.IsGrounded = true;
                }
                else if (newY <= support)
                {
                    // Landing on the floor, a container roof, the pit floor or
                    // a catwalk/crane beam.
                    newY = support;
                    if (vertical < 0f) vertical = 0f;
                    body.IsGrounded = true;
                }
                else
                {
                    body.IsGrounded = false;
                }
            }

            body.Position = new Vec3(x, newY, z);
            body.Velocity = new Vec3(horizontalX, vertical, horizontalZ);
        }
    }
}
