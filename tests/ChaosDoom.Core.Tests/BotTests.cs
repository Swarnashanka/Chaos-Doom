using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Simulation;

namespace ChaosDoom.Core.Tests;

public sealed class BotTests
{
    [Fact]
    public void BotProfiles_TiersAreDistinctAndDifficultyScaleNarrows()
    {
        BotProfile easy = BotProfile.For(BotDifficulty.Easy);
        BotProfile normal = BotProfile.For(BotDifficulty.Normal);
        BotProfile hard = BotProfile.For(BotDifficulty.Hard);

        Assert.Equal(BotDifficulty.Easy, easy.Difficulty);
        Assert.Equal(BotDifficulty.Normal, normal.Difficulty);
        Assert.Equal(BotDifficulty.Hard, hard.Difficulty);

        Assert.True(easy.AimWobbleDegrees > normal.AimWobbleDegrees);
        Assert.True(normal.AimWobbleDegrees > hard.AimWobbleDegrees);
        Assert.True(easy.PreferredRangeFactor > normal.PreferredRangeFactor);
        Assert.True(normal.PreferredRangeFactor > hard.PreferredRangeFactor);
        Assert.True(easy.MoveScale < normal.MoveScale);
        Assert.True(normal.MoveScale <= hard.MoveScale);
        Assert.True(easy.StrafeScale < normal.StrafeScale);
        Assert.True(normal.StrafeScale <= hard.StrafeScale);

        Assert.True(easy.Ability1PeriodTicks > normal.Ability1PeriodTicks);
        Assert.True(normal.Ability1PeriodTicks > hard.Ability1PeriodTicks);
        Assert.True(easy.Ability2PeriodTicks > normal.Ability2PeriodTicks);
        Assert.True(normal.Ability2PeriodTicks > hard.Ability2PeriodTicks);
        Assert.True(easy.UltimatePeriodTicks > normal.UltimatePeriodTicks);
        Assert.True(normal.UltimatePeriodTicks > hard.UltimatePeriodTicks);

        Assert.True(easy.AbilityRange <= normal.AbilityRange);
        Assert.True(normal.AbilityRange <= hard.AbilityRange);
        Assert.True(easy.PickupRange <= normal.PickupRange);
        Assert.True(normal.PickupRange <= hard.PickupRange);

        Assert.Equal("EASY", easy.DisplayName);
        Assert.Equal("NORMAL", normal.DisplayName);
        Assert.Equal("HARD", hard.DisplayName);
        Assert.False(string.IsNullOrWhiteSpace(easy.Describe));
        Assert.False(string.IsNullOrWhiteSpace(normal.Describe));
        Assert.False(string.IsNullOrWhiteSpace(hard.Describe));
    }

    [Fact]
    public void BotDifficulty_ParseAndClampAreBounded()
    {
        Assert.True(BotProfile.TryParseId(0, out BotDifficulty parsedEasy));
        Assert.Equal(BotDifficulty.Easy, parsedEasy);
        Assert.True(BotProfile.TryParseId(1, out BotDifficulty parsedNormal));
        Assert.Equal(BotDifficulty.Normal, parsedNormal);
        Assert.True(BotProfile.TryParseId(2, out BotDifficulty parsedHard));
        Assert.Equal(BotDifficulty.Hard, parsedHard);

        Assert.False(BotProfile.TryParseId(-1, out BotDifficulty invalidLow));
        Assert.Equal(BotDifficulty.Normal, invalidLow);
        Assert.False(BotProfile.TryParseId(3, out BotDifficulty invalidHigh));
        Assert.Equal(BotDifficulty.Normal, invalidHigh);

        Assert.Equal(BotDifficulty.Easy, BotProfile.Clamp(-7));
        Assert.Equal(BotDifficulty.Normal, BotProfile.Clamp(1));
        Assert.Equal(BotDifficulty.Hard, BotProfile.Clamp(99));
    }

