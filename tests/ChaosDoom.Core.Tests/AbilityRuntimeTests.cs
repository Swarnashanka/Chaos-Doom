using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Simulation;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Tests;

public sealed class AbilityRuntimeTests
{
    [Fact]
    public void DamageAbility_AppliesDamageOncePerCooldown()
    {
        var sim = new MatchSimulation(seed: 11);
        AbilitySpec spec = DamageSpec(damage: 40f, cooldown: 5f);
        var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ability1: spec));
        var victim = Add(sim, 2, TdmMatch.TeamB, new Vec3(0f, 0f, 5f));

        InputCommand cast = new(caster.Id, 0f, 0f, 0f, 0f, ability1: true);
        InputCommand idle = InputCommand.Idle(victim.Id);

        sim.Tick(new[] { cast, idle });
        Assert.Equal(160f, victim.Health.CurrentHealth, 3);
        Assert.False(caster.Abilities.Ability1!.IsReady);

        sim.Tick(new[] { cast, idle });
        Assert.Equal(160f, victim.Health.CurrentHealth, 3);

        while (!caster.Abilities.Ability1!.IsReady) sim.Tick(new[] { idle, idle });

        sim.Tick(new[] { cast, idle });
        Assert.Equal(120f, victim.Health.CurrentHealth, 3);
    }

    [Fact]
    public void HealAbility_CapsAtMaxHealth()
    {
        var sim = new MatchSimulation(seed: 11);
        AbilitySpec heal = HealSpec(amount: 100f);
        var healer = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ability1: heal));
        var ally = Add(sim, 2, TdmMatch.TeamA, new Vec3(0f, 0f, 4f));
        ally.ApplyDamage(50f);

        sim.Tick(new[]
        {
            new InputCommand(healer.Id, 0f, 0f, 0f, 0f, ability1: true),
            InputCommand.Idle(ally.Id)
        });

        Assert.Equal(200f, ally.Health.CurrentHealth, 3);
    }

    [Fact]
    public void ShieldAbility_AddsShieldUpToCap()
    {
        var sim = new MatchSimulation(seed: 11);
        AbilitySpec shield = ShieldSpec(amount: 60f);
        var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ability1: shield));
        var ally = Add(sim, 2, TdmMatch.TeamA, new Vec3(0f, 0f, 4f), maxShield: 50f);

        sim.Tick(new[]
        {
            new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true),
            InputCommand.Idle(ally.Id)
        });

        Assert.Equal(50f, ally.Health.CurrentShield, 3);
    }

    [Fact]
    public void Overshield_AbsorbsDamageBeforeHealth()
    {
        var sim = new MatchSimulation(seed: 11);
        var combatant = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero);

        combatant.AddShield(100f);
        Assert.Equal(100f, combatant.Overshield, 3);
        Assert.Equal(100f, combatant.TotalShield, 3);

        combatant.ApplyDamage(60f);
        Assert.Equal(40f, combatant.Overshield, 3);
        Assert.Equal(200f, combatant.Health.CurrentHealth, 3);

        combatant.ApplyDamage(60f);
        Assert.Equal(0f, combatant.Overshield, 3);
        Assert.Equal(180f, combatant.Health.CurrentHealth, 3);
    }

    [Fact]
    public void Overshield_ClearsOnRespawn()
    {
        var sim = new MatchSimulation(seed: 11);
        var combatant = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero);

        combatant.AddShield(80f);
        combatant.Respawn(Vec3.Zero);

        Assert.Equal(0f, combatant.Overshield, 3);
        Assert.Equal(0f, combatant.TotalShield, 3);
    }

    [Fact]
    public void Overshield_IsCappedAndExpires()
    {
        var sim = new MatchSimulation(seed: 11);
        var combatant = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero);

        combatant.AddShield(1000f, durationSeconds: 1f);
        Assert.Equal(CombatantState.MaxOvershield, combatant.Overshield, 3);

        combatant.Tick(1.1f, InputCommand.Idle(combatant.Id));
        Assert.Equal(0f, combatant.Overshield, 3);
    }

    [Fact]
    public void Zone_PulsesDamageAndExpires()
    {
        var sim = new MatchSimulation(seed: 11);
        AbilitySpec zone = ZoneSpec(
            AbilityEffect.Damage(10f, AbilityEffectTarget.AreaEnemies),
            durationSeconds: 2f);
        var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ability1: zone));
        var victim = Add(sim, 2, TdmMatch.TeamB, new Vec3(0f, 0f, 1f));

        sim.Tick(new[] { new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true) });

        Assert.Single(sim.Zones);
        Assert.Equal(zone.Id, sim.Zones[0].SourceAbilityId);
        Assert.Equal(190f, victim.Health.CurrentHealth, 3);

        for (int i = 0; i < 30; i++) sim.Tick(Array.Empty<InputCommand>());
        Assert.Equal(180f, victim.Health.CurrentHealth, 3);

        for (int i = 0; i < 30; i++) sim.Tick(Array.Empty<InputCommand>());
        Assert.Empty(sim.Zones);
        Assert.Equal(180f, victim.Health.CurrentHealth, 3);
    }

    [Fact]
    public void Zone_HealsAlliesInsideRadius()
    {
        var sim = new MatchSimulation(seed: 11);
        AbilitySpec zone = ZoneSpec(
            AbilityEffect.Heal(10f, AbilityEffectTarget.AreaAllies),
            durationSeconds: 2f);
        var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ability1: zone));
        var ally = Add(sim, 2, TdmMatch.TeamA, new Vec3(0f, 0f, 2f));
        ally.ApplyDamage(50f);

        sim.Tick(new[] { new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true) });
        Assert.Equal(160f, ally.Health.CurrentHealth, 3);

        for (int i = 0; i < 30; i++) sim.Tick(Array.Empty<InputCommand>());
        Assert.Equal(170f, ally.Health.CurrentHealth, 3);
    }

    [Fact]
    public void Zone_DoesNotAffectTargetsOutsideRadius()
    {
        var sim = new MatchSimulation(seed: 11);
        AbilitySpec zone = ZoneSpec(
            AbilityEffect.Damage(10f, AbilityEffectTarget.AreaEnemies),
            durationSeconds: 2f,
            radius: 2f);
        var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ability1: zone));
        var far = Add(sim, 2, TdmMatch.TeamB, new Vec3(0f, 0f, 8f));

        sim.Tick(new[] { new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true) });
        Assert.Equal(200f, far.Health.CurrentHealth, 3);
    }

    [Fact]
    public void HealBlock_PreventsHealing()
    {
        var sim = new MatchSimulation(seed: 11);
        var combatant = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero);
        combatant.ApplyDamage(100f);

        combatant.ApplyEffect(new StatusEffect(StatusEffectKind.HealBlock, 1f, 3f, "ability.nix"));
        Assert.Equal(0f, combatant.Heal(50f), 3);
        Assert.Equal(100f, combatant.Health.CurrentHealth, 3);

        combatant.CleanseStatuses();
        combatant.ApplyEffect(new StatusEffect(StatusEffectKind.HealBlock, 0.5f, 3f, "ability.lumen"));
        Assert.Equal(20f, combatant.Heal(40f), 3);
        Assert.Equal(120f, combatant.Health.CurrentHealth, 3);
    }

    [Fact]
    public void Zone_IsDeterministicInStateHash()
    {
        Assert.Equal(RunZoneCast(), RunZoneCast());

        static uint RunZoneCast()
        {
            var sim = new MatchSimulation(seed: 77);
            AbilitySpec zone = ZoneSpec(
                AbilityEffect.Damage(7f, AbilityEffectTarget.AreaEnemies),
                durationSeconds: 3f);
            var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ability1: zone));
            Add(sim, 2, TdmMatch.TeamB, new Vec3(0f, 0f, 1f));
            sim.Tick(new[] { new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true) });
            return sim.StateHash();
        }
    }

    [Fact]
    public void CleanseAbility_RemovesSlow()
    {
        var sim = new MatchSimulation(seed: 11);
        AbilitySpec cleanse = new(
            "ability.test.cleanse",
            "Cleanse",
            AbilitySlot.Ability1,
            AbilityCastType.Instant,
            cooldownSeconds: 6f,
            range: 0.5f,
            AbilityTargetType.Self,
            new[] { AbilityEffect.Cleanse() });

        var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ability1: cleanse));
        caster.ApplyEffect(new StatusEffect(StatusEffectKind.Slow, 0.5f, 5f));
        caster.ApplyEffect(new StatusEffect(StatusEffectKind.Burn, 8f, 5f, "hazard.fire"));
        caster.ApplyEffect(new StatusEffect(StatusEffectKind.Haste, 0.2f, 5f));

        sim.Tick(new[] { new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true) });

        Assert.False(caster.Statuses.Has(StatusEffectKind.Slow));
        Assert.False(caster.Statuses.Has(StatusEffectKind.Burn));
        Assert.True(caster.Statuses.Has(StatusEffectKind.Haste));
    }

    [Fact]
    public void ApplyStatusAbility_DebuffsEnemyMovement()
    {
        var sim = new MatchSimulation(seed: 11);
        AbilitySpec slow = new(
            "ability.test.slow",
            "Slow",
            AbilitySlot.Ability1,
            AbilityCastType.Instant,
            cooldownSeconds: 8f,
            range: 12f,
            AbilityTargetType.Enemy,
            new[] { AbilityEffect.ApplyStatus(StatusEffectKind.Slow, 0.5f, 3f) });

        var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ability1: slow));
        var victim = Add(sim, 2, TdmMatch.TeamB, new Vec3(0f, 0f, 6f));

        sim.Tick(new[]
        {
            new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true),
            InputCommand.Idle(victim.Id)
        });

        Assert.True(victim.Statuses.Has(StatusEffectKind.Slow));
        Assert.Equal(0.5f, victim.Statuses.MovementMultiplier, 3);
    }

    [Fact]
    public void DashAbility_MovesCasterForward()
    {
        var sim = new MatchSimulation(seed: 11);
        AbilitySpec dash = new(
            "ability.test.dash",
            "Dash",
            AbilitySlot.Ability1,
            AbilityCastType.Instant,
            cooldownSeconds: 7f,
            range: 0.5f,
            AbilityTargetType.Self,
            new[] { AbilityEffect.Dash(5f) });

        var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ability1: dash));

        sim.Tick(new[] { new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true) });

        Assert.Equal(5f, caster.Position.Z, 2);
        Assert.Equal(0f, caster.Position.Y, 3);
    }

    [Fact]
    public void KnockbackAbility_PushesTargetAway()
    {
        var sim = new MatchSimulation(seed: 11);
        AbilitySpec bash = new(
            "ability.test.bash",
            "Bash",
            AbilitySlot.Ability1,
            AbilityCastType.Cone,
            cooldownSeconds: 8f,
            range: 4f,
            AbilityTargetType.Enemy,
            new[] { AbilityEffect.Knockback(3f) });

        var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ability1: bash));
        var victim = Add(sim, 2, TdmMatch.TeamB, new Vec3(0f, 0f, 3f));

        sim.Tick(new[]
        {
            new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true),
            InputCommand.Idle(victim.Id)
        });

        Assert.Equal(6f, victim.Position.Z, 2);
    }

    [Fact]
    public void Ultimate_RequiresChargeAndConsumesIt()
    {
        var sim = new MatchSimulation(seed: 11);
        AbilitySpec ultimate = new(
            "ability.test.ultimate",
            "Ultimate",
            AbilitySlot.Ultimate,
            AbilityCastType.Instant,
            cooldownSeconds: 20f,
            range: 15f,
            AbilityTargetType.Enemy,
            new[] { AbilityEffect.Damage(60f) },
            ultimateCost: 100f);

        var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ultimate: ultimate));
        var victim = Add(sim, 2, TdmMatch.TeamB, new Vec3(0f, 0f, 8f));

        InputCommand cast = new(caster.Id, 0f, 0f, 0f, 0f, ultimate: true);
        InputCommand idle = InputCommand.Idle(victim.Id);

        sim.Tick(new[] { cast, idle });
        Assert.Equal(200f, victim.Health.CurrentHealth, 3);
        Assert.Equal(0f, caster.UltimateCharge, 3);

        caster.AddUltimateCharge(100f);
        Assert.True(caster.UltimateReady);

        sim.Tick(new[] { cast, idle });
        Assert.Equal(140f, victim.Health.CurrentHealth, 3);
        Assert.False(caster.UltimateReady);
        Assert.True(caster.UltimateCharge < 100f);
    }

    [Fact]
    public void Silence_BlocksCasting()
    {
        var sim = new MatchSimulation(seed: 11);
        AbilitySpec damage = DamageSpec(damage: 40f);
        var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ability1: damage));
        var victim = Add(sim, 2, TdmMatch.TeamB, new Vec3(0f, 0f, 5f));
        caster.ApplyEffect(new StatusEffect(StatusEffectKind.Silence, 0f, 5f));

        sim.Tick(new[]
        {
            new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true),
            InputCommand.Idle(victim.Id)
        });

        Assert.Equal(200f, victim.Health.CurrentHealth, 3);
        Assert.True(caster.Abilities.Ability1!.IsReady);
    }

    [Fact]
    public void OutOfRange_BlocksCasting()
    {
        var sim = new MatchSimulation(seed: 11);
        AbilitySpec damage = DamageSpec(damage: 40f, range: 10f);
        var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ability1: damage));
        var victim = Add(sim, 2, TdmMatch.TeamB, new Vec3(0f, 0f, 20f));

        sim.Tick(new[]
        {
            new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true),
            InputCommand.Idle(victim.Id)
        });

        Assert.Equal(200f, victim.Health.CurrentHealth, 3);
        Assert.True(caster.Abilities.Ability1!.IsReady);
    }

    [Fact]
    public void AbilityKill_AwardsScoreAndDeath()
    {
        var sim = new MatchSimulation(seed: 11, scoreLimit: 30);
        AbilitySpec nuke = DamageSpec(damage: 999f);
        var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ability1: nuke));
        var victim = Add(sim, 2, TdmMatch.TeamB, new Vec3(0f, 0f, 5f));

        bool killed = false;
        sim.Killed += _ => killed = true;

        sim.Tick(new[]
        {
            new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true),
            InputCommand.Idle(victim.Id)
        });

        Assert.True(killed);
        Assert.False(victim.IsAlive);
        Assert.Equal(1, caster.Kills);
        Assert.Equal(1, victim.Deaths);
        Assert.Equal(1, sim.Match.TeamAScore);
    }

    [Fact]
    public void AreaDamage_HitsEnemiesInsideRadiusOnly()
    {
        var sim = new MatchSimulation(seed: 11);
        AbilitySpec nova = new(
            "ability.test.nova",
            "Nova",
            AbilitySlot.Ability1,
            AbilityCastType.Instant,
            cooldownSeconds: 12f,
            range: 0.5f,
            AbilityTargetType.Self,
            new[] { AbilityEffect.Damage(25f, AbilityEffectTarget.AreaEnemies) },
            radius: 10f);

        var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ability1: nova));
        var nearEnemy = Add(sim, 2, TdmMatch.TeamB, new Vec3(0f, 0f, 3f));
        var farEnemy = Add(sim, 3, TdmMatch.TeamB, new Vec3(0f, 0f, 7f));
        var ally = Add(sim, 4, TdmMatch.TeamA, new Vec3(0f, 0f, 5f));

        sim.Tick(new[]
        {
            new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ability1: true),
            InputCommand.Idle(nearEnemy.Id),
            InputCommand.Idle(farEnemy.Id),
            InputCommand.Idle(ally.Id)
        });

        Assert.Equal(175f, nearEnemy.Health.CurrentHealth, 3);
        Assert.Equal(175f, farEnemy.Health.CurrentHealth, 3);
        Assert.Equal(200f, ally.Health.CurrentHealth, 3);
    }

    [Fact]
    public void AreaBuff_AppliesToSelfAndAlliesButNotEnemies()
    {
        var sim = new MatchSimulation(seed: 11);
        AbilitySpec holdTheLine = new(
            "ability.test.hold",
            "Hold the Line",
            AbilitySlot.Ultimate,
            AbilityCastType.Instant,
            cooldownSeconds: 20f,
            range: 0.5f,
            AbilityTargetType.Self,
            new[]
            {
                AbilityEffect.ApplyStatus(StatusEffectKind.Fortify, 0.4f, 6f, AbilityEffectTarget.Self),
                AbilityEffect.ApplyStatus(StatusEffectKind.Fortify, 0.2f, 6f, AbilityEffectTarget.AreaAllies)
            },
            radius: 7f,
            ultimateCost: 200f);

        var caster = Add(sim, 1, TdmMatch.TeamA, Vec3.Zero, new AbilityLoadout(ultimate: holdTheLine));
        var ally = Add(sim, 2, TdmMatch.TeamA, new Vec3(0f, 0f, 4f));
        var enemy = Add(sim, 3, TdmMatch.TeamB, new Vec3(0f, 0f, 5f));
        caster.AddUltimateCharge(200f);

        sim.Tick(new[]
        {
            new InputCommand(caster.Id, 0f, 0f, 0f, 0f, ultimate: true),
            InputCommand.Idle(ally.Id),
            InputCommand.Idle(enemy.Id)
        });

        Assert.Equal(0.6f, caster.Statuses.IncomingDamageMultiplier, 3);
        Assert.Equal(0.8f, ally.Statuses.IncomingDamageMultiplier, 3);
        Assert.Equal(1f, enemy.Statuses.IncomingDamageMultiplier, 3);
    }

    [Fact]
    public void SpecValidation_RejectsMalformedAbilities()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AbilitySpec(
            "ability.test.bad_ult",
            "Bad Ult",
            AbilitySlot.Ultimate,
            AbilityCastType.Instant,
            10f,
            5f,
            AbilityTargetType.Enemy,
            new[] { AbilityEffect.Damage(10f) }));

        Assert.Throws<ArgumentException>(() => new AbilitySpec(
            "ability.test.empty",
            "Empty",
            AbilitySlot.Ability1,
            AbilityCastType.Instant,
            10f,
            5f,
            AbilityTargetType.Self,
            Array.Empty<AbilityEffect>()));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new AbilityEffect(AbilityEffectKind.Damage, -1f));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AbilityEffect.ApplyStatus(StatusEffectKind.Slow, 0.5f, 0f));
    }

    [Fact]
    public void Loadout_TickRechargesAndResetRefills()
    {
        var loadout = new AbilityLoadout(
            ability1: DamageSpec(damage: 10f, cooldown: 4f),
            ability2: HealSpec(amount: 10f, cooldown: 6f),
            ultimate: new AbilitySpec(
                "ability.test.ult",
                "Ult",
                AbilitySlot.Ultimate,
                AbilityCastType.Instant,
                20f,
                5f,
                AbilityTargetType.Enemy,
                new[] { AbilityEffect.Damage(10f) },
                ultimateCost: 100f));

        Assert.True(loadout.Ability1!.TryUse());
        Assert.True(loadout.Ability2!.TryUse());
        Assert.True(loadout.Ultimate!.TryUse());

        loadout.Tick(4f);
        Assert.True(loadout.Ability1.IsReady);
        Assert.False(loadout.Ability2.IsReady);
        Assert.False(loadout.Ultimate.IsReady);

        loadout.Reset();
        Assert.True(loadout.Ability1.IsReady);
        Assert.True(loadout.Ability2.IsReady);
        Assert.True(loadout.Ultimate.IsReady);
    }

    private static CombatantState Add(
        MatchSimulation sim,
        int id,
        int team,
        Vec3 spawn,
        AbilityLoadout? abilities = null,
        float maxShield = 0f)
    {
        CombatantState combatant = TestCombatant.Create(
            id,
            team,
            spawn,
            abilities: abilities,
            maxShield: maxShield);
        sim.AddCombatant(combatant);
        return combatant;
    }

    private static AbilitySpec DamageSpec(float damage = 40f, float cooldown = 5f, float range = 10f)
    {
        return new AbilitySpec(
            "ability.test.damage",
            "Test Damage",
            AbilitySlot.Ability1,
            AbilityCastType.Instant,
            cooldown,
            range,
            AbilityTargetType.Enemy,
            new[] { AbilityEffect.Damage(damage) });
    }

    private static AbilitySpec ZoneSpec(
        AbilityEffect effect,
        float durationSeconds = 4f,
        float radius = 5f)
    {
        return new AbilitySpec(
            "ability.test.zone",
            "Test Zone",
            AbilitySlot.Ability1,
            AbilityCastType.GroundTarget,
            cooldownSeconds: 12f,
            range: 0f,
            AbilityTargetType.Area,
            new[] { effect },
            radius: radius,
            durationSeconds: durationSeconds,
            createsZone: true,
            zonePulseSeconds: 1f);
    }

    private static AbilitySpec HealSpec(float amount = 100f, float cooldown = 6f)
    {
        return new AbilitySpec(
            "ability.test.heal",
            "Test Heal",
            AbilitySlot.Ability1,
            AbilityCastType.AllyTarget,
            cooldown,
            range: 12f,
            AbilityTargetType.Ally,
            new[] { AbilityEffect.Heal(amount) });
    }

    private static AbilitySpec ShieldSpec(float amount = 60f)
    {
        return new AbilitySpec(
            "ability.test.shield",
            "Test Shield",
            AbilitySlot.Ability1,
            AbilityCastType.AllyTarget,
            cooldownSeconds: 10f,
            range: 12f,
            AbilityTargetType.Ally,
            new[] { AbilityEffect.Shield(amount) });
    }
}
