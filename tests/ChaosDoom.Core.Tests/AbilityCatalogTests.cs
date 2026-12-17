using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Simulation;

namespace ChaosDoom.Core.Tests;

/// <summary>
/// Guards the 20-hero ability catalog: every hero has a complete three-slot kit,
/// every runtime-ready entry converts into a valid <see cref="AbilitySpec"/>, and
/// the whole runtime-ready set actually executes in the authoritative simulation.
/// </summary>
public sealed class AbilityCatalogTests
{
    private static readonly string[] MvpHeroes = { "hero.rook", "hero.kestrel", "hero.wisp", "hero.lumen" };

    [Fact]
    public void Catalog_HasTwentyHeroesWithThreeAbilitiesEach()
    {
        AbilityCatalogData catalog = LoadCatalog();

        Assert.Equal(60, catalog.Abilities.Count);
        Assert.Equal(20, catalog.Abilities.Select(a => a.HeroId).Distinct().Count());

        foreach (var group in catalog.Abilities.GroupBy(a => a.HeroId))
        {
            Assert.Equal(3, group.Count());
        }
    }

    [Fact]
    public void Catalog_HasExactlyOneOfEachSlotPerHero()
    {
        AbilityCatalogData catalog = LoadCatalog();

        foreach (var group in catalog.Abilities.GroupBy(a => a.HeroId))
        {
            var slots = group.Select(a => a.Slot).OrderBy(s => s).ToArray();
            Assert.Equal(new[] { "Ability1", "Ability2", "Ultimate" }, slots);
        }
    }

    [Fact]
    public void Catalog_IdsAreUniqueAndFollowConvention()
    {
        AbilityCatalogData catalog = LoadCatalog();

        Assert.Equal(60, catalog.Abilities.Select(a => a.Id).Distinct().Count());

        foreach (AbilityDefinitionData ability in catalog.Abilities)
        {
            Assert.StartsWith("ability.", ability.Id);
            string heroSlug = ability.HeroId.Replace("hero.", string.Empty);
            Assert.Contains($".{heroSlug}.", ability.Id);
        }
    }

    [Fact]
    public void Catalog_HeroIdsExistInHeroCatalog()
    {
        AbilityCatalogData catalog = LoadCatalog();
        HeroCatalog heroes = TestData.Load<HeroCatalog>("heroes.json");
        var heroIds = heroes.Heroes.Select(h => h.Id).ToHashSet();

        foreach (AbilityDefinitionData ability in catalog.Abilities)
        {
            Assert.Contains(ability.HeroId, heroIds);
        }
    }

    [Fact]
    public void RuntimeReadyAbilities_ConvertToValidSpecs()
    {
        AbilityCatalogData catalog = LoadCatalog();
        var ready = catalog.Abilities.Where(a => a.RuntimeReady).ToList();

        Assert.NotEmpty(ready);

        foreach (AbilityDefinitionData ability in ready)
        {
            Assert.True(ability.TryToSpec(out AbilitySpec? spec, out string? error),
                $"{ability.Id}: {error}");
            Assert.NotNull(spec);
            Assert.Equal(ability.Id, spec!.Id);
            Assert.True(spec.CooldownSeconds > 0f, $"{ability.Id} needs a positive cooldown");

            if (spec.Slot == AbilitySlot.Ultimate)
            {
                Assert.True(spec.UltimateCost > 0f, $"{ability.Id} needs an ultimate cost");
            }
            else
            {
                Assert.Equal(0f, spec.UltimateCost);
            }

            Assert.NotEmpty(spec.Effects);
        }
    }

    [Fact]
    public void NonRuntimeReadyAbilities_ExplainTheMissingSystem()
    {
        AbilityCatalogData catalog = LoadCatalog();

        foreach (AbilityDefinitionData ability in catalog.Abilities.Where(a => !a.RuntimeReady))
        {
            Assert.False(string.IsNullOrWhiteSpace(ability.Notes),
                $"{ability.Id} is not runtime-ready but has no notes");
            Assert.False(ability.TryToSpec(out _, out _),
                $"{ability.Id} should not silently convert while marked not runtime-ready");
        }
    }

    [Fact]
    public void MvpHeroes_HaveCompleteRuntimeKits()
    {
        AbilityCatalogData catalog = LoadCatalog();

        foreach (string heroId in MvpHeroes)
        {
            var kit = catalog.Abilities.Where(a => a.HeroId == heroId).ToList();
            Assert.Equal(3, kit.Count);

            AbilityLoadout loadout = AbilityCatalogLoader.BuildLoadout(catalog, heroId);
            Assert.NotNull(loadout.Ability1);
            Assert.NotNull(loadout.Ability2);
            Assert.NotNull(loadout.Ultimate);
        }
    }