    [Fact]
    public void Decide_IsDeterministicForIdenticalState()
    {
        MatchSimulation sim = CreateDuel(out CombatantState hero, out _);

        InputCommand first = SimpleBot.Decide(sim, hero, tick: 37, BotDifficulty.Normal);
        InputCommand second = SimpleBot.Decide(sim, hero, tick: 37, BotDifficulty.Normal);

        AssertSameInput(first, second);

        uint hashA = RunShortBotMatch(seed: 11, ticks: 240, BotDifficulty.Normal);
        uint hashB = RunShortBotMatch(seed: 11, ticks: 240, BotDifficulty.Normal);
        Assert.Equal(hashA, hashB);

        uint hashC = RunShortBotMatch(seed: 12, ticks: 240, BotDifficulty.Normal);
        Assert.NotEqual(hashA, hashC);
    }

    [Fact]
    public void Decide_DifficultyChangesAimBehavior()
    {
        var sim = new MatchSimulation(seed: 3);
        var plain = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, weapon: TestWeapon.Create());
        sim.AddCombatant(plain);
        sim.AddCombatant(TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 10f)));

        InputCommand easy = SimpleBot.Decide(sim, plain, tick: 10, BotDifficulty.Easy);
        InputCommand normal = SimpleBot.Decide(sim, plain, tick: 10, BotDifficulty.Normal);
        InputCommand hard = SimpleBot.Decide(sim, plain, tick: 10, BotDifficulty.Hard);

        Assert.NotEqual(easy.YawDegrees, normal.YawDegrees);
        Assert.NotEqual(normal.YawDegrees, hard.YawDegrees);
        Assert.True(MathF.Abs(easy.YawDegrees - hard.YawDegrees) > 1f,
            $"easy yaw {easy.YawDegrees}, hard yaw {hard.YawDegrees}");
        Assert.InRange(easy.YawDegrees, 0f, 360f);
        Assert.InRange(hard.YawDegrees, 0f, 360f);
    }

    [Fact]
    public void Decide_MirroredTeamsProduceReflectedInputs()
    {
        var simA = new MatchSimulation(seed: 5);
        CombatantState a = TestCombatant.Create(0, TdmMatch.TeamA, new Vec3(-5f, 0f, 0f));
        CombatantState b = TestCombatant.Create(100, TdmMatch.TeamB, new Vec3(5f, 0f, 0f));
        simA.AddCombatant(a);
        simA.AddCombatant(b);

        var simB = new MatchSimulation(seed: 5);
        CombatantState aMirror = TestCombatant.Create(0, TdmMatch.TeamA, new Vec3(-5f, 0f, 0f));
        CombatantState bMirror = TestCombatant.Create(100, TdmMatch.TeamB, new Vec3(5f, 0f, 0f));
        simB.AddCombatant(aMirror);
        simB.AddCombatant(bMirror);

        InputCommand teamA = SimpleBot.Decide(simA, a, tick: 10, BotDifficulty.Normal);
        InputCommand teamB = SimpleBot.Decide(simB, b, tick: 10, BotDifficulty.Normal);

        Assert.Equal(teamA.MoveZ, teamB.MoveZ, 4);
        Assert.Equal(teamA.MoveX, -teamB.MoveX, 4);
        Assert.Equal(teamA.PitchDegrees, teamB.PitchDegrees, 4);
        Assert.Equal(InputCommand.NormalizeYaw(-teamA.YawDegrees), teamB.YawDegrees, 3);
    }

    [Fact]
    public void Decide_OnlyFiresInsideWeaponRangeAndRespectsProtection()
    {
        var sim = new MatchSimulation(seed: 17);
        CombatantState shooter = TestCombatant.Create(
            1,
            TdmMatch.TeamA,
            Vec3.Zero,
            weapon: TestWeapon.Create(rangeOptimal: 18f, rangeMax: 30f));
        CombatantState target = TestCombatant.Create(
            2,
            TdmMatch.TeamB,
            new Vec3(0f, 0f, 40f));
        sim.AddCombatant(shooter);
        sim.AddCombatant(target);

        for (int tick = 0; tick < 180; tick++)
        {
            InputCommand far = SimpleBot.Decide(sim, shooter, tick, BotDifficulty.Normal);
            Assert.False(far.Fire, $"fired out of range at tick {tick}");
            Assert.False(far.Grenade, $"threw grenade out of range at tick {tick}");
        }

        target.Respawn(new Vec3(0f, 0f, 10f), protectionSeconds: 5f);
        Assert.True(target.IsProtected);
        for (int tick = 0; tick < 180; tick++)
        {
            InputCommand protectedInput = SimpleBot.Decide(sim, shooter, tick, BotDifficulty.Normal);
            Assert.False(protectedInput.Fire, $"fired at protected target at tick {tick}");
        }

        target.Respawn(new Vec3(0f, 0f, 10f), protectionSeconds: 0f);
        bool fired = false;
        for (int tick = 0; tick < 180; tick++)
        {
            if (SimpleBot.Decide(sim, shooter, tick, BotDifficulty.Normal).Fire)
            {
                fired = true;
                break;
            }
        }

        Assert.True(fired, "bot never fired in range");
    }

    [Fact]
    public void Decide_UsesAbilitiesOnlyAtReachableRange()
    {
        AbilityLoadout rookKit = RookKit();
        var sim = new MatchSimulation(seed: 19);
        CombatantState rook = TestCombatant.Create(
            1,
            TdmMatch.TeamA,
            Vec3.Zero,
            abilities: rookKit);
        CombatantState enemy = TestCombatant.Create(
            2,
            TdmMatch.TeamB,
            new Vec3(0f, 0f, 10f));
        sim.AddCombatant(rook);
        sim.AddCombatant(enemy);

        // Bulwark Bash is a 4.5 m area around Rook: it should not be requested
        // while the enemy is 10 m away.
        for (int tick = 0; tick < 90; tick++)
        {
            InputCommand far = SimpleBot.Decide(sim, rook, tick, BotDifficulty.Normal);
            Assert.False(far.Ability1, $"offensive area ability requested at 10 m (tick {tick})");
        }

        enemy.Respawn(new Vec3(0f, 0f, 4f), protectionSeconds: 0f);
        bool usedAbility1 = false;
        bool usedAbility2 = false;
        rook.AddUltimateCharge(1000f);
        bool usedUltimate = false;
        for (int tick = 0; tick < 200; tick++)
        {
            InputCommand near = SimpleBot.Decide(sim, rook, tick, BotDifficulty.Normal);
            usedAbility1 |= near.Ability1;
            usedAbility2 |= near.Ability2;
            usedUltimate |= near.Ultimate;
        }

        Assert.True(usedAbility1, "bot never requested Rook's Bulwark Bash in range");
        Assert.True(usedAbility2, "bot never requested Rook's Deploy Cover in range");
        Assert.True(usedUltimate, "bot never requested charged ultimate in range");

        // Enemy-targeted abilities also respect the spec's own reach.
        var bolt = new AbilitySpec(
            "ability.test.bolt",
            "Test Bolt",
            AbilitySlot.Ability1,
            AbilityCastType.Instant,
            5f,
            6f,
            AbilityTargetType.Enemy,
            new[] { AbilityEffect.Damage(10f) });
        var sim2 = new MatchSimulation(seed: 23);
        CombatantState caster = TestCombatant.Create(
            1,
            TdmMatch.TeamA,
            Vec3.Zero,
            abilities: new AbilityLoadout(ability1: bolt));
        CombatantState outOfReach = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 9f));
        sim2.AddCombatant(caster);
        sim2.AddCombatant(outOfReach);

        for (int tick = 0; tick < 60; tick++)
        {
            Assert.False(SimpleBot.Decide(sim2, caster, tick, BotDifficulty.Normal).Ability1);
        }

        outOfReach.Respawn(new Vec3(0f, 0f, 4f), protectionSeconds: 0f);
        bool usedBolt = false;
        for (int tick = 0; tick < 60; tick++)
        {
            usedBolt |= SimpleBot.Decide(sim2, caster, tick, BotDifficulty.Normal).Ability1;
        }

        Assert.True(usedBolt, "enemy-targeted ability was never requested in range");
    }

    [Fact]
    public void Decide_SteersToWantedPickupWhileAimingAtEnemy()
    {
        var sim = new MatchSimulation(seed: 29);
        CombatantState hurt = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
        CombatantState enemy = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 15f));
        sim.AddCombatant(hurt);
        sim.AddCombatant(enemy);
        hurt.ApplyDamage(140f);
        Assert.Equal(60f, hurt.Health.CurrentHealth, 3);

        PickupState health = sim.AddPickup(PickupKind.Health, new Vec3(3f, 0f, 0f), lockSeconds: 0f);
        Assert.True(health.CanCollect);

        InputCommand first = SimpleBot.Decide(sim, hurt, tick: 0, BotDifficulty.Normal);
        Assert.True(first.MoveX > 0.7f, $"expected rightward pickup steering, got x={first.MoveX}");
        Assert.InRange(first.MoveZ, -0.25f, 0.25f);
        Assert.InRange(first.YawDegrees, 0f, 10f);

        for (int tick = 0; tick < 120 && !sim.IsOver; tick++)
        {
            InputCommand botInput = SimpleBot.Decide(sim, hurt, tick, BotDifficulty.Normal);
            sim.Tick(new[]
            {
                botInput,
                InputCommand.Idle(enemy.Id, enemy.YawDegrees)
            });
        }

        Assert.False(health.IsAvailable, "bot never collected the nearby health pickup");
        Assert.True(hurt.Health.CurrentHealth > 60f, $"health did not increase: {hurt.Health.CurrentHealth}");
    }

    [Fact]
    public void Decide_NavigatesAroundObstacleWithoutSticking()
    {
        var world = new WorldGrid(-20f, -20f, 0.5f, 80, 80);
        world.AddSolidBox(-0.6f, -4f, 0.6f, 4f, 0f, 3f);

        var sim = new MatchSimulation(seed: 31) { World = world };
        CombatantState runner = TestCombatant.Create(
            1,
            TdmMatch.TeamA,
            new Vec3(-6f, 0f, 0f),
            weapon: TestWeapon.Create(rangeOptimal: 8f, rangeMax: 45f));
        CombatantState target = TestCombatant.Create(
            2,
            TdmMatch.TeamB,
            new Vec3(6f, 0f, 0f));
        sim.AddCombatant(runner);
        sim.AddCombatant(target);
        target.Respawn(new Vec3(6f, 0f, 0f), protectionSeconds: 100f);

        float maxX = float.NegativeInfinity;
        for (int tick = 0; tick < 600 && !sim.IsOver; tick++)
        {
            InputCommand botInput = SimpleBot.Decide(sim, runner, tick, BotDifficulty.Normal);
            sim.Tick(new[]
            {
                botInput,
                InputCommand.Idle(target.Id, target.YawDegrees)
            });

            AssertFinite(runner.Position, "runner position");
            AssertFinite(runner.Velocity, "runner velocity");
            maxX = MathF.Max(maxX, runner.Position.X);
            if (target.IsProtected) target.Respawn(new Vec3(6f, 0f, 0f), protectionSeconds: 100f);
        }

        Assert.True(runner.IsAlive);
        Assert.True(maxX > 1.5f, $"bot never got around the wall (max x={maxX:0.00})");
    }

    [Fact]
    public void BotMatch_CompletesOnCatalogRosterWithoutNaN()
    {
        MatchSimulation sim = CreateCatalogMatch(seed: 7);
        const int safetyTicks = (int)(370f * MatchSimulation.TickRate);

        while (!sim.IsOver && sim.TickCount < safetyTicks)
        {
            var inputs = new InputCommand[sim.Combatants.Count];
            for (int i = 0; i < inputs.Length; i++)
            {
                inputs[i] = SimpleBot.Decide(sim, sim.Combatants[i], sim.TickCount, BotDifficulty.Normal);
            }

            sim.Tick(inputs);

            for (int i = 0; i < sim.Combatants.Count; i++)
            {
                CombatantState combatant = sim.Combatants[i];
                AssertFinite(combatant.Position, $"combatant {combatant.Id} position");
                AssertFinite(combatant.Velocity, $"combatant {combatant.Id} velocity");
                Assert.True(float.IsFinite(combatant.Health.CurrentHealth));
                Assert.True(combatant.Health.CurrentHealth >= 0f);
            }
        }

        Assert.True(sim.IsOver, $"match did not finish within {safetyTicks} ticks");
        Assert.True(sim.Match.TeamAScore >= 30 || sim.Match.TeamBScore >= 30,
            $"score limit not reached before the clock: {sim.Match.TeamAScore}-{sim.Match.TeamBScore}");
        Assert.True(sim.ElapsedSeconds <= 370f);
    }

    private static AbilityLoadout RookKit()
    {
        AbilityCatalogData catalog = TestData.Load<AbilityCatalogData>("abilities.json");
        return AbilityCatalogLoader.BuildLoadout(catalog, "hero.rook");
    }

    private static MatchSimulation CreateDuel(out CombatantState hero, out CombatantState enemy)
    {
        var sim = new MatchSimulation(seed: 7);
        hero = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero, abilities: RookKit());
        enemy = TestCombatant.Create(2, TdmMatch.TeamB, new Vec3(0f, 0f, 8f));
        sim.AddCombatant(hero);
        sim.AddCombatant(enemy);
        return sim;
    }

    private static uint RunShortBotMatch(int seed, int ticks, BotDifficulty difficulty)
    {
        MatchSimulation sim = CreateCatalogMatch(seed);
        for (int tick = 0; tick < ticks && !sim.IsOver; tick++)
        {
            var inputs = new InputCommand[sim.Combatants.Count];
            for (int i = 0; i < inputs.Length; i++)
            {
                inputs[i] = SimpleBot.Decide(sim, sim.Combatants[i], sim.TickCount, difficulty);
            }

            sim.Tick(inputs);
        }

        return sim.StateHash();
    }

    private static MatchSimulation CreateCatalogMatch(int seed)
    {
        HeroCatalogData heroes = TestData.Load<HeroCatalogData>("heroes.json");
        WeaponCatalogData weapons = TestData.Load<WeaponCatalogData>("weapons.json");
        AbilityCatalogData abilities = TestData.Load<AbilityCatalogData>("abilities.json");

        var sim = new MatchSimulation(
            seed: seed,
            scoreLimit: 30,
            durationSeconds: 360f,
            suddenDeathSeconds: 90f,
            hitConeDegrees: 2.5f,
            headshotChance: 0.10f);

        string[] heroIds = { "hero.rook", "hero.kestrel", "hero.wisp", "hero.lumen" };
        for (int team = 0; team < 2; team++)
        {
            float spawnX = team == TdmMatch.TeamA ? -18f : 18f;
            for (int i = 0; i < heroIds.Length; i++)
            {
                HeroEntryData hero = heroes.Find(heroIds[i])
                                     ?? throw new InvalidOperationException($"Missing hero {heroIds[i]}");
                sim.AddCombatant(HeroLoadoutFactory.CreateCombatant(
                    hero,
                    id: team * 100 + i,
                    team: team,
                    spawnPoint: new Vec3(spawnX, 0f, (i - 1.5f) * 6f),
                    weapons: weapons,
                    abilities: abilities,
                    rosterIndex: i));
            }
        }

        sim.AddPickup(PickupKind.Health, new Vec3(-9.8f, 0f, 9.8f));
        sim.AddPickup(PickupKind.Health, new Vec3(9.8f, 0f, -9.8f));
        sim.AddPickup(PickupKind.Ammo, new Vec3(-9.8f, 0f, -9.8f));
        sim.AddPickup(PickupKind.Ammo, new Vec3(9.8f, 0f, 9.8f));
        return sim;
    }

    private static void AssertSameInput(InputCommand expected, InputCommand actual)
    {
        Assert.Equal(expected.CombatantId, actual.CombatantId);
        Assert.Equal(expected.MoveX, actual.MoveX, 5);
        Assert.Equal(expected.MoveZ, actual.MoveZ, 5);
        Assert.Equal(expected.YawDegrees, actual.YawDegrees, 4);
        Assert.Equal(expected.PitchDegrees, actual.PitchDegrees, 4);
        Assert.Equal(expected.Jump, actual.Jump);
        Assert.Equal(expected.Jetpack, actual.Jetpack);
        Assert.Equal(expected.Fire, actual.Fire);
        Assert.Equal(expected.Reload, actual.Reload);
        Assert.Equal(expected.Ability1, actual.Ability1);
        Assert.Equal(expected.Ability2, actual.Ability2);
        Assert.Equal(expected.Ultimate, actual.Ultimate);
        Assert.Equal(expected.Melee, actual.Melee);
        Assert.Equal(expected.Swap, actual.Swap);
        Assert.Equal(expected.AirSlam, actual.AirSlam);
        Assert.Equal(expected.Grenade, actual.Grenade);
    }

    private static void AssertFinite(Vec3 value, string label)
    {
        Assert.True(float.IsFinite(value.X), $"{label} X is not finite: {value.X}");
        Assert.True(float.IsFinite(value.Y), $"{label} Y is not finite: {value.Y}");
        Assert.True(float.IsFinite(value.Z), $"{label} Z is not finite: {value.Z}");
    }
}
