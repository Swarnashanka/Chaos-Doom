#nullable enable
using System;

namespace ChaosDoom.Core.Status
{
    /// <summary>
    /// Status effects are the shared language between abilities, weapons, and
    /// hazards. The server owns the authoritative set; the client mirrors it for
    /// UI and prediction. Duration is always in seconds of simulation time.
    /// </summary>
    public enum StatusEffectKind
    {
        Slow = 0,
        Haste = 1,
        Stun = 2,
        Silence = 3,
        Root = 4,
        Burn = 5,
        Regen = 6,
        Weaken = 7,
        Fortify = 8,
        HealBlock = 9,

        /// <summary>
        /// Flash grenade effect: the screen vignettes and aim assist is disabled.
        /// The server also widens the victim's shot spread while it is active.
        /// </summary>
        Blind = 10
    }

    /// <summary>
    /// One effect to apply. Percentage kinds (Slow/Haste/Weaken/Fortify) use a
    /// 0..1 magnitude; rate kinds (Burn/Regen) use points per second.
    /// </summary>
    public readonly struct StatusEffect
    {
        public StatusEffectKind Kind { get; }
        public float Magnitude { get; }
        public float DurationSeconds { get; }
        public string SourceId { get; }

        public StatusEffect(StatusEffectKind kind, float magnitude, float durationSeconds, string sourceId = "")
        {
            if (!Enum.IsDefined(typeof(StatusEffectKind), kind))
            {
                throw new ArgumentOutOfRangeException(nameof(kind));
            }

            if (float.IsNaN(magnitude) || float.IsInfinity(magnitude) || magnitude < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(magnitude), "must be finite and >= 0");
            }

            if (float.IsNaN(durationSeconds) || durationSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(durationSeconds), "must be > 0");
            }

