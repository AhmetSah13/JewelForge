using System;

namespace JewelForge.Core
{
    public enum GameState
    {
        /// <summary>No game has been started yet.</summary>
        None,
        /// <summary>A new board is being created.</summary>
        Initializing,
        /// <summary>Waiting for the player's next swap.</summary>
        Idle,
        /// <summary>A swap is being played back; input is locked.</summary>
        Resolving,
        /// <summary>Every goal of the level was completed.</summary>
        Won,
        /// <summary>Moves ran out before every goal was completed.</summary>
        Lost
    }

    /// <summary>
    /// Explicit transition table for the game flow. Illegal transitions throw, which turns
    /// flow bugs (e.g. accepting input mid-cascade) into immediate, testable failures.
    /// </summary>
    public sealed class GameStateMachine
    {
        /// <summary>Raised after a transition with (previous, current).</summary>
        public event Action<GameState, GameState> StateChanged;

        public GameState Current { get; private set; } = GameState.None;

        public bool CanTransitionTo(GameState next) => IsAllowed(Current, next);

        /// <summary>
        /// The transition table. A switch (rather than a static lookup collection) keeps the
        /// domain free of static state, so it needs no lifecycle handling when Unity skips domain reloads.
        /// </summary>
        public static bool IsAllowed(GameState from, GameState to)
        {
            switch (from)
            {
                case GameState.None: return to == GameState.Initializing;
                case GameState.Initializing: return to == GameState.Idle;
                case GameState.Idle: return to == GameState.Resolving || to == GameState.Initializing;
                case GameState.Resolving: return to == GameState.Idle || to == GameState.Won || to == GameState.Lost;
                case GameState.Won:
                case GameState.Lost: return to == GameState.Initializing;
                default: return false;
            }
        }

        public void TransitionTo(GameState next)
        {
            if (!CanTransitionTo(next))
            {
                throw new InvalidOperationException($"Illegal game state transition {Current} -> {next}.");
            }

            GameState previous = Current;
            Current = next;
            StateChanged?.Invoke(previous, next);
        }
    }
}
