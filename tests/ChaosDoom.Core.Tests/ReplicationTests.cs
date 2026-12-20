using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Replication;
using ChaosDoom.Core.Simulation;
using ChaosDoom.Core.Status;

namespace ChaosDoom.Core.Tests;

public sealed class ReplicationTests
{
    [Fact]
    public void Capture_ReflectsSimulationState()
    {
        MatchSimulation sim = CreateSimulation(seed: 7);
        RunTicks(sim, 60);

        MatchSnapshot snapshot = SnapshotCapture.From(sim);

        Assert.Equal(sim.TickCount, snapshot.Tick);
        Assert.Equal(sim.Match.TeamAScore, snapshot.TeamAScore);
        Assert.Equal(sim.Match.TeamBScore, snapshot.TeamBScore);
        Assert.Equal(sim.Combatants.Count, snapshot.Combatants.Count);

        for (int i = 0; i < sim.Combatants.Count; i++)
        {
            CombatantState combatant = sim.Combatants[i];
            CombatantSnapshot captured = snapshot.Find(combatant.Id)!;
            Assert.Equal(combatant.Id, captured.Id);
            Assert.Equal(combatant.Team, captured.Team);
            Assert.Equal(combatant.Position.X, captured.Position.X, 3);
            Assert.Equal(combatant.Health.CurrentHealth, captured.Health, 3);
            Assert.Equal(combatant.Weapon.Ammo, captured.Ammo);
        }
    }

    [Fact]
    public void Codec_RoundTrip_ReproducesWireBytes()
    {
        MatchSimulation sim = CreateSimulation(seed: 11);
        RunTicks(sim, 75);

        MatchSnapshot snapshot = SnapshotCapture.From(sim);
        byte[] encoded = SnapshotCodec.Encode(snapshot);
        MatchSnapshot decoded = SnapshotCodec.Decode(encoded);

        Assert.Equal(snapshot.Tick, decoded.Tick);
        Assert.Equal(snapshot.TeamAScore, decoded.TeamAScore);
        Assert.Equal(snapshot.TeamBScore, decoded.TeamBScore);
        Assert.Equal(snapshot.Combatants.Count, decoded.Combatants.Count);

        for (int i = 0; i < snapshot.Combatants.Count; i++)
        {
            CombatantSnapshot expected = snapshot.Combatants[i];
            CombatantSnapshot actual = decoded.Find(expected.Id)!;

            Assert.InRange(MathF.Abs(expected.Position.X - actual.Position.X), 0f, 0.005f);
            Assert.InRange(MathF.Abs(expected.Position.Y - actual.Position.Y), 0f, 0.005f);
            Assert.InRange(MathF.Abs(expected.Position.Z - actual.Position.Z), 0f, 0.005f);
            Assert.InRange(MathF.Abs(expected.Health - actual.Health), 0f, 0.125f);
            Assert.InRange(MathF.Abs(expected.YawDegrees - actual.YawDegrees), 0f, 360f / 256f);
            Assert.Equal(expected.Ammo, actual.Ammo);
            Assert.Equal(expected.Kills, actual.Kills);
            Assert.Equal(expected.IsAlive, actual.IsAlive);
        }

        // Quantization is idempotent: decoding then re-encoding must be stable.
        Assert.Equal(encoded, SnapshotCodec.Encode(decoded));
    }