            if (IsPercentage(kind) && magnitude > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(magnitude), "percentage effects must be between 0 and 1");
            }

            Kind = kind;
            Magnitude = magnitude;
            DurationSeconds = durationSeconds;
            SourceId = sourceId ?? string.Empty;
        }

        /// <summary>True for effects whose magnitude is a fraction rather than a rate.</summary>
        public static bool IsPercentage(StatusEffectKind kind)
        {
            return kind == StatusEffectKind.Slow
                || kind == StatusEffectKind.Haste
                || kind == StatusEffectKind.Weaken
                || kind == StatusEffectKind.Fortify
                || kind == StatusEffectKind.HealBlock;
        }

        /// <summary>True for effects that deal or restore health over time.</summary>
        public static bool IsRate(StatusEffectKind kind)
        {
            return kind == StatusEffectKind.Burn || kind == StatusEffectKind.Regen;
        }

        /// <summary>True for effects that directly disable an action.</summary>
        public static bool IsControl(StatusEffectKind kind)
        {
            return kind == StatusEffectKind.Stun
                || kind == StatusEffectKind.Silence
                || kind == StatusEffectKind.Root;
        }
    }

    /// <summary>An effect currently ticking on a combatant.</summary>
    public sealed class ActiveStatusEffect
    {
        public StatusEffectKind Kind { get; }
        public float Magnitude { get; internal set; }
        public float RemainingSeconds { get; internal set; }
        public string SourceId { get; }

        internal ActiveStatusEffect(StatusEffect effect)
        {
            Kind = effect.Kind;
            Magnitude = effect.Magnitude;
            RemainingSeconds = effect.DurationSeconds;
            SourceId = effect.SourceId;
        }

        public float NormalizedRemaining(float originalDuration)
            => originalDuration <= 0f ? 0f : Math.Clamp(RemainingSeconds / originalDuration, 0f, 1f);
    }

    /// <summary>
    /// Ordered set of active effects with deterministic stacking rules:
    /// control and percentage effects keep the strongest magnitude and the
    /// longest remaining duration; rate effects stack per source.
    /// </summary>
    public sealed class StatusEffectSet
    {
        private const int MaxStackedRateEffects = 8;

        private readonly System.Collections.Generic.List<ActiveStatusEffect> _active = new();

        public System.Collections.Generic.IReadOnlyList<ActiveStatusEffect> Active => _active;
        public int Count => _active.Count;

        public void Apply(in StatusEffect effect)
        {
            if (StatusEffect.IsRate(effect.Kind))
            {
                ApplyRate(effect);
                return;
            }

            for (int i = 0; i < _active.Count; i++)
            {
                ActiveStatusEffect existing = _active[i];
                if (existing.Kind != effect.Kind || existing.SourceId != effect.SourceId) continue;

                if (effect.Magnitude >= existing.Magnitude) existing.Magnitude = effect.Magnitude;
                if (effect.DurationSeconds > existing.RemainingSeconds)
                {
                    existing.RemainingSeconds = effect.DurationSeconds;
                }

                return;
            }

            _active.Add(new ActiveStatusEffect(effect));
        }

        /// <summary>Removes every instance of a kind, e.g. a cleanse on movement debuffs.</summary>
        public int Remove(StatusEffectKind kind)
        {
            return _active.RemoveAll(effect => effect.Kind == kind);
        }

        /// <summary>Removes all effects applied by one source, e.g. leaving an aura.</summary>
        public int RemoveBySource(string sourceId)
        {
            if (string.IsNullOrEmpty(sourceId)) return 0;
            return _active.RemoveAll(effect => effect.SourceId == sourceId);
        }

        /// <summary>Removes all negative effects; buffs survive a cleanse.</summary>
        public int Cleanse()
        {
            return _active.RemoveAll(effect => IsNegative(effect.Kind));
        }

        public void Clear() => _active.Clear();

        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f) throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (deltaTime == 0f) return;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveStatusEffect effect = _active[i];
                effect.RemainingSeconds -= deltaTime;
                if (effect.RemainingSeconds <= 0f) _active.RemoveAt(i);
            }
        }

        public bool Has(StatusEffectKind kind)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Kind == kind) return true;
            }

            return false;
        }

        /// <summary>Strongest percentage magnitude of a kind, or 0 when absent.</summary>
        public float Strongest(StatusEffectKind kind)
        {
            float strongest = 0f;
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Kind == kind && _active[i].Magnitude > strongest)
                {
                    strongest = _active[i].Magnitude;
                }
            }

            return strongest;
        }

        /// <summary>Summed per-second magnitude of a rate effect (Burn/Regen).</summary>
        public float TotalRate(StatusEffectKind kind)
        {
            if (!StatusEffect.IsRate(kind)) return 0f;

            float total = 0f;
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Kind == kind) total += _active[i].Magnitude;
            }

            return total;
        }

        /// <summary>1 = normal speed, 0 = rooted/stunned. Slows and haste combine additively.</summary>
        public float MovementMultiplier
        {
            get
            {
                if (!CanMove) return 0f;
                float multiplier = 1f - Strongest(StatusEffectKind.Slow) + Strongest(StatusEffectKind.Haste);
                return Math.Clamp(multiplier, 0.1f, 2f);
            }
        }

        /// <summary>1 = normal damage taken. Fortify reduces; Weaken increases.</summary>
        public float IncomingDamageMultiplier
        {
            get
            {
                float multiplier = 1f + Strongest(StatusEffectKind.Weaken) - Strongest(StatusEffectKind.Fortify);
                return Math.Clamp(multiplier, 0.1f, 2f);
            }
        }

        /// <summary>1 = normal healing. HealBlock reduces it; 0 = no healing.</summary>
        public float HealingMultiplier
        {
            get
            {
                float multiplier = 1f - Strongest(StatusEffectKind.HealBlock);
                return Math.Clamp(multiplier, 0f, 1f);
            }
        }

        public bool CanMove => !Has(StatusEffectKind.Stun) && !Has(StatusEffectKind.Root);
        public bool CanAct => !Has(StatusEffectKind.Stun) && !Has(StatusEffectKind.Silence);
        public bool IsStunned => Has(StatusEffectKind.Stun);
        public bool IsBlinded => Has(StatusEffectKind.Blind);

        public static bool IsNegative(StatusEffectKind kind)
        {
            return kind == StatusEffectKind.Slow
                || kind == StatusEffectKind.Stun
                || kind == StatusEffectKind.Silence
                || kind == StatusEffectKind.Root
                || kind == StatusEffectKind.Burn
                || kind == StatusEffectKind.Weaken
                || kind == StatusEffectKind.HealBlock
                || kind == StatusEffectKind.Blind;
        }

        private void ApplyRate(in StatusEffect effect)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                ActiveStatusEffect existing = _active[i];
                if (existing.Kind != effect.Kind || existing.SourceId != effect.SourceId) continue;

                existing.Magnitude = effect.Magnitude;
                existing.RemainingSeconds = effect.DurationSeconds;
                return;
            }

            if (_active.Count >= MaxStackedRateEffects)
            {
                // Drop the shortest remaining rate effect to keep the set bounded.
                int shortestIndex = -1;
                float shortest = float.MaxValue;
                for (int i = 0; i < _active.Count; i++)
                {
                    if (!StatusEffect.IsRate(_active[i].Kind)) continue;
                    if (_active[i].RemainingSeconds < shortest)
                    {
                        shortest = _active[i].RemainingSeconds;
                        shortestIndex = i;
                    }
                }

                if (shortestIndex >= 0 && shortest <= effect.DurationSeconds)
                {
                    _active.RemoveAt(shortestIndex);
                }
                else
                {
                    return;
                }
            }

            _active.Add(new ActiveStatusEffect(effect));
        }
    }
}