    [Fact]
    public void EffectValues_AreValid()
    {
        AbilityCatalogData catalog = LoadCatalog();

        foreach (AbilityDefinitionData ability in catalog.Abilities)
        {
            Assert.NotEmpty(ability.Effects);

            foreach (AbilityEffectData effect in ability.Effects)
            {
                Assert.True(Enum.TryParse<AbilityEffectKind>(effect.Kind, true, out var kind),
                    $"{ability.Id} has unknown effect kind '{effect.Kind}'");
                Assert.True(Enum.TryParse<AbilityEffectTarget>(effect.Target, true, out _),
                    $"{ability.Id} has unknown effect target '{effect.Target}'");

                if (kind is AbilityEffectKind.Damage or AbilityEffectKind.Heal or AbilityEffectKind.Shield)
                {
                    Assert.True(effect.Amount > 0f, $"{ability.Id} {kind} must be positive");
                }

                if (kind == AbilityEffectKind.ApplyStatus)
                {
                    Assert.True(effect.DurationSeconds > 0f, $"{ability.Id} status needs a duration");
                    Assert.True(Enum.TryParse<ChaosDoom.Core.Status.StatusEffectKind>(effect.Status, true, out var status),
                        $"{ability.Id} has unknown status '{effect.Status}'");

                    if (ChaosDoom.Core.Status.StatusEffect.IsPercentage(status))
                    {
                        Assert.InRange(effect.Amount, 0f, 1f);
                    }
                }
            }
        }
    }

    [Fact]
    public void RuntimeReadyAbilities_ExecuteInSimulation()
    {
        AbilityCatalogData catalog = LoadCatalog();
        var ready = catalog.Abilities.Where(a => a.RuntimeReady).ToList();

        foreach (AbilityDefinitionData ability in ready)
        {
            Assert.True(ability.TryToSpec(out AbilitySpec? spec, out string? error), $"{ability.Id}: {error}");
            CastOnce(spec!);
        }
    }

    [Fact]
    public void AllAbilities_CastInSimulation_IncludingApproximations()
    {
        AbilityCatalogData catalog = LoadCatalog();

        foreach (AbilityDefinitionData ability in catalog.Abilities)
        {
            AbilitySpec spec = ability.ToSpec(allowApproximate: true);
            CastOnce(spec);
        }
    }

    [Fact]
    public void ArrowStorm_IsATenPulseZone()
    {
        AbilityCatalogData catalog = LoadCatalog();
        AbilityDefinitionData arrow = catalog.Find("ability.mara.arrow_storm")!;

        Assert.True(arrow.CreatesZone);
        Assert.Equal(8f, arrow.DurationSeconds, 3);
        Assert.Equal(0.8f, arrow.ZonePulseSeconds, 3);

        AbilityEffectData damage = arrow.Effects.Single(effect => effect.Kind == "Damage");
        Assert.Equal(30f, damage.Amount, 3);

        int pulses = (int)MathF.Round(arrow.DurationSeconds / arrow.ZonePulseSeconds);
        Assert.Equal(10, pulses);
    }

    private static void CastOnce(AbilitySpec spec)
    {
        var simulation = new MatchSimulation(seed: 41);
        var caster = new CombatantState(
            1,
            TdmMatch.TeamA,
            "hero.test.caster",
            "Caster",
            HeroRole.Fighter,
            maxHealth: 300f,
            baseSpeed: 6.5f,
            weapon: TestWeapon.Create(),
            spawnPoint: Vec3.Zero,
            abilities: LoadoutFor(spec));

        CombatantState enemy = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 1f));
        CombatantState ally = TestCombatant.Create(3, TdmMatch.TeamA, new Vec3(0f, 0f, 1f));

        simulation.AddCombatant(caster);
        simulation.AddCombatant(enemy);
        simulation.AddCombatant(ally);

        if (spec.IsUltimate) caster.AddUltimateCharge(caster.UltimateCost);

        if (spec.RequiresAirborne)
        {
            var thrust = new[] { new InputCommand(caster.Id, 0f, 0f, 0f, 0f, jetpack: true) };
            for (int tick = 0; tick < 10; tick++) simulation.Tick(thrust);
            Assert.False(caster.IsGrounded, $"{spec.Id} needs an airborne caster");
        }

        int casts = 0;
        simulation.AbilityCast += _ => casts++;

        InputCommand input = spec.Slot switch
        {
            AbilitySlot.Ability1 => new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true),
            AbilitySlot.Ability2 => new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability2: true),
            _ => new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ultimate: true)
        };

        simulation.Tick(new[] { input });

        Assert.Equal(1, casts);
        AbilityState? state = caster.Abilities.Get(spec.Slot);
        Assert.NotNull(state);
        Assert.Equal(0, state!.Charges);
    }

    private static AbilityLoadout LoadoutFor(AbilitySpec spec)
    {
        return spec.Slot switch
        {
            AbilitySlot.Ability1 => new AbilityLoadout(ability1: spec),
            AbilitySlot.Ability2 => new AbilityLoadout(ability2: spec),
            _ => new AbilityLoadout(ultimate: spec)
        };
    }

    private static AbilityCatalogData LoadCatalog() => TestData.Load<AbilityCatalogData>("abilities.json");
}
