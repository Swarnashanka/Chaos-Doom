#nullable enable
using System;

namespace ChaosDoom.Core.Modes
{
    /// <summary>
    /// Authoritative Team Deathmatch state machine: score limit, match timer,
    /// sudden death on a tie, and self-kill penalties. Pure C# so the same code
    /// can drive a local bot match or a dedicated server.
    /// </summary>
    public sealed class TdmMatch
    {
        public const int TeamA = 0;
        public const int TeamB = 1;

        public int ScoreLimit { get; }
        public float DurationSeconds { get; }
        public float SuddenDeathSeconds { get; }
        public int TeamAScore { get; private set; }
        public int TeamBScore { get; private set; }
        public float RemainingSeconds { get; private set; }
        public bool IsOver { get; private set; }
        public bool IsSuddenDeath { get; private set; }
        public int? WinningTeam { get; private set; }

        public TdmMatch(int scoreLimit = 30, float durationSeconds = 360f, float suddenDeathSeconds = 90f)
        {
            if (scoreLimit <= 0) throw new ArgumentOutOfRangeException(nameof(scoreLimit));
            if (durationSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(durationSeconds));
            if (suddenDeathSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(suddenDeathSeconds));

            ScoreLimit = scoreLimit;
            DurationSeconds = durationSeconds;
            SuddenDeathSeconds = suddenDeathSeconds;
            RemainingSeconds = durationSeconds;
        }

        /// <summary>Awards a kill to <paramref name="team"/> (0 or 1).</summary>
        public void RegisterKill(int team)
        {
            ValidateTeam(team);
            if (IsOver) return;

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
            RegisterKill(victimTeam == TeamA ? TeamB : TeamA);
        }

        /// <summary>Self-kill: the player's team loses a point (docs: -1).</summary>
        public void RegisterSelfKill(int team)
        {
            ValidateTeam(team);
            if (IsOver) return;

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
            if (TeamAScore < ScoreLimit && TeamBScore < ScoreLimit) return;

            WinningTeam = TeamAScore >= ScoreLimit ? TeamA : TeamB;
            if (TeamAScore >= ScoreLimit && TeamBScore >= ScoreLimit)
            {
                WinningTeam = TeamAScore >= TeamBScore ? TeamA : TeamB;
            }

            IsOver = true;
            RemainingSeconds = 0f;
        }

        private void FinishWithLeader()
        {
            if (TeamAScore > TeamBScore) WinningTeam = TeamA;
            else if (TeamBScore > TeamAScore) WinningTeam = TeamB;
            else WinningTeam = null;

            IsOver = true;
            RemainingSeconds = 0f;
        }

        private static void ValidateTeam(int team)
        {
            if (team != TeamA && team != TeamB)
            {
                throw new ArgumentOutOfRangeException(nameof(team), "team must be 0 or 1");
            }
        }
    }
}
