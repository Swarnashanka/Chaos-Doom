#nullable enable
using System;
using System.Collections.Generic;

namespace ChaosDoom.Core.Replication
{
    /// <summary>
    /// Per-player snapshot broadcaster. The server keeps one baseline per client,
    /// sends a keyframe on join/resync, then streams deltas against the packet the
    /// client last acknowledged by construction (the reliable channel is ordered).
    /// A periodic keyframe bounds recovery time after a dropped or corrupted
    /// packet.
    ///
    /// This type is engine-independent so the exact bytes a Fusion server sends
    /// can be produced and verified in unit tests.
    /// </summary>
    public sealed class SnapshotBroadcaster
    {
        private sealed class PlayerState
        {
            public MatchSnapshot? Baseline;
            public int SnapshotsSinceKeyframe;
        }

        private readonly Dictionary<int, PlayerState> _players = new();

        /// <summary>
        /// Maximum number of deltas between forced keyframes. At 20 Hz a value of
        /// 60 is a keyframe every three seconds.
        /// </summary>
        public int KeyframeInterval { get; set; } = 60;

        public int KeyframesSent { get; private set; }
        public int DeltasSent { get; private set; }
        public long BytesSent { get; private set; }
        public int LastPacketBytes { get; private set; }

        public bool HasPlayer(int playerId) => _players.ContainsKey(playerId);

        public int PlayerCount => _players.Count;

        public void AddPlayer(int playerId)
        {
            if (playerId < 0) throw new ArgumentOutOfRangeException(nameof(playerId));
            _players[playerId] = new PlayerState();
        }

        public void RemovePlayer(int playerId)
        {
            _players.Remove(playerId);
        }

        /// <summary>
        /// Builds the next packet for one player. The first packet after
        /// <see cref="AddPlayer"/> is always a keyframe. Pass
        /// <paramref name="forceKeyframe"/> after a client requests a resync.
        /// </summary>
        public byte[] Build(
            int playerId,
            MatchSnapshot current,
            bool forceKeyframe = false,
            uint ackSequence = 0)
        {
            if (current is null) throw new ArgumentNullException(nameof(current));

            if (!_players.TryGetValue(playerId, out PlayerState? state))
            {
                throw new InvalidOperationException(
                    $"Player {playerId} is not registered with the snapshot broadcaster.");
            }

            int interval = Math.Max(1, KeyframeInterval);
            bool keyframe = forceKeyframe
                || state.Baseline is null
                || current.Tick <= state.Baseline.Tick
                || state.SnapshotsSinceKeyframe >= interval;

            byte[] packet;
            if (keyframe)
            {
                packet = MatchProtocol.EncodeKeyframe(current, ackSequence);
                state.SnapshotsSinceKeyframe = 0;
                KeyframesSent++;
            }
            else
            {
                MatchSnapshotDelta delta = SnapshotDelta.Compute(state.Baseline!, current);
                packet = MatchProtocol.EncodeDelta(delta, ackSequence);
                state.SnapshotsSinceKeyframe++;
                DeltasSent++;
            }

            state.Baseline = current.Clone();
            BytesSent += packet.Length;
            LastPacketBytes = packet.Length;
            return packet;
        }

        public void Reset()
        {
            _players.Clear();
            KeyframesSent = 0;
            DeltasSent = 0;
            BytesSent = 0;
            LastPacketBytes = 0;
        }
    }
}
