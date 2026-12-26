#nullable enable
using System;
using System.Collections.Generic;
using ChaosDoom.Core.Simulation;

namespace ChaosDoom.Core.Replication
{
    /// <summary>One tick of recorded inputs plus the state hash it produced.</summary>
    public sealed class ReplayFrame
    {
        /// <summary>Zero-based simulation tick these inputs apply to.</summary>
        public int Tick { get; set; }

        public InputCommand[] Inputs { get; set; } = Array.Empty<InputCommand>();

        /// <summary>Authoritative state hash after the tick. Used to detect divergence.</summary>
        public uint StateHash { get; set; }
    }

    /// <summary>
    /// Deterministic input log: the seed, the simulation tuning, and every tick's
    /// inputs. Replaying the same log against an identically-built roster must
    /// reproduce every recorded state hash. The roster itself is rebuilt from the
    /// same content catalog version rather than embedded here.
    /// </summary>
    public sealed class InputLog
    {
        public const byte Version = 3;

        public int Seed { get; set; }
        public int ScoreLimit { get; set; } = 30;
        public float DurationSeconds { get; set; } = 360f;
        public float SuddenDeathSeconds { get; set; } = 90f;
        public float HitConeDegrees { get; set; } = 2.5f;
        public float HeadshotChance { get; set; } = 0.1f;

        public List<ReplayFrame> Frames { get; } = new();

        /// <summary>Creates a simulation with the same tuning but no combatants.</summary>
        public MatchSimulation CreateSimulation()
        {
            return new MatchSimulation(
                Seed,
                ScoreLimit,
                DurationSeconds,
                SuddenDeathSeconds,
                HitConeDegrees,
                HeadshotChance);
        }

        public void Record(int tick, IReadOnlyList<InputCommand> inputs, uint stateHash)
        {
            if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));
            if (inputs is null) throw new ArgumentNullException(nameof(inputs));

            var copy = new InputCommand[inputs.Count];
            for (int i = 0; i < inputs.Count; i++) copy[i] = inputs[i];

