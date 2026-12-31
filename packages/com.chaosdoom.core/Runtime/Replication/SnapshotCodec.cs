#nullable enable
using System;
using System.Collections.Generic;
using System.Text;
using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Simulation;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Replication
{
    /// <summary>
    /// Quantization shared by the full-snapshot codec and the delta encoder. Both
    /// sides compare quantized integers, so a delta that is "unchanged" on the
    /// wire can never disagree with the keyframe encoding.
    /// </summary>
    public static class SnapshotQuantization
    {
        public const float PositionScale = 100f;   // 1 cm
        public const float HealthScale = 4f;       // quarter hit point
        public const float NormalizedScale = 255f; // 8-bit bar
        public const float TimeScale = 30f;        // simulation ticks
        public const float ZoneTimeScale = 10f;    // 100 ms; zone timers do not need per-tick precision
        public const float MagnitudeScale = 1000f;
        public const int YawSteps = 256;

        public static int Position(float value) => (int)MathF.Round(value * PositionScale);
        public static int Health(float value) => (int)MathF.Round(value * HealthScale);
        public static int Normalized(float value) => Math.Clamp((int)MathF.Round(value * NormalizedScale), 0, 255);
        public static int Ticks(float seconds) => Math.Clamp((int)MathF.Round(seconds * TimeScale), 0, 65535);
        public static int ZoneTime(float seconds) => Math.Clamp((int)MathF.Round(seconds * ZoneTimeScale), 0, 65535);
        public static int Magnitude(float value) => Math.Clamp((int)MathF.Round(value * MagnitudeScale), 0, int.MaxValue);

        public static int Yaw(float degrees)
        {
            float wrapped = degrees % 360f;
            if (wrapped < 0f) wrapped += 360f;
            int step = (int)MathF.Round(wrapped * YawSteps / 360f) % YawSteps;
            return step < 0 ? step + YawSteps : step;
        }

        public static int Pitch(float degrees) => Math.Clamp((int)MathF.Round(degrees), -89, 89);

        public static float DequantizePosition(int value) => value / PositionScale;
        public static float DequantizeHealth(int value) => value / HealthScale;
        public static float DequantizeNormalized(int value) => value / NormalizedScale;
        public static float DequantizeTicks(int value) => value / TimeScale;
        public static float DequantizeZoneTime(int value) => value / ZoneTimeScale;
        public static float DequantizeMagnitude(int value) => value / MagnitudeScale;
        public static float DequantizeYaw(int value) => value * 360f / YawSteps;
        public static float DequantizePitch(int value) => value;
    }

    /// <summary>
    /// Compact binary encoding for snapshots. Values are quantized (centimetres,
    /// quarter hit points, 8-bit normalized bars, 30 Hz ticks) and written as
    /// varints, so a full 8-player keyframe stays small enough for a mobile
    /// snapshot budget. A trailing FNV-1a checksum rejects corrupted packets.
    /// </summary>
    public static class SnapshotCodec
    {
        public const byte Version = 5;

        public static byte[] Encode(MatchSnapshot snapshot)
        {
            if (snapshot is null) throw new ArgumentNullException(nameof(snapshot));

            var writer = new SnapshotWriter();
            writer.WriteByte(Version);
            writer.WriteVarUInt((uint)snapshot.Tick);
            writer.WriteVarInt(snapshot.TeamAScore);
            writer.WriteVarInt(snapshot.TeamBScore);
            writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(snapshot.RemainingSeconds));
            writer.WriteByte(snapshot.IsOver ? (byte)1 : (byte)0);
            writer.WriteVarUInt((uint)snapshot.Combatants.Count);

            for (int i = 0; i < snapshot.Combatants.Count; i++)
            {
                WriteCombatant(writer, snapshot.Combatants[i]);
            }

            WriteZones(writer, snapshot.Zones);
            WriteProjectiles(writer, snapshot.Projectiles);
            WritePickups(writer, snapshot.Pickups);

            writer.WriteChecksum();
            return writer.ToArray();
        }

        public static MatchSnapshot Decode(byte[] data)
        {
            if (data is null) throw new ArgumentNullException(nameof(data));
            if (data.Length < 5) throw new FormatException("Snapshot is too short.");

            var reader = new SnapshotReader(data);
            byte version = reader.ReadByte();
            if (version != Version)
            {
                throw new FormatException($"Unsupported snapshot version {version}.");
            }

            var snapshot = new MatchSnapshot
            {
                Tick = (int)reader.ReadVarUInt(),
                TeamAScore = reader.ReadVarInt(),
                TeamBScore = reader.ReadVarInt(),
                RemainingSeconds = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt()),
                IsOver = reader.ReadByte() != 0
            };

            int count = (int)reader.ReadVarUInt();
            if (count < 0 || count > 64) throw new FormatException("Invalid combatant count.");

            for (int i = 0; i < count; i++)
            {
                snapshot.Combatants.Add(ReadCombatant(reader));
            }

            snapshot.Zones = ReadZones(reader);
            snapshot.Projectiles = ReadProjectiles(reader);
            snapshot.Pickups = ReadPickups(reader);

            reader.VerifyChecksum();
            reader.EnsureFullyConsumed();
            return snapshot;
        }

        internal static void WriteCombatant(SnapshotWriter writer, CombatantSnapshot combatant)
        {
            writer.WriteVarUInt((uint)combatant.Id);
            writer.WriteVarUInt((uint)combatant.Team);
            WritePosition(writer, combatant.Position);
            WritePosition(writer, combatant.Velocity);
            writer.WriteByte((byte)SnapshotQuantization.Yaw(combatant.YawDegrees));
            writer.WriteByte((byte)(SnapshotQuantization.Pitch(combatant.PitchDegrees) + 90));
            writer.WriteVarUInt((uint)SnapshotQuantization.Health(combatant.Health));
            writer.WriteVarUInt((uint)SnapshotQuantization.Health(combatant.Shield));
            writer.WriteVarUInt((uint)combatant.Ammo);
            writer.WriteByte(combatant.IsReloading ? (byte)1 : (byte)0);
            writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(combatant.ReloadRemaining));
            writer.WriteByte(combatant.IsAlive ? (byte)1 : (byte)0);
            writer.WriteVarUInt((uint)combatant.Kills);
            writer.WriteVarUInt((uint)combatant.Deaths);
            writer.WriteByte((byte)SnapshotQuantization.Normalized(combatant.UltimateNormalized));
            writer.WriteByte((byte)SnapshotQuantization.Normalized(combatant.JetpackNormalized));
            writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(combatant.JetpackSecondsSinceThrust));
            writer.WriteByte(combatant.IsGrounded ? (byte)1 : (byte)0);
            writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(combatant.ProtectionRemaining));
            writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(combatant.RespawnRemaining));
            writer.WriteByte((byte)combatant.ActiveWeaponSlot);
            writer.WriteString(combatant.ActiveWeaponId);
            writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(combatant.SwapRemaining));
            writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(combatant.MeleeCooldownRemaining));
            writer.WriteByte((byte)combatant.MeleeComboStep);
            writer.WriteVarUInt((uint)combatant.MeleeAttackCount);
            writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(combatant.HeavyCooldownRemaining));
            writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(combatant.AirSlamCooldownRemaining));
            writer.WriteByte(combatant.IsAirSlamming ? (byte)1 : (byte)0);
            writer.WriteVarUInt((uint)combatant.HeavyAttackCount);
            writer.WriteVarUInt((uint)combatant.AirSlamCount);
            writer.WriteByte((byte)combatant.GrenadeKind);
            writer.WriteVarUInt((uint)combatant.Grenades);
            writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(combatant.GrenadeCooldownRemaining));
            writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(combatant.GrenadeChargeSeconds));
            writer.WriteByte(combatant.IsCookingGrenade ? (byte)1 : (byte)0);
            WriteStatuses(writer, combatant.Statuses);
            WriteAbilities(writer, combatant.Abilities);
        }

        internal static CombatantSnapshot ReadCombatant(SnapshotReader reader)
        {
            var combatant = new CombatantSnapshot
            {
                Id = (int)reader.ReadVarUInt(),
                Team = (int)reader.ReadVarUInt(),
                Position = ReadPosition(reader),
                Velocity = ReadPosition(reader),
                YawDegrees = SnapshotQuantization.DequantizeYaw(reader.ReadByte()),
                PitchDegrees = SnapshotQuantization.DequantizePitch(reader.ReadByte() - 90),
                Health = SnapshotQuantization.DequantizeHealth((int)reader.ReadVarUInt()),
                Shield = SnapshotQuantization.DequantizeHealth((int)reader.ReadVarUInt()),
                Ammo = (int)reader.ReadVarUInt(),
                IsReloading = reader.ReadByte() != 0,
                ReloadRemaining = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt()),
                IsAlive = reader.ReadByte() != 0,
                Kills = (int)reader.ReadVarUInt(),
                Deaths = (int)reader.ReadVarUInt(),
                UltimateNormalized = SnapshotQuantization.DequantizeNormalized(reader.ReadByte()),
                JetpackNormalized = SnapshotQuantization.DequantizeNormalized(reader.ReadByte()),
                JetpackSecondsSinceThrust = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt()),
                IsGrounded = reader.ReadByte() != 0,
                ProtectionRemaining = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt()),
                RespawnRemaining = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt()),
                ActiveWeaponSlot = (WeaponSlot)reader.ReadByte(),
                ActiveWeaponId = reader.ReadString(),
                SwapRemaining = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt()),
                MeleeCooldownRemaining = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt()),
                MeleeComboStep = reader.ReadByte(),
                MeleeAttackCount = (int)reader.ReadVarUInt(),
                HeavyCooldownRemaining = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt()),
                AirSlamCooldownRemaining = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt()),
                IsAirSlamming = reader.ReadByte() != 0,
                HeavyAttackCount = (int)reader.ReadVarUInt(),
                AirSlamCount = (int)reader.ReadVarUInt(),
                GrenadeKind = (GrenadeKind)reader.ReadByte(),
                Grenades = (int)reader.ReadVarUInt(),
                GrenadeCooldownRemaining = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt()),
                GrenadeChargeSeconds = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt()),
                IsCookingGrenade = reader.ReadByte() != 0
            };

            if (!Enum.IsDefined(typeof(WeaponSlot), combatant.ActiveWeaponSlot))
            {
                throw new FormatException($"Unknown weapon slot {(int)combatant.ActiveWeaponSlot}.");
            }

            if (!Enum.IsDefined(typeof(GrenadeKind), combatant.GrenadeKind))
            {
                throw new FormatException($"Unknown grenade kind {(int)combatant.GrenadeKind}.");
            }

            if (combatant.Grenades < 0 || combatant.Grenades > 16)
            {
                throw new FormatException("Invalid grenade count.");
            }

            combatant.Statuses = ReadStatuses(reader);
            combatant.Abilities = ReadAbilities(reader);
            return combatant;
        }

        internal static void WritePosition(SnapshotWriter writer, Vec3 position)
        {
            writer.WriteVarInt(SnapshotQuantization.Position(position.X));
            writer.WriteVarInt(SnapshotQuantization.Position(position.Y));
            writer.WriteVarInt(SnapshotQuantization.Position(position.Z));
        }

        internal static Vec3 ReadPosition(SnapshotReader reader)
        {
            return new Vec3(
                SnapshotQuantization.DequantizePosition(reader.ReadVarInt()),
                SnapshotQuantization.DequantizePosition(reader.ReadVarInt()),
                SnapshotQuantization.DequantizePosition(reader.ReadVarInt()));
        }

        internal static void WriteStatuses(SnapshotWriter writer, List<StatusSnapshot> statuses)
        {
            writer.WriteVarUInt((uint)statuses.Count);
            for (int i = 0; i < statuses.Count; i++)
            {
                StatusSnapshot status = statuses[i];
                writer.WriteByte((byte)status.Kind);
                writer.WriteVarUInt((uint)SnapshotQuantization.Magnitude(status.Magnitude));
                writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(status.RemainingSeconds));
                writer.WriteString(status.SourceId);
            }
        }

        internal static List<StatusSnapshot> ReadStatuses(SnapshotReader reader)
        {
            int count = (int)reader.ReadVarUInt();
            if (count < 0 || count > 64) throw new FormatException("Invalid status count.");

            var statuses = new List<StatusSnapshot>(count);
            for (int i = 0; i < count; i++)
            {
                var status = new StatusSnapshot
                {
                    Kind = (StatusEffectKind)reader.ReadByte(),
                    Magnitude = SnapshotQuantization.DequantizeMagnitude((int)reader.ReadVarUInt()),
                    RemainingSeconds = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt()),
                    SourceId = reader.ReadString()
                };

                if (!Enum.IsDefined(typeof(StatusEffectKind), status.Kind))
                {
                    throw new FormatException($"Unknown status kind {(int)status.Kind}.");
                }

                statuses.Add(status);
            }

            return statuses;
        }

        internal static void WriteAbilities(SnapshotWriter writer, List<AbilitySnapshot> abilities)
        {
            writer.WriteVarUInt((uint)abilities.Count);
            for (int i = 0; i < abilities.Count; i++)
            {
                AbilitySnapshot ability = abilities[i];
                writer.WriteByte((byte)ability.Slot);
                writer.WriteVarUInt((uint)ability.Charges);
                writer.WriteByte((byte)SnapshotQuantization.Normalized(ability.NormalizedCharge));
            }
        }

        internal static List<AbilitySnapshot> ReadAbilities(SnapshotReader reader)
        {
            int count = (int)reader.ReadVarUInt();
            if (count < 0 || count > 8) throw new FormatException("Invalid ability count.");

            var abilities = new List<AbilitySnapshot>(count);
            for (int i = 0; i < count; i++)
            {
                var ability = new AbilitySnapshot
                {
                    Slot = (AbilitySlot)reader.ReadByte(),
                    Charges = (int)reader.ReadVarUInt(),
                    NormalizedCharge = SnapshotQuantization.DequantizeNormalized(reader.ReadByte())
                };

                if (!Enum.IsDefined(typeof(AbilitySlot), ability.Slot))
                {
                    throw new FormatException($"Unknown ability slot {(int)ability.Slot}.");
                }

                abilities.Add(ability);
            }

            return abilities;
        }

        internal static void WriteZones(SnapshotWriter writer, List<ZoneSnapshot> zones)
        {
            writer.WriteVarUInt((uint)zones.Count);
            for (int i = 0; i < zones.Count; i++)
            {
                WriteZone(writer, zones[i]);
            }
        }

        internal static List<ZoneSnapshot> ReadZones(SnapshotReader reader)
        {
            int count = (int)reader.ReadVarUInt();
            if (count < 0 || count > 64) throw new FormatException("Invalid zone count.");

            var zones = new List<ZoneSnapshot>(count);
            for (int i = 0; i < count; i++)
            {
                zones.Add(ReadZone(reader));
            }

            return zones;
        }

        private static void WriteZone(SnapshotWriter writer, ZoneSnapshot zone)
        {
            writer.WriteVarUInt((uint)zone.Id);
            writer.WriteVarUInt((uint)zone.OwnerId);
            writer.WriteVarUInt((uint)zone.Team);
            writer.WriteString(zone.SourceAbilityId);
            WritePosition(writer, zone.Center);
            writer.WriteVarUInt((uint)SnapshotQuantization.Position(zone.Radius));
            writer.WriteVarUInt((uint)SnapshotQuantization.ZoneTime(zone.RemainingSeconds));
            writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(zone.PulseIntervalSeconds));
            writer.WriteVarUInt((uint)SnapshotQuantization.ZoneTime(zone.SecondsUntilPulse));
            writer.WriteVarUInt((uint)zone.PulseCount);
            writer.WriteVarUInt((uint)zone.Effects.Count);

            for (int i = 0; i < zone.Effects.Count; i++)
            {
                WriteEffect(writer, zone.Effects[i]);
            }
        }

        private static ZoneSnapshot ReadZone(SnapshotReader reader)
        {
            var zone = new ZoneSnapshot
            {
                Id = (int)reader.ReadVarUInt(),
                OwnerId = (int)reader.ReadVarUInt(),
                Team = (int)reader.ReadVarUInt(),
                SourceAbilityId = reader.ReadString(),
                Center = ReadPosition(reader),
                Radius = SnapshotQuantization.DequantizePosition((int)reader.ReadVarUInt()),
                RemainingSeconds = SnapshotQuantization.DequantizeZoneTime((int)reader.ReadVarUInt()),
                PulseIntervalSeconds = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt()),
                SecondsUntilPulse = SnapshotQuantization.DequantizeZoneTime((int)reader.ReadVarUInt()),
                PulseCount = (int)reader.ReadVarUInt()
            };

            if (zone.Id < 0 || zone.OwnerId < 0 || zone.Team < 0 || zone.Radius < 0f)
            {
                throw new FormatException("Invalid zone header.");
            }

            int effectCount = (int)reader.ReadVarUInt();
            if (effectCount < 0 || effectCount > 32) throw new FormatException("Invalid zone effect count.");

            for (int i = 0; i < effectCount; i++)
            {
                zone.Effects.Add(ReadEffect(reader));
            }

            return zone;
        }

        internal static void WriteProjectiles(SnapshotWriter writer, List<ProjectileSnapshot> projectiles)
        {
            writer.WriteVarUInt((uint)projectiles.Count);
            for (int i = 0; i < projectiles.Count; i++)
            {
                ProjectileSnapshot p = projectiles[i];
                writer.WriteVarUInt((uint)p.Id);
                writer.WriteByte((byte)p.Kind);
                writer.WriteString(p.SourceId);
                writer.WriteVarUInt((uint)p.OwnerId);
                writer.WriteVarUInt((uint)p.Team);
                WritePosition(writer, p.Position);
                WritePosition(writer, p.Velocity);
                writer.WriteVarUInt((uint)SnapshotQuantization.Position(p.Radius));
                writer.WriteVarUInt((uint)SnapshotQuantization.Position(p.RemainingRange));
                writer.WriteVarInt(p.FuseRemaining < 0f ? -1 : SnapshotQuantization.Ticks(p.FuseRemaining));
                writer.WriteByte(p.Landed ? (byte)1 : (byte)0);
                writer.WriteByte(p.Stuck ? (byte)1 : (byte)0);
                writer.WriteVarInt(p.StuckTargetId);
                WritePosition(writer, p.ConeDirection);
            }
        }

        internal static List<ProjectileSnapshot> ReadProjectiles(SnapshotReader reader)
        {
            int count = (int)reader.ReadVarUInt();
            if (count < 0 || count > 128) throw new FormatException("Invalid projectile count.");

            var projectiles = new List<ProjectileSnapshot>(count);
            for (int i = 0; i < count; i++)
            {
                var p = new ProjectileSnapshot
                {
                    Id = (int)reader.ReadVarUInt(),
                    Kind = (ProjectileKind)reader.ReadByte(),
                    SourceId = reader.ReadString(),
                    OwnerId = (int)reader.ReadVarUInt(),
                    Team = (int)reader.ReadVarUInt(),
                    Position = ReadPosition(reader),
                    Velocity = ReadPosition(reader),
                    Radius = SnapshotQuantization.DequantizePosition((int)reader.ReadVarUInt()),
                    RemainingRange = SnapshotQuantization.DequantizePosition((int)reader.ReadVarUInt())
                };

                int fuse = reader.ReadVarInt();
                p.FuseRemaining = fuse < 0 ? -1f : SnapshotQuantization.DequantizeTicks(fuse);
                p.Landed = reader.ReadByte() != 0;
                p.Stuck = reader.ReadByte() != 0;
                p.StuckTargetId = reader.ReadVarInt();
                p.ConeDirection = ReadPosition(reader);

                if (!Enum.IsDefined(typeof(ProjectileKind), p.Kind))
                {
                    throw new FormatException($"Unknown projectile kind {(int)p.Kind}.");
                }

                if (p.Radius <= 0f || p.RemainingRange < 0f || p.OwnerId < 0 || p.Team < 0)
                {
                    throw new FormatException("Invalid projectile header.");
                }

                projectiles.Add(p);
            }

            return projectiles;
        }

        internal static void WritePickups(SnapshotWriter writer, List<PickupSnapshot> pickups)
        {
            writer.WriteVarUInt((uint)pickups.Count);
            for (int i = 0; i < pickups.Count; i++)
            {
                PickupSnapshot p = pickups[i];
                writer.WriteVarUInt((uint)p.Id);
                writer.WriteVarUInt((uint)p.Kind);
                WritePosition(writer, p.Position);
                writer.WriteVarUInt((uint)SnapshotQuantization.Position(p.Radius));
                byte flags = 0;
                if (p.IsAvailable) flags |= 1 << 0;
                if (p.IsLocked) flags |= 1 << 1;
                writer.WriteByte(flags);
                writer.WriteVarUInt((uint)SnapshotQuantization.ZoneTime(p.LockRemaining));
                writer.WriteVarUInt((uint)SnapshotQuantization.ZoneTime(p.RespawnRemaining));
            }
        }

        internal static List<PickupSnapshot> ReadPickups(SnapshotReader reader)
        {
            int count = (int)reader.ReadVarUInt();
            if (count < 0 || count > 128) throw new FormatException("Invalid pickup count.");

            var pickups = new List<PickupSnapshot>(count);
            for (int i = 0; i < count; i++)
            {
                var p = new PickupSnapshot
                {
                    Id = (int)reader.ReadVarUInt(),
                    Kind = (PickupKind)reader.ReadVarUInt(),
                    Position = ReadPosition(reader),
                    Radius = SnapshotQuantization.DequantizePosition((int)reader.ReadVarUInt())
                };

                byte flags = reader.ReadByte();
                if ((flags & ~0x03) != 0) throw new FormatException("Unknown pickup flags.");
                p.IsAvailable = (flags & (1 << 0)) != 0;
                p.IsLocked = (flags & (1 << 1)) != 0;
                p.LockRemaining = SnapshotQuantization.DequantizeZoneTime((int)reader.ReadVarUInt());
                p.RespawnRemaining = SnapshotQuantization.DequantizeZoneTime((int)reader.ReadVarUInt());

                if (!Enum.IsDefined(typeof(PickupKind), p.Kind) || p.Radius <= 0f)
                {
                    throw new FormatException("Invalid pickup header.");
                }

                pickups.Add(p);
            }

            return pickups;
        }

        private static void WriteEffect(SnapshotWriter writer, AbilityEffect effect)
        {
            writer.WriteByte((byte)effect.Kind);
            writer.WriteByte((byte)effect.Target);
            writer.WriteVarUInt((uint)SnapshotQuantization.Magnitude(effect.Amount));
            writer.WriteVarUInt((uint)SnapshotQuantization.Ticks(effect.DurationSeconds));
            writer.WriteByte((byte)effect.StatusKind);
        }

        private static AbilityEffect ReadEffect(SnapshotReader reader)
        {
            var kind = (AbilityEffectKind)reader.ReadByte();
            var target = (AbilityEffectTarget)reader.ReadByte();
            float amount = SnapshotQuantization.DequantizeMagnitude((int)reader.ReadVarUInt());
            float duration = SnapshotQuantization.DequantizeTicks((int)reader.ReadVarUInt());
            var status = (StatusEffectKind)reader.ReadByte();

            if (!Enum.IsDefined(typeof(AbilityEffectKind), kind)
                || !Enum.IsDefined(typeof(AbilityEffectTarget), target)
                || !Enum.IsDefined(typeof(StatusEffectKind), status))
            {
                throw new FormatException("Unknown zone effect field.");
            }

            if (kind == AbilityEffectKind.ApplyStatus && duration <= 0f)
            {
                throw new FormatException("Zone status effect has no duration.");
            }

            return new AbilityEffect(kind, amount, target, duration, status);
        }
    }

    /// <summary>Growable little-endian byte writer with LEB128 varints.</summary>
    internal sealed class SnapshotWriter
    {
        private byte[] _buffer;
        private int _length;

        public SnapshotWriter(int capacity = 256)
        {
            _buffer = new byte[Math.Max(capacity, 16)];
        }

        public void WriteByte(byte value)
        {
            EnsureCapacity(1);
            _buffer[_length++] = value;
        }

        public void WriteVarUInt(uint value)
        {
            EnsureCapacity(5);
            while (value >= 0x80u)
            {
                _buffer[_length++] = (byte)(value | 0x80u);
                value >>= 7;
            }

            _buffer[_length++] = (byte)value;
        }

        /// <summary>Zigzag-encoded signed integer; negatives stay one byte.</summary>
        public void WriteVarInt(int value)
        {
            WriteVarUInt((uint)((value << 1) ^ (value >> 31)));
        }

        internal void WriteBytes(byte[] data, int offset, int count)
        {
            if (count <= 0) return;
            EnsureCapacity(count);
            Buffer.BlockCopy(data, offset, _buffer, _length, count);
            _length += count;
        }

        public void WriteString(string? value)
        {
            if (string.IsNullOrEmpty(value))
            {
                WriteVarUInt(0);
                return;
            }

            byte[] bytes = Encoding.UTF8.GetBytes(value);
            WriteVarUInt((uint)bytes.Length);
            EnsureCapacity(bytes.Length);
            Buffer.BlockCopy(bytes, 0, _buffer, _length, bytes.Length);
            _length += bytes.Length;
        }

        public void WriteChecksum()
        {
            uint hash = Fnv1a(_buffer, _length);
            EnsureCapacity(4);
            _buffer[_length++] = (byte)hash;
            _buffer[_length++] = (byte)(hash >> 8);
            _buffer[_length++] = (byte)(hash >> 16);
            _buffer[_length++] = (byte)(hash >> 24);
        }

        public byte[] ToArray()
        {
            var result = new byte[_length];
            Buffer.BlockCopy(_buffer, 0, result, 0, _length);
            return result;
        }

        private void EnsureCapacity(int extra)
        {
            int required = _length + extra;
            if (required <= _buffer.Length) return;

            int size = _buffer.Length;
            while (size < required) size *= 2;
            Array.Resize(ref _buffer, size);
        }

        internal static uint Fnv1a(byte[] data, int length)
        {
            uint hash = 2166136261u;
            for (int i = 0; i < length; i++)
            {
                hash ^= data[i];
                hash *= 16777619u;
            }

            return hash;
        }
    }

    /// <summary>Bounds-checked reader for <see cref="SnapshotWriter"/> output.</summary>
    internal sealed class SnapshotReader
    {
        private readonly byte[] _data;
        private int _offset;

        public SnapshotReader(byte[] data)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
        }

        public byte ReadByte()
        {
            if (_offset >= _data.Length) throw new FormatException("Unexpected end of snapshot.");
            return _data[_offset++];
        }

        public uint ReadVarUInt()
        {
            uint result = 0;
            int shift = 0;

            while (true)
            {
                if (_offset >= _data.Length) throw new FormatException("Truncated varint.");
                if (shift > 28) throw new FormatException("Varint is too long.");

                byte value = _data[_offset++];
                result |= (uint)(value & 0x7F) << shift;
                if ((value & 0x80) == 0) return result;
                shift += 7;
            }
        }

        public int ReadVarInt()
        {
            uint raw = ReadVarUInt();
            return (int)(raw >> 1) ^ -(int)(raw & 1);
        }

        public string ReadString()
        {
            int length = (int)ReadVarUInt();
            if (length < 0 || length > _data.Length - _offset) throw new FormatException("Invalid string length.");
            string value = length == 0 ? string.Empty : Encoding.UTF8.GetString(_data, _offset, length);
            _offset += length;
            return value;
        }

        public void VerifyChecksum()
        {
            if (_data.Length - _offset < 4) throw new FormatException("Missing snapshot checksum.");

            int payloadLength = _data.Length - 4;
            uint expected = SnapshotWriter.Fnv1a(_data, payloadLength);
            uint actual = (uint)(_data[payloadLength]
                | (_data[payloadLength + 1] << 8)
                | (_data[payloadLength + 2] << 16)
                | (_data[payloadLength + 3] << 24));

            if (expected != actual) throw new FormatException("Snapshot checksum mismatch.");
        }

        public void EnsureFullyConsumed()
        {
            if (_offset != _data.Length - 4)
            {
                throw new FormatException("Snapshot has trailing data.");
            }
        }

        /// <summary>Verifies a payload without a checksum consumed every byte.</summary>
        public void EnsureFullyRead()
        {
            if (_offset != _data.Length)
            {
                throw new FormatException("Packet has trailing data.");
            }
        }

        /// <summary>Returns an unread suffix (used to hand a wrapped snapshot to its codec).</summary>
        public byte[] ReadRemainingBytes()
        {
            int count = _data.Length - _offset;
            var result = new byte[count];
            Buffer.BlockCopy(_data, _offset, result, 0, count);
            _offset = _data.Length;
            return result;
        }
    }
}
