#nullable enable
using System;
using System.Collections.Generic;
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
        public const int TeamPlayerSlots = TeamSize * 2;
        public const int MaxPlayers = 16;
        public const int PlayerSlots = MaxPlayers;
        public const int FfaPlayerCount = MaxPlayers;

        public static readonly string[] TeamAHeroes =
        {
            "hero.rook", "hero.kestrel", "hero.wisp", "hero.lumen"
        };

        public static readonly string[] TeamBHeroes =
        {
            "hero.magmara", "hero.volt", "hero.shade", "hero.oasis"
        };

        public static int SlotCountFor(bool ffaMode) => ffaMode ? MaxPlayers : TeamPlayerSlots;

        public static MatchSimulation CreateSimulation(
            int seed,
            HeroCatalogData heroes,
            WeaponCatalogData weapons,
            AbilityCatalogData abilities,
            int scoreLimit = 0,
            float durationSeconds = 300f,
            float suddenDeathSeconds = 90f,
            float hitConeDegrees = 2.5f,
            float headshotChance = 0.10f,
            bool ffaMode = false,
            string? localHeroId = null)
        {
            var simulation = new MatchSimulation(
                seed: seed,
                scoreLimit: scoreLimit,
                durationSeconds: durationSeconds,
                suddenDeathSeconds: suddenDeathSeconds,
                hitConeDegrees: hitConeDegrees,
                headshotChance: headshotChance,
                freeForAll: ffaMode);

            if (ffaMode)
            {
                // Every FFA player gets a unique team id so all other players
                // are valid targets and kills are tracked per player.
                List<string> roster = BuildFfaHeroIds(heroes, localHeroId, FfaPlayerCount);
                for (int i = 0; i < roster.Count; i++)
                {
                    HeroEntryData hero = heroes.Find(roster[i])
                                         ?? throw new InvalidOperationException(
                                             $"Hero '{roster[i]}' is missing from heroes.json.");
                    simulation.AddCombatant(HeroLoadoutFactory.CreateCombatant(
                        hero,
                        id: i,
                        team: i,
                        spawnPoint: FfaSpawnPoint(i),
                        weapons: weapons,
                        abilities: abilities,
                        rosterIndex: i));
                }
            }
            else
            {
                AddTeam(simulation, heroes, weapons, abilities, TeamAHeroes, TdmMatch.TeamA,
                    spawnX: -27f, localHeroId: localHeroId);
                AddTeam(simulation, heroes, weapons, abilities, TeamBHeroes, TdmMatch.TeamB, spawnX: 27f);
            }
            AddArenaPickups(simulation);
            return simulation;
        }

        /// <summary>
        /// Pickup spots on the advanced Riftyard: Health and Ammo on the four
        /// diagonal corners outside the compactor pit rim, and Fuel on the North
        /// and South spoke lanes between the ring and the sector decks. Kept
        /// here so offline play, a Fusion host and a dedicated server place the
        /// exact same pickups at the same simulation ids.
        /// </summary>
        public static readonly (PickupKind Kind, Vec3 Position)[] ArenaPickups =
        {
            (PickupKind.Health, new Vec3(-9.8f, 0f, 9.8f)),
            (PickupKind.Health, new Vec3(9.8f, 0f, -9.8f)),
            (PickupKind.Ammo, new Vec3(-9.8f, 0f, -9.8f)),
            (PickupKind.Ammo, new Vec3(9.8f, 0f, 9.8f)),
            (PickupKind.Fuel, new Vec3(0f, 0f, 20.5f)),
            (PickupKind.Fuel, new Vec3(0f, 0f, -20.5f))
        };

        /// <summary>
        /// Evenly spaced FFA spawn pads around the circular outer ring lane
        /// (radius 25.5 m) so players do not start in each other's crosshair.
        /// </summary>
        public static Vec3 FfaSpawnPoint(int slot)
        {
            int count = Math.Max(1, FfaPlayerCount);
            float angle = 2f * MathF.PI * (slot % count) / count;
            return new Vec3(MathF.Cos(angle) * 25.5f, 0f, MathF.Sin(angle) * 25.5f);
        }

        private static void AddArenaPickups(MatchSimulation simulation)
        {
            for (int i = 0; i < ArenaPickups.Length; i++)
            {
                simulation.AddPickup(ArenaPickups[i].Kind, ArenaPickups[i].Position);
            }
        }

        /// <summary>
        /// Returns the hero ids for a 16-player FFA roster: the local player's
        /// selected hero first, then as many distinct heroes from heroes.json
        /// as exist (cycling only when the catalog has fewer entries).
        /// </summary>
        public static List<string> BuildFfaHeroIds(
            HeroCatalogData heroes,
            string? localHeroId,
            int count = FfaPlayerCount)
        {
            if (heroes is null) throw new ArgumentNullException(nameof(heroes));
            if (count <= 0) return new List<string>();

            var roster = new List<string>(count);
            var used = new HashSet<string>(StringComparer.Ordinal);

            string first = !string.IsNullOrWhiteSpace(localHeroId) && heroes.Find(localHeroId) is not null
                ? localHeroId!.Trim()
                : heroes.Heroes.Count > 0 ? heroes.Heroes[0].Id : "hero.rook";
            roster.Add(first);
            used.Add(first);

            for (int i = 0; i < heroes.Heroes.Count && roster.Count < count; i++)
            {
                string id = heroes.Heroes[i].Id;
                if (used.Add(id)) roster.Add(id);
            }

            if (heroes.Heroes.Count == 0)
            {
                while (roster.Count < count) roster.Add(first);
                return roster;
            }

            string source = roster[0];
            for (int i = 0; roster.Count < count; i++)
            {
                string id = heroes.Heroes.Count > 0 ? heroes.Heroes[i % heroes.Heroes.Count].Id : source;
                roster.Add(id);
            }

            return roster;
        }

        /// <summary>
        /// Combatant id for join slot. Team modes use slots 0..7 (ids 0..3 for
        /// team A, 100..103 for team B). FFA uses slots 0..15 with id == slot
        /// and a unique team id per player.
        /// </summary>
        public static int CombatantIdForSlot(int slot, bool ffaMode = false)
        {
            if (slot < 0 || slot >= SlotCountFor(ffaMode))
            {
                throw new ArgumentOutOfRangeException(nameof(slot));
            }

            if (ffaMode) return slot;

            if (slot < TeamSize) return TdmMatch.TeamA * 100 + slot;
            return TdmMatch.TeamB * 100 + (slot - TeamSize);
        }

        public static HeroEntryData FindHero(
            HeroCatalogData heroes,
            int combatantId,
            bool ffaMode = false,
            string? localHeroId = null)
        {
            if (heroes is null) throw new ArgumentNullException(nameof(heroes));

            int slot = SlotForCombatantId(combatantId, ffaMode);
            if (ffaMode)
            {
                List<string> roster = BuildFfaHeroIds(heroes, localHeroId, FfaPlayerCount);
                string ffaHeroId = roster[Math.Min(slot, roster.Count - 1)];
                return heroes.Find(ffaHeroId)
                       ?? throw new InvalidOperationException(
                           $"Hero '{ffaHeroId}' is missing from heroes.json.");
            }

            int index = slot % TeamSize;
            string heroId = index == 0 && slot == 0 &&
                            !string.IsNullOrWhiteSpace(localHeroId) &&
                            heroes.Find(localHeroId) is not null
                ? localHeroId!.Trim()
                : slot < TeamSize ? TeamAHeroes[index] : TeamBHeroes[index];
            return heroes.Find(heroId)
                   ?? throw new InvalidOperationException(
                       $"Hero '{heroId}' is missing from heroes.json.");
        }

        public static int SlotForCombatantId(int combatantId, bool ffaMode = false)
        {
            if (ffaMode)
            {
                if (combatantId < 0 || combatantId >= MaxPlayers)
                {
                    throw new ArgumentOutOfRangeException(nameof(combatantId));
                }

                return combatantId;
            }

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
            float spawnX,
            string? localHeroId = null)
        {
            for (int i = 0; i < heroIds.Length; i++)
            {
                string heroId = i == 0 && team == TdmMatch.TeamA &&
                                !string.IsNullOrWhiteSpace(localHeroId) &&
                                heroes.Find(localHeroId) is not null
                    ? localHeroId!.Trim()
                    : heroIds[i];

                HeroEntryData hero = heroes.Find(heroId)
                                     ?? throw new InvalidOperationException(
                                         $"Hero '{heroId}' is missing from heroes.json.");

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
