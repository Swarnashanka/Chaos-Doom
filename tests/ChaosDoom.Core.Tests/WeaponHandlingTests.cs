using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Simulation;

namespace ChaosDoom.Core.Tests;

/// <summary>
/// M2 weapon handling: primary/sidearm swap, the universal M1 Tap pistol, the
/// Rift Fist melee combo, and the shot/melee/swap presentation events.
/// </summary>
public sealed class WeaponHandlingTests
{
    private static MatchSimulation Duel(
        out CombatantState attacker,
        out CombatantState victim,
        Vec3? victimPosition = null,
        float victimHealth = 200f)
    {
        var sim = new MatchSimulation(seed: 31, headshotChance: 0f);
        attacker = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
        victim = TestCombatant.Create(2, TdmMatch.TeamB, victimPosition ?? new Vec3(0f, 0f, 10f), maxHealth: victimHealth);
        sim.AddCombatant(attacker);
        sim.AddCombatant(victim);
        return sim;
    }

    private static InputCommand Command(CombatantState self, bool fire = false, bool reload = false, bool swap = false, bool melee = false, float yaw = 0f)
        => new(self.Id, 0f, 0f, yaw, 0f, fire: fire, reload: reload, melee: melee, swap: swap);

    private static void TickWith(MatchSimulation sim, CombatantState self, CombatantState other, InputCommand selfInput)
    {
        sim.Tick(new[] { selfInput, InputCommand.Idle(other.Id) });
    }

    private static void TickIdle(MatchSimulation sim, CombatantState self, CombatantState other, int ticks)
    {
        for (int i = 0; i < ticks; i++) TickWith(sim, self, other, InputCommand.Idle(self.Id));
    }

    [Fact]
    public void Swap_RaisesSidearm_AndBlocksFireDuringSwap()
    {
        MatchSimulation sim = Duel(out CombatantState attacker, out CombatantState victim);
        var swaps = new List<WeaponSwappedEvent>();
        sim.WeaponSwapped += e => swaps.Add(e);

        TickWith(sim, attacker, victim, Command(attacker, swap: true));

        Assert.Equal(WeaponSlot.Sidearm, attacker.ActiveWeaponSlot);
        Assert.Equal(WeaponDefaults.M1TapId, attacker.Weapon.WeaponId);
        Assert.Equal("M1 Tap", attacker.Weapon.DisplayName);
        Assert.True(attacker.IsSwapping);
        Assert.True(attacker.SwapRemaining > 0.4f);
        Assert.Single(swaps);
        Assert.Equal(attacker.Id, swaps[0].CombatantId);
        Assert.Equal(WeaponSlot.Sidearm, swaps[0].Slot);

        // Swap raise locks the trigger: firing on the next tick must not spend ammo.
        int ammoBefore = attacker.Sidearm.Ammo;
        TickWith(sim, attacker, victim, Command(attacker, fire: true));
        Assert.Equal(ammoBefore, attacker.Sidearm.Ammo);

        while (attacker.IsSwapping) TickWith(sim, attacker, victim, InputCommand.Idle(attacker.Id));
        Assert.False(attacker.IsSwapping);

        // Sidearm now fires with M1 Tap stats (22 damage, no falloff at 10 m).
        TickWith(sim, attacker, victim, Command(attacker, fire: true));
        Assert.Equal(ammoBefore - 1, attacker.Sidearm.Ammo);
        Assert.Equal(178f, victim.Health.CurrentHealth, 3);
    }

