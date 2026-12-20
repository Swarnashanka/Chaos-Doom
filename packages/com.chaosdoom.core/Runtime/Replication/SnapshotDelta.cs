#nullable enable
using System;
using System.Collections.Generic;
using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Simulation;

namespace ChaosDoom.Core.Replication
{
    /// <summary>
    /// Computes and applies delta snapshots. Fields are compared after
    /// quantization, which guarantees that a reconstructed delta and a full
    /// keyframe produce byte-identical encodings.
    /// </summary>
    public static class SnapshotDelta
    {
        public static MatchSnapshotDelta Compute(MatchSnapshot baseline, MatchSnapshot current)
        {
            if (baseline is null) throw new ArgumentNullException(nameof(baseline));
            if (current is null) throw new ArgumentNullException(nameof(current));

            var delta = new MatchSnapshotDelta
            {
                BaselineTick = baseline.Tick,
                Tick = current.Tick,
                TeamAScore = current.TeamAScore,
                TeamBScore = current.TeamBScore,
                RemainingSeconds = current.RemainingSeconds,
                IsOver = current.IsOver
            };

            for (int i = 0; i < current.Combatants.Count; i++)
            {
                CombatantSnapshot next = current.Combatants[i];
                CombatantSnapshot? previous = baseline.Find(next.Id);
                SnapshotField changed = previous is null ? SnapshotField.All : Compare(previous, next);
                if (changed == SnapshotField.None) continue;

                delta.Changes.Add(new CombatantDelta
                {
                    Id = next.Id,
                    Changed = changed,
                    Value = next
                });
            }

            for (int i = 0; i < baseline.Combatants.Count; i++)
            {
                CombatantSnapshot previous = baseline.Combatants[i];
                if (current.Find(previous.Id) is not null) continue;

                delta.Changes.Add(new CombatantDelta
                {
                    Id = previous.Id,
                    Changed = SnapshotField.Removed,
                    Removed = true
                });
            }

            delta.ZonesChanged = !ZonesEqual(baseline.Zones, current.Zones);
            if (delta.ZonesChanged)
            {
                for (int i = 0; i < current.Zones.Count; i++)
                {
                    delta.Zones.Add(current.Zones[i].Clone());
                }
            }

            return delta;
        }

        public static byte[] Encode(MatchSnapshotDelta delta)
        {
            if (delta is null) throw new ArgumentNullException(nameof(delta));

            var writer = new SnapshotWriter();
            writer.WriteByte(SnapshotCodec.Version);
            writer.WriteVarUInt((uint)delta.BaselineTick);
            writer.WriteVarUInt((uint)delta.Tick);
            writer.WriteVarInt(delta.TeamAScore);
            writer.WriteVarInt(delta.TeamBScore);
            writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(delta.RemainingSeconds));
            writer.WriteByte(delta.IsOver ? (byte)1 : (byte)0);
            writer.WriteVarUInt((uint)delta.Changes.Count);

            for (int i = 0; i < delta.Changes.Count; i++)
            {
                CombatantDelta change = delta.Changes[i];
                writer.WriteVarUInt((uint)change.Id);
                writer.WriteVarUInt((uint)change.Changed);
                if (change.Removed) continue;

                CombatantSnapshot value = change.Value
                    ?? throw new InvalidOperationException($"Delta for combatant {change.Id} has no value.");
                WriteChangedFields(writer, change.Changed, value);
            }

            writer.WriteByte(delta.ZonesChanged ? (byte)1 : (byte)0);
            if (delta.ZonesChanged)
            {
                SnapshotCodec.WriteZones(writer, delta.Zones);
            }

            writer.WriteChecksum();
            return writer.ToArray();
        }

