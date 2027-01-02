#nullable enable
using System;
using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Simulation
{
    /// <summary>
    /// Deterministic rule-based bot used for offline opponents and headless
    /// simulation: approaches the nearest enemy, keeps a preferred range,
    /// strafes, fires in bursts, requests abilities on a cadence and collects
    /// useful pickups. Obstacle steering probes the world grid and picks the
    /// clearest heading toward the desired direction, with a wider detour search
    /// when wedged. All randomness comes from the tick/slot phase so replays
    /// stay identical and mirrored teams behave symmetrically.
    /// </summary>
    public static class SimpleBot
    {
        private const float ProbeNear = 1.2f;
        private const float ProbeFar = 2.6f;
        private const int AbilityWindowTicks = 10;
        private const int Ability2WindowTicks = 8;

        private static readonly float[] NavOffsetDegrees = { 0f, 25f, -25f, 50f, -50f, 80f, -80f, 115f, -115f };
        private static readonly float[] NavOffsetCos = BuildOffsetCos();
        private static readonly float[] NavOffsetSin = BuildOffsetSin();
        private static readonly float[] NavProbeDistances = { 1.2f, 2.4f, 3.8f };

        public static BotProfile Profile(BotDifficulty difficulty) => BotProfile.For(difficulty);

        public static InputCommand Decide(
            MatchSimulation simulation,
            CombatantState self,
            int tick,
            BotDifficulty difficulty = BotDifficulty.Normal)
        {
            if (!self.IsAlive) return InputCommand.Idle(self.Id, self.YawDegrees);

            CombatantState? target = FindTarget(simulation, self);
            if (target is null) return InputCommand.Idle(self.Id, self.YawDegrees);

            // Slot (not global id) keeps mirrored teams behaviorally identical.
            int slot = self.Id % 100;
            BotProfile profile = BotProfile.For(difficulty);

            Vec3 toTarget = target.Position - self.Position;
            float distance = toTarget.Magnitude;
            float horizontal = MathF.Sqrt(toTarget.X * toTarget.X + toTarget.Z * toTarget.Z);

            float exactYaw = horizontal < 0.001f ? self.YawDegrees : MathF.Atan2(toTarget.X, toTarget.Z) * (180f / MathF.PI);
            float pitch = horizontal < 0.001f ? 0f : MathF.Atan2(toTarget.Y, horizontal) * (180f / MathF.PI);

            // Mirror the lateral components for team B so both teams are true
            // reflections of each other and the harness can measure side bias.
            float mirrorSign = self.Team == TdmMatch.TeamA ? 1f : -1f;

            // Deterministic aim error scaled by difficulty so bots are not
            // literal aimbots but harder tiers feel sharper.
            float wobble = MathF.Sin((tick + slot * 17) * 0.09f) * profile.AimWobbleDegrees;
            float yaw = exactYaw + wobble * mirrorSign;
            pitch += wobble * 0.35f;

            float preferred = self.Weapon.RangeOptimal * profile.PreferredRangeFactor;
            float moveZ = distance > self.Weapon.RangeOptimal ? 1f
                : distance < preferred ? -0.8f
                : 0.25f;

            float strafe = MathF.Sin((tick + slot * 23) * 0.045f)
                * (distance < 22f ? 0.8f : 0.25f)
                * mirrorSign
                * profile.StrafeScale;

            // Break off toward a useful ammo / health / fuel pickup when one is
            // available. Aim stays on the enemy so the bot can still fight while
            // walking to the pickup; movement is converted into local axes.
            PickupState? pickup = FindWantedPickup(simulation, self, profile);
            bool pickupClimb = false;
            float pickupFlat = float.MaxValue;
            if (pickup is not null)
            {
                Vec3 toPickup = pickup.Position - self.Position;
                pickupFlat = MathF.Sqrt(toPickup.X * toPickup.X + toPickup.Z * toPickup.Z);
                if (pickupFlat > 0.25f)
                {
                    float pickupDirX = toPickup.X / pickupFlat;
                    float pickupDirZ = toPickup.Z / pickupFlat;
                    float aimRadians = yaw * (MathF.PI / 180f);
                    float aimForwardX = MathF.Sin(aimRadians);
                    float aimForwardZ = MathF.Cos(aimRadians);
                    float aimRightX = MathF.Cos(aimRadians);
                    float aimRightZ = -MathF.Sin(aimRadians);
                    strafe = pickupDirX * aimRightX + pickupDirZ * aimRightZ;
                    moveZ = pickupDirX * aimForwardX + pickupDirZ * aimForwardZ;
                }

                pickupClimb = pickup.Position.Y > self.Position.Y + 0.8f;
            }

            bool jetpack = (distance > 16f && (tick + slot * 7) % 150 < 16)
                || (target.Position.Y > self.Position.Y + 2.5f
                    && distance < 22f
                    && self.Jetpack.NormalizedFuel > 0.12f
                    && (tick + slot * 7) % 60 < 18)
                || (pickupClimb && pickupFlat < 5f);
            bool jump = ((tick + slot * 11) % 210 < 4 && distance < 12f)
                || (pickupClimb && pickupFlat < 3f);

            // Probe the world grid so bots steer around containers instead of
            // grinding into them, then convert the chosen world heading back
            // into local move axes relative to the aim yaw.
            if (simulation.World is { } world && self.IsGrounded)
            {
                float yawRadians = yaw * (MathF.PI / 180f);
                float forwardX = MathF.Sin(yawRadians);
                float forwardZ = MathF.Cos(yawRadians);
                float rightX = MathF.Cos(yawRadians);
                float rightZ = -MathF.Sin(yawRadians);

                float dirX = forwardX * moveZ + rightX * strafe;
                float dirZ = forwardZ * moveZ + rightZ * strafe;
                float length = MathF.Sqrt(dirX * dirX + dirZ * dirZ);
                if (length > 0.01f)
                {
                    dirX /= length;
                    dirZ /= length;

                    float feetY = self.Position.Y;
                    float maxStep = feetY + CombatantState.StepHeight;
                    float horizontalSpeed = MathF.Sqrt(
                        self.Velocity.X * self.Velocity.X + self.Velocity.Z * self.Velocity.Z);
                    bool stuck = horizontalSpeed < 0.4f;

                    if (stuck && (tick + slot) % 12 < 6)
                    {
                        jump = true;
                    }

                    if (stuck
                        || IsDirectionBlocked(world, self, dirX, dirZ, feetY, maxStep, ProbeNear)
                        || IsDirectionBlocked(world, self, dirX, dirZ, feetY, maxStep, ProbeFar))
                    {
                        ChooseDetour(
                            world, self, dirX, dirZ, feetY, maxStep, mirrorSign, stuck,
                            out dirX, out dirZ);
                    }

                    strafe = (dirX * rightX + dirZ * rightZ) * profile.MoveScale;
                    moveZ = (dirX * forwardX + dirZ * forwardZ) * profile.MoveScale;
                }
                else
                {
                    strafe *= profile.MoveScale;
                    moveZ *= profile.MoveScale;
                }
            }
            else
            {
                strafe *= profile.MoveScale;
                moveZ *= profile.MoveScale;
            }

            // Burst fire with a per-player cadence, plus occasional repositioning
            // pauses. Real players are not firing 100% of the time.
            bool burstWindow = (tick + slot * 11) % profile.BurstPeriodTicks < profile.BurstActiveTicks;
            bool repositioning = (tick + slot * 29) % 300 < profile.RepositionWindowTicks;
            bool fire = burstWindow
                        && !repositioning
                        && !self.Weapon.IsReloading
                        && distance <= self.Weapon.RangeMax
                        && !target.IsProtected;

            // Request abilities on a cadence, only when the target is in a
            // plausible engagement range and the ability itself can reach it.
            // The server still validates range, line of sight and targeting
            // rules and rejects invalid casts.
            bool ability1 = self.Abilities.Ability1 is { IsReady: true } ability1State
                            && CanUseAbility(simulation, self, target, ability1State.Spec, distance, profile)
                            && (tick + slot * 7) % profile.Ability1PeriodTicks < AbilityWindowTicks;
            bool ability2 = self.Abilities.Ability2 is { IsReady: true } ability2State
                            && CanUseAbility(simulation, self, target, ability2State.Spec, distance, profile)
                            && (tick + slot * 11) % profile.Ability2PeriodTicks < Ability2WindowTicks;
            bool ultimate = self.UltimateReady
                            && self.Abilities.Ultimate is { } ultimateState
                            && CanUseAbility(simulation, self, target, ultimateState.Spec, distance, profile)
                            && (tick + slot * 13) % profile.UltimatePeriodTicks < AbilityWindowTicks;

            // Charged grenade throw: hold for ~10 ticks at medium range or ~21
            // ticks (full 20 m) at long range, then release. Nearby targets are
            // skipped so the bot does not blow itself up.
            int grenadePhase = (tick + slot * 13) % 240;
            int grenadeHoldTicks = distance > 16f ? 21 : 10;
            bool canThrowGrenade = self.Grenades > 0
                                   && self.GrenadeCooldownRemaining <= 0f
                                   && !target.IsProtected
                                   && distance >= 5f
                                   && distance <= 20f
                                   && pickup is null;
            bool grenade = canThrowGrenade
                           && grenadePhase >= 20
                           && grenadePhase < 20 + grenadeHoldTicks
                           && !self.Statuses.IsStunned
                           && !self.Statuses.Has(StatusEffectKind.Silence);

            // Rift Fist when the target is in reach: 8-tick holds turn into the
            // heavy strike after the 0.2 s wind-up. Also slam down on a nearby
            // target while already high in the air.
            bool melee = distance <= 2.2f
                         && !target.IsProtected
                         && (tick + slot * 5) % 36 < 8;
            bool airSlam = !self.IsGrounded
                           && !self.IsAirSlamming
                           && self.AirSlamCooldownRemaining <= 0f
                           && self.HeightAboveSupport() > 4.2f
                           && horizontal <= 8f
                           && !self.Statuses.IsStunned;
            bool swap = !self.IsSwapping
                        && ((self.ActiveWeaponSlot == WeaponSlot.Primary
                             && self.PrimaryWeapon.IsReloading
                             && self.Sidearm.Ammo > 0
                             && distance < 14f)
                            || (self.ActiveWeaponSlot == WeaponSlot.Sidearm
                                && (self.Sidearm.IsReloading || self.Sidearm.Ammo == 0)
                                && self.PrimaryWeapon.Ammo > 0
                                && !self.PrimaryWeapon.IsReloading));

            return new InputCommand(
                self.Id,
                strafe,
                moveZ,
                yaw,
                pitch,
                jump: jump,
                jetpack: jetpack,
                fire: fire,
                reload: self.Weapon.IsMagazineEmpty && !self.Weapon.IsReloading,
                ability1: ability1,
                ability2: ability2,
                ultimate: ultimate,
                melee: melee,
                swap: swap,
                airSlam: airSlam,
                grenade: grenade);
        }

        private static bool IsDirectionBlocked(
            WorldGrid world,
            CombatantState self,
            float dirX,
            float dirZ,
            float feetY,
            float maxStep,
            float distance)
        {
            return world.IsBlocked(
                self.Position.X + dirX * distance,
                self.Position.Z + dirZ * distance,
                CombatantState.BodyRadius,
                feetY,
                maxStep,
                CombatantState.BodyHeight);
        }

        /// <summary>
        /// Scores a symmetric fan of candidate headings around the desired
        /// direction, preferring clear probes and small deviations. Wider
        /// detours get a bonus when the bot is physically stuck, and the fan is
        /// mirrored for team B so mirror matches stay symmetric.
        /// </summary>
        private static void ChooseDetour(
            WorldGrid world,
            CombatantState self,
            float desiredX,
            float desiredZ,
            float feetY,
            float maxStep,
            float mirrorSign,
            bool stuck,
            out float chosenX,
            out float chosenZ)
        {
            chosenX = desiredX;
            chosenZ = desiredZ;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < NavOffsetDegrees.Length; i++)
            {
                float cos = NavOffsetCos[i];
                float sin = NavOffsetSin[i] * mirrorSign;
                float candX = desiredX * cos + desiredZ * sin;
                float candZ = desiredZ * cos - desiredX * sin;

                int blockedAt = NavProbeDistances.Length;
                for (int p = 0; p < NavProbeDistances.Length; p++)
                {
                    if (IsDirectionBlocked(world, self, candX, candZ, feetY, maxStep, NavProbeDistances[p]))
                    {
                        blockedAt = p;
                        break;
                    }
                }

                float absOffset = MathF.Abs(NavOffsetDegrees[i]);
                float score = NavOffsetCos[i] * 2.4f - (absOffset / 115f) * 0.7f;
                if (blockedAt < NavProbeDistances.Length)
                {
                    score -= 2.0f + (NavProbeDistances.Length - blockedAt) * 1.4f;
                }
                else
                {
                    score += 0.9f;
                }

                if (stuck)
                {
                    score += (absOffset / 115f) * 0.8f;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    chosenX = candX;
                    chosenZ = candZ;
                }
            }
        }

        private static float[] BuildOffsetCos()
        {
            var values = new float[NavOffsetDegrees.Length];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = MathF.Cos(NavOffsetDegrees[i] * (MathF.PI / 180f));
            }

            return values;
        }

        private static float[] BuildOffsetSin()
        {
            var values = new float[NavOffsetDegrees.Length];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = MathF.Sin(NavOffsetDegrees[i] * (MathF.PI / 180f));
            }

            return values;
        }

        /// <summary>
        /// Checks whether an ability is worth requesting against the current
        /// target. Enemy-targeted abilities need the target inside the spec's
        /// own range, ally-targeted abilities need a living ally in range, and
        /// self/area abilities with offensive area effects only fire when the
        /// target is inside the blast radius. This keeps bots from burning
        /// cooldowns on casts that cannot hit anything.
        /// </summary>
        private static bool CanUseAbility(
            MatchSimulation simulation,
            CombatantState self,
            CombatantState target,
            AbilitySpec spec,
            float distance,
            BotProfile profile)
        {
            if (target.IsProtected) return false;
            if (distance > profile.AbilityRange) return false;
            if (spec.RequiresAirborne && self.IsGrounded) return false;

            switch (spec.TargetType)
            {
                case AbilityTargetType.Enemy:
                    return spec.Range > 0f && distance <= spec.Range;
                case AbilityTargetType.Ally:
                    return HasAllyInRange(simulation, self, spec.Range);
            }

            bool areaOffense = false;
            for (int i = 0; i < spec.Effects.Count; i++)
            {
                AbilityEffect effect = spec.Effects[i];
                if (effect.Target != AbilityEffectTarget.AreaEnemies) continue;
                if (effect.Kind is AbilityEffectKind.Damage
                    or AbilityEffectKind.Knockback
                    or AbilityEffectKind.ApplyStatus)
                {
                    areaOffense = true;
                    break;
                }
            }

            if (areaOffense && spec.Radius > 0f)
            {
                return distance <= spec.Radius + 0.75f;
            }

            return true;
        }

        private static bool HasAllyInRange(MatchSimulation simulation, CombatantState self, float range)
        {
            if (range <= 0f) return false;
            float rangeSqr = range * range;
            for (int i = 0; i < simulation.Combatants.Count; i++)
            {
                CombatantState candidate = simulation.Combatants[i];
                if (candidate.Id == self.Id || candidate.Team != self.Team || !candidate.IsAlive) continue;
                if (Vec3.SqrDistance(candidate.Position, self.Position) <= rangeSqr) return true;
            }

            return false;
        }

        /// <summary>
        /// Nearest collectible pickup within reach that restores something the
        /// bot is actually low on: health below max-50, primary magazine half
        /// empty or missing a grenade, or fuel below 25%. Low health widens the
        /// health-pickup search so a hurt bot stays alive longer.
        /// </summary>
        private static PickupState? FindWantedPickup(
            MatchSimulation simulation,
            CombatantState self,
            BotProfile profile)
        {
            bool needsHealth = self.Health.CurrentHealth <= self.Health.MaxHealth - PickupState.HealthRestore;
            bool needsAmmo = self.PrimaryWeapon.Ammo * 2 <= self.PrimaryWeapon.MagazineSize
                             || self.Grenades == 0;
            bool needsFuel = self.Jetpack.NormalizedFuel <= 0.25f;

            bool lowHealth = self.Health.MaxHealth > 0f
                             && self.Health.CurrentHealth <= self.Health.MaxHealth * 0.5f;
            float range = lowHealth ? profile.HealthPickupRange : profile.PickupRange;
            PickupState? best = null;
            float bestSqr = range * range;

            for (int i = 0; i < simulation.Pickups.Count; i++)
            {
                PickupState pickup = simulation.Pickups[i];
                if (!pickup.CanCollect) continue;

                bool wanted = pickup.Kind switch
                {
                    PickupKind.Health => needsHealth,
                    PickupKind.Ammo => needsAmmo,
                    PickupKind.Fuel => needsFuel,
                    _ => false
                };
                if (!wanted) continue;

                float sqr = Vec3.SqrDistance(pickup.Position, self.Position);
                if (sqr >= bestSqr) continue;

                bestSqr = sqr;
                best = pickup;
            }

            return best;
        }

        private static CombatantState? FindTarget(MatchSimulation simulation, CombatantState self)
        {
            CombatantState? best = null;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < simulation.Combatants.Count; i++)
            {
                CombatantState candidate = simulation.Combatants[i];
                if (candidate.Team == self.Team || !candidate.IsAlive) continue;

                float distance = Vec3.SqrDistance(candidate.Position, self.Position);
                if (distance >= bestDistance) continue;

                bestDistance = distance;
                best = candidate;
            }

            return best;
        }
    }
}