    [Fact]
    public void Swap_CancelsOutgoingReload_AndKeepsPerWeaponAmmo()
    {
        MatchSimulation sim = Duel(out CombatantState attacker, out CombatantState victim);

        TickWith(sim, attacker, victim, Command(attacker, fire: true));
        Assert.Equal(attacker.PrimaryWeapon.MagazineSize - 1, attacker.PrimaryWeapon.Ammo);

        TickWith(sim, attacker, victim, Command(attacker, reload: true));
        Assert.True(attacker.PrimaryWeapon.IsReloading);

        TickWith(sim, attacker, victim, Command(attacker, swap: true));
        Assert.Equal(WeaponSlot.Sidearm, attacker.ActiveWeaponSlot);
        Assert.False(attacker.PrimaryWeapon.IsReloading);
        Assert.Equal(0f, attacker.PrimaryWeapon.ReloadRemaining);
        Assert.Equal(attacker.PrimaryWeapon.MagazineSize - 1, attacker.PrimaryWeapon.Ammo);
        Assert.Equal(12, attacker.Sidearm.Ammo);

        while (attacker.IsSwapping) TickWith(sim, attacker, victim, InputCommand.Idle(attacker.Id));
        TickWith(sim, attacker, victim, Command(attacker, fire: true));
        Assert.Equal(11, attacker.Sidearm.Ammo);
        Assert.Equal(attacker.PrimaryWeapon.MagazineSize - 1, attacker.PrimaryWeapon.Ammo);

        // Swap back to the primary: its partial magazine is still there.
        TickWith(sim, attacker, victim, Command(attacker, swap: true));
        Assert.Equal(WeaponSlot.Primary, attacker.ActiveWeaponSlot);
        Assert.Equal("weapon.vk7_chatter", attacker.Weapon.WeaponId);
        Assert.Equal(attacker.PrimaryWeapon.MagazineSize - 1, attacker.PrimaryWeapon.Ammo);
    }

    [Fact]
    public void Swap_IsEdgeTriggered_SoHoldingTheButtonTogglesOnce()
    {
        MatchSimulation sim = Duel(out CombatantState attacker, out CombatantState victim);
        int swapEvents = 0;
        sim.WeaponSwapped += _ => swapEvents++;

        for (int i = 0; i < 30; i++)
        {
            TickWith(sim, attacker, victim, Command(attacker, swap: true));
        }

        Assert.Equal(WeaponSlot.Sidearm, attacker.ActiveWeaponSlot);
        Assert.Equal(1, swapEvents);

        // Release, then press again: back to primary.
        TickIdle(sim, attacker, victim, 1);
        TickWith(sim, attacker, victim, Command(attacker, swap: true));
        Assert.Equal(WeaponSlot.Primary, attacker.ActiveWeaponSlot);
        Assert.Equal(2, swapEvents);
    }

    [Fact]
    public void Respawn_ResetsToPrimaryWithFullMagazines()
    {
        MatchSimulation sim = Duel(out CombatantState attacker, out CombatantState victim);

        TickWith(sim, attacker, victim, Command(attacker, fire: true));
        TickWith(sim, attacker, victim, Command(attacker, swap: true));
        while (attacker.IsSwapping) TickWith(sim, attacker, victim, InputCommand.Idle(attacker.Id));
        TickWith(sim, attacker, victim, Command(attacker, fire: true));
        Assert.Equal(11, attacker.Sidearm.Ammo);

        attacker.Respawn(Vec3.Zero);

        Assert.Equal(WeaponSlot.Primary, attacker.ActiveWeaponSlot);
        Assert.False(attacker.IsSwapping);
        Assert.Equal(attacker.PrimaryWeapon.MagazineSize, attacker.PrimaryWeapon.Ammo);
        Assert.Equal(attacker.Sidearm.MagazineSize, attacker.Sidearm.Ammo);
    }

