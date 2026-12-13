using System;
using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>
    /// One play-through of a level: owns the board, score, move budget and goals, and drives the
    /// state machine. The presentation layer talks to the game only through this class and its events.
    /// </summary>
    public sealed class GameSession
    {
        private readonly GameStateMachine _stateMachine = new GameStateMachine();
        private Match3Engine _engine;
        private GoalTracker _goals;

        public GameSession(GameSessionSettings settings)
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _stateMachine.StateChanged += (previous, current) => StateChanged?.Invoke(previous, current);
        }

        /// <summary>Raised after a new board is created, before the session becomes <see cref="GameState.Idle"/>.</summary>
        public event Action<GameSession> GameStarted;

        public event Action<int> ScoreChanged;
        public event Action<int> MovesChanged;

        /// <summary>Raised with the current progress of every goal when a game starts and after each successful swap.</summary>
        public event Action<IReadOnlyList<GoalProgress>> GoalsChanged;

        /// <summary>Raised with (previous, current) on every state transition.</summary>
        public event Action<GameState, GameState> StateChanged;

        /// <summary>Rules of the current level; replaced by <see cref="StartNewGame(GameSessionSettings, int)"/>.</summary>
        public GameSessionSettings Settings { get; private set; }

        public Board Board => _engine?.Board;
        public int Seed { get; private set; }
        public int Score { get; private set; }
        public int MovesRemaining { get; private set; }
        public IReadOnlyList<GoalProgress> Goals => _goals?.Progress ?? Array.Empty<GoalProgress>();
        public GameState State => _stateMachine.Current;
        public bool AcceptsInput => State == GameState.Idle;
        public bool IsGameOver => State == GameState.Won || State == GameState.Lost;

        /// <summary>Stars earned by the finished game: 0 unless it was won, then 1-3 from <see cref="GameSessionSettings.Stars"/>.</summary>
        public int Stars => Settings.Stars.Rate(State == GameState.Won, Score);

        /// <summary>Creates a fresh board from <paramref name="seed"/>. Not allowed while a swap is resolving.</summary>
        public void StartNewGame(int seed) => StartNewGame(Settings, seed);

        /// <summary>Switches to another level's rules and starts it. Not allowed while a swap is resolving.</summary>
        public void StartNewGame(GameSessionSettings settings, int seed)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            _stateMachine.TransitionTo(GameState.Initializing);

            Settings = settings;
            Seed = seed;
            var random = new Pcg32Random(seed);
            var factory = new TileFactory(settings.TileTypeCount, random);
            var generator = new BoardGenerator(factory);
            var shuffler = new BoardShuffler(random, generator);
            Board board = generator.Create(settings.Width, settings.Height, settings.InitialTiles);
            foreach (BlockerPlacement blocker in settings.Blockers)
            {
                board.SetBlockerLayers(blocker.Position, blocker.Layers);
            }

            _engine = new Match3Engine(board, factory, shuffler, settings.Scoring);
            _goals = new GoalTracker(settings.Goals, board.CountBlockers());

            SetScore(0);
            SetMoves(settings.MoveLimit);
            GameStarted?.Invoke(this);
            GoalsChanged?.Invoke(_goals.Progress);

            _stateMachine.TransitionTo(GameState.Idle);
        }

        /// <summary>
        /// Applies a swap. A successful or attempted-but-unmatched swap moves the session to
        /// <see cref="GameState.Resolving"/> until <see cref="CompleteResolution"/> is called, which
        /// locks out further input while the presentation animates the result.
        /// </summary>
        public SwapResult RequestSwap(GridPosition from, GridPosition to)
        {
            if (!AcceptsInput)
            {
                return SwapResult.Rejected(SwapOutcome.InputLocked, new SwapMove(from, to));
            }

            SwapResult result = _engine.TrySwap(from, to);

            if (result.IsSuccess)
            {
                SetMoves(MovesRemaining - 1);
                SetScore(Score + result.ScoreGained);
                _goals.Apply(result, Score);
                GoalsChanged?.Invoke(_goals.Progress);
            }

            if (result.RequiresPlayback)
            {
                _stateMachine.TransitionTo(GameState.Resolving);
            }

            return result;
        }

        /// <summary>Suggests a move while the session accepts input; see <see cref="HintFinder"/>.</summary>
        public bool TryGetHint(out SwapMove hint)
        {
            if (!AcceptsInput)
            {
                hint = default;
                return false;
            }

            return HintFinder.TryFindHint(Board, out hint);
        }

        /// <summary>Called when playback of the last swap has finished; decides win, loss or next turn.</summary>
        public void CompleteResolution()
        {
            if (State != GameState.Resolving)
            {
                throw new InvalidOperationException($"No swap is resolving (state is {State}).");
            }

            if (_goals.AllComplete)
            {
                _stateMachine.TransitionTo(GameState.Won);
            }
            else if (MovesRemaining <= 0)
            {
                _stateMachine.TransitionTo(GameState.Lost);
            }
            else
            {
                _stateMachine.TransitionTo(GameState.Idle);
            }
        }

        private void SetScore(int value)
        {
            Score = value;
            ScoreChanged?.Invoke(value);
        }

        private void SetMoves(int value)
        {
            MovesRemaining = value;
            MovesChanged?.Invoke(value);
        }
    }
}
