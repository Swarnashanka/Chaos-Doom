#nullable enable
using System;
using ChaosDoom.Core.Simulation;

namespace ChaosDoom.Core.Replication
{
    /// <summary>
    /// Shared input serialization for replay logs and network input packets.
    /// Keeping one encoder means a recorded command and a live command can never
    /// disagree about clamping or flag layout.
    /// </summary>
    internal static class InputCommandCodec
    {
        public static void Write(SnapshotWriter writer, in InputCommand input)
        {
            writer.WriteVarUInt((uint)input.CombatantId);
            WriteFloat(writer, input.MoveX);
            WriteFloat(writer, input.MoveZ);
            WriteFloat(writer, input.YawDegrees);
            WriteFloat(writer, input.PitchDegrees);

            byte actions = 0;
            if (input.Jump) actions |= 1 << 0;
            if (input.Jetpack) actions |= 1 << 1;
            if (input.Fire) actions |= 1 << 2;
            if (input.Reload) actions |= 1 << 3;
            if (input.Ability1) actions |= 1 << 4;
            if (input.Ability2) actions |= 1 << 5;
            if (input.Ultimate) actions |= 1 << 6;
            writer.WriteByte(actions);

            byte extra = 0;
            if (input.Melee) extra |= 1 << 0;
            if (input.Swap) extra |= 1 << 1;
            if (input.AirSlam) extra |= 1 << 2;
            if (input.Grenade) extra |= 1 << 3;
            writer.WriteByte(extra);
        }

        public static InputCommand Read(SnapshotReader reader)
        {
            int id = (int)reader.ReadVarUInt();
            float moveX = ReadFloat(reader);
            float moveZ = ReadFloat(reader);
            float yaw = ReadFloat(reader);
            float pitch = ReadFloat(reader);
            byte actions = reader.ReadByte();
            byte extra = reader.ReadByte();
            if ((actions & ~0x7F) != 0) throw new FormatException("Unknown input action flags.");
            if ((extra & ~0x0F) != 0) throw new FormatException("Unknown input extra flags.");

            return new InputCommand(
                id,
                moveX,
                moveZ,
                yaw,
                pitch,
                jump: (actions & (1 << 0)) != 0,
                jetpack: (actions & (1 << 1)) != 0,
                fire: (actions & (1 << 2)) != 0,
                reload: (actions & (1 << 3)) != 0,
                ability1: (actions & (1 << 4)) != 0,
                ability2: (actions & (1 << 5)) != 0,
                ultimate: (actions & (1 << 6)) != 0,
                melee: (extra & (1 << 0)) != 0,
                swap: (extra & (1 << 1)) != 0,
                airSlam: (extra & (1 << 2)) != 0,
                grenade: (extra & (1 << 3)) != 0);
        }

        private static void WriteFloat(SnapshotWriter writer, float value)
        {
            writer.WriteVarInt(BitConverter.SingleToInt32Bits(value));
        }

        private static float ReadFloat(SnapshotReader reader)
        {
            return BitConverter.Int32BitsToSingle(reader.ReadVarInt());
        }
    }
}