    [Fact]
    public void Codec_RoundTripsStatusesAndAbilities()
    {
        var spec = new AbilitySpec(
            "ability.test.codec",
            "Codec Test",
            AbilitySlot.Ability1,
            AbilityCastType.Instant,
            cooldownSeconds: 6f,
            range: 10f,
            AbilityTargetType.Enemy,
            new[] { AbilityEffect.Damage(25f) },
            maxCharges: 2);

        MatchSimulation sim = new(seed: 3);
        var combatant = TestCombatant.Create(
            1,
            TdmMatch.TeamA,
            Vec3.Zero,
            abilities: new AbilityLoadout(ability1: spec));
        sim.AddCombatant(combatant);

        // AddCombatant performs a respawn, which clears statuses, so apply them
        // after the combatant is registered.
        combatant.ApplyEffect(new StatusEffect(StatusEffectKind.Slow, 0.4f, 2.5f, "hero.test1"));
        combatant.ApplyEffect(new StatusEffect(StatusEffectKind.Burn, 3f, 4f, "hero.test2"));

        MatchSnapshot decoded = SnapshotCodec.Decode(SnapshotCodec.Encode(SnapshotCapture.From(sim)));
        CombatantSnapshot captured = decoded.Find(1)!;

        Assert.Equal(2, captured.Statuses.Count);
        Assert.Equal(StatusEffectKind.Slow, captured.Statuses[0].Kind);
        Assert.Equal(0.4f, captured.Statuses[0].Magnitude, 3);
        Assert.Equal("hero.test1", captured.Statuses[0].SourceId);
        Assert.Equal(StatusEffectKind.Burn, captured.Statuses[1].Kind);

        Assert.Single(captured.Abilities);
        Assert.Equal(AbilitySlot.Ability1, captured.Abilities[0].Slot);
        Assert.Equal(2, captured.Abilities[0].Charges);
    }

    [Fact]
    public void Codec_RejectsCorruptedChecksum()
    {
        MatchSimulation sim = CreateSimulation(seed: 5);
        RunTicks(sim, 30);
        byte[] encoded = SnapshotCodec.Encode(SnapshotCapture.From(sim));

        encoded[encoded.Length / 2] ^= 0xFF;

        Assert.Throws<FormatException>(() => SnapshotCodec.Decode(encoded));
    }

    [Fact]
    public void Codec_RejectsUnknownVersion()
    {
        MatchSimulation sim = CreateSimulation(seed: 5);
        byte[] encoded = SnapshotCodec.Encode(SnapshotCapture.From(sim));
        encoded[0] = 99;

        Assert.Throws<FormatException>(() => SnapshotCodec.Decode(encoded));
    }

    [Fact]
    public void Delta_IdenticalSnapshots_ProducesNoChanges()
    {
        MatchSimulation sim = CreateSimulation(seed: 2);
        RunTicks(sim, 40);
        MatchSnapshot snapshot = SnapshotCapture.From(sim);

        MatchSnapshotDelta delta = SnapshotDelta.Compute(snapshot, snapshot);

        Assert.Empty(delta.Changes);
        MatchSnapshot applied = SnapshotDelta.Apply(snapshot, SnapshotDelta.Decode(SnapshotDelta.Encode(delta)));
        Assert.Equal(SnapshotCodec.Encode(snapshot), SnapshotCodec.Encode(applied));
    }

    [Fact]
    public void Delta_RebuildsCurrentSnapshotExactly()
    {
        MatchSimulation sim = CreateSimulation(seed: 9);
        RunTicks(sim, 45);
        MatchSnapshot baseline = SnapshotCapture.From(sim);

        RunTicks(sim, 45);
        MatchSnapshot current = SnapshotCapture.From(sim);

        MatchSnapshotDelta delta = SnapshotDelta.Compute(baseline, current);
        Assert.NotEmpty(delta.Changes);

        byte[] encoded = SnapshotDelta.Encode(delta);
        MatchSnapshotDelta decoded = SnapshotDelta.Decode(encoded);
        MatchSnapshot rebuilt = SnapshotDelta.Apply(baseline, decoded);

        // Applying the delta must reproduce the keyframe byte-for-byte, not just
        // approximately: this is the contract the client reconciliation relies on.
        Assert.Equal(SnapshotCodec.Encode(current), SnapshotCodec.Encode(rebuilt));
    }

    [Fact]
    public void Delta_IsSmallerThanKeyframeForSmallChanges()
    {
        MatchSimulation sim = new(seed: 4);
        sim.AddCombatant(TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero));

