#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChaosDoom.Runtime
{
    /// <summary>Every sound effect, UI blip and music/ambience loop the game can play.</summary>
    public enum SfxKind
    {
        // Original match combat cues (indices kept stable for compatibility).
        Explosion = 0,
        FlashBang = 1,
        GrenadeThrow = 2,
        MeleeSwing = 3,
        MeleeHeavy = 4,
        AirSlam = 5,
        Pickup = 6,
        BlindRing = 7,
        Hit = 8,
        // Earshot sound-bank additions.
        WeaponRifle = 9,
        WeaponShotgun = 10,
        WeaponSniper = 11,
        WeaponLauncher = 12,
        WeaponEnergy = 13,
        Reload = 14,
        Swap = 15,
        Jump = 16,
        Land = 17,
        Step = 18,
        Jetpack = 19,
        Ability = 20,
        Victory = 21,
        Defeat = 22,
        UiHover = 23,
        UiClick = 24,
        UiBack = 25,
        UiToggle = 26,
        UiOpen = 27,
        UiSuccess = 28,
        UiError = 29,
        // Looping beds (not played through Play).
        Ambience = 30,
        MenuMusic = 31
    }

    /// <summary>
    /// Owns the game's audio bank. Curated clips rendered with Earshot ship in
    /// <c>Resources/Audio</c> and are loaded by name; any clip that is missing
    /// falls back to a deterministic runtime synth so the game is never silent.
    /// A single persistent instance mixes one-shots through <see cref="PlayOneShot"/>
    /// and keeps the menu music, arena ambience and jetpack loop on separate
    /// fading sources.
    /// </summary>
    public sealed class ProceduralSfx : MonoBehaviour
    {
        private const int SampleRate = 22050;
        private const string ResourceRoot = "Audio/";

        private static ProceduralSfx? _instance;

        /// <summary>Returns the persistent audio host, creating it on first use.</summary>
        public static ProceduralSfx Instance
        {
            get
            {
                if (_instance != null) return _instance;
                _instance = FindAnyObjectByType<ProceduralSfx>();
                if (_instance != null) return _instance;

                var go = new GameObject("Chaos Doom Audio");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<ProceduralSfx>();
                return _instance;
            }
        }

        private sealed class LoopVoice
        {
            public AudioSource Source = null!;
            public SfxKind Kind;
            public float BaseTarget;
            public float Volume;
            public float Target;
            public float Rate = 1f;
        }

        private readonly Dictionary<SfxKind, AudioClip[]> _clips = new();
        private readonly Dictionary<SfxKind, float> _lastPlayed = new();
        private readonly Dictionary<SfxKind, int> _rotation = new();
        private readonly Dictionary<SfxKind, LoopVoice> _loops = new();
        private AudioSource? _source;
        private bool _ready;
        private bool _failed;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);

            try
            {
                if (FindAnyObjectByType<AudioListener>() is null)
                {
                    gameObject.AddComponent<AudioListener>();
                }

                _source = gameObject.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.loop = false;
                _source.spatialBlend = 0f;
                _source.volume = 1f;

                // Combat one-shots.
                Register(SfxKind.Explosion, "sfx_explosion", 0.62f, Explosion, 101);
                Register(SfxKind.FlashBang, "sfx_flashbang", 0.42f, FlashBang, 202);
                Register(SfxKind.GrenadeThrow, "sfx_throw", 0.24f, Whoosh, 303);
                Register(SfxKind.MeleeSwing, "sfx_melee_swing", 0.16f, Whoosh, 404);
                Register(SfxKind.MeleeHeavy, "sfx_melee_heavy", 0.30f, HeavyThump, 505);
                Register(SfxKind.AirSlam, "sfx_air_slam", 0.50f, AirSlam, 606);
                Register(SfxKind.Pickup, "sfx_pickup", 0.32f, PickupChime, 707);
                Register(SfxKind.BlindRing, "sfx_blind_ring", 0.95f, BlindRing, 808);
                Register(SfxKind.Hit, "sfx_hit", 0.09f, HitTick, 909);

                // Weapon, movement and ability one-shots.
                Register(SfxKind.WeaponRifle, "sfx_weapon_rifle", 0.22f, RifleShot, 1001);
                Register(SfxKind.WeaponShotgun, "sfx_weapon_shotgun", 0.48f, ShotgunShot, 1002);
                Register(SfxKind.WeaponSniper, "sfx_weapon_sniper", 0.55f, SniperShot, 1003);
                Register(SfxKind.WeaponLauncher, "sfx_weapon_launcher", 0.45f, LauncherShot, 1004);
                Register(SfxKind.WeaponEnergy, "sfx_weapon_energy", 0.32f, EnergyShot, 1005);
                Register(SfxKind.Reload, "sfx_reload", 0.45f, ReloadClicks, 1006);
                Register(SfxKind.Swap, "sfx_swap", 0.18f, SwapClicks, 1007);
                Register(SfxKind.Jump, "sfx_jump", 0.20f, JumpRise, 1008);
                Register(SfxKind.Land, "sfx_land", 0.22f, LandThump, 1009);
                RegisterSteps();
                Register(SfxKind.Ability, "sfx_ability", 0.55f, AbilitySurge, 1010);
                Register(SfxKind.Victory, "sfx_victory", 1.20f, VictoryFanfare, 1011);
                Register(SfxKind.Defeat, "sfx_defeat", 1.10f, DefeatSting, 1012);

                // Menu and pause UI.
                Register(SfxKind.UiHover, "ui_hover", 0.06f, UiHoverTick, 1101);
                Register(SfxKind.UiClick, "ui_click", 0.14f, UiClickTone, 1102);
                Register(SfxKind.UiBack, "ui_back", 0.14f, UiBackTone, 1103);
                Register(SfxKind.UiToggle, "ui_toggle", 0.12f, UiToggleTone, 1104);
                Register(SfxKind.UiOpen, "ui_open", 0.28f, UiOpenSweep, 1105);
                Register(SfxKind.UiSuccess, "ui_success", 0.42f, UiSuccessArp, 1106);
                Register(SfxKind.UiError, "ui_error", 0.28f, UiErrorBuzz, 1107);

                // Seamless looping beds.
                RegisterLoop(SfxKind.Jetpack, "sfx_jetpack_loop", 2.0f, JetpackSynth, 1201);
                RegisterLoop(SfxKind.Ambience, "amb_arena", 4.0f, AmbienceSynth, 1202);
                RegisterLoop(SfxKind.MenuMusic, "music_menu", 4.0f, MenuMusicSynth, 1203);

                _ready = true;
            }
            catch (Exception exception)
            {
                _failed = true;
                Debug.LogWarning($"Procedural SFX disabled: {exception.Message}");
            }
        }

        private void Register(SfxKind kind, string resourceName, float synthSeconds,
            Func<float, float, float, float> sample, uint seed)
        {
            AudioClip? clip = Resources.Load<AudioClip>(ResourceRoot + resourceName);
            if (clip is null) clip = Build(resourceName, synthSeconds, sample, seed);
            _clips[kind] = new[] { clip };
        }

        private void RegisterSteps()
        {
            AudioClip? first = Resources.Load<AudioClip>(ResourceRoot + "sfx_step_1");
            AudioClip? second = Resources.Load<AudioClip>(ResourceRoot + "sfx_step_2");
            if (first is null) first = Build("sfx_step_1", 0.13f, StepTick, 1031);
            if (second is null) second = Build("sfx_step_2", 0.14f, StepTick, 1032);
            _clips[SfxKind.Step] = new[] { first, second };
        }

        private void RegisterLoop(SfxKind kind, string resourceName, float synthSeconds,
            Func<float, float, float, float> sample, uint seed)
        {
            AudioClip? clip = Resources.Load<AudioClip>(ResourceRoot + resourceName);
            if (clip is null) clip = Build(resourceName, synthSeconds, sample, seed);
            _clips[kind] = new[] { clip };
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (dt <= 0f) return;

            foreach (KeyValuePair<SfxKind, LoopVoice> pair in _loops)
            {
                LoopVoice voice = pair.Value;
                if (voice.Source is null) continue;
                float target = EffectiveLoopTarget(voice.Kind, voice.BaseTarget);
                if (!Mathf.Approximately(voice.Target, target))
                {
                    voice.Target = target;
                    voice.Rate = Mathf.Max(0.01f, Mathf.Abs(target - voice.Volume) / 0.2f);
                }

                if (voice.Volume == voice.Target && voice.Target <= 0f)
                {
                    if (voice.Source.isPlaying) voice.Source.Stop();
                    continue;
                }

                voice.Volume = Mathf.MoveTowards(voice.Volume, voice.Target, voice.Rate * dt);
                voice.Source.volume = Mathf.Clamp01(voice.Volume);
                if (voice.Volume <= 0f && voice.Target <= 0f && voice.Source.isPlaying)
                {
                    voice.Source.Stop();
                }
            }
        }

        /// <summary>
        /// Plays a one-shot effect. <paramref name="volume"/> is the linear gain.
        /// </summary>
        public void Play(SfxKind kind, float volume = 0.6f, float minIntervalSeconds = 0.04f)
        {
            if (!_ready || _failed || _source is null) return;
            if (!_clips.TryGetValue(kind, out AudioClip[]? clips) || clips.Length == 0) return;

            float now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(kind, out float last) && now - last < minIntervalSeconds) return;
            _lastPlayed[kind] = now;

            int index = 0;
            if (clips.Length > 1)
            {
                _rotation.TryGetValue(kind, out int cursor);
                index = cursor % clips.Length;
                _rotation[kind] = cursor + 1;
            }

            AudioClip clip = clips[index];
            if (clip is null) return;

            try
            {
                float gain = AppSettings.MasterVolume * AppSettings.SfxVolume;
                _source.PlayOneShot(clip, Mathf.Clamp01(volume * gain));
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

        /// <summary>Starts or raises a looping bed (and fades it in when needed).</summary>
        public void PlayLoop(SfxKind kind, float volume = 0.35f, float fadeSeconds = 0.35f)
        {
            if (!_ready || _failed) return;
            if (!IsLoopKind(kind)) return;
            if (!_clips.TryGetValue(kind, out AudioClip[]? clips) || clips.Length == 0 || clips[0] is null) return;

            if (!_loops.TryGetValue(kind, out LoopVoice? voice))
            {
                var go = new GameObject($"Loop {kind}");
                go.transform.SetParent(transform, false);
                AudioSource source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0f;
                source.volume = 0f;
                source.priority = 128;
                voice = new LoopVoice { Source = source, Kind = kind };
                _loops[kind] = voice;
            }

            voice.Kind = kind;
            voice.BaseTarget = Mathf.Clamp01(volume);
            float target = EffectiveLoopTarget(kind, voice.BaseTarget);
            float fade = Mathf.Max(0.01f, fadeSeconds);
            if (!voice.Source.isPlaying)
            {
                voice.Source.clip = clips[0];
                voice.Source.volume = 0f;
                voice.Volume = 0f;
                voice.Target = target;
                voice.Rate = Mathf.Max(0.01f, target / fade);
                voice.Source.Play();
                return;
            }

            if (!Mathf.Approximately(voice.Target, target))
            {
                voice.Target = target;
                voice.Rate = Mathf.Abs(target - voice.Volume) / fade;
                if (voice.Rate < 0.01f) voice.Rate = 0.01f;
            }
        }

        private static float EffectiveLoopTarget(SfxKind kind, float baseVolume)
        {
            float category = kind == SfxKind.MenuMusic
                ? AppSettings.MusicVolume
                : AppSettings.SfxVolume;
            return Mathf.Clamp01(baseVolume * AppSettings.MasterVolume * category);
        }

        /// <summary>Fades out and stops a looping bed.</summary>
        public void StopLoop(SfxKind kind, float fadeSeconds = 0.25f)
        {
            if (!_loops.TryGetValue(kind, out LoopVoice? voice) || voice.Source is null) return;
            voice.BaseTarget = 0f;
            if (!voice.Source.isPlaying)
            {
                voice.Volume = 0f;
                voice.Target = 0f;
                return;
            }

            float fade = Mathf.Max(0.01f, fadeSeconds);
            voice.Target = 0f;
            voice.Rate = Mathf.Max(0.01f, voice.Volume / fade);
            if (voice.Volume <= 0.0001f)
            {
                voice.Source.Stop();
            }
        }

        /// <summary>Stops every looping bed that is currently playing.</summary>
        public void StopAllLoops(float fadeSeconds = 0.2f)
        {
            foreach (SfxKind kind in _loops.Keys)
            {
                StopLoop(kind, fadeSeconds);
            }
        }

        private static bool IsLoopKind(SfxKind kind) =>
            kind == SfxKind.Jetpack || kind == SfxKind.Ambience || kind == SfxKind.MenuMusic;

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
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

        // ------------------------------------------------------------------
        // Synth fallbacks. The imported Earshot clips are preferred; these
        // only run when a resource is missing from a stripped build.
        // ------------------------------------------------------------------

        private static float Note(float t, float start, float frequency, float decay)
        {
            if (t < start) return 0f;
            float u = t - start;
            float attack = Mathf.Clamp01(u / 0.004f);
            return MathF.Sin(2f * MathF.PI * frequency * u) * MathF.Exp(-u * decay) * attack;
        }

        private static float NoiseDecay(float t, float decay) => MathF.Exp(-t * decay);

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

        private static float RifleShot(float t, float seconds, float noise)
        {
            float attack = Mathf.Clamp01(t / 0.002f);
            float sweep = 90f + 420f * MathF.Exp(-t * 55f);
            float body = MathF.Sin(2f * MathF.PI * sweep * t) * MathF.Exp(-t * 24f) * 0.9f;
            float crack = noise * NoiseDecay(t, 34f) * 0.85f;
            return (body + crack) * attack;
        }

        private static float ShotgunShot(float t, float seconds, float noise)
        {
            float attack = Mathf.Clamp01(t / 0.004f);
            float body = MathF.Sin(2f * MathF.PI * (52f + 150f * MathF.Exp(-t * 26f)) * t) * NoiseDecay(t, 8f);
            float blast = noise * NoiseDecay(t, 12f) * 1.1f;
            float tail = noise * NoiseDecay(t, 3.2f) * 0.28f;
            return (body * 1.15f + blast + tail) * attack;
        }

        private static float SniperShot(float t, float seconds, float noise)
        {
            float attack = Mathf.Clamp01(t / 0.002f);
            float crack = noise * NoiseDecay(t, 38f) * 1.2f;
            float boom = MathF.Sin(2f * MathF.PI * (40f + 110f * MathF.Exp(-t * 18f)) * t) * NoiseDecay(t, 4.2f);
            float ring = MathF.Sin(2f * MathF.PI * 1900f * t) * NoiseDecay(t, 12f) * 0.18f;
            return (crack + boom * 1.1f + ring) * attack;
        }

        private static float LauncherShot(float t, float seconds, float noise)
        {
            float attack = Mathf.Clamp01(t / 0.004f);
            float puff = noise * NoiseDecay(t, 18f) * 0.7f;
            float thump = MathF.Sin(2f * MathF.PI * (42f + 90f * MathF.Exp(-t * 16f)) * t) * NoiseDecay(t, 6.5f) * 1.2f;
            float tube = MathF.Sin(2f * MathF.PI * 135f * t) * NoiseDecay(t, 9f) * 0.22f;
            return (puff + thump + tube) * attack;
        }

        private static float EnergyShot(float t, float seconds, float noise)
        {
            float attack = Mathf.Clamp01(t / 0.003f);
            float phase = 2f * MathF.PI * (180f * t + 1500f * (1f - MathF.Exp(-t * 8f)) / 8f);
            float zap = MathF.Sin(phase) * NoiseDecay(t, 9f);
            float air = noise * NoiseDecay(t, 20f) * 0.25f;
            return (zap * 0.9f + air) * attack;
        }

        private static float ReloadClicks(float t, float seconds, float noise)
        {
            float value = 0f;
            float[] clicks = { 0.06f, 0.20f, 0.31f };
            for (int i = 0; i < clicks.Length; i++)
            {
                float u = t - clicks[i];
                if (u < 0f || u > 0.08f) continue;
                float env = MathF.Exp(-u * 95f);
                value += (noise * 0.7f + MathF.Sin(2f * MathF.PI * (500f + i * 160f) * u) * 0.5f) * env;
            }
            return value * 0.9f;
        }

        private static float SwapClicks(float t, float seconds, float noise)
        {
            float first = NoiseDecay(t, 70f) * MathF.Sin(2f * MathF.PI * 760f * t);
            float second = Note(t, 0.07f, 520f, 60f);
            return (first * 0.7f + noise * NoiseDecay(t, 50f) * 0.3f + second) * 0.8f;
        }

        private static float JumpRise(float t, float seconds, float noise)
        {
            float x = Mathf.Clamp01(t / seconds);
            float freq = 190f + 420f * x;
            float phase = 2f * MathF.PI * (190f * t + 210f * t * x);
            float env = MathF.Sin(Mathf.Min(1f, x * 1.05f) * MathF.PI);
            return (MathF.Sin(phase) * 0.55f + noise * 0.28f) * env * 0.8f;
        }

        private static float LandThump(float t, float seconds, float noise)
        {
            float sweep = 46f + 90f * MathF.Exp(-t * 30f);
            float thump = MathF.Sin(2f * MathF.PI * sweep * t) * NoiseDecay(t, 20f);
            float grit = noise * NoiseDecay(t, 45f) * 0.45f;
            return thump + grit;
        }

        private static float StepTick(float t, float seconds, float noise)
        {
            float attack = Mathf.Clamp01(t / 0.002f);
            float body = MathF.Sin(2f * MathF.PI * 130f * t) * NoiseDecay(t, 55f);
            float scuff = noise * NoiseDecay(t, 48f) * 0.55f;
            return (body * 0.65f + scuff) * attack;
        }

        private static float AbilitySurge(float t, float seconds, float noise)
        {
            float x = Mathf.Clamp01(t / 0.32f);
            float env = x < 1f ? x : MathF.Exp(-(t - 0.32f) * 6f);
            float freq = 220f + 900f * x * x;
            float phase = 2f * MathF.PI * (220f * t + 300f * t * x * x);
            float tone = MathF.Sin(phase) * 0.7f + MathF.Sin(phase * 1.5f) * 0.25f;
            float sparkle = noise * env * 0.18f;
            return (tone + sparkle) * env * 0.85f;
        }

        private static float VictoryFanfare(float t, float seconds, float noise)
        {
            float v = Note(t, 0.00f, 523.25f, 4.5f) * 0.55f;
            v += Note(t, 0.14f, 659.25f, 4.5f) * 0.55f;
            v += Note(t, 0.28f, 783.99f, 4.5f) * 0.55f;
            v += Note(t, 0.46f, 1046.5f, 3.0f) * 0.6f;
            v += Note(t, 0.46f, 523.25f, 2.6f) * 0.35f;
            return v * 0.8f;
        }

        private static float DefeatSting(float t, float seconds, float noise)
        {
            float v = Note(t, 0.00f, 329.63f, 4.0f) * 0.55f;
            v += Note(t, 0.22f, 261.63f, 4.0f) * 0.55f;
            v += Note(t, 0.44f, 196.00f, 2.6f) * 0.65f;
            v += Note(t, 0.44f, 130.81f, 2.2f) * 0.4f;
            return v * 0.8f;
        }

        private static float UiHoverTick(float t, float seconds, float noise)
        {
            float attack = Mathf.Clamp01(t / 0.002f);
            return MathF.Sin(2f * MathF.PI * 1760f * t) * NoiseDecay(t, 55f) * 0.6f * attack;
        }

        private static float UiClickTone(float t, float seconds, float noise)
        {
            float v = Note(t, 0f, 880f, 70f) * 0.55f + Note(t, 0.035f, 1320f, 65f) * 0.5f;
            return v + noise * NoiseDecay(t, 120f) * 0.18f;
        }

        private static float UiBackTone(float t, float seconds, float noise)
        {
            float v = Note(t, 0f, 880f, 70f) * 0.5f + Note(t, 0.035f, 587.33f, 60f) * 0.55f;
            return v + noise * NoiseDecay(t, 120f) * 0.14f;
        }

        private static float UiToggleTone(float t, float seconds, float noise)
        {
            float v = Note(t, 0f, 740f, 80f) * 0.45f + noise * NoiseDecay(t, 95f) * 0.35f;
            return v;
        }

        private static float UiOpenSweep(float t, float seconds, float noise)
        {
            float x = Mathf.Clamp01(t / seconds);
            float env = MathF.Sin(x * MathF.PI);
            float freq = 260f + 620f * x;
            float phase = 2f * MathF.PI * (260f * t + 310f * t * x);
            return (MathF.Sin(phase) * 0.4f + noise * 0.3f) * env * 0.8f;
        }

        private static float UiSuccessArp(float t, float seconds, float noise)
        {
            float v = Note(t, 0.00f, 659.25f, 18f) * 0.45f;
            v += Note(t, 0.09f, 830.61f, 16f) * 0.45f;
            v += Note(t, 0.18f, 987.77f, 12f) * 0.5f;
            return v;
        }

        private static float UiErrorBuzz(float t, float seconds, float noise)
        {
            float env = MathF.Exp(-t * 6f) * Mathf.Clamp01(t / 0.01f);
            float buzz = MathF.Sign(MathF.Sin(2f * MathF.PI * 110f * t)) * 0.22f;
            float low = MathF.Sin(2f * MathF.PI * 138f * t) * 0.5f;
            return (buzz + low) * env;
        }

        private static float JetpackSynth(float t, float seconds, float noise)
        {
            float flutter = 0.7f + 0.3f * MathF.Sin(2f * MathF.PI * 7f * t);
            float roar = MathF.Sin(2f * MathF.PI * 74f * t) * 0.28f + MathF.Sin(2f * MathF.PI * 111f * t) * 0.18f;
            return (noise * 0.34f + roar) * flutter;
        }

        private static float AmbienceSynth(float t, float seconds, float noise)
        {
            float swell = 0.75f + 0.25f * MathF.Sin(2f * MathF.PI * (1f / seconds) * t);
            float drone = MathF.Sin(2f * MathF.PI * 55f * t) * 0.22f
                          + MathF.Sin(2f * MathF.PI * 82.5f * t) * 0.14f
                          + MathF.Sin(2f * MathF.PI * 110f * t) * 0.08f;
            return (drone + noise * 0.06f) * swell * 0.55f;
        }

        private static float MenuMusicSynth(float t, float seconds, float noise)
        {
            // Slow warm pad fallback; the imported bed/warm loop replaces it.
            float chord = MathF.Sin(2f * MathF.PI * 110f * t) * 0.22f
                          + MathF.Sin(2f * MathF.PI * 165f * t) * 0.18f
                          + MathF.Sin(2f * MathF.PI * 220f * t) * 0.14f
                          + MathF.Sin(2f * MathF.PI * 277.5f * t) * 0.10f;
            float pulse = 0.82f + 0.18f * MathF.Sin(2f * MathF.PI * 0.5f * t);
            return chord * pulse * 0.5f;
        }
    }
}