        public static MatchSnapshotDelta Decode(byte[] data)
        {
            if (data is null) throw new ArgumentNullException(nameof(data));
            if (data.Length < 5) throw new FormatException("Delta is too short.");

            var reader = new SnapshotReader(data);
            byte version = reader.ReadByte();
            if (version != SnapshotCodec.Version)
            {
                throw new FormatException($"Unsupported delta version {version}.");
            }

            var delta = new MatchSnapshotDelta
            {
                BaselineTick = (int)reader.ReadVarUInt(),
                Tick = (int)reader.ReadVarUInt(),
                TeamAScore = reader.ReadVarInt(),
                TeamBScore = reader.ReadVarInt(),
                RemainingSeconds = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt()),
                IsOver = reader.ReadByte() != 0
            };

            int count = (int)reader.ReadVarUInt();
            if (count < 0 || count > 64) throw new FormatException("Invalid delta count.");

            for (int i = 0; i < count; i++)
            {
                var change = new CombatantDelta
                {
                    Id = (int)reader.ReadVarUInt(),
                    Changed = (SnapshotField)reader.ReadVarUInt()
                };

                if ((change.Changed & ~SnapshotField.All & ~SnapshotField.Removed) != 0)
                {
                    throw new FormatException("Delta contains unknown field bits.");
                }

                if ((change.Changed & SnapshotField.Removed) != 0)
                {
                    change.Removed = true;
                }
                else
                {
                    change.Value = ReadChangedFields(reader, change.Changed);
                    change.Value.Id = change.Id;
                }

                delta.Changes.Add(change);
            }

            delta.ZonesChanged = reader.ReadByte() != 0;
            if (delta.ZonesChanged)
            {
                delta.Zones = SnapshotCodec.ReadZones(reader);
            }

