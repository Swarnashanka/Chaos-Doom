#nullable enable
using System;
using System.Collections.Generic;

namespace ChaosDoom.Core.Modes
{
    /// <summary>
    /// Authoritative match state machine: score limit, match timer, sudden
    /// death on a tie, and self-kill penalties. Pure C# so the same code can
    /// drive a local bot match, a dedicated server, or a 16-player free-for-all
    /// (one unique team id per combatant, kills tracked per player, time-based
    /// winner when <see cref="ScoreLimit"/> is 0).
    /// </summary>
    public sealed class TdmMatch
    {
        public const int TeamA = 0;
        public const int TeamB = 1;

        private readonly Dictionary<int, int> _freeForAllScores = new();

        public int ScoreLimit { get; }
        public float DurationSeconds { get; }
        public float SuddenDeathSeconds { get; }
        public bool IsFreeForAll { get; }

        /// <summary>Read-only view of per-player scores in free-for-all.</summary>
        public IReadOnlyDictionary<int, int> FreeForAllScores => _freeForAllScores;
        public int TeamAScore { get; private set; }
        public int TeamBScore { get; private set; }
        public float RemainingSeconds { get; private set; }
        public bool IsOver { get; private set; }
        public bool IsSuddenDeath { get; private set; }
        public int? WinningTeam { get; private set; }

        public TdmMatch(
            int scoreLimit = 30,
            float durationSeconds = 360f,
            float suddenDeathSeconds = 90f,
            bool freeForAll = false)
        {
            if (scoreLimit < 0) throw new ArgumentOutOfRangeException(nameof(scoreLimit));
            if (durationSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(durationSeconds));
            if (suddenDeathSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(suddenDeathSeconds));

            ScoreLimit = scoreLimit;
            DurationSeconds = durationSeconds;
            SuddenDeathSeconds = suddenDeathSeconds;
            IsFreeForAll = freeForAll;
            RemainingSeconds = durationSeconds;
        }

        /// <summary>
        /// Score of one team (0/1 in team modes) or one combatant team id in
        /// free-for-all. Returns 0 for a team that has not scored yet.
        /// </summary>
        public int ScoreOf(int team)
        {
            if (IsFreeForAll)
            {
                if (team < 0) throw new ArgumentOutOfRangeException(nameof(team));
                return _freeForAllScores.TryGetValue(team, out int score) ? score : 0;
            }

            ValidateTeam(team);
            return team == TeamA ? TeamAScore : TeamBScore;
        }

        /// <summary>Awards a kill to <paramref name="team"/> (0 or 1, or any unique team id in FFA).</summary>
        public void RegisterKill(int team)
        {
            ValidateTeam(team);
            if (IsOver) return;

            if (IsFreeForAll)
            {
                _freeForAllScores[team] = ScoreOf(team) + 1;
                CheckFreeForAllScoreLimit();
                return;
            }

            if (team == TeamA) TeamAScore++;
            else TeamBScore++;

            CheckScoreLimit();

            if (!IsOver && IsSuddenDeath)
            {
                FinishWithLeader();
            }
        }

        /// <summary>Environmental or hazard kill: the surviving team is credited.</summary>
        public void RegisterEnvironmentalKill(int victimTeam)
        {
            ValidateTeam(victimTeam);
            if (IsFreeForAll) return;
            RegisterKill(victimTeam == TeamA ? TeamB : TeamA);
        }

        /// <summary>Self-kill: the player's team loses a point (docs: -1), minimum 0 in FFA.</summary>
        public void RegisterSelfKill(int team)
        {
            ValidateTeam(team);
            if (IsOver) return;

            if (IsFreeForAll)
            {
                int current = ScoreOf(team);
                _freeForAllScores[team] = Math.Max(0, current - 1);
                return;
            }

            if (team == TeamA) TeamAScore--;
            else TeamBScore--;

            if (IsSuddenDeath) FinishWithLeader();
        }

        public void RegisterAssist(int team)
        {
            ValidateTeam(team);
        }

        /// <summary>Advances the match clock. Call once per simulation tick.</summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f) throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (IsOver || deltaTime == 0f) return;

            RemainingSeconds -= deltaTime;
            if (RemainingSeconds > 0f) return;

            RemainingSeconds = 0f;

            if (IsFreeForAll)
            {
                FinishFreeForAll();
                return;
            }

            if (IsSuddenDeath)
            {
                FinishWithLeader();
                return;
            }

            if (TeamAScore == TeamBScore)
            {
                IsSuddenDeath = true;
                RemainingSeconds = SuddenDeathSeconds;
                return;
            }

            FinishWithLeader();
        }

        public bool IsDraw => IsOver && WinningTeam == null;

        private void CheckScoreLimit()
        {
            if (ScoreLimit <= 0) return;
            if (TeamAScore < ScoreLimit && TeamBScore < ScoreLimit) return;

            WinningTeam = TeamAScore >= ScoreLimit ? TeamA : TeamB;
            if (TeamAScore >= ScoreLimit && TeamBScore >= ScoreLimit)
            {
                WinningTeam = TeamAScore >= TeamBScore ? TeamA : TeamB;
            }

            IsOver = true;
            RemainingSeconds = 0f;
        }

        private void CheckFreeForAllScoreLimit()
        {
            if (ScoreLimit <= 0) return;

            PickFreeForAllLeader(out int bestTeam, out int bestScore, out bool tied);
            if (bestScore < ScoreLimit) return;

            WinningTeam = tied ? null : bestTeam;
            IsOver = true;
            RemainingSeconds = 0f;
        }

        private void FinishFreeForAll()
        {
            PickFreeForAllLeader(out int bestTeam, out int bestScore, out bool tied);

            WinningTeam = tied || bestScore <= 0 ? null : bestTeam;
            IsOver = true;
            RemainingSeconds = 0f;
        }

        private void PickFreeForAllLeader(out int bestTeam, out int bestScore, out bool tied)
        {
            bestTeam = -1;
            bestScore = 0;
            tied = false;

            foreach (KeyValuePair<int, int> pair in _freeForAllScores)
            {
                if (pair.Value > bestScore)
                {
                    bestScore = pair.Value;
                    bestTeam = pair.Key;
                    tied = false;
                }
                else if (pair.Value == bestScore && pair.Value > 0)
                {
                    tied = true;
                }
            }
        }

        private void FinishWithLeader()
        {
            if (TeamAScore > TeamBScore) WinningTeam = TeamA;
            else if (TeamBScore > TeamAScore) WinningTeam = TeamB;
            else WinningTeam = null;

            IsOver = true;
            RemainingSeconds = 0f;
        }

        private void ValidateTeam(int team)
        {
            if (IsFreeForAll)
            {
                if (team < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(team), "FFA team id must be non-negative");
                }
                return;
            }

            if (team != TeamA && team != TeamB)
            {
                throw new ArgumentOutOfRangeException(nameof(team), "team must be 0 or 1");
            }
        }
    }
}
