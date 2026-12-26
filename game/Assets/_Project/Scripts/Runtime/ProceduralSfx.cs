#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChaosDoom.Runtime
{
    /// <summary>Short procedural sound effects synthesized at runtime (no audio assets ship).</summary>
    public enum SfxKind
    {
        Explosion = 0,
        FlashBang = 1,
        GrenadeThrow = 2,
        MeleeSwing = 3,
        MeleeHeavy = 4,
        AirSlam = 5,
        Pickup = 6,
        BlindRing = 7,
        Hit = 8
    }

    /// <summary>
    /// Synthesizes every combat sound effect into monophonic <see cref="AudioClip"/>s
    /// the first time the match boots and plays them through a single 2D
    /// <see cref="AudioSource"/>. All clips are deterministic (fixed LCG noise)
    /// and short, so the whole bank is a few hundred KB of float data and needs
    /// no imported audio assets on WebGL or Android.
    /// </summary>
    public sealed class ProceduralSfx : MonoBehaviour
    {
        private const int SampleRate = 22050;

        private readonly Dictionary<SfxKind, AudioClip> _clips = new();
        private readonly Dictionary<SfxKind, float> _lastPlayed = new();
        private AudioSource? _source;
        private bool _ready;
        private bool _failed;

        private void Awake()
        {
            try
            {
                _source = gameObject.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.loop = false;
                _source.spatialBlend = 0f;
                _source.volume = 1f;

                _clips[SfxKind.Explosion] = Build("sfx_explosion", 0.62f, Explosion, seed: 101);
                _clips[SfxKind.FlashBang] = Build("sfx_flashbang", 0.42f, FlashBang, seed: 202);
                _clips[SfxKind.GrenadeThrow] = Build("sfx_throw", 0.24f, Whoosh, seed: 303);
                _clips[SfxKind.MeleeSwing] = Build("sfx_melee_swing", 0.16f, Whoosh, seed: 404);
                _clips[SfxKind.MeleeHeavy] = Build("sfx_melee_heavy", 0.30f, HeavyThump, seed: 505);
                _clips[SfxKind.AirSlam] = Build("sfx_air_slam", 0.50f, AirSlam, seed: 606);
                _clips[SfxKind.Pickup] = Build("sfx_pickup", 0.32f, PickupChime, seed: 707);
                _clips[SfxKind.BlindRing] = Build("sfx_blind_ring", 0.95f, BlindRing, seed: 808);
                _clips[SfxKind.Hit] = Build("sfx_hit", 0.09f, HitTick, seed: 909);
                _ready = true;
            }
            catch (Exception exception)
            {
                _failed = true;
                Debug.LogWarning($"Procedural SFX disabled: {exception.Message}");
            }
        }

        /// <summary>
        /// Plays a one-shot effect. <paramref name="volume"/> is the linear gain.
        /// </summary>
        public void Play(SfxKind kind, float volume = 0.6f, float minIntervalSeconds = 0.04f)
        {
            if (!_ready || _failed || _source is null) return;
            if (!_clips.TryGetValue(kind, out AudioClip? clip) || clip is null) return;

            float now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(kind, out float last) && now - last < minIntervalSeconds) return;
            _lastPlayed[kind] = now;

            try
            {
                _source.PlayOneShot(clip, Mathf.Clamp01(volume));
            }
            catch (Exception)
            {
                _failed = true;
            }
        }

        /// <summary>Multiplies <paramref name="volume"/> by camera-distance attenuation.</summary>
        public void PlayAt(SfxKind kind, Vector3 worldPosition, float volume = 0.6f, float minIntervalSeconds = 0.04f)
        {
            Camera? camera = Camera.main;
            float gain = 1f;
            if (camera is not null)
            {
                float distance = Vector3.Distance(camera.transform.position, worldPosition);
                gain = Mathf.Clamp01(1f / (1f + distance * 0.045f));
            }

            if (gain < 0.04f) return;
            Play(kind, volume * gain, minIntervalSeconds);
        }

        private static AudioClip Build(string name, float seconds, Func<float, float, float, float> sample, uint seed)
        {
            int length = Mathf.Max(1, Mathf.RoundToInt(seconds * SampleRate));
            var data = new float[length];
            uint state = seed;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)SampleRate;
                // Deterministic LCG shared by every synth function.
                state = unchecked(state * 1664525u + 1013904223u);
                float noise = (state >> 8) / 8388608f - 1f;
                float value = sample(t, seconds, noise);
                // Soft-clip and fade the last 6 ms to avoid end clicks.
                value = (float)Math.Tanh(value);
                float remaining = seconds - t;
                if (remaining < 0.006f) value *= Mathf.Clamp01(remaining / 0.006f);
                data[i] = Mathf.Clamp(value, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Explosion(float t, float seconds, float noise)
        {
            float env = MathF.Exp(-t * 6.5f);
            float sweep = 34f + 150f * MathF.Exp(-t * 16f);
            float body = MathF.Sin(2f * MathF.PI * sweep * t) * env;
            float crackle = noise * MathF.Exp(-t * 18f) * 0.65f;
            float rumble = MathF.Sin(2f * MathF.PI * 46f * t) * MathF.Exp(-t * 3.2f) * 0.45f;
            return body * 0.85f + crackle + rumble;
        }

        private static float FlashBang(float t, float seconds, float noise)
        {
            float env = MathF.Exp(-t * 9f);
            float sweep = 60f + 520f * MathF.Exp(-t * 30f);
            float body = MathF.Sin(2f * MathF.PI * sweep * t) * env * 0.55f;
            float crackle = noise * MathF.Exp(-t * 26f) * 0.9f;
            float ring = MathF.Sin(2f * MathF.PI * 2400f * t) * MathF.Exp(-t * 5f) * 0.18f;
            return body + crackle + ring;
        }

        private static float Whoosh(float t, float seconds, float noise)
        {
            float x = Mathf.Clamp01(t / seconds);
            float env = MathF.Sin(x * MathF.PI);
            env *= env;
            float low = MathF.Sin(2f * MathF.PI * (280f + 900f * x) * t) * 0.25f;
            return (noise * 0.55f + low) * env * 0.9f;
        }

        private static float HeavyThump(float t, float seconds, float noise)
        {
            float x = Mathf.Clamp01(t / 0.14f);
            float whoosh = MathF.Sin(x * MathF.PI) * noise * 0.55f;
            float impact = 0f;
            if (t > 0.07f)
            {
                float u = t - 0.07f;
                float sweep = 48f + 110f * MathF.Exp(-u * 25f);
                impact = MathF.Sin(2f * MathF.PI * sweep * u) * MathF.Exp(-u * 14f) * 1.05f;
            }
            return whoosh + impact;
        }

        private static float AirSlam(float t, float seconds, float noise)
        {
            float env = MathF.Exp(-t * 5f);
            float sweep = 28f + 120f * MathF.Exp(-t * 18f);
            float body = MathF.Sin(2f * MathF.PI * sweep * t) * env;
            float burst = noise * MathF.Exp(-t * 22f) * 0.8f;
            float fall = MathF.Sin(2f * MathF.PI * 520f * t) * MathF.Exp(-t * 20f) * 0.12f;
            return body * 1.05f + burst + fall;
        }

        private static float PickupChime(float t, float seconds, float noise)
        {
            float noteA = MathF.Sin(2f * MathF.PI * 660f * t) * MathF.Exp(-t * 7f);
            float noteB = t > 0.07f
                ? MathF.Sin(2f * MathF.PI * 990f * (t - 0.07f)) * MathF.Exp(-(t - 0.07f) * 6f)
                : 0f;
            float attack = Mathf.Clamp01(t / 0.006f);
            return (noteA * 0.55f + noteB * 0.65f) * attack;
        }

        private static float BlindRing(float t, float seconds, float noise)
        {
            float env = MathF.Exp(-t * 2.6f) * Mathf.Clamp01(t / 0.02f);
            float tremolo = 0.85f + 0.15f * MathF.Sin(2f * MathF.PI * 7f * t);
            float tone = MathF.Sin(2f * MathF.PI * 3150f * t) * 0.5f
                         + MathF.Sin(2f * MathF.PI * 4330f * t) * 0.28f
                         + MathF.Sin(2f * MathF.PI * 6100f * t) * 0.12f;
            return tone * env * tremolo * 0.6f;
        }

        private static float HitTick(float t, float seconds, float noise)
        {
            float env = MathF.Exp(-t * 55f);
            float tone = MathF.Sin(2f * MathF.PI * 1450f * t) * 0.5f + MathF.Sin(2f * MathF.PI * 2300f * t) * 0.25f;
            return (tone + noise * 0.25f) * env;
        }
    }
}
