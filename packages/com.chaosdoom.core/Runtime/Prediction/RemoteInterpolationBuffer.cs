#nullable enable
using System;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Replication;
using ChaosDoom.Core.Simulation;

namespace ChaosDoom.Core.Prediction
{
    /// <summary>
    /// Small per-combatant snapshot history used to render remote players
    /// smoothly between 20 Hz server snapshots. Positions and yaw are linearly
    /// interpolated at the client render tick; if the render tick runs past the
    /// newest sample the transform is extrapolated from the replicated velocity
    /// for at most <see cref="MaxExtrapolationSeconds"/> so a short gap never
    /// causes a frozen or runaway ghost.
    /// </summary>
    public sealed class RemoteInterpolationBuffer
    {
        public const int Capacity = 4;
        public const float MaxExtrapolationSeconds = 0.15f;

        /// <summary>Position jumps larger than this snap instead of sliding across the map.</summary>
        public const float TeleportDistance = 8f;

        private struct Sample
        {
            public int Tick;
            public Vec3 Position;
            public float YawDegrees;
            public Vec3 Velocity;
        }

        private readonly Sample[] _samples = new Sample[Capacity];
        private int _count;
        private int _head;

        public int Count => _count;
        public int OldestTick => _count == 0 ? -1 : _samples[_head].Tick;
        public int LatestTick => _count == 0 ? -1 : _samples[(_head + _count - 1) % Capacity].Tick;

        public void Reset()
        {
            _count = 0;
            _head = 0;
        }

        /// <summary>
        /// Adds a snapshot sample. Duplicate or out-of-order ticks are ignored so
        /// a jittered delivery order cannot make interpolation run backwards.
        /// </summary>
        public bool Push(int tick, Vec3 position, float yawDegrees, Vec3 velocity)
        {
            if (_count > 0 && tick <= LatestTick) return false;

            if (_count > 0)
            {
                Sample newest = _samples[(_head + _count - 1) % Capacity];
                float dx = position.X - newest.Position.X;
                float dy = position.Y - newest.Position.Y;
                float dz = position.Z - newest.Position.Z;
                if (dx * dx + dy * dy + dz * dz > TeleportDistance * TeleportDistance)
                {
                    // Respawn or teleport: never interpolate a slide across the arena.
                    _count = 0;
                    _head = 0;
                }
            }

            if (_count < Capacity)
            {
                _samples[(_head + _count) % Capacity] = new Sample
                {
                    Tick = tick,
                    Position = position,
                    YawDegrees = yawDegrees,
                    Velocity = velocity
                };
                _count++;
                return true;
            }

            _head = (_head + 1) % Capacity;
            _samples[(_head + _count - 1) % Capacity] = new Sample
            {
                Tick = tick,
                Position = position,
                YawDegrees = yawDegrees,
                Velocity = velocity
            };
            return true;
        }

        public bool Push(int tick, CombatantSnapshot snapshot)
        {
            if (snapshot is null) throw new ArgumentNullException(nameof(snapshot));
            return Push(tick, snapshot.Position, snapshot.YawDegrees, snapshot.Velocity);
        }

        public bool TryEvaluate(float renderTick, out Vec3 position, out float yawDegrees)
        {
            return TryEvaluate(renderTick, out position, out yawDegrees, out _);
        }

        public bool TryEvaluate(
            float renderTick,
            out Vec3 position,
            out float yawDegrees,
            out Vec3 velocity)
        {
            position = Vec3.Zero;
            yawDegrees = 0f;
            velocity = Vec3.Zero;
            if (_count == 0) return false;

            Sample first = _samples[_head];
            if (renderTick <= first.Tick)
            {
                position = first.Position;
                yawDegrees = NormalizeYaw(first.YawDegrees);
                velocity = first.Velocity;
                return true;
            }

            Sample last = _samples[(_head + _count - 1) % Capacity];
            if (renderTick >= last.Tick)
            {
                float seconds = (renderTick - last.Tick) / MatchSimulation.TickRate;
                if (seconds > MaxExtrapolationSeconds) seconds = MaxExtrapolationSeconds;
                if (seconds < 0f) seconds = 0f;
                position = last.Position + last.Velocity * seconds;
                yawDegrees = NormalizeYaw(last.YawDegrees);
                velocity = last.Velocity;
                return true;
            }

            for (int i = 0; i < _count - 1; i++)
            {
                Sample a = _samples[(_head + i) % Capacity];
                Sample b = _samples[(_head + i + 1) % Capacity];
                if (renderTick < a.Tick || renderTick > b.Tick) continue;

                int span = b.Tick - a.Tick;
                float alpha = span <= 0 ? 0f : (renderTick - a.Tick) / span;
                position = Vec3.Lerp(a.Position, b.Position, alpha);
                yawDegrees = LerpAngle(a.YawDegrees, b.YawDegrees, alpha);
                velocity = Vec3.Lerp(a.Velocity, b.Velocity, alpha);
                return true;
            }

            position = last.Position;
            yawDegrees = NormalizeYaw(last.YawDegrees);
            velocity = last.Velocity;
            return true;
        }

        private static float LerpAngle(float from, float to, float alpha)
        {
            float delta = to - from;
            delta -= MathF.Floor((delta + 180f) / 360f) * 360f;
            return NormalizeYaw(from + delta * alpha);
        }

        private static float NormalizeYaw(float degrees)
        {
            float wrapped = degrees % 360f;
            if (wrapped < 0f) wrapped += 360f;
            return wrapped >= 360f ? 0f : wrapped;
        }
    }
}