            reader.VerifyChecksum();
            reader.EnsureFullyConsumed();
            return delta;
        }

        /// <summary>
        /// Rebuilds the current snapshot from a baseline. Throws when the delta was
        /// computed against a different tick, which is exactly the condition a
        /// client uses to request a fresh keyframe.
        /// </summary>
        public static MatchSnapshot Apply(MatchSnapshot baseline, MatchSnapshotDelta delta)
        {
            if (baseline is null) throw new ArgumentNullException(nameof(baseline));
            if (delta is null) throw new ArgumentNullException(nameof(delta));
            if (baseline.Tick != delta.BaselineTick)
            {
                throw new InvalidOperationException(
                    $"Delta baseline tick {delta.BaselineTick} does not match snapshot tick {baseline.Tick}.");
            }

            MatchSnapshot result = baseline.Clone();
            result.Tick = delta.Tick;
            result.TeamAScore = delta.TeamAScore;
            result.TeamBScore = delta.TeamBScore;
            result.RemainingSeconds = delta.RemainingSeconds;
            result.IsOver = delta.IsOver;

            for (int i = 0; i < delta.Changes.Count; i++)
            {
                CombatantDelta change = delta.Changes[i];
                if (change.Removed)
                {
                    result.Combatants.RemoveAll(c => c.Id == change.Id);
                    continue;
                }

                CombatantSnapshot value = change.Value
                    ?? throw new InvalidOperationException($"Delta for combatant {change.Id} has no value.");

                CombatantSnapshot? target = result.Find(change.Id);
                if (target is null)
                {
                    target = new CombatantSnapshot { Id = change.Id, Team = value.Team };
                    result.Combatants.Add(target);
                }

                ApplyFields(target, change.Changed, value);
            }

            if (delta.ZonesChanged)
            {
                result.Zones.Clear();
                for (int i = 0; i < delta.Zones.Count; i++)
                {
                    result.Zones.Add(delta.Zones[i].Clone());
                }
            }

            return result;
        }

        private static SnapshotField Compare(CombatantSnapshot a, CombatantSnapshot b)
        {
            SnapshotField changed = SnapshotField.None;

            if (SnapshotQuantization.Position(a.Position.X) != SnapshotQuantization.Position(b.Position.X)
                || SnapshotQuantization.Position(a.Position.Y) != SnapshotQuantization.Position(b.Position.Y)
                || SnapshotQuantization.Position(a.Position.Z) != SnapshotQuantization.Position(b.Position.Z))
            {
                changed |= SnapshotField.Position;
            }

            if (SnapshotQuantization.Yaw(a.YawDegrees) != SnapshotQuantization.Yaw(b.YawDegrees))
            {
                changed |= SnapshotField.Yaw;
            }

            if (SnapshotQuantization.Pitch(a.PitchDegrees) != SnapshotQuantization.Pitch(b.PitchDegrees))
            {
                changed |= SnapshotField.Pitch;
            }

            if (SnapshotQuantization.Health(a.Health) != SnapshotQuantization.Health(b.Health))
            {
                changed |= SnapshotField.Health;
            }

            if (SnapshotQuantization.Health(a.Shield) != SnapshotQuantization.Health(b.Shield))
            {
                changed |= SnapshotField.Shield;
            }

            if (a.Ammo != b.Ammo) changed |= SnapshotField.Ammo;

            if (a.IsReloading != b.IsReloading
                || SnapshotQuantization.Ticks(a.ReloadRemaining) != SnapshotQuantization.Ticks(b.ReloadRemaining))
            {
                changed |= SnapshotField.Reload;
            }

            if (a.IsAlive != b.IsAlive) changed |= SnapshotField.Alive;
            if (a.Kills != b.Kills) changed |= SnapshotField.Kills;
            if (a.Deaths != b.Deaths) changed |= SnapshotField.Deaths;

            if (SnapshotQuantization.Normalized(a.UltimateNormalized) != SnapshotQuantization.Normalized(b.UltimateNormalized))
            {
                changed |= SnapshotField.Ultimate;
            }

            if (SnapshotQuantization.Normalized(a.JetpackNormalized) != SnapshotQuantization.Normalized(b.JetpackNormalized))
            {
                changed |= SnapshotField.Jetpack;
            }

            if (a.IsGrounded != b.IsGrounded) changed |= SnapshotField.Grounded;

            if (SnapshotQuantization.Ticks(a.ProtectionRemaining) != SnapshotQuantization.Ticks(b.ProtectionRemaining))
            {
                changed |= SnapshotField.Protection;
            }

            if (SnapshotQuantization.Ticks(a.RespawnRemaining) != SnapshotQuantization.Ticks(b.RespawnRemaining))
            {
                changed |= SnapshotField.Respawn;
            }

            if (!StatusesEqual(a.Statuses, b.Statuses)) changed |= SnapshotField.Statuses;
            if (!AbilitiesEqual(a.Abilities, b.Abilities)) changed |= SnapshotField.Abilities;

            if (a.ActiveWeaponSlot != b.ActiveWeaponSlot
                || !string.Equals(a.ActiveWeaponId, b.ActiveWeaponId, StringComparison.Ordinal))
            {
                changed |= SnapshotField.Weapon;
            }

            if (SnapshotQuantization.Ticks(a.SwapRemaining) != SnapshotQuantization.Ticks(b.SwapRemaining))
            {
                changed |= SnapshotField.Swap;
            }

            if (SnapshotQuantization.Ticks(a.MeleeCooldownRemaining) != SnapshotQuantization.Ticks(b.MeleeCooldownRemaining)
                || a.MeleeComboStep != b.MeleeComboStep
                || a.MeleeAttackCount != b.MeleeAttackCount)
            {
                changed |= SnapshotField.Melee;
            }

            return changed;
        }

        private static bool StatusesEqual(List<StatusSnapshot> a, List<StatusSnapshot> b)
        {
            if (a.Count != b.Count) return false;

            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].Kind != b[i].Kind) return false;
                if (SnapshotQuantization.Magnitude(a[i].Magnitude) != SnapshotQuantization.Magnitude(b[i].Magnitude)) return false;
                if (SnapshotQuantization.Ticks(a[i].RemainingSeconds) != SnapshotQuantization.Ticks(b[i].RemainingSeconds)) return false;
                if (!string.Equals(a[i].SourceId, b[i].SourceId, StringComparison.Ordinal)) return false;
            }

            return true;
        }

        private static bool AbilitiesEqual(List<AbilitySnapshot> a, List<AbilitySnapshot> b)
        {
            if (a.Count != b.Count) return false;

            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].Slot != b[i].Slot) return false;
                if (a[i].Charges != b[i].Charges) return false;
                if (SnapshotQuantization.Normalized(a[i].NormalizedCharge) != SnapshotQuantization.Normalized(b[i].NormalizedCharge)) return false;
            }

            return true;
        }

        private static bool ZonesEqual(List<ZoneSnapshot> a, List<ZoneSnapshot> b)
        {
            if (a.Count != b.Count) return false;

            for (int i = 0; i < a.Count; i++)
            {
                if (!ZoneEqual(a[i], b[i])) return false;
            }

            return true;
        }

        private static bool ZoneEqual(ZoneSnapshot a, ZoneSnapshot b)
        {
            if (a.Id != b.Id || a.OwnerId != b.OwnerId || a.Team != b.Team) return false;
            if (!string.Equals(a.SourceAbilityId, b.SourceAbilityId, StringComparison.Ordinal)) return false;
            if (SnapshotQuantization.Position(a.Center.X) != SnapshotQuantization.Position(b.Center.X)) return false;
            if (SnapshotQuantization.Position(a.Center.Y) != SnapshotQuantization.Position(b.Center.Y)) return false;
            if (SnapshotQuantization.Position(a.Center.Z) != SnapshotQuantization.Position(b.Center.Z)) return false;
            if (SnapshotQuantization.Position(a.Radius) != SnapshotQuantization.Position(b.Radius)) return false;
            if (SnapshotQuantization.ZoneTime(a.RemainingSeconds) != SnapshotQuantization.ZoneTime(b.RemainingSeconds)) return false;
            if (SnapshotQuantization.Ticks(a.PulseIntervalSeconds) != SnapshotQuantization.Ticks(b.PulseIntervalSeconds)) return false;
            if (SnapshotQuantization.ZoneTime(a.SecondsUntilPulse) != SnapshotQuantization.ZoneTime(b.SecondsUntilPulse)) return false;
            if (a.PulseCount != b.PulseCount) return false;
            return EffectsEqual(a.Effects, b.Effects);
        }

        private static bool EffectsEqual(List<AbilityEffect> a, List<AbilityEffect> b)
        {
            if (a.Count != b.Count) return false;

            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].Kind != b[i].Kind) return false;
                if (a[i].Target != b[i].Target) return false;
                if (SnapshotQuantization.Magnitude(a[i].Amount) != SnapshotQuantization.Magnitude(b[i].Amount)) return false;
                if (SnapshotQuantization.Ticks(a[i].DurationSeconds) != SnapshotQuantization.Ticks(b[i].DurationSeconds)) return false;
                if (a[i].StatusKind != b[i].StatusKind) return false;
            }

            return true;
        }

        private static void WriteChangedFields(SnapshotWriter writer, SnapshotField changed, CombatantSnapshot value)
        {
            if ((changed & SnapshotField.Position) != 0) SnapshotCodec.WritePosition(writer, value.Position);
            if ((changed & SnapshotField.Yaw) != 0) writer.WriteByte((byte)SnapshotQuantization.Yaw(value.YawDegrees));
            if ((changed & SnapshotField.Pitch) != 0) writer.WriteByte((byte)(SnapshotQuantization.Pitch(value.PitchDegrees) + 90));
            if ((changed & SnapshotField.Health) != 0) writer.WriteVarUInt((uint)SnapshotQuantization.Health(value.Health));
            if ((changed & SnapshotField.Shield) != 0) writer.WriteVarUInt((uint)SnapshotQuantization.Health(value.Shield));
            if ((changed & SnapshotField.Ammo) != 0) writer.WriteVarUInt((uint)value.Ammo);
            if ((changed & SnapshotField.Reload) != 0)
            {
                writer.WriteByte(value.IsReloading ? (byte)1 : (byte)0);
                writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(value.ReloadRemaining));
            }

            if ((changed & SnapshotField.Alive) != 0) writer.WriteByte(value.IsAlive ? (byte)1 : (byte)0);
            if ((changed & SnapshotField.Kills) != 0) writer.WriteVarUInt((uint)value.Kills);
            if ((changed & SnapshotField.Deaths) != 0) writer.WriteVarUInt((uint)value.Deaths);
            if ((changed & SnapshotField.Ultimate) != 0) writer.WriteByte((byte)SnapshotQuantization.Normalized(value.UltimateNormalized));
            if ((changed & SnapshotField.Jetpack) != 0) writer.WriteByte((byte)SnapshotQuantization.Normalized(value.JetpackNormalized));
            if ((changed & SnapshotField.Grounded) != 0) writer.WriteByte(value.IsGrounded ? (byte)1 : (byte)0);
            if ((changed & SnapshotField.Protection) != 0) writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(value.ProtectionRemaining));
            if ((changed & SnapshotField.Respawn) != 0) writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(value.RespawnRemaining));
            if ((changed & SnapshotField.Weapon) != 0)
            {
                writer.WriteByte((byte)value.ActiveWeaponSlot);
                writer.WriteString(value.ActiveWeaponId);
            }

            if ((changed & SnapshotField.Swap) != 0) writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(value.SwapRemaining));
            if ((changed & SnapshotField.Melee) != 0)
            {
                writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(value.MeleeCooldownRemaining));
                writer.WriteByte((byte)value.MeleeComboStep);
                writer.WriteVarUInt((uint)value.MeleeAttackCount);
            }

            if ((changed & SnapshotField.Statuses) != 0) SnapshotCodec.WriteStatuses(writer, value.Statuses);
            if ((changed & SnapshotField.Abilities) != 0) SnapshotCodec.WriteAbilities(writer, value.Abilities);
        }

        private static CombatantSnapshot ReadChangedFields(SnapshotReader reader, SnapshotField changed)
        {
            var value = new CombatantSnapshot();
            if ((changed & SnapshotField.Position) != 0) value.Position = SnapshotCodec.ReadPosition(reader);
            if ((changed & SnapshotField.Yaw) != 0) value.YawDegrees = SnapshotQuantization.DequantizeYaw(reader.ReadByte());
            if ((changed & SnapshotField.Pitch) != 0) value.PitchDegrees = SnapshotQuantization.DequantizePitch(reader.ReadByte() - 90);
            if ((changed & SnapshotField.Health) != 0) value.Health = SnapshotQuantization.DequantizeHealth((int)reader.ReadVarUInt());
            if ((changed & SnapshotField.Shield) != 0) value.Shield = SnapshotQuantization.DequantizeHealth((int)reader.ReadVarUInt());
            if ((changed & SnapshotField.Ammo) != 0) value.Ammo = (int)reader.ReadVarUInt();
            if ((changed & SnapshotField.Reload) != 0)
            {
                value.IsReloading = reader.ReadByte() != 0;
                value.ReloadRemaining = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt());
            }

            if ((changed & SnapshotField.Alive) != 0) value.IsAlive = reader.ReadByte() != 0;
            if ((changed & SnapshotField.Kills) != 0) value.Kills = (int)reader.ReadVarUInt();
            if ((changed & SnapshotField.Deaths) != 0) value.Deaths = (int)reader.ReadVarUInt();
            if ((changed & SnapshotField.Ultimate) != 0) value.UltimateNormalized = SnapshotQuantization.DequantizeNormalized(reader.ReadByte());
            if ((changed & SnapshotField.Jetpack) != 0) value.JetpackNormalized = SnapshotQuantization.DequantizeNormalized(reader.ReadByte());
            if ((changed & SnapshotField.Grounded) != 0) value.IsGrounded = reader.ReadByte() != 0;
            if ((changed & SnapshotField.Protection) != 0) value.ProtectionRemaining = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt());
            if ((changed & SnapshotField.Respawn) != 0) value.RespawnRemaining = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt());
            if ((changed & SnapshotField.Weapon) != 0)
            {
                value.ActiveWeaponSlot = (WeaponSlot)reader.ReadByte();
                if (!Enum.IsDefined(typeof(WeaponSlot), value.ActiveWeaponSlot))
                {
                    throw new FormatException($"Unknown weapon slot {(int)value.ActiveWeaponSlot}.");
                }

                value.ActiveWeaponId = reader.ReadString();
            }

            if ((changed & SnapshotField.Swap) != 0) value.SwapRemaining = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt());
            if ((changed & SnapshotField.Melee) != 0)
            {
                value.MeleeCooldownRemaining = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt());
                value.MeleeComboStep = reader.ReadByte();
                value.MeleeAttackCount = (int)reader.ReadVarUInt();
            }

            if ((changed & SnapshotField.Statuses) != 0) value.Statuses = SnapshotCodec.ReadStatuses(reader);
            if ((changed & SnapshotField.Abilities) != 0) value.Abilities = SnapshotCodec.ReadAbilities(reader);
            return value;
        }

        private static void ApplyFields(CombatantSnapshot target, SnapshotField changed, CombatantSnapshot value)
        {
            if ((changed & SnapshotField.Position) != 0) target.Position = value.Position;
            if ((changed & SnapshotField.Yaw) != 0) target.YawDegrees = value.YawDegrees;
            if ((changed & SnapshotField.Pitch) != 0) target.PitchDegrees = value.PitchDegrees;
            if ((changed & SnapshotField.Health) != 0) target.Health = value.Health;
            if ((changed & SnapshotField.Shield) != 0) target.Shield = value.Shield;
            if ((changed & SnapshotField.Ammo) != 0) target.Ammo = value.Ammo;
            if ((changed & SnapshotField.Reload) != 0)
            {
                target.IsReloading = value.IsReloading;
                target.ReloadRemaining = value.ReloadRemaining;
            }

            if ((changed & SnapshotField.Alive) != 0) target.IsAlive = value.IsAlive;
            if ((changed & SnapshotField.Kills) != 0) target.Kills = value.Kills;
            if ((changed & SnapshotField.Deaths) != 0) target.Deaths = value.Deaths;
            if ((changed & SnapshotField.Ultimate) != 0) target.UltimateNormalized = value.UltimateNormalized;
            if ((changed & SnapshotField.Jetpack) != 0) target.JetpackNormalized = value.JetpackNormalized;
            if ((changed & SnapshotField.Grounded) != 0) target.IsGrounded = value.IsGrounded;
            if ((changed & SnapshotField.Protection) != 0) target.ProtectionRemaining = value.ProtectionRemaining;
            if ((changed & SnapshotField.Respawn) != 0) target.RespawnRemaining = value.RespawnRemaining;
            if ((changed & SnapshotField.Weapon) != 0)
            {
                target.ActiveWeaponSlot = value.ActiveWeaponSlot;
                target.ActiveWeaponId = value.ActiveWeaponId;
            }

            if ((changed & SnapshotField.Swap) != 0) target.SwapRemaining = value.SwapRemaining;
            if ((changed & SnapshotField.Melee) != 0)
            {
                target.MeleeCooldownRemaining = value.MeleeCooldownRemaining;
                target.MeleeComboStep = value.MeleeComboStep;
                target.MeleeAttackCount = value.MeleeAttackCount;
            }

            if ((changed & SnapshotField.Statuses) != 0) target.Statuses = value.Statuses;
            if ((changed & SnapshotField.Abilities) != 0) target.Abilities = value.Abilities;
        }
    }
}
