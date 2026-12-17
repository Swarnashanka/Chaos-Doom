#nullable enable
using System;
using System.Collections.Generic;
using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Content
{
    /// <summary>
    /// Machine-readable ability catalog. This is the engine-independent twin of
    /// the Unity <c>AbilityDefinition</c> assets and the source of truth for the
    /// 20 hero kits. Entries marked <see cref="AbilityDefinitionData.RuntimeReady"/>
    /// convert directly into an <see cref="AbilitySpec"/>; the rest document the
    /// intended design and the missing runtime system in <see cref="Notes"/>.
    /// </summary>
    public sealed class AbilityCatalogData
    {
        public int Version { get; set; }
        public List<AbilityDefinitionData> Abilities { get; set; } = new();

        public AbilityDefinitionData? Find(string id)
        {
            for (int i = 0; i < Abilities.Count; i++)
            {
                if (string.Equals(Abilities[i].Id, id, StringComparison.Ordinal)) return Abilities[i];
            }

            return null;
        }
    }

    public sealed class AbilityDefinitionData
    {
        public string Id { get; set; } = string.Empty;
        public string HeroId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Slot { get; set; } = string.Empty;
        public string CastType { get; set; } = string.Empty;
        public string TargetType { get; set; } = string.Empty;

        public float CooldownSeconds { get; set; }
        public float Range { get; set; }
        public float Radius { get; set; }
        public float DurationSeconds { get; set; }
        public float UltimateCost { get; set; }

        public int MaxCharges { get; set; } = 1;
        public bool RequiresLineOfSight { get; set; } = true;
        public bool RequiresAirborne { get; set; }

        /// <summary>True when the area effect persists as a pulsing ground zone.</summary>
        public bool CreatesZone { get; set; }

        /// <summary>Seconds between zone pulses (default 1 s).</summary>
        public float ZonePulseSeconds { get; set; } = 1f;

        /// <summary>True when the current server runtime can execute this entry as-is.</summary>
        public bool RuntimeReady { get; set; }

        /// <summary>Design intent or the runtime system still missing for this ability.</summary>
        public string Notes { get; set; } = string.Empty;

        public List<AbilityEffectData> Effects { get; set; } = new();

        public AbilitySpec ToSpec(bool allowApproximate = false)
        {
            if (!RuntimeReady && !allowApproximate)
            {
                throw new InvalidOperationException(
                    $"Ability '{Id}' is not runtime-ready. {Notes}".TrimEnd());
            }

            if (!Enum.TryParse(Slot, ignoreCase: true, out AbilitySlot slot))
            {
                throw new FormatException($"Ability '{Id}' has invalid slot '{Slot}'.");
            }

            if (!Enum.TryParse(CastType, ignoreCase: true, out AbilityCastType castType))
            {
                throw new FormatException($"Ability '{Id}' has invalid cast type '{CastType}'.");
            }

            if (!Enum.TryParse(TargetType, ignoreCase: true, out AbilityTargetType targetType))
            {
                throw new FormatException($"Ability '{Id}' has invalid target type '{TargetType}'.");
            }

            if (Effects.Count == 0)
            {
                throw new FormatException($"Ability '{Id}' has no effects.");
            }

            var effects = new AbilityEffect[Effects.Count];
            for (int i = 0; i < Effects.Count; i++)
            {
                effects[i] = Effects[i].ToEffect(Id);
            }

            return new AbilitySpec(
                Id,
                Name,
                slot,
                castType,
                CooldownSeconds,
                Range,
                targetType,
                effects,
                MaxCharges,
                Radius,
                DurationSeconds,
                UltimateCost,
                RequiresLineOfSight,
                RequiresAirborne,
                CreatesZone,
                ZonePulseSeconds);
        }

        public bool TryToSpec(out AbilitySpec? spec, out string? error)
            => TryToSpec(allowApproximate: false, out spec, out error);

        public bool TryToSpec(bool allowApproximate, out AbilitySpec? spec, out string? error)
        {
            try
            {
                spec = ToSpec(allowApproximate);
                error = null;
                return true;
            }
            catch (ArgumentException ex)
            {
                spec = null;
                error = ex.Message;
                return false;
            }
            catch (InvalidOperationException ex)
            {
                spec = null;
                error = ex.Message;
                return false;
            }
            catch (FormatException ex)
            {
                spec = null;
                error = ex.Message;
                return false;
            }
        }
    }

    public sealed class AbilityEffectData
    {
        public string Kind { get; set; } = string.Empty;
        public string Target { get; set; } = "Primary";
        public float Amount { get; set; }
        public float DurationSeconds { get; set; }
        public string Status { get; set; } = "Slow";

        public AbilityEffect ToEffect(string abilityId)
        {
            if (!Enum.TryParse(Kind, ignoreCase: true, out AbilityEffectKind kind))
            {
                throw new FormatException($"Ability '{abilityId}' has invalid effect kind '{Kind}'.");
            }

            if (!Enum.TryParse(Target, ignoreCase: true, out AbilityEffectTarget target))
            {
                throw new FormatException($"Ability '{abilityId}' has invalid effect target '{Target}'.");
            }

            StatusEffectKind status = StatusEffectKind.Slow;
            if (kind == AbilityEffectKind.ApplyStatus
                && !Enum.TryParse(Status, ignoreCase: true, out status))
            {
                throw new FormatException($"Ability '{abilityId}' has invalid status '{Status}'.");
            }

            return new AbilityEffect(kind, Amount, target, DurationSeconds, status);
        }
    }

    /// <summary>
    /// Builds a three-slot loadout for one hero from the catalog. Missing slots
    /// are allowed so a partial kit still runs.
    /// </summary>
    public static class AbilityCatalogLoader
    {
        public static AbilityLoadout BuildLoadout(AbilityCatalogData catalog, string heroId)
        {
            if (catalog is null) throw new ArgumentNullException(nameof(catalog));
            if (string.IsNullOrWhiteSpace(heroId)) throw new ArgumentException("hero ID is required", nameof(heroId));

            AbilitySpec? ability1 = null;
            AbilitySpec? ability2 = null;
            AbilitySpec? ultimate = null;

            for (int i = 0; i < catalog.Abilities.Count; i++)
            {
                AbilityDefinitionData entry = catalog.Abilities[i];
                if (!string.Equals(entry.HeroId, heroId, StringComparison.Ordinal)) continue;

                // Design-only entries still expose their documented approximation
                // so every hero has a complete three-slot kit in-game. The catalog
                // note records which system is not yet faithful.
                AbilitySpec spec = entry.ToSpec(allowApproximate: true);
                switch (spec.Slot)
                {
                    case AbilitySlot.Ability1:
                        ability1 = spec;
                        break;
                    case AbilitySlot.Ability2:
                        ability2 = spec;
                        break;
                    case AbilitySlot.Ultimate:
                        ultimate = spec;
                        break;
                }
            }

            return new AbilityLoadout(ability1, ability2, ultimate);
        }
    }
}
