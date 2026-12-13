using System;

namespace JewelForge.Core
{
    /// <summary>
    /// One play-through: owns the board, score and move budget, and drives the state machine.
    /// The presentation layer talks to the game only through this class and its events.
    /// </summary>
    public sealed class GameSession
    {
        private readonly GameStateMachine _stateMachine = new GameStateMachine();
        private Match3Engine _engine;

        public GameSession(GameSessionSettings settings)
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _stateMachine.StateChanged += (previous, current) => StateChanged?.Invoke(previous, current);
        }

        /// <summary>Raised after a new board is created, before the session becomes <see cref="GameState.Idle"/>.</summary>
        public event Action<GameSession> GameStarted;

        public event Action<int> ScoreChanged;
        public event Action<int> MovesChanged;

        /// <summary>Raised with (previous, current) on every state transition.</summary>
        public event Action<GameState, GameState> StateChanged;

        public GameSessionSettings Settings { get; }
        public Board Board => _engine?.Board;
        public int Seed { get; private set; }
        public int Score { get; private set; }
        public int MovesRemaining { get; private set; }
        public GameState State => _stateMachine.Current;
        public bool AcceptsInput => State == GameState.Idle;
        public bool IsGameOver => State == GameState.Won || State == GameState.Lost;

        /// <summary>Creates a fresh board from <paramref name="seed"/>. Not allowed while a swap is resolving.</summary>
        public void StartNewGame(int seed)
        {
            _stateMachine.TransitionTo(GameState.Initializing);

            Seed = seed;
            var random = new Pcg32Random(seed);
            var factory = new TileFactory(Settings.TileTypeCount, random);
            var generator = new BoardGenerator(factory);
            var shuffler = new BoardShuffler(random, generator);
            Board board = generator.Create(Settings.Width, Settings.Height);
            _engine = new Match3Engine(board, factory, shuffler, Settings.Scoring);

            SetScore(0);
            SetMoves(Settings.MoveLimit);
            GameStarted?.Invoke(this);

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
            }

            if (result.RequiresPlayback)
            {
                _stateMachine.TransitionTo(GameState.Resolving);
            }

            return result;
        }

        /// <summary>Called when playback of the last swap has finished; decides win, loss or next turn.</summary>
        public void CompleteResolution()
        {
            if (State != GameState.Resolving)
            {
                throw new InvalidOperationException($"No swap is resolving (state is {State}).");
            }

            if (Score >= Settings.TargetScore)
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
