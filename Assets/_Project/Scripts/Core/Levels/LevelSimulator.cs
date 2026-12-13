using System;
using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>How a simulated player picks its moves.</summary>
    public enum SimulationPolicy
    {
        /// <summary>A uniformly random valid move: a careless player, a lower bound.</summary>
        RandomMove,
        /// <summary>Always the <see cref="HintFinder"/> move: greedy, prefers specials, never plans ahead.</summary>
        Hint
    }

    /// <summary>Difficulty label derived from the hint policy's simulated win rate.</summary>
    public enum LevelDifficulty
    {
        Easy,
        Medium,
        Hard,
        VeryHard
    }

    /// <summary>Aggregated outcome of simulated games of one level with one policy.</summary>
    public sealed class SimulationReport
    {
        internal SimulationReport(SimulationPolicy policy, int goalCount)
        {
            Policy = policy;
            GoalCompletions = new int[goalCount];
        }

        public SimulationPolicy Policy { get; }
        public int GamesPlayed { get; internal set; }
        public int Wins { get; internal set; }

        /// <summary>Seeds whose starting board could not be generated (such a seed would fail at runtime too).</summary>
        public int FailedGenerations { get; internal set; }

        public bool Cancelled { get; internal set; }

        /// <summary>Per goal (in level order): games in which that goal was completed.</summary>
        public int[] GoalCompletions { get; }

        internal List<int> WinningScores { get; } = new List<int>();
        internal List<int> Scores { get; } = new List<int>();
        internal long MovesLeftOnWinsTotal { get; set; }

        public double WinRate => GamesPlayed > 0 ? (double)Wins / GamesPlayed : 0d;
        public double AverageMovesLeftOnWin => Wins > 0 ? (double)MovesLeftOnWinsTotal / Wins : 0d;
        public int MedianScore => Percentile(Scores, 0.5);

        /// <summary>Score at percentile <paramref name="fraction"/> (0-1) of the won games; 0 without wins.</summary>
        public int WinningScorePercentile(double fraction) => Percentile(WinningScores, fraction);

        public double GoalCompletionRate(int goalIndex) => GamesPlayed > 0 ? (double)GoalCompletions[goalIndex] / GamesPlayed : 0d;

        public override string ToString()
        {
            return $"{Policy}: {Wins}/{GamesPlayed} won ({WinRate:P0}), median score {MedianScore}, " +
                   $"avg moves left on win {AverageMovesLeftOnWin:F1}, failed boards {FailedGenerations}";
        }

        private static int Percentile(List<int> values, double fraction)
        {
            if (values.Count == 0) return 0;
            var sorted = new List<int>(values);
            sorted.Sort();
            int index = (int)Math.Round(Math.Clamp(fraction, 0d, 1d) * (sorted.Count - 1));
            return sorted[index];
        }
    }

    /// <summary>
    /// Plays a level headlessly with a scripted policy, using the same <see cref="GameSession"/> as the
    /// game. Results are deterministic for the same inputs. They estimate relative difficulty only:
    /// they neither prove that a level can (or cannot) be solved nor predict real players' win rates.
    /// </summary>
    public static class LevelSimulator
    {
        public const int DefaultGames = 100;

        // Hint win-rate bands for the difficulty labels.
        private const double EasyWinRate = 0.8;
        private const double MediumWinRate = 0.6;
        private const double HardWinRate = 0.4;

        // Star suggestions: percentiles of the hint policy's winning scores.
        private const double TwoStarPercentile = 0.5;
        private const double ThreeStarPercentile = 0.85;
        private const int StarRounding = 50;
        private const int MinWinsForStarSuggestion = 5;

        private const int PolicySeedMultiplier = 7919;

        /// <param name="games">Games to play; board seeds are <paramref name="firstSeed"/>, +1, ...</param>
        /// <param name="fixedSeed">When the level uses a fixed seed every game starts from it (only the random policy then varies).</param>
        /// <param name="onGameFinished">Called with the number of finished games; return false to stop early.</param>
        public static SimulationReport Run(GameSessionSettings settings, SimulationPolicy policy, int games,
            int? fixedSeed = null, int firstSeed = 1, Func<int, bool> onGameFinished = null)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (games < 1) throw new ArgumentOutOfRangeException(nameof(games), games, "Simulate at least one game.");

            var report = new SimulationReport(policy, settings.Goals.Count);
            for (int i = 0; i < games; i++)
            {
                int seed = firstSeed + i;
                PlayOne(settings, policy, fixedSeed ?? seed, seed, report);
                if (onGameFinished != null && !onGameFinished(i + 1))
                {
                    report.Cancelled = true;
                    break;
                }
            }

            return report;
        }

        public static LevelDifficulty Classify(double hintWinRate)
        {
            if (hintWinRate >= EasyWinRate) return LevelDifficulty.Easy;
            if (hintWinRate >= MediumWinRate) return LevelDifficulty.Medium;
            if (hintWinRate >= HardWinRate) return LevelDifficulty.Hard;
            return LevelDifficulty.VeryHard;
        }

        /// <summary>
        /// Suggests star thresholds from a hint-policy report: two stars at the median winning score,
        /// three at the 85th percentile, rounded up. Returns false when too few games were won.
        /// </summary>
        public static bool TrySuggestStars(SimulationReport hintReport, out StarThresholds stars)
        {
            if (hintReport == null) throw new ArgumentNullException(nameof(hintReport));

            stars = StarThresholds.None;
            if (hintReport.Wins < MinWinsForStarSuggestion) return false;

            int two = RoundUp(hintReport.WinningScorePercentile(TwoStarPercentile));
            int three = Math.Max(two, RoundUp(hintReport.WinningScorePercentile(ThreeStarPercentile)));
            stars = new StarThresholds(Math.Max(StarRounding, two), Math.Max(StarRounding, three));
            return true;
        }

        private static void PlayOne(GameSessionSettings settings, SimulationPolicy policy, int boardSeed, int gameSeed, SimulationReport report)
        {
            var session = new GameSession(settings);
            try
            {
                session.StartNewGame(boardSeed);
            }
            catch (InvalidOperationException)
            {
                report.FailedGenerations++;
                return;
            }

            var picker = new Pcg32Random(gameSeed * PolicySeedMultiplier);
            while (!session.IsGameOver)
            {
                if (!TryPickMove(session, policy, picker, out SwapMove move)) break;

                session.RequestSwap(move.From, move.To);
                session.CompleteResolution();
            }

            report.GamesPlayed++;
            report.Scores.Add(session.Score);
            if (session.State == GameState.Won)
            {
                report.Wins++;
                report.WinningScores.Add(session.Score);
                report.MovesLeftOnWinsTotal += session.MovesRemaining;
            }

            for (int g = 0; g < session.Goals.Count; g++)
            {
                if (session.Goals[g].IsComplete) report.GoalCompletions[g]++;
            }
        }

        private static bool TryPickMove(GameSession session, SimulationPolicy policy, IRandomSource picker, out SwapMove move)
        {
            if (policy == SimulationPolicy.Hint) return session.TryGetHint(out move);

            List<SwapMove> moves = MoveFinder.FindAll(session.Board);
            if (moves.Count == 0)
            {
                move = default;
                return false;
            }

            move = moves[picker.NextInt(moves.Count)];
            return true;
        }

        private static int RoundUp(int score) => (score + StarRounding - 1) / StarRounding * StarRounding;
    }
}
