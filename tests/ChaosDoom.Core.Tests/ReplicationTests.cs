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
    public void Snapshot_CarriesVelocityAndJetpackThrustDelay()
    {
        var sim = new MatchSimulation(seed: 63, scoreLimit: 30);
        CombatantState combatant = TestCombatant.Create(
            1,
            TdmMatch.TeamA,
            new Vec3(0f, 0f, 0f),
            speed: 6.5f);
        sim.AddCombatant(combatant);

        sim.Tick(new[]
        {
            new InputCommand(1, 0f, 1f, 0f, 0f, jump: true, jetpack: true)
        });
        for (int i = 0; i < 4; i++)
        {
            sim.Tick(new[] { new InputCommand(1, 0.5f, 0f, 90f, 0f, jetpack: true) });
        }

        MatchSnapshot before = SnapshotCapture.From(sim);
        CombatantSnapshot beforeCombatant = before.Find(1)!;
        Assert.Equal(combatant.Velocity.X, beforeCombatant.Velocity.X, 3);
        Assert.Equal(combatant.Velocity.Y, beforeCombatant.Velocity.Y, 3);
        Assert.Equal(combatant.Velocity.Z, beforeCombatant.Velocity.Z, 3);
        Assert.Equal(combatant.Jetpack.SecondsSinceThrust, beforeCombatant.JetpackSecondsSinceThrust, 3);

        // Releasing thrust while airborne leaves velocity non-zero, fuel below
        // full, and a growing regen delay that prediction must reproduce.
        for (int i = 0; i < 3; i++)
        {
            sim.Tick(new[] { new InputCommand(1, 0.5f, 0f, 90f, 0f) });
        }

        MatchSnapshot current = SnapshotCapture.From(sim);
        CombatantSnapshot captured = current.Find(1)!;
        Assert.True(captured.Velocity.SqrMagnitude > 0.01f);
        Assert.Equal(combatant.Velocity.X, captured.Velocity.X, 3);
        Assert.Equal(combatant.Velocity.Y, captured.Velocity.Y, 3);
        Assert.Equal(combatant.Velocity.Z, captured.Velocity.Z, 3);
        Assert.Equal(0.1f, captured.JetpackSecondsSinceThrust, 2);
        Assert.Equal(combatant.Jetpack.NormalizedFuel, captured.JetpackNormalized, 3);
        Assert.Equal(combatant.IsGrounded, captured.IsGrounded);

        MatchSnapshot decodedSnapshot = SnapshotCodec.Decode(SnapshotCodec.Encode(current));
        CombatantSnapshot decoded = decodedSnapshot.Find(1)!;
        Assert.InRange(MathF.Abs(captured.Velocity.X - decoded.Velocity.X), 0f, 0.011f);
        Assert.InRange(MathF.Abs(captured.Velocity.Y - decoded.Velocity.Y), 0f, 0.011f);
        Assert.InRange(MathF.Abs(captured.Velocity.Z - decoded.Velocity.Z), 0f, 0.011f);
        Assert.InRange(
            MathF.Abs(captured.JetpackSecondsSinceThrust - decoded.JetpackSecondsSinceThrust),
            0f,
            1f / 30f + 1e-3f);
        Assert.Equal(captured.IsGrounded, decoded.IsGrounded);

        MatchSnapshotDelta delta = SnapshotDelta.Compute(before, current);
        CombatantDelta? change = null;
        for (int i = 0; i < delta.Changes.Count; i++)
        {
            if (delta.Changes[i].Id == 1) change = delta.Changes[i];
        }

        Assert.NotNull(change);
        Assert.True((change!.Changed & SnapshotField.Velocity) != 0);
        Assert.True((change.Changed & SnapshotField.Jetpack) != 0);

        MatchSnapshot rebuilt = SnapshotDelta.Apply(
            before,
            SnapshotDelta.Decode(SnapshotDelta.Encode(delta)));
        Assert.Equal(SnapshotCodec.Encode(current), SnapshotCodec.Encode(rebuilt));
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

    [Fact]
    public void Capture_And_Codec_CarryProjectilesAndPickups()
    {
        var sim = new MatchSimulation(seed: 61, hitConeDegrees: 3f, headshotChance: 0f);
        var actor = TestCombatant.Create(
            1,
            TdmMatch.TeamA,
            Vec3.Zero,
            weapon: TestWeapon.Create(
                damage: 80f,
                roundsPerMinute: 35f,
                magazineSize: 1,
                splashDamage: 70f,
                splashRadius: 4f,
                projectileSpeed: 26f,
                knockback: 3f));
        sim.AddCombatant(actor);
        PickupState pickup = sim.AddPickup(PickupKind.Health, new Vec3(4f, 0f, 2f));

        // Tick 1 starts the grenade cook and fires the rocket; tick 2 throws the grenade.
        sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, fire: true, grenade: true) });
        sim.Tick(new[] { InputCommand.Idle(1) });
        Assert.Equal(2, sim.Projectiles.Count);

        MatchSnapshot snapshot = SnapshotCapture.From(sim);
        Assert.Equal(2, snapshot.Projectiles.Count);

        ProjectileSnapshot rocket = snapshot.Projectiles[0];
        Assert.Equal(ProjectileKind.Rocket, rocket.Kind);
        Assert.Equal("weapon.vk7_chatter", rocket.SourceId);
        Assert.Equal(1, rocket.OwnerId);
        Assert.Equal(TdmMatch.TeamA, rocket.Team);
        Assert.Equal(0.18f, rocket.Radius, 2);
        Assert.Equal(-1f, rocket.FuseRemaining, 2);
        Assert.Equal(-1, rocket.StuckTargetId);
        Assert.False(rocket.Landed);
        Assert.False(rocket.Stuck);
        Assert.True(rocket.Position.Z > 0.5f);
        Assert.True(rocket.RemainingRange > 0f && rocket.RemainingRange < 45f);
        Assert.Equal(26f, rocket.Velocity.Z, 2);

        ProjectileSnapshot grenade = snapshot.Projectiles[1];
        Assert.Equal(ProjectileKind.FragGrenade, grenade.Kind);
        Assert.Equal("grenade.frag", grenade.SourceId);
        Assert.Equal(1, grenade.OwnerId);
        Assert.Equal(TdmMatch.TeamA, grenade.Team);
        Assert.True(grenade.FuseRemaining > 1.5f);
        Assert.True(grenade.Position.Z > 0.5f);
        Assert.Equal(0f, grenade.ConeDirection.X, 3);
        Assert.Equal(1f, grenade.ConeDirection.Z, 3);

        PickupSnapshot capturedPickup = Assert.Single(snapshot.Pickups);
        Assert.Equal(pickup.Id, capturedPickup.Id);
        Assert.Equal(PickupKind.Health, capturedPickup.Kind);
        Assert.Equal(4f, capturedPickup.Position.X, 2);
        Assert.Equal(2f, capturedPickup.Position.Z, 2);
        Assert.Equal(1.4f, capturedPickup.Radius, 2);
        Assert.True(capturedPickup.IsAvailable);
        Assert.True(capturedPickup.IsLocked);
        Assert.True(capturedPickup.LockRemaining > 1.8f);
        Assert.Equal(0f, capturedPickup.RespawnRemaining, 2);

        byte[] encoded = SnapshotCodec.Encode(snapshot);
        MatchSnapshot decoded = SnapshotCodec.Decode(encoded);

        Assert.Equal(2, decoded.Projectiles.Count);
        ProjectileSnapshot decodedRocket = decoded.Projectiles[0];
        Assert.Equal(rocket.Kind, decodedRocket.Kind);
        Assert.Equal(rocket.SourceId, decodedRocket.SourceId);
        Assert.Equal(rocket.OwnerId, decodedRocket.OwnerId);
        Assert.Equal(rocket.Team, decodedRocket.Team);
        Assert.Equal(rocket.Radius, decodedRocket.Radius, 2);
        Assert.Equal(rocket.FuseRemaining, decodedRocket.FuseRemaining, 2);
        Assert.Equal(rocket.Landed, decodedRocket.Landed);
        Assert.Equal(rocket.Stuck, decodedRocket.Stuck);
        Assert.Equal(rocket.StuckTargetId, decodedRocket.StuckTargetId);
        Assert.Equal(0f, decodedRocket.Velocity.Y, 2);
        Assert.Equal(rocket.Velocity.Z, decodedRocket.Velocity.Z, 2);
        Assert.Equal(rocket.Position.Z, decodedRocket.Position.Z, 2);
        Assert.InRange(rocket.RemainingRange - decodedRocket.RemainingRange, -0.01f, 0.01f);
        Assert.Equal(rocket.ConeDirection.Z, decodedRocket.ConeDirection.Z, 3);

        ProjectileSnapshot decodedGrenade = decoded.Projectiles[1];
        Assert.Equal(ProjectileKind.FragGrenade, decodedGrenade.Kind);
        Assert.Equal("grenade.frag", decodedGrenade.SourceId);
        Assert.InRange(grenade.FuseRemaining - decodedGrenade.FuseRemaining, -0.04f, 0.04f);
        Assert.Equal(grenade.Landed, decodedGrenade.Landed);
        Assert.Equal(grenade.Position.Z, decodedGrenade.Position.Z, 2);

        PickupSnapshot decodedPickup = Assert.Single(decoded.Pickups);
        Assert.Equal(capturedPickup.Id, decodedPickup.Id);
        Assert.Equal(capturedPickup.Kind, decodedPickup.Kind);
        Assert.Equal(capturedPickup.IsAvailable, decodedPickup.IsAvailable);
        Assert.Equal(capturedPickup.IsLocked, decodedPickup.IsLocked);
        Assert.Equal(capturedPickup.Position.X, decodedPickup.Position.X, 2);
        Assert.Equal(capturedPickup.Position.Z, decodedPickup.Position.Z, 2);
        Assert.Equal(capturedPickup.Radius, decodedPickup.Radius, 2);
        Assert.InRange(capturedPickup.LockRemaining - decodedPickup.LockRemaining, -0.1f, 0.1f);
        Assert.Equal(0f, decodedPickup.RespawnRemaining, 2);

        // Re-encoding the decoded snapshot must be stable (fuse/landed/stuck order regression).
        Assert.Equal(encoded, SnapshotCodec.Encode(decoded));
    }

    [Fact]
    public void Codec_RoundTripsStuckAndLandedProjectilesAndPickupTimers()
    {
        var snapshot = new MatchSnapshot { Tick = 12, RemainingSeconds = 240f };
        snapshot.Projectiles.Add(new ProjectileSnapshot
        {
            Id = 3,
            Kind = ProjectileKind.StickyGrenade,
            SourceId = "grenade.sticky",
            OwnerId = 1,
            Team = 0,
            Position = new Vec3(1.25f, 0.5f, 5.75f),
            Velocity = Vec3.Zero,
            Radius = 0.12f,
            RemainingRange = 0f,
            FuseRemaining = 1.5f,
            Landed = false,
            Stuck = true,
            StuckTargetId = 7,
            ConeDirection = new Vec3(-0.6f, 0f, 0.8f)
        });
        snapshot.Projectiles.Add(new ProjectileSnapshot
        {
            Id = 4,
            Kind = ProjectileKind.LobberBomb,
            SourceId = "weapon.lobber",
            OwnerId = 2,
            Team = 1,
            Position = new Vec3(-3.1f, 0.1f, 14.4f),
            Velocity = new Vec3(0f, 2.5f, 17.6f),
            Radius = 0.18f,
            RemainingRange = 22.5f,
            FuseRemaining = -1f,
            Landed = true,
            Stuck = false,
            StuckTargetId = -1,
            ConeDirection = new Vec3(0f, 0f, 1f)
        });
        snapshot.Pickups.Add(new PickupSnapshot
        {
            Id = 5,
            Kind = PickupKind.Ammo,
            Position = new Vec3(-6f, 0f, 3f),
            Radius = 1.4f,
            IsAvailable = false,
            IsLocked = false,
            LockRemaining = 0f,
            RespawnRemaining = 12.3f
        });
        snapshot.Pickups.Add(new PickupSnapshot
        {
            Id = 6,
            Kind = PickupKind.Fuel,
            Position = new Vec3(8f, 2.5f, -4f),
            Radius = 1.4f,
            IsAvailable = true,
            IsLocked = true,
            LockRemaining = 1.7f,
            RespawnRemaining = 0f
        });

        byte[] encoded = SnapshotCodec.Encode(snapshot);
        MatchSnapshot decoded = SnapshotCodec.Decode(encoded);

        Assert.Equal(2, decoded.Projectiles.Count);
        ProjectileSnapshot sticky = decoded.Projectiles[0];
        Assert.Equal(ProjectileKind.StickyGrenade, sticky.Kind);
        Assert.Equal("grenade.sticky", sticky.SourceId);
        Assert.True(sticky.Stuck);
        Assert.False(sticky.Landed);
        Assert.Equal(7, sticky.StuckTargetId);
        Assert.Equal(1.5f, sticky.FuseRemaining, 2);
        Assert.Equal(0.12f, sticky.Radius, 2);
        Assert.Equal(0f, sticky.RemainingRange, 2);
        Assert.Equal(new Vec3(1.25f, 0.5f, 5.75f).X, sticky.Position.X, 2);
        Assert.Equal(-0.6f, sticky.ConeDirection.X, 2);
        Assert.Equal(0.8f, sticky.ConeDirection.Z, 2);

        ProjectileSnapshot bomb = decoded.Projectiles[1];
        Assert.Equal(ProjectileKind.LobberBomb, bomb.Kind);
        Assert.True(bomb.Landed);
        Assert.False(bomb.Stuck);
        Assert.Equal(-1, bomb.StuckTargetId);
        Assert.Equal(-1f, bomb.FuseRemaining, 2);
        Assert.Equal(2.5f, bomb.Velocity.Y, 2);
        Assert.Equal(17.6f, bomb.Velocity.Z, 2);
        Assert.InRange(bomb.RemainingRange, 22.4f, 22.6f);

        PickupSnapshot ammo = decoded.Pickups[0];
        Assert.Equal(PickupKind.Ammo, ammo.Kind);
        Assert.False(ammo.IsAvailable);
        Assert.False(ammo.IsLocked);
        Assert.False(ammo.CanCollect);
        Assert.InRange(ammo.RespawnRemaining, 12.2f, 12.4f);

        PickupSnapshot fuel = decoded.Pickups[1];
        Assert.Equal(PickupKind.Fuel, fuel.Kind);
        Assert.True(fuel.IsAvailable);
        Assert.True(fuel.IsLocked);
        Assert.False(fuel.CanCollect);
        Assert.Equal(8f, fuel.Position.X, 2);
        Assert.Equal(2.5f, fuel.Position.Y, 2);
        Assert.InRange(fuel.LockRemaining, 1.6f, 1.8f);

        Assert.Equal(encoded, SnapshotCodec.Encode(decoded));
    }

    [Fact]
    public void Codec_RejectsInvalidProjectileKindAndRadius()
    {
        var snapshot = new MatchSnapshot { Tick = 1 };
        snapshot.Projectiles.Add(new ProjectileSnapshot
        {
            Id = 1,
            Kind = ProjectileKind.Rocket,
            SourceId = string.Empty,
            OwnerId = 0,
            Team = 0,
            Position = Vec3.Zero,
            Velocity = Vec3.Zero,
            Radius = 0.18f,
            RemainingRange = 10f,
            FuseRemaining = -1f,
            StuckTargetId = -1,
            ConeDirection = new Vec3(0f, 0f, 1f)
        });

        byte[] valid = SnapshotCodec.Encode(snapshot);
        Assert.Equal(SnapshotCodec.Version, valid[0]);
        Assert.Equal((byte)ProjectileKind.Rocket, valid[10]);
        Assert.Equal((byte)SnapshotQuantization.Position(0.18f), valid[20]);
        Assert.NotNull(SnapshotCodec.Decode(valid));

        byte[] badKind = (byte[])valid.Clone();
        badKind[10] = 250;
        Rechecksum(badKind);
        Assert.Throws<FormatException>(() => SnapshotCodec.Decode(badKind));

        byte[] badRadius = (byte[])valid.Clone();
        badRadius[20] = 0;
        Rechecksum(badRadius);
        Assert.Throws<FormatException>(() => SnapshotCodec.Decode(badRadius));
    }

    [Fact]
    public void Delta_CarriesProjectilesAndPickups_AndSkipsWhenUnchanged()
    {
        var sim = new MatchSimulation(seed: 62, hitConeDegrees: 3f, headshotChance: 0f);
        var actor = TestCombatant.Create(
            1,
            TdmMatch.TeamA,
            Vec3.Zero,
            weapon: TestWeapon.Create(
                damage: 80f,
                roundsPerMinute: 35f,
                magazineSize: 1,
                splashDamage: 70f,
                splashRadius: 4f,
                projectileSpeed: 26f,
                knockback: 3f));
        sim.AddCombatant(actor);
        sim.AddPickup(PickupKind.Ammo, new Vec3(-6f, 0f, 3f));

        MatchSnapshot baseline = SnapshotCapture.From(sim);
        sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, fire: true, grenade: true) });
        sim.Tick(new[] { InputCommand.Idle(1) });
        MatchSnapshot current = SnapshotCapture.From(sim);

        MatchSnapshotDelta delta = SnapshotDelta.Compute(baseline, current);
        Assert.True(delta.ProjectilesChanged);
        Assert.Equal(2, delta.Projectiles.Count);
        Assert.True(delta.PickupsChanged); // the spawn lock timer moved
        Assert.Single(delta.Pickups);

        MatchSnapshotDelta decodedDelta = SnapshotDelta.Decode(SnapshotDelta.Encode(delta));
        Assert.True(decodedDelta.ProjectilesChanged);
        Assert.True(decodedDelta.PickupsChanged);
        Assert.Equal(2, decodedDelta.Projectiles.Count);
        Assert.Single(decodedDelta.Pickups);
        MatchSnapshot rebuilt = SnapshotDelta.Apply(baseline, decodedDelta);
        Assert.Equal(SnapshotCodec.Encode(current), SnapshotCodec.Encode(rebuilt));

        // An unchanged snapshot pair omits both lists and applying it preserves them.
        MatchSnapshot sameTick = current.Clone();
        sameTick.Tick++;
        MatchSnapshotDelta none = SnapshotDelta.Compute(current, sameTick);
        Assert.False(none.ProjectilesChanged);
        Assert.False(none.PickupsChanged);
        Assert.Empty(none.Projectiles);
        Assert.Empty(none.Pickups);
        MatchSnapshot kept = SnapshotDelta.Apply(current, SnapshotDelta.Decode(SnapshotDelta.Encode(none)));
        Assert.Equal(2, kept.Projectiles.Count);
        Assert.Single(kept.Pickups);
        Assert.Equal(SnapshotCodec.Encode(sameTick), SnapshotCodec.Encode(kept));

        // Removing the live projectiles resends the full list, now empty, without touching pickups.
        MatchSnapshot afterDetonation = current.Clone();
        afterDetonation.Tick++;
        afterDetonation.Projectiles.Clear();
        MatchSnapshotDelta removed = SnapshotDelta.Compute(current, afterDetonation);
        Assert.True(removed.ProjectilesChanged);
        Assert.Empty(removed.Projectiles);
        Assert.False(removed.PickupsChanged);
        MatchSnapshot emptied = SnapshotDelta.Apply(current, SnapshotDelta.Decode(SnapshotDelta.Encode(removed)));
        Assert.Empty(emptied.Projectiles);
        Assert.Single(emptied.Pickups);
        Assert.Equal(SnapshotCodec.Encode(afterDetonation), SnapshotCodec.Encode(emptied));
    }

    [Fact]
    public void Delta_FlagsHeavyAndGrenadeFieldGroups()
    {
        var sim = new MatchSimulation(seed: 63);
        var actor = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
        sim.AddCombatant(actor);

        // Tick 1: light swing. Holding six more ticks fires the heavy strike on tick 7.
        MatchSnapshot beforeMelee = SnapshotCapture.From(sim);
        var held = new[] { new InputCommand(1, 0f, 0f, 0f, 0f, melee: true) };
        sim.Tick(held);
        MatchSnapshot afterLight = SnapshotCapture.From(sim);
        MatchSnapshotDelta lightDelta = SnapshotDelta.Compute(beforeMelee, afterLight);
        CombatantDelta lightChange = lightDelta.Changes.Single(c => c.Id == 1);
        Assert.True((lightChange.Changed & SnapshotField.Melee) != 0);
        Assert.True((lightChange.Changed & SnapshotField.Heavy) == 0);
        MatchSnapshot lightRebuilt = SnapshotDelta.Apply(
            beforeMelee,
            SnapshotDelta.Decode(SnapshotDelta.Encode(lightDelta)));
        Assert.Equal(SnapshotCodec.Encode(afterLight), SnapshotCodec.Encode(lightRebuilt));

        for (int i = 0; i < 6; i++) sim.Tick(held);
        MatchSnapshot afterHeavy = SnapshotCapture.From(sim);
        Assert.Equal(1, actor.HeavyAttackCount);
        CombatantSnapshot heavyState = afterHeavy.Find(1)!;
        Assert.Equal(1, heavyState.HeavyAttackCount);
        Assert.True(heavyState.HeavyCooldownRemaining > 1f);
        MatchSnapshotDelta heavyDelta = SnapshotDelta.Compute(afterLight, afterHeavy);
        CombatantDelta heavyChange = heavyDelta.Changes.Single(c => c.Id == 1);
        Assert.True((heavyChange.Changed & SnapshotField.Heavy) != 0);
        MatchSnapshot heavyRebuilt = SnapshotDelta.Apply(
            afterLight,
            SnapshotDelta.Decode(SnapshotDelta.Encode(heavyDelta)));
        Assert.Equal(SnapshotCodec.Encode(afterHeavy), SnapshotCodec.Encode(heavyRebuilt));

        // Pressing grenade starts the cook; releasing throws it and sets the cooldown.
        MatchSnapshot beforeGrenade = SnapshotCapture.From(sim);
        sim.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, grenade: true) });
        MatchSnapshot cooking = SnapshotCapture.From(sim);
        CombatantSnapshot cookingState = cooking.Find(1)!;
        Assert.True(cookingState.IsCookingGrenade);
        Assert.Equal(1, cookingState.Grenades);
        Assert.Equal(0f, cookingState.GrenadeChargeSeconds, 3);
        Assert.Equal(GrenadeKind.Frag, cookingState.GrenadeKind);
        MatchSnapshotDelta cookDelta = SnapshotDelta.Compute(beforeGrenade, cooking);
        CombatantDelta cookChange = cookDelta.Changes.Single(c => c.Id == 1);
        Assert.True((cookChange.Changed & SnapshotField.Grenade) != 0);
        Assert.Equal(0f, cookChange.Value!.GrenadeChargeSeconds, 3);
        MatchSnapshot cookRebuilt = SnapshotDelta.Apply(
            beforeGrenade,
            SnapshotDelta.Decode(SnapshotDelta.Encode(cookDelta)));
        Assert.Equal(SnapshotCodec.Encode(cooking), SnapshotCodec.Encode(cookRebuilt));

        sim.Tick(new[] { InputCommand.Idle(1) });
        MatchSnapshot thrown = SnapshotCapture.From(sim);
        CombatantSnapshot thrownState = thrown.Find(1)!;
        Assert.False(thrownState.IsCookingGrenade);
        Assert.Equal(0, thrownState.Grenades);
        Assert.True(thrownState.GrenadeCooldownRemaining > 17f);
        Assert.Single(sim.Projectiles);
        MatchSnapshotDelta throwDelta = SnapshotDelta.Compute(cooking, thrown);
        CombatantDelta throwChange = throwDelta.Changes.Single(c => c.Id == 1);
        Assert.True((throwChange.Changed & SnapshotField.Grenade) != 0);
        Assert.True(throwDelta.ProjectilesChanged);
        Assert.Single(throwDelta.Projectiles);
        MatchSnapshot throwRebuilt = SnapshotDelta.Apply(
            cooking,
            SnapshotDelta.Decode(SnapshotDelta.Encode(throwDelta)));
        Assert.Equal(SnapshotCodec.Encode(thrown), SnapshotCodec.Encode(throwRebuilt));
    }

    [Fact]
    public void InputLog_RoundTripsAirSlamAndGrenadeFlags()
    {
        MatchSimulation Create(out CombatantState actor)
        {
            var sim = new MatchSimulation(seed: 91) { World = new WorldGrid(-10f, -10f, 1f, 20, 20) };
            actor = TestCombatant.Create(1, TdmMatch.TeamA, new Vec3(0f, 6f, 0f));
            sim.AddCombatant(actor);
            return sim;
        }

        MatchSimulation original = Create(out _);
        var recorder = new MatchRecorder(original);
        var first = new InputCommand(1, 0f, 0f, 0f, 0f, airSlam: true, grenade: true);
        recorder.Tick(new[] { first });
        for (int i = 0; i < 20; i++) recorder.Tick(new[] { InputCommand.Idle(1) });

        byte[] encoded = recorder.Log.Encode();
        InputLog decoded = InputLog.Decode(encoded);
        InputCommand logged = decoded.Frames[0].Inputs[0];
        Assert.True(logged.AirSlam);
        Assert.True(logged.Grenade);
        Assert.False(logged.Melee);
        Assert.False(logged.Swap);
        Assert.Equal(21, decoded.Frames.Count);

        MatchSimulation replay = Create(out _);
        uint replayHash = ReplayRunner.Run(replay, decoded);
        Assert.Equal(original.StateHash(), replayHash);
        Assert.Equal(original.TickCount, replay.TickCount);
    }

    private static void Rechecksum(byte[] bytes)
    {
        int payloadLength = bytes.Length - 4;
        uint hash = 2166136261u;
        for (int i = 0; i < payloadLength; i++)
        {
            hash ^= bytes[i];
            hash *= 16777619u;
        }

        bytes[payloadLength] = (byte)hash;
        bytes[payloadLength + 1] = (byte)(hash >> 8);
        bytes[payloadLength + 2] = (byte)(hash >> 16);
        bytes[payloadLength + 3] = (byte)(hash >> 24);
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
