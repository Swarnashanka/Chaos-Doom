using ChaosDoom.Core.Content;
using UnityEngine;

namespace ChaosDoom.Data
{
    /// <summary>Rules for one game mode. Scoring logic lives in the mode director, not here.</summary>
    [CreateAssetMenu(menuName = "Chaos Doom/Game Mode", fileName = "Mode")]
    public sealed class GameModeDefinition : ScriptableObject
    {
        [Header("Identity")]
        public GameModeId modeId = GameModeId.TeamDeathmatch;
        public string displayName = "Team Deathmatch";
        [TextArea(2, 4)] public string description;

        [Header("Match")]
        [Range(1, 16)] public int teamSize = 4;
        [Min(30f)] public float durationSeconds = 300f;
        [Min(0)] public int scoreLimit = 0; // 0 = time-based only, >0 = kill limit
        [Min(0f)] public float respawnSeconds = 4f;
        [Min(0f)] public float spawnProtectionSeconds = 2f;
        [Min(0f)] public float suddenDeathSeconds = 90f;

        [Header("Rules")]
        public bool friendlyFire;
        [Range(0f, 1f)] public float friendlyFireKnockback = 0.5f;
        [Range(0, 8)] public int heroDuplicatesCasual = 2;
        [Range(0, 8)] public int heroDuplicatesRanked;
        public bool rankedEligible;
        public bool botsAllowed = true;
        public bool backfillAllowed = true;

        [Header("Scoring")]
        public int killScore = 1;
        public int assistScore;
        public int selfKillScore = -1;
        public int environmentalKillScore = 1;
        public int objectiveScore = 5;
    }
}
