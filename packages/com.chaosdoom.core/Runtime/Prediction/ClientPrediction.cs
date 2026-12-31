#nullable enable
using System;
using System.Collections.Generic;
using ChaosDoom.Core.Movement;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Replication;
using ChaosDoom.Core.Simulation;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Prediction
{
    /// <summary>One client input kept until the server acknowledges its sequence.</summary>
    public readonly struct PendingInput
    {
        public PendingInput(uint sequence, in InputCommand input)
        {
            Sequence = sequence;
            Input = input;
        }

        public uint Sequence { get; }
        public InputCommand Input { get; }
    }

    /// <summary>
    /// Client-side movement prediction and server reconciliation. The predictor
    /// replays the same deterministic <see cref="CombatantMovement.Step"/> the
    /// authoritative simulation uses, starting from the latest accepted server
    /// snapshot and re-applying only inputs the server has not acknowledged yet.
    ///
    /// It predicts movement, aim-facing velocity, jump, jetpack and status
    /// effects; shots, abilities, damage and score remain server-authoritative
    /// and arrive through snapshots. Non-hard corrections are kept as a decaying
    /// render offset so the local view never snaps to the server state.
    /// </summary>
    public sealed class ClientPrediction
    {
        /// <summary>Position errors above this snap immediately instead of smoothing.</summary>
        public const float HardSnapDistance = 2.5f;

        /// <summary>Largest render-space correction applied to the local view.</summary>
        public const float MaxVisualOffset = 1.0f;

        /// <summary>Exponential decay rate (per second) of the smoothing offset.</summary>
        public const float SmoothingRate = 12f;

        /// <summary>Three seconds of 30 Hz inputs; bounds memory and replay cost.</summary>
        public const int DefaultMaxPendingInputs = 90;

        private readonly List<PendingInput> _pending = new();
        private readonly JetpackState _jetpack = new();
        private readonly StatusEffectSet _statuses = new();
        private readonly int _maxPendingInputs;

        private MovementBody _body;
        private bool _isAirSlamming;
        private uint _nextSequence;

        public ClientPrediction(
            int combatantId,
            MovementTuning tuning,
            int maxPendingInputs = DefaultMaxPendingInputs)
        {
            if (combatantId < 0) throw new ArgumentOutOfRangeException(nameof(combatantId));
            if (maxPendingInputs <= 0) throw new ArgumentOutOfRangeException(nameof(maxPendingInputs));

            CombatantId = combatantId;
            Tuning = tuning;
            _maxPendingInputs = maxPendingInputs;
        }

        public int CombatantId { get; private set; }
        public MovementTuning Tuning { get; private set; }

        public bool HasAuthoritativeBase { get; private set; }
        public bool IsAlive { get; private set; }
        public int BaseTick { get; private set; }
        public uint LastAcknowledgedSequence { get; private set; }
        public uint NextSequence => _nextSequence;

        public Vec3 Position => _body.Position;
        public Vec3 Velocity => _body.Velocity;
        public bool IsGrounded => _body.IsGrounded;
        public bool IsAirSlamming => _isAirSlamming;
        public float JetpackNormalized => _jetpack.NormalizedFuel;
        public float JetpackSecondsSinceThrust => _jetpack.SecondsSinceThrust;
        public float MovementMultiplier => _statuses.MovementMultiplier;
        public int StatusCount => _statuses.Count;
        public int PendingCount => _pending.Count;
        public PendingInput? PendingAt(int index) => index >= 0 && index < _pending.Count ? _pending[index] : null;

        /// <summary>Decaying visual correction added to <see cref="Position"/> for rendering.</summary>
        public Vec3 RenderOffset { get; private set; }
        public Vec3 RenderPosition => _body.Position + RenderOffset;

        public int ReconciliationCount { get; private set; }
        public int ReplayedTicks { get; private set; }
        public int HardSnapCount { get; private set; }
        public int DroppedInputCount { get; private set; }
        public int StaleSnapshotsIgnored { get; private set; }
        public float LastCorrectionDistance { get; private set; }
        public float MaxCorrectionDistance { get; private set; }
        public float MaxSmoothedCorrection { get; private set; }

        /// <summary>Allocates the next monotonic input sequence number.</summary>
        public uint AllocateSequence()
        {
            _nextSequence++;
            if (_nextSequence == 0) _nextSequence = 1;
            return _nextSequence;
        }

        /// <summary>
        /// Assigns a sequence number and queues the input for replay until the
        /// server acknowledges it. Bounded so a stalled link cannot grow memory.
        /// </summary>
        public uint RecordInput(in InputCommand input)
        {
            uint sequence = AllocateSequence();
            if (_pending.Count >= _maxPendingInputs)
            {
                _pending.RemoveAt(0);
                DroppedInputCount++;
            }

            _pending.Add(new PendingInput(sequence, input));
            return sequence;
        }

        /// <summary>
        /// Advances the predicted local body one fixed simulation tick. Does
        /// nothing until an authoritative base exists or while the local
        /// combatant is dead.
        /// </summary>
        public bool Predict(in InputCommand input, float deltaTime, float weaponMoveSpeedMultiplier)
        {
            if (!HasAuthoritativeBase || !IsAlive) return false;
            StepPredicted(deltaTime, input, weaponMoveSpeedMultiplier);
            return true;
        }

        /// <summary>
        /// Rebuilds prediction from a server snapshot and replays every pending
        /// input newer than <paramref name="ackSequence"/>. Stale snapshots are
        /// ignored; dead, respawned or teleported states hard-snap.
        /// </summary>
        public bool Reconcile(
            CombatantSnapshot authoritative,
            int snapshotTick,
            uint ackSequence,
            float weaponMoveSpeedMultiplier)
        {
            if (authoritative is null) throw new ArgumentNullException(nameof(authoritative));

            if (HasAuthoritativeBase && snapshotTick <= BaseTick)
            {
                StaleSnapshotsIgnored++;
                return false;
            }
            if (authoritative.Id != CombatantId)
            {
                throw new ArgumentException(
                    $"Snapshot combatant {authoritative.Id} does not match predictor {CombatantId}.",
                    nameof(authoritative));
            }
            if (weaponMoveSpeedMultiplier <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(weaponMoveSpeedMultiplier));
            }

            bool hadBase = HasAuthoritativeBase;
            bool wasAlive = IsAlive;
            Vec3 renderedBefore = _body.Position + RenderOffset;

            if (ackSequence > LastAcknowledgedSequence)
            {
                LastAcknowledgedSequence = ackSequence;
            }

            // Compact acknowledged inputs without allocating a delegate closure.
            int write = 0;
            for (int read = 0; read < _pending.Count; read++)
            {
                PendingInput pending = _pending[read];
                if (pending.Sequence <= LastAcknowledgedSequence) continue;
                _pending[write++] = pending;
            }
            if (write < _pending.Count) _pending.RemoveRange(write, _pending.Count - write);

            _body = new MovementBody(authoritative.Position, authoritative.Velocity, authoritative.IsGrounded);
            _jetpack.Restore(
                authoritative.JetpackNormalized * _jetpack.Capacity,
                authoritative.JetpackSecondsSinceThrust);
            RestoreStatuses(authoritative.Statuses);
            _isAirSlamming = authoritative.IsAirSlamming;

            IsAlive = authoritative.IsAlive;
            BaseTick = snapshotTick;
            HasAuthoritativeBase = true;

            if (!IsAlive)
            {
                _pending.Clear();
                RenderOffset = Vec3.Zero;
                LastCorrectionDistance = 0f;
                if (!hadBase || wasAlive)
                {
                    HardSnapCount++;
                }

                ReconciliationCount++;
                return true;
            }

            // Replaying only the unacknowledged inputs reproduces the local
            // prediction at the current client time from the server's base.
            for (int i = 0; i < _pending.Count; i++)
            {
                StepPredicted(MatchSimulation.TickSeconds, _pending[i].Input, weaponMoveSpeedMultiplier);
                ReplayedTicks++;
            }

            if (!hadBase || !wasAlive)
            {
                // First snapshot, respawn, or assignment change: adopt the
                // authoritative transform immediately instead of smoothing a
                // meaningless offset from the previous life or origin.
                RenderOffset = Vec3.Zero;
                LastCorrectionDistance = 0f;
                HardSnapCount++;
                ReconciliationCount++;
                return true;
            }

            Vec3 correction = renderedBefore - _body.Position;
            float distance = correction.Magnitude;
            LastCorrectionDistance = distance;
            if (distance > MaxCorrectionDistance) MaxCorrectionDistance = distance;

            if (distance > HardSnapDistance)
            {
                RenderOffset = Vec3.Zero;
                HardSnapCount++;
            }
            else
            {
                RenderOffset = ClampMagnitude(correction, MaxVisualOffset);
                float offsetDistance = RenderOffset.Magnitude;
                if (offsetDistance > MaxSmoothedCorrection) MaxSmoothedCorrection = offsetDistance;
            }

            ReconciliationCount++;
            return true;
        }

        /// <summary>Decays the visual correction offset toward zero.</summary>
        public void DecayVisualOffset(float deltaTime)
        {
            if (deltaTime <= 0f || RenderOffset.SqrMagnitude <= 0f) return;

            float factor = MathF.Exp(-SmoothingRate * deltaTime);
            RenderOffset *= factor;
            if (RenderOffset.SqrMagnitude < 1e-6f)
            {
                RenderOffset = Vec3.Zero;
            }
        }

        /// <summary>
        /// Clears prediction state for a fresh assignment or reconnect. Input
        /// sequence numbers stay monotonic for the whole connection so a server
        /// acknowledgement never moves backwards across a combatant reassignment.
        /// </summary>
        public void Reset()
        {
            _pending.Clear();
            _statuses.Clear();
            _jetpack.Reset();
            _body = default;
            _isAirSlamming = false;
            RenderOffset = Vec3.Zero;
            HasAuthoritativeBase = false;
            IsAlive = false;
            BaseTick = 0;
            LastAcknowledgedSequence = 0;
            ReconciliationCount = 0;
            ReplayedTicks = 0;
            HardSnapCount = 0;
            DroppedInputCount = 0;
            StaleSnapshotsIgnored = 0;
            LastCorrectionDistance = 0f;
            MaxCorrectionDistance = 0f;
            MaxSmoothedCorrection = 0f;
        }

        /// <summary>
        /// Switches the predictor to a newly assigned combatant while keeping the
        /// connection's input sequence monotonic.
        /// </summary>
        public void Reassign(int combatantId, MovementTuning tuning)
        {
            if (combatantId < 0) throw new ArgumentOutOfRangeException(nameof(combatantId));
            Reset();
            CombatantId = combatantId;
            Tuning = tuning;
        }

        private void StepPredicted(float deltaTime, in InputCommand input, float weaponMoveSpeedMultiplier)
        {
            // Mirror CombatantState.Tick's order: statuses decay before movement.
            _statuses.Tick(deltaTime);
            var body = _body;
            CombatantMovement.Step(
                deltaTime,
                input,
                Tuning,
                ref body,
                _jetpack,
                _statuses,
                _isAirSlamming,
                weaponMoveSpeedMultiplier,
                world: null);
            _body = body;
            if (_isAirSlamming && _body.IsGrounded)
            {
                // The host resolves the slam landing immediately after movement.
                _isAirSlamming = false;
            }
        }

        private void RestoreStatuses(List<StatusSnapshot> statuses)
        {
            _statuses.Clear();
            for (int i = 0; i < statuses.Count; i++)
            {
                StatusSnapshot status = statuses[i];
                if (status.RemainingSeconds <= 0f) continue;
                _statuses.Apply(new StatusEffect(
                    status.Kind,
                    status.Magnitude,
                    status.RemainingSeconds,
                    status.SourceId));
            }
        }

        private static Vec3 ClampMagnitude(Vec3 value, float max)
        {
            float magnitude = value.Magnitude;
            if (magnitude <= max || magnitude < 1e-6f) return value;
            return value * (max / magnitude);
        }
    }
}