            Frames.Add(new ReplayFrame
            {
                Tick = tick,
                Inputs = copy,
                StateHash = stateHash
            });
        }

        public byte[] Encode()
        {
            var writer = new SnapshotWriter();
            writer.WriteByte(Version);
            writer.WriteVarInt(Seed);
            writer.WriteVarInt(ScoreLimit);
            WriteFloat(writer, DurationSeconds);
            WriteFloat(writer, SuddenDeathSeconds);
            WriteFloat(writer, HitConeDegrees);
            WriteFloat(writer, HeadshotChance);
            writer.WriteVarUInt((uint)Frames.Count);

            for (int i = 0; i < Frames.Count; i++)
            {
                ReplayFrame frame = Frames[i];
                writer.WriteVarUInt((uint)frame.Tick);
                writer.WriteVarUInt(frame.StateHash);
                writer.WriteVarUInt((uint)frame.Inputs.Length);

                for (int j = 0; j < frame.Inputs.Length; j++)
                {
                    WriteInput(writer, frame.Inputs[j]);
                }
            }

            writer.WriteChecksum();
            return writer.ToArray();
        }

        public static InputLog Decode(byte[] data)
        {
            if (data is null) throw new ArgumentNullException(nameof(data));
            if (data.Length < 5) throw new FormatException("Replay is too short.");

            var reader = new SnapshotReader(data);
            byte version = reader.ReadByte();
            if (version != Version)
            {
                throw new FormatException($"Unsupported replay version {version}.");
            }

            var log = new InputLog
            {
                Seed = reader.ReadVarInt(),
                ScoreLimit = reader.ReadVarInt(),
                DurationSeconds = ReadFloat(reader),
                SuddenDeathSeconds = ReadFloat(reader),
                HitConeDegrees = ReadFloat(reader),
                HeadshotChance = ReadFloat(reader)
            };

            int frameCount = (int)reader.ReadVarUInt();
            if (frameCount < 0 || frameCount > 1_000_000) throw new FormatException("Invalid replay frame count.");

            for (int i = 0; i < frameCount; i++)
            {
                int tick = (int)reader.ReadVarUInt();
                uint hash = reader.ReadVarUInt();
                int inputCount = (int)reader.ReadVarUInt();
                if (inputCount < 0 || inputCount > 64) throw new FormatException("Invalid input count.");

                var inputs = new InputCommand[inputCount];
                for (int j = 0; j < inputCount; j++)
                {
                    inputs[j] = ReadInput(reader);
                }

                log.Frames.Add(new ReplayFrame { Tick = tick, Inputs = inputs, StateHash = hash });
            }

            reader.VerifyChecksum();
            reader.EnsureFullyConsumed();
            return log;
        }

        private static void WriteInput(SnapshotWriter writer, in InputCommand input)
        {
            InputCommandCodec.Write(writer, input);
        }

        private static InputCommand ReadInput(SnapshotReader reader)
        {
            return InputCommandCodec.Read(reader);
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

    /// <summary>Replays a log against a simulation and verifies every state hash.</summary>
    public static class ReplayRunner
    {
        public static uint Run(MatchSimulation simulation, InputLog log, bool verifyHashes = true)
        {
            if (simulation is null) throw new ArgumentNullException(nameof(simulation));
            if (log is null) throw new ArgumentNullException(nameof(log));

            for (int i = 0; i < log.Frames.Count; i++)
            {
                ReplayFrame frame = log.Frames[i];
                if (frame.Tick != simulation.TickCount)
                {
                    throw new ReplayDivergenceException(
                        frame.Tick,
                        expectedHash: frame.StateHash,
                        actualHash: simulation.StateHash(),
                        reason: $"Expected tick {frame.Tick} but simulation is at tick {simulation.TickCount}.");
                }

                simulation.Tick(frame.Inputs);

                if (!verifyHashes) continue;

                uint actual = simulation.StateHash();
                if (actual != frame.StateHash)
                {
                    throw new ReplayDivergenceException(
                        frame.Tick,
                        frame.StateHash,
                        actual,
                        "State hash diverged during replay.");
                }
            }

            return simulation.StateHash();
        }
    }

    /// <summary>Records every tick of a live simulation into an <see cref="InputLog"/>.</summary>
    public sealed class MatchRecorder
    {
        private readonly MatchSimulation _simulation;
        private readonly InputLog _log;

        public MatchRecorder(MatchSimulation simulation)
        {
            _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            _log = new InputLog
            {
                Seed = simulation.Seed,
                ScoreLimit = simulation.Match.ScoreLimit,
                DurationSeconds = simulation.Match.DurationSeconds,
                SuddenDeathSeconds = simulation.Match.SuddenDeathSeconds,
                HitConeDegrees = simulation.HitConeDegrees,
                HeadshotChance = simulation.HeadshotChance
            };
        }

        public InputLog Log => _log;
        public MatchSimulation Simulation => _simulation;

        /// <summary>Advances one tick and records its inputs and resulting hash.</summary>
        public void Tick(IReadOnlyList<InputCommand> inputs)
        {
            int tick = _simulation.TickCount;
            _simulation.Tick(inputs);

            // A finished match ignores further ticks; do not record a frame that
            // would make the log expect an extra tick on replay.
            if (_simulation.TickCount != tick + 1) return;
            _log.Record(tick, inputs, _simulation.StateHash());
        }
    }

    /// <summary>Raised when a replay does not reproduce the recorded hashes.</summary>
    public sealed class ReplayDivergenceException : Exception
    {
        public int Tick { get; }
        public uint ExpectedHash { get; }
        public uint ActualHash { get; }

        public ReplayDivergenceException(int tick, uint expectedHash, uint actualHash, string reason)
            : base($"Replay divergence at tick {tick}: expected 0x{expectedHash:X8}, got 0x{actualHash:X8}. {reason}")
        {
            Tick = tick;
            ExpectedHash = expectedHash;
            ActualHash = actualHash;
        }
    }
}
