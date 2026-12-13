using System;
using System.Collections.Generic;

namespace JewelForge.Core
{
    public enum IssueSeverity
    {
        Warning,
        Error
    }

    /// <summary>
    /// One finding of level validation. <see cref="IsStatistical"/> marks findings based on sampled
    /// seeds or simulated play: they can miss problems or flag levels that a real player could solve.
    /// </summary>
    public sealed class ValidationIssue
    {
        public ValidationIssue(IssueSeverity severity, string message, bool isStatistical = false)
        {
            Severity = severity;
            Message = message ?? throw new ArgumentNullException(nameof(message));
            IsStatistical = isStatistical;
        }

        public IssueSeverity Severity { get; }
        public string Message { get; }
        public bool IsStatistical { get; }

        public override string ToString() => $"{Severity}{(IsStatistical ? " (sampled)" : string.Empty)}: {Message}";
    }

    /// <summary>
    /// Checks a level whose settings could be built (structural errors such as bad layouts or goals
    /// already fail in <see cref="GameSessionSettings"/>). Exact checks: a fixed seed yields a playable
    /// board, duplicate goals, star thresholds. Statistical checks: sampled seeds yield playable boards,
    /// and every goal is completed at least once in simulated play. Passing them is no guarantee.
    /// </summary>
    public static class LevelValidator
    {
        public const int DefaultSampledGames = 30;

        public static List<ValidationIssue> Validate(GameSessionSettings settings, int? fixedSeed, int sampledGames = DefaultSampledGames)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (sampledGames < 1) throw new ArgumentOutOfRangeException(nameof(sampledGames));

            var issues = new List<ValidationIssue>();
            CheckGoals(settings, issues);
            CheckStars(settings, issues);

            if (fixedSeed.HasValue && !CanGenerate(settings, fixedSeed.Value, out string reason))
            {
                issues.Add(new ValidationIssue(IssueSeverity.Error,
                    $"The fixed seed {fixedSeed.Value} cannot produce a starting board with a valid move: {reason}"));
                return issues;
            }

            // A fixed seed always starts from the same board, so the greedy hint policy plays one game.
            SimulationReport hint = LevelSimulator.Run(settings, SimulationPolicy.Hint, fixedSeed.HasValue ? 1 : sampledGames, fixedSeed);
            SimulationReport random = LevelSimulator.Run(settings, SimulationPolicy.RandomMove, sampledGames, fixedSeed);

            int failed = Math.Max(hint.FailedGenerations, random.FailedGenerations);
            if (failed > 0)
            {
                issues.Add(new ValidationIssue(IssueSeverity.Error,
                    $"{failed} of {sampledGames} sampled seeds could not produce a starting board with a valid move. " +
                    "Use more tile types, a larger board or fewer starting tiles.", isStatistical: true));
            }

            if (hint.GamesPlayed + random.GamesPlayed == 0) return issues; // nothing could be played; the error above says why

            for (int g = 0; g < settings.Goals.Count; g++)
            {
                if (hint.GoalCompletions[g] == 0 && random.GoalCompletions[g] == 0)
                {
                    issues.Add(new ValidationIssue(IssueSeverity.Warning,
                        $"Goal '{Describe(settings.Goals[g])}' was never completed in {hint.GamesPlayed + random.GamesPlayed} simulated games; " +
                        "it may be unreachable within the move limit.", isStatistical: true));
                }
            }

            if (hint.Wins == 0 && random.Wins == 0)
            {
                issues.Add(new ValidationIssue(IssueSeverity.Warning,
                    "No simulated game was won. Consider more moves or easier goals.", isStatistical: true));
            }

            return issues;
        }

        public static bool HasErrors(IEnumerable<ValidationIssue> issues)
        {
            foreach (ValidationIssue issue in issues)
            {
                if (issue.Severity == IssueSeverity.Error) return true;
            }

            return false;
        }

        public static string Describe(LevelGoal goal)
        {
            switch (goal.Kind)
            {
                case GoalKind.Score: return $"score {goal.Amount}";
                case GoalKind.CollectTiles: return $"collect {goal.Amount} of type {goal.TileType}";
                case GoalKind.ClearBlockers: return "clear all blockers";
                default: return goal.ToString();
            }
        }

        private static void CheckGoals(GameSessionSettings settings, List<ValidationIssue> issues)
        {
            var seen = new HashSet<(GoalKind, int)>();
            foreach (LevelGoal goal in settings.Goals)
            {
                if (!seen.Add((goal.Kind, goal.TileType)))
                {
                    issues.Add(new ValidationIssue(IssueSeverity.Warning, $"Goal '{Describe(goal)}' is listed more than once; only the largest target matters."));
                }
            }
        }

        private static void CheckStars(GameSessionSettings settings, List<ValidationIssue> issues)
        {
            StarThresholds stars = settings.Stars;
            if (!stars.IsConfigured)
            {
                issues.Add(new ValidationIssue(IssueSeverity.Warning, "Star thresholds are not set: every win earns exactly one star."));
                return;
            }

            foreach (LevelGoal goal in settings.Goals)
            {
                if (goal.Kind != GoalKind.Score) continue;

                if (stars.ThreeStars <= goal.Amount)
                {
                    issues.Add(new ValidationIssue(IssueSeverity.Warning,
                        $"The three-star score ({stars.ThreeStars}) does not exceed the score goal ({goal.Amount}): every win earns three stars."));
                }
                else if (stars.TwoStars <= goal.Amount)
                {
                    issues.Add(new ValidationIssue(IssueSeverity.Warning,
                        $"The two-star score ({stars.TwoStars}) does not exceed the score goal ({goal.Amount}): every win earns at least two stars."));
                }
            }
        }

        private static bool CanGenerate(GameSessionSettings settings, int seed, out string reason)
        {
            try
            {
                new GameSession(settings).StartNewGame(seed);
                reason = null;
                return true;
            }
            catch (InvalidOperationException exception)
            {
                reason = exception.Message;
                return false;
            }
        }
    }
}