        MatchSnapshot baseline = SnapshotCapture.From(sim);
        sim.Tick(new[] { InputCommand.Idle(1) });
        MatchSnapshot current = SnapshotCapture.From(sim);

        byte[] keyframe = SnapshotCodec.Encode(current);
        byte[] delta = SnapshotDelta.Encode(SnapshotDelta.Compute(baseline, current));

        Assert.True(delta.Length < keyframe.Length,
            $"Expected delta ({delta.Length} bytes) to be smaller than keyframe ({keyframe.Length} bytes).");
    }

    [Fact]
    public void Delta_ThrowsWhenBaselineTickDoesNotMatch()
    {
        MatchSimulation sim = CreateSimulation(seed: 6);
        RunTicks(sim, 20);
        MatchSnapshot baseline = SnapshotCapture.From(sim);
        RunTicks(sim, 10);
        MatchSnapshot current = SnapshotCapture.From(sim);

        MatchSnapshotDelta delta = SnapshotDelta.Compute(baseline, current);
        MatchSnapshot wrongBaseline = baseline.Clone();
        wrongBaseline.Tick -= 1;

        Assert.Throws<InvalidOperationException>(() => SnapshotDelta.Apply(wrongBaseline, delta));
    }

    [Fact]
    public void Delta_RemovesCombatantsMissingFromCurrentSnapshot()
    {
        MatchSimulation sim = CreateSimulation(seed: 8);
        RunTicks(sim, 15);
        MatchSnapshot baseline = SnapshotCapture.From(sim);

        MatchSnapshot current = baseline.Clone();
        current.Tick++;
        current.Combatants.RemoveAll(c => c.Id == 4);

        MatchSnapshotDelta delta = SnapshotDelta.Compute(baseline, current);
        MatchSnapshot rebuilt = SnapshotDelta.Apply(baseline, SnapshotDelta.Decode(SnapshotDelta.Encode(delta)));

        Assert.Null(rebuilt.Find(4));
        Assert.Equal(3, rebuilt.Combatants.Count);
    }

    [Fact]
    public void Capture_IncludesActiveZones()
    {
        var sim = new MatchSimulation(seed: 21);
        sim.AddCombatant(TestCombatant.Create(
            1,
            TdmMatch.TeamA,
            Vec3.Zero,
            abilities: new AbilityLoadout(ability1: CreateZoneSpec())));

        sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, ability1: true) });
        ZoneState authoritative = Assert.Single(sim.Zones);

        MatchSnapshot snapshot = SnapshotCapture.From(sim);
        ZoneSnapshot captured = Assert.Single(snapshot.Zones);

        Assert.Equal(authoritative.Id, captured.Id);
        Assert.Equal(authoritative.OwnerId, captured.OwnerId);
        Assert.Equal(authoritative.Team, captured.Team);
        Assert.Equal(authoritative.SourceAbilityId, captured.SourceAbilityId);
        Assert.Equal(authoritative.Radius, captured.Radius, 3);
        Assert.Equal(authoritative.Effects.Count, captured.Effects.Count);
    }

    [Fact]
    public void Codec_RoundTripsZones()
    {
        var sim = new MatchSimulation(seed: 22);
        sim.AddCombatant(TestCombatant.Create(
            1,
            TdmMatch.TeamA,
            Vec3.Zero,
            abilities: new AbilityLoadout(ability1: CreateZoneSpec())));
        sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, ability1: true) });

        MatchSnapshot snapshot = SnapshotCapture.From(sim);
        byte[] encoded = SnapshotCodec.Encode(snapshot);
        MatchSnapshot decoded = SnapshotCodec.Decode(encoded);

        ZoneSnapshot expected = Assert.Single(snapshot.Zones);
        ZoneSnapshot actual = Assert.Single(decoded.Zones);

        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.OwnerId, actual.OwnerId);
        Assert.Equal(expected.Team, actual.Team);
        Assert.Equal(expected.SourceAbilityId, actual.SourceAbilityId);
        Assert.InRange(MathF.Abs(expected.Center.X - actual.Center.X), 0f, 0.01f);
        Assert.InRange(MathF.Abs(expected.Center.Z - actual.Center.Z), 0f, 0.01f);
        Assert.InRange(MathF.Abs(expected.Radius - actual.Radius), 0f, 0.01f);
        Assert.InRange(MathF.Abs(expected.RemainingSeconds - actual.RemainingSeconds), 0f, 0.1f);
        Assert.Equal(expected.PulseCount, actual.PulseCount);
        Assert.Equal(expected.Effects.Count, actual.Effects.Count);

        for (int i = 0; i < expected.Effects.Count; i++)
        {
            Assert.Equal(expected.Effects[i].Kind, actual.Effects[i].Kind);
            Assert.Equal(expected.Effects[i].Target, actual.Effects[i].Target);
            Assert.Equal(expected.Effects[i].StatusKind, actual.Effects[i].StatusKind);
            Assert.InRange(MathF.Abs(expected.Effects[i].Amount - actual.Effects[i].Amount), 0f, 0.001f);
        }

        Assert.Equal(encoded, SnapshotCodec.Encode(decoded));
    }

    [Fact]
    public void Delta_CarriesZoneSpawnAndExpiry()
    {
        var sim = new MatchSimulation(seed: 23);
        sim.AddCombatant(TestCombatant.Create(
            1,
            TdmMatch.TeamA,
            Vec3.Zero,
            abilities: new AbilityLoadout(ability1: CreateZoneSpec(durationSeconds: 1f))));
        sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, ability1: true) });

        MatchSnapshot baseline = SnapshotCapture.From(sim);
        Assert.Single(baseline.Zones);

        for (int i = 0; i < 40; i++) sim.Tick(Array.Empty<InputCommand>());
        MatchSnapshot current = SnapshotCapture.From(sim);
        Assert.Empty(current.Zones);

        MatchSnapshotDelta delta = SnapshotDelta.Compute(baseline, current);
        Assert.True(delta.ZonesChanged);
        Assert.Empty(delta.Zones);

        MatchSnapshot rebuilt = SnapshotDelta.Apply(
            baseline,
            SnapshotDelta.Decode(SnapshotDelta.Encode(delta)));

        Assert.Empty(rebuilt.Zones);
        Assert.Equal(SnapshotCodec.Encode(current), SnapshotCodec.Encode(rebuilt));
    }

    [Fact]
    public void Delta_SkipsZonesWhenUnchanged()
    {
        var sim = new MatchSimulation(seed: 24);
        sim.AddCombatant(TestCombatant.Create(
            1,
            TdmMatch.TeamA,
            Vec3.Zero,
            abilities: new AbilityLoadout(ability1: CreateZoneSpec())));
        sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, ability1: true) });

        MatchSnapshot baseline = SnapshotCapture.From(sim);
        MatchSnapshot current = baseline.Clone();
        current.Tick++;

        MatchSnapshotDelta delta = SnapshotDelta.Compute(baseline, current);

        Assert.False(delta.ZonesChanged);
        Assert.Empty(delta.Zones);

        MatchSnapshot rebuilt = SnapshotDelta.Apply(
            baseline,
            SnapshotDelta.Decode(SnapshotDelta.Encode(delta)));

        Assert.Single(rebuilt.Zones);
        Assert.Equal(SnapshotCodec.Encode(current), SnapshotCodec.Encode(rebuilt));
    }

    [Fact]
    public void Snapshot_CarriesWeaponSwapAndMeleeState()
    {
        MatchSimulation sim = CreateSimulation(seed: 27);
        CombatantState actor = sim.Combatants[0];

        // Swap to the M1 Tap, wait out the raise, fire once, then throw a punch.
        sim.Tick(new[] { new InputCommand(actor.Id, 0f, 0f, actor.YawDegrees, 0f, swap: true) });
        for (int i = 0; i < 16; i++) sim.Tick(Array.Empty<InputCommand>());
        sim.Tick(new[]
        {
            new InputCommand(actor.Id, 0f, 0f, actor.YawDegrees, 0f, fire: true, melee: true)
        });

        MatchSnapshot snapshot = SnapshotCapture.From(sim);
        CombatantSnapshot captured = snapshot.Find(actor.Id)!;
        Assert.Equal(WeaponSlot.Sidearm, captured.ActiveWeaponSlot);
        Assert.Equal(WeaponDefaults.M1TapId, captured.ActiveWeaponId);
        Assert.Equal(actor.Sidearm.Ammo, captured.Ammo);
        Assert.InRange(MathF.Abs(actor.MeleeCooldownRemaining - captured.MeleeCooldownRemaining), 0f, 0.04f);
        Assert.Equal(actor.MeleeAttackCount, captured.MeleeAttackCount);
        Assert.Equal(1, captured.MeleeAttackCount);

        MatchSnapshot decoded = SnapshotCodec.Decode(SnapshotCodec.Encode(snapshot));
        CombatantSnapshot roundTripped = decoded.Find(actor.Id)!;
        Assert.Equal(WeaponSlot.Sidearm, roundTripped.ActiveWeaponSlot);
        Assert.Equal(WeaponDefaults.M1TapId, roundTripped.ActiveWeaponId);
        Assert.Equal(captured.Ammo, roundTripped.Ammo);
        Assert.Equal(captured.MeleeAttackCount, roundTripped.MeleeAttackCount);
    }

    [Fact]
    public void Delta_CarriesWeaponSwapAndMeleeChangesExactly()
    {
        MatchSimulation sim = CreateSimulation(seed: 28);
        CombatantState actor = sim.Combatants[0];

        // Swap tick flags Weapon + Swap.
        MatchSnapshot baseline = SnapshotCapture.From(sim);
        sim.Tick(new[] { new InputCommand(actor.Id, 0f, 0f, actor.YawDegrees, 0f, swap: true) });
        MatchSnapshot afterSwap = SnapshotCapture.From(sim);

        MatchSnapshotDelta swapDelta = SnapshotDelta.Compute(baseline, afterSwap);
        CombatantDelta swapChange = swapDelta.Changes.Single(c => c.Id == actor.Id);
        Assert.True((swapChange.Changed & SnapshotField.Weapon) != 0);
        Assert.True((swapChange.Changed & SnapshotField.Swap) != 0);

        MatchSnapshot swapRebuilt = SnapshotDelta.Apply(baseline, SnapshotDelta.Decode(SnapshotDelta.Encode(swapDelta)));
        Assert.Equal(SnapshotCodec.Encode(afterSwap), SnapshotCodec.Encode(swapRebuilt));

        // Once the raise finishes, a punch flags the Melee group.
        for (int i = 0; i < 16; i++) sim.Tick(Array.Empty<InputCommand>());
        MatchSnapshot meleeBaseline = SnapshotCapture.From(sim);
        sim.Tick(new[] { new InputCommand(actor.Id, 0f, 0f, actor.YawDegrees, 0f, melee: true) });
        MatchSnapshot afterMelee = SnapshotCapture.From(sim);

        MatchSnapshotDelta meleeDelta = SnapshotDelta.Compute(meleeBaseline, afterMelee);
        CombatantDelta meleeChange = meleeDelta.Changes.Single(c => c.Id == actor.Id);
        Assert.True((meleeChange.Changed & SnapshotField.Melee) != 0);

        MatchSnapshot meleeRebuilt = SnapshotDelta.Apply(meleeBaseline, SnapshotDelta.Decode(SnapshotDelta.Encode(meleeDelta)));
        Assert.Equal(SnapshotCodec.Encode(afterMelee), SnapshotCodec.Encode(meleeRebuilt));
    }

    [Fact]
    public void InputLog_RoundTripsAndReplaysDeterministically()
    {
        MatchSimulation original = CreateSimulation(seed: 13);
        var recorder = new MatchRecorder(original);
        RunTicks(original, 150, recorder);

        byte[] encoded = recorder.Log.Encode();
        InputLog decoded = InputLog.Decode(encoded);

        Assert.Equal(150, decoded.Frames.Count);
        Assert.Equal(original.Seed, decoded.Seed);
        Assert.Equal(recorder.Log.Frames[0].Inputs[0].MoveX, decoded.Frames[0].Inputs[0].MoveX);

        MatchSimulation replay = CreateSimulation(seed: 13);
        uint replayedHash = ReplayRunner.Run(replay, decoded);

        Assert.Equal(original.StateHash(), replayedHash);
        Assert.Equal(original.TickCount, replay.TickCount);
    }

    [Fact]
    public void InputLog_DetectsTamperedInput()
    {
        MatchSimulation original = CreateSimulation(seed: 17);
        var recorder = new MatchRecorder(original);
        RunTicks(original, 60, recorder);

        InputLog tampered = InputLog.Decode(recorder.Log.Encode());
        ReplayFrame frame = tampered.Frames[40];
        InputCommand originalInput = frame.Inputs[0];
        frame.Inputs[0] = new InputCommand(
            originalInput.CombatantId,
            0f,
            -originalInput.MoveZ,
            originalInput.YawDegrees,
            originalInput.PitchDegrees,
            jump: originalInput.Jump,
            jetpack: originalInput.Jetpack,
            fire: originalInput.Fire,
            reload: originalInput.Reload,
            ability1: originalInput.Ability1,
            ability2: originalInput.Ability2,
            ultimate: originalInput.Ultimate);

        MatchSimulation replay = CreateSimulation(seed: 17);
        Assert.Throws<ReplayDivergenceException>(() => ReplayRunner.Run(replay, tampered));
    }

    private static AbilitySpec CreateZoneSpec(float durationSeconds = 2f)
    {
        return new AbilitySpec(
            "ability.test.replicated_zone",
            "Replicated Zone",
            AbilitySlot.Ability1,
            AbilityCastType.GroundTarget,
            cooldownSeconds: 10f,
            range: 0f,
            AbilityTargetType.Area,
            new[]
            {
                AbilityEffect.Damage(12f, AbilityEffectTarget.AreaEnemies),
                AbilityEffect.ApplyStatus(
                    StatusEffectKind.Slow,
                    0.3f,
                    2f,
                    AbilityEffectTarget.AreaEnemies)
            },
            radius: 4f,
            durationSeconds: durationSeconds,
            createsZone: true,
            zonePulseSeconds: 0.5f);
    }

    private static MatchSimulation CreateSimulation(int seed)
    {
        var sim = new MatchSimulation(seed, scoreLimit: 30, hitConeDegrees: 3f, headshotChance: 0.1f);

        for (int id = 1; id <= 4; id++)
        {
            bool teamA = id <= 2;
            Vec3 spawn = teamA
                ? new Vec3(-12f, 0f, (id - 1) * 5f)
                : new Vec3(12f, 0f, (id - 3) * 5f);
            sim.AddCombatant(TestCombatant.Create(
                id,
                teamA ? TdmMatch.TeamA : TdmMatch.TeamB,
                spawn));
        }

        return sim;
    }

    private static void RunTicks(MatchSimulation sim, int ticks, MatchRecorder? recorder = null)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            InputCommand[] inputs = CreateInputs(sim.TickCount);
            if (recorder is null) sim.Tick(inputs);
            else recorder.Tick(inputs);
        }
    }

    private static InputCommand[] CreateInputs(int tick)
    {
        var inputs = new InputCommand[4];
        for (int i = 0; i < inputs.Length; i++)
        {
            bool teamA = i < 2;
            inputs[i] = new InputCommand(
                i + 1,
                MathF.Sin((tick + i * 9) * 0.07f),
                teamA ? 1f : -1f,
                InputCommand.NormalizeYaw(tick * 6f + i * 90f),
                0f,
                fire: (tick + i) % 3 == 0);
        }

        return inputs;
    }
}
