#nullable enable
using System;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;

namespace ChaosDoom.Core.Simulation
{
    /// <summary>
    /// Deliberately simple bot: face the nearest enemy, hold a preferred range,
    /// strafe, fire in bursts, and request abilities on a cadence. It is shared by
    /// the headless harness and the Unity bootstrap so both drive the same rules.
    /// It is not a shipping AI.
    /// </summary>
    public static class SimpleBot
    {
        public static InputCommand Decide(MatchSimulation simulation, CombatantState self, int tick)
        {
            if (!self.IsAlive) return InputCommand.Idle(self.Id, self.YawDegrees);

            CombatantState? target = FindTarget(simulation, self);
            if (target is null) return InputCommand.Idle(self.Id, self.YawDegrees);

            // Slot (not global id) keeps mirrored teams behaviorally identical.
            int slot = self.Id % 100;

            Vec3 toTarget = target.Position - self.Position;
            float distance = toTarget.Magnitude;
            float horizontal = MathF.Sqrt(toTarget.X * toTarget.X + toTarget.Z * toTarget.Z);

            float yaw = horizontal < 0.001f ? self.YawDegrees : MathF.Atan2(toTarget.X, toTarget.Z) * (180f / MathF.PI);
            float pitch = horizontal < 0.001f ? 0f : MathF.Atan2(toTarget.Y, horizontal) * (180f / MathF.PI);

            // Mirror the lateral components for team B so both teams are true
            // reflections of each other and the harness can measure side bias.
            float mirrorSign = self.Team == TdmMatch.TeamA ? 1f : -1f;

            // Small deterministic aim error so bots are not literal aimbots.
            float wobble = MathF.Sin((tick + slot * 17) * 0.09f) * 3.0f;
            yaw += wobble * mirrorSign;
            pitch += wobble * 0.35f;

            float preferred = self.Weapon.RangeOptimal * 0.55f;
            float moveZ = distance > self.Weapon.RangeOptimal ? 1f
                : distance < preferred ? -0.8f
                : 0.25f;

            float strafe = MathF.Sin((tick + slot * 23) * 0.045f) * (distance < 22f ? 0.8f : 0.25f) * mirrorSign;

            bool jetpack = distance > 16f && (tick + slot * 7) % 150 < 16;
            bool jump = (tick + slot * 11) % 210 < 4 && distance < 12f;

            // Burst fire with a per-player cadence, plus occasional repositioning
            // pauses. Real players are not firing 100% of the time.
            bool burstWindow = (tick + slot * 11) % 60 < 14;
            bool repositioning = (tick + slot * 29) % 300 < 30;
            bool fire = burstWindow
                        && !repositioning
                        && !self.Weapon.IsReloading
                        && distance <= self.Weapon.RangeMax
                        && !target.IsProtected;

            // Request abilities on a cadence. The server rejects out-of-range or
            // untargetable casts without spending the cooldown, so the bot can ask
            // freely without encoding every hero's targeting rule.
            bool ability1 = self.Abilities.Ability1 is { IsReady: true } && (tick + slot * 7) % 75 < 10;
            bool ability2 = self.Abilities.Ability2 is { IsReady: true } && (tick + slot * 11) % 110 < 8;
            bool ultimate = self.UltimateReady && (tick + slot * 13) % 90 < 10;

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
                ultimate: ultimate);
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