    [Fact]
    public void Melee_ChainsThreeStepCombo_WithKnockbackOnFinisher()
    {
        MatchSimulation sim = Duel(out CombatantState attacker, out CombatantState victim, new Vec3(0f, 0f, 1.2f));
        var attacks = new List<MeleeAttackEvent>();
        sim.MeleeAttack += e => attacks.Add(e);

        // Step 1.
        TickWith(sim, attacker, victim, Command(attacker, melee: true));
        Assert.Equal(178f, victim.Health.CurrentHealth, 3);
        Assert.True(attacker.MeleeCooldownRemaining > 0.3f);

        // Cooldown 0.35 s = 10.5 ticks at 30 Hz; release for 11 ticks.
        TickIdle(sim, attacker, victim, 11);

        // Step 2.
        TickWith(sim, attacker, victim, Command(attacker, melee: true));
        Assert.Equal(156f, victim.Health.CurrentHealth, 3);

        TickIdle(sim, attacker, victim, 11);

        float victimZBeforeFinisher = victim.Position.Z;

        // Step 3 (finisher): 35 damage and 2.5 m knockback away from the attacker.
        TickWith(sim, attacker, victim, Command(attacker, melee: true));
        Assert.Equal(121f, victim.Health.CurrentHealth, 3);
        Assert.True(victim.Position.Z > victimZBeforeFinisher + 2f,
            $"Finisher should knock the target back ~2.5 m, moved from {victimZBeforeFinisher} to {victim.Position.Z}");

        Assert.Equal(3, attacks.Count);
        Assert.Equal(new[] { 1, 2, 3 }, attacks.Select(a => a.Step).ToArray());
        Assert.All(attacks, a =>
        {
            Assert.Equal(attacker.Id, a.AttackerId);
            Assert.Equal(victim.Id, a.TargetId);
            Assert.True(a.Hit);
        });
        Assert.Equal(3, attacker.MeleeAttackCount);
    }

    [Fact]
    public void Melee_ComboWindowExpires_SoNextSwingResetsToStepOne()
    {
        MatchSimulation sim = Duel(out CombatantState attacker, out CombatantState victim, new Vec3(0f, 0f, 1.2f));
        var attacks = new List<MeleeAttackEvent>();
        sim.MeleeAttack += e => attacks.Add(e);

        TickWith(sim, attacker, victim, Command(attacker, melee: true));
        Assert.Equal(1, attacks[^1].Step);

        // 0.7 s combo window = 21 ticks; wait 25 ticks (cooldown is long clear).
        TickIdle(sim, attacker, victim, 25);
        TickWith(sim, attacker, victim, Command(attacker, melee: true));
        Assert.Equal(2, attacks.Count);
        Assert.Equal(1, attacks[^1].Step);
    }

    [Fact]
    public void Melee_MissesOutsideRangeOrCone_AndDealsNoDamage()
    {
        // Out of reach (range 1.8 m + 0.45 m body radius = 2.25 m).
        MatchSimulation sim = Duel(out CombatantState attacker, out CombatantState victim, new Vec3(0f, 0f, 3f));
        var attacks = new List<MeleeAttackEvent>();
        sim.MeleeAttack += e => attacks.Add(e);

        TickWith(sim, attacker, victim, Command(attacker, melee: true));
        Assert.Equal(200f, victim.Health.CurrentHealth, 3);
        Assert.Equal(0f, attacker.UltimateCharge, 3);
        Assert.Single(attacks);
        Assert.False(attacks[0].Hit);
        Assert.Equal(-1, attacks[0].TargetId);

        // Behind the attacker while facing +Z.
        MatchSimulation behindSim = Duel(out CombatantState attacker2, out CombatantState victim2, new Vec3(0f, 0f, -1.2f));
        var behindAttacks = new List<MeleeAttackEvent>();
        behindSim.MeleeAttack += e => behindAttacks.Add(e);

        TickWith(behindSim, attacker2, victim2, Command(attacker2, melee: true));
        Assert.Equal(200f, victim2.Health.CurrentHealth, 3);
        Assert.Single(behindAttacks);
        Assert.False(behindAttacks[0].Hit);
    }

    [Fact]
    public void Melee_GrantsBonusUltimateChargeOnHitAndKill()
    {
        MatchSimulation sim = Duel(out CombatantState attacker, out CombatantState victim, new Vec3(0f, 0f, 1.2f));
        float ultimateCost = attacker.UltimateCost;

        TickWith(sim, attacker, victim, Command(attacker, melee: true));
        // 22 damage * 0.5 from ApplyDamage + 8% of the ultimate cost from the melee hit.
        float expectedHitCharge = 22f * 0.5f + ultimateCost * 0.08f;
        Assert.Equal(expectedHitCharge, attacker.UltimateCharge, 3);

        // Killing blow: damage charge, the +8% melee hit bonus, the +15% melee
        // kill bonus, and the existing +20 flat kill reward from RegisterKill.
        MatchSimulation killSim = Duel(out CombatantState killer, out CombatantState doomed, new Vec3(0f, 0f, 1.2f), victimHealth: 20f);
        TickWith(killSim, killer, doomed, Command(killer, melee: true));
        Assert.False(doomed.IsAlive);
        float expectedKillCharge = 20f * 0.5f + ultimateCost * 0.08f + ultimateCost * 0.15f + 20f;
        Assert.Equal(expectedKillCharge, killer.UltimateCharge, 3);
    }

