#nullable enable
using System;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Simulation;

namespace ChaosDoom.Runtime
{
    /// <summary>
    /// Builds the fixed MVP roster shared by offline play, a Fusion host, and the
    /// dedicated server. Keeping the construction here guarantees that the ids
    /// referenced by snapshot packets and client input match the simulation.
    /// </summary>
    public static class MatchRoster
    {
        public const int TeamSize = 4;
        public const int PlayerSlots = TeamSize * 2;

        public static readonly string[] TeamAHeroes =
        {
            "hero.rook", "hero.kestrel", "hero.wisp", "hero.lumen"
        };

        public static readonly string[] TeamBHeroes =
        {
            "hero.magmara", "hero.volt", "hero.shade", "hero.oasis"
        };

        public static MatchSimulation CreateSimulation(
            int seed,
            HeroCatalogData heroes,
            WeaponCatalogData weapons,
            AbilityCatalogData abilities,
            int scoreLimit = 30,
            float durationSeconds = 360f,
            float suddenDeathSeconds = 90f,
            float hitConeDegrees = 2.5f,
            float headshotChance = 0.10f)
        {
            var simulation = new MatchSimulation(
                seed: seed,
                scoreLimit: scoreLimit,
                durationSeconds: durationSeconds,
                suddenDeathSeconds: suddenDeathSeconds,
                hitConeDegrees: hitConeDegrees,
                headshotChance: headshotChance);

            AddTeam(simulation, heroes, weapons, abilities, TeamAHeroes, TdmMatch.TeamA, spawnX: -18f);
            AddTeam(simulation, heroes, weapons, abilities, TeamBHeroes, TdmMatch.TeamB, spawnX: 18f);
            return simulation;
        }

        /// <summary>
        /// Combatant id for join slot 0..7. Slot 0..3 are team A, slot 4..7 team B,
        /// matching <see cref="CombatantState.Id"/> in <see cref="CreateSimulation"/>.
        /// </summary>
        public static int CombatantIdForSlot(int slot)
        {
            if (slot < 0 || slot >= PlayerSlots)
            {
                throw new ArgumentOutOfRangeException(nameof(slot));
            }

            int team = slot < TeamSize ? TdmMatch.TeamA : TdmMatch.TeamB;
            return team * 100 + (slot % TeamSize);
        }

        public static HeroEntryData FindHero(HeroCatalogData heroes, int combatantId)
        {
            if (heroes is null) throw new ArgumentNullException(nameof(heroes));

            int slot = SlotForCombatantId(combatantId);
            string[] roster = slot < TeamSize ? TeamAHeroes : TeamBHeroes;
            return heroes.Find(roster[slot % TeamSize])
                   ?? throw new InvalidOperationException(
                       $"Hero '{roster[slot % TeamSize]}' is missing from heroes.json.");
        }

        public static int SlotForCombatantId(int combatantId)
        {
            int team = combatantId / 100;
            int index = combatantId % 100;
            if (index < 0 || index >= TeamSize)
            {
                throw new ArgumentOutOfRangeException(nameof(combatantId));
            }

            if (team == TdmMatch.TeamA) return index;
            if (team == TdmMatch.TeamB) return TeamSize + index;
            throw new ArgumentOutOfRangeException(nameof(combatantId));
        }

        private static void AddTeam(
            MatchSimulation simulation,
            HeroCatalogData heroes,
            WeaponCatalogData weapons,
            AbilityCatalogData abilities,
            string[] heroIds,
            int team,
            float spawnX)
        {
            for (int i = 0; i < heroIds.Length; i++)
            {
                HeroEntryData hero = heroes.Find(heroIds[i])
                                     ?? throw new InvalidOperationException(
                                         $"Hero '{heroIds[i]}' is missing from heroes.json.");

                var spawn = new Vec3(spawnX, 0f, (i - 1.5f) * 6f);
                simulation.AddCombatant(HeroLoadoutFactory.CreateCombatant(
                    hero,
                    id: team * 100 + i,
                    team: team,
                    spawnPoint: spawn,
                    weapons: weapons,
                    abilities: abilities,
                    rosterIndex: i));
            }
        }
    }
}
