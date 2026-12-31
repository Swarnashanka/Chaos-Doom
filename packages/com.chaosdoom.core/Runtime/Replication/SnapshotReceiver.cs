#nullable enable
using System;

namespace ChaosDoom.Core.Replication
{
    /// <summary>Outcome of feeding one snapshot packet to a client receiver.</summary>
    public enum SnapshotApplyResult
    {
        /// <summary>The packet was accepted and the local snapshot advanced.</summary>
        Applied,

        /// <summary>The delta was older than the snapshot already held.</summary>
        Stale,

        /// <summary>The receiver does not hold the delta's baseline tick.</summary>
        BaselineMismatch,

        /// <summary>The packet was malformed, corrupt, or not a snapshot message.</summary>
        Invalid
    }

    /// <summary>
    /// Client-side snapshot reassembly. Keyframes replace the local snapshot;
    /// deltas are only applied when their baseline tick matches exactly, which is
    /// the guard that makes a lost packet a recoverable keyframe request instead
    /// of a silent state divergence.
    /// </summary>
    public sealed class SnapshotReceiver
    {
        public MatchSnapshot? Current { get; private set; }

        /// <summary>
        /// Input sequence acknowledged by the server on the last applied snapshot.
        /// Packets rejected as stale or inconsistent never advance it.
        /// </summary>
        public uint CurrentAckSequence { get; private set; }

        /// <summary>True until a keyframe arrives, or after a delta that cannot be applied.</summary>
        public bool NeedsKeyframe { get; private set; } = true;

        public long BytesReceived { get; private set; }
        public int KeyframesApplied { get; private set; }
        public int DeltasApplied { get; private set; }
        public int RejectedPackets { get; private set; }

        public SnapshotApplyResult Apply(byte[] packet)
        {
            if (packet is null) throw new ArgumentNullException(nameof(packet));

            BytesReceived += packet.Length;

            try
            {
                MatchMessageKind kind = MatchProtocol.ReadKind(packet);

                if (kind == MatchMessageKind.Keyframe)
                {
                    KeyframePacket keyframe = MatchProtocol.ReadKeyframePacket(packet);
                    MatchSnapshot snapshot = keyframe.Snapshot;
                    if (Current is not null && snapshot.Tick <= Current.Tick)
                    {
                        RejectedPackets++;
                        return SnapshotApplyResult.Stale;
                    }

                    Current = snapshot;
                    CurrentAckSequence = keyframe.AckSequence;
                    NeedsKeyframe = false;
                    KeyframesApplied++;
                    return SnapshotApplyResult.Applied;
                }

                if (kind == MatchMessageKind.Delta)
                {
                    if (Current is null)
                    {
                        NeedsKeyframe = true;
                        RejectedPackets++;
                        return SnapshotApplyResult.BaselineMismatch;
                    }

                    DeltaPacket deltaPacket = MatchProtocol.ReadDeltaPacket(packet);
                    MatchSnapshotDelta delta = deltaPacket.Delta;
                    if (delta.BaselineTick != Current.Tick)
                    {
                        NeedsKeyframe = true;
                        RejectedPackets++;
                        return SnapshotApplyResult.BaselineMismatch;
                    }

                    if (delta.Tick <= Current.Tick)
                    {
                        RejectedPackets++;
                        return SnapshotApplyResult.Stale;
                    }

                    Current = SnapshotDelta.Apply(Current, delta);
                    CurrentAckSequence = deltaPacket.AckSequence;
                    NeedsKeyframe = false;
                    DeltasApplied++;
                    return SnapshotApplyResult.Applied;
                }

                RejectedPackets++;
                return SnapshotApplyResult.Invalid;
            }
            catch (FormatException)
            {
                RejectedPackets++;
                NeedsKeyframe = true;
                return SnapshotApplyResult.Invalid;
            }
            catch (InvalidOperationException)
            {
                RejectedPackets++;
                NeedsKeyframe = true;
                return SnapshotApplyResult.BaselineMismatch;
            }
        }

        public void Reset()
        {
            Current = null;
            CurrentAckSequence = 0;
            NeedsKeyframe = true;
            BytesReceived = 0;
            KeyframesApplied = 0;
            DeltasApplied = 0;
            RejectedPackets = 0;
        }
    }
}