    [Fact]
    public void Melee_IsBlockedDuringSwapRaise()
    {
        MatchSimulation sim = Duel(out CombatantState attacker, out CombatantState victim, new Vec3(0f, 0f, 1.2f));
        int attacks = 0;
        sim.MeleeAttack += _ => attacks++;

        // Swap and melee on the same tick: raise time blocks the punch.
        TickWith(sim, attacker, victim, Command(attacker, swap: true, melee: true));
        Assert.Equal(0, attacks);
        Assert.Equal(200f, victim.Health.CurrentHealth, 3);
        Assert.Equal(0, attacker.MeleeAttackCount);

        while (attacker.IsSwapping) TickWith(sim, attacker, victim, InputCommand.Idle(attacker.Id));
        TickWith(sim, attacker, victim, Command(attacker, melee: true));
        Assert.Equal(1, attacks);
        Assert.Equal(178f, victim.Health.CurrentHealth, 3);
    }

    [Fact]
    public void ShotFired_ReportsWeaponIdForHitsAndMisses()
    {
        MatchSimulation sim = Duel(out CombatantState attacker, out CombatantState victim, new Vec3(0f, 0f, 10f));
        var shots = new List<ShotFiredEvent>();
        sim.ShotFired += e => shots.Add(e);

        TickWith(sim, attacker, victim, Command(attacker, fire: true));
        Assert.Single(shots);
        Assert.Equal("weapon.vk7_chatter", shots[0].WeaponId);
        Assert.Equal(attacker.Id, shots[0].AttackerId);
        Assert.Equal(victim.Id, shots[0].TargetId);
        Assert.True(shots[0].Hit);

        // Swap to M1 Tap and fire after the raise.
        TickIdle(sim, attacker, victim, 12);
        TickWith(sim, attacker, victim, Command(attacker, swap: true));
        TickIdle(sim, attacker, victim, 15);
        TickWith(sim, attacker, victim, Command(attacker, fire: true));
        Assert.Equal(2, shots.Count);
        Assert.Equal(WeaponDefaults.M1TapId, shots[1].WeaponId);
        Assert.True(shots[1].Hit);

        // A miss still emits a shot so tracers can be drawn.
        var solo = new MatchSimulation(seed: 5, headshotChance: 0f);
        var shooter = TestCombatant.Create(1, TdmMatch.TeamA, Vec3.Zero);
        solo.AddCombatant(shooter);
        var soloShots = new List<ShotFiredEvent>();
        solo.ShotFired += e => soloShots.Add(e);

        solo.Tick(new[] { new InputCommand(1, 0f, 0f, 0f, 0f, fire: true) });
        Assert.Single(soloShots);
        Assert.False(soloShots[0].Hit);
        Assert.Equal(-1, soloShots[0].TargetId);
    }

    [Fact]
    public void Sidearm_UsesPistolCadenceAndMagazine()
    {
        MatchSimulation sim = Duel(out CombatantState attacker, out CombatantState victim);
        TickWith(sim, attacker, victim, Command(attacker, swap: true));
        while (attacker.IsSwapping) TickWith(sim, attacker, victim, InputCommand.Idle(attacker.Id));

        // 300 rpm = 0.2 s = 6 ticks of cooldown; 15 ticks of held trigger fire
        // on ticks 0, 7, and 14, so exactly three rounds leave the magazine.
        for (int i = 0; i < 15; i++) TickWith(sim, attacker, victim, Command(attacker, fire: true));
        Assert.Equal(12 - 3, attacker.Sidearm.Ammo);
    }
}
