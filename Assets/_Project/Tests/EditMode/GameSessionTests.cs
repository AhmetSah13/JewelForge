using System;
using System.Collections.Generic;
using JewelForge.Core;
using NUnit.Framework;

namespace JewelForge.Core.Tests
{
    public class GameSessionTests
    {
        private static GameSession CreateSession(int moveLimit = 20, int targetScore = 100000)
        {
            return new GameSession(new GameSessionSettings(8, 8, 6, moveLimit, targetScore, pointsPerTile: 10));
        }

        private static SwapMove FirstValidMove(GameSession session)
        {
            Assert.IsTrue(MoveFinder.TryFindMove(session.Board, out SwapMove move));
            return move;
        }

        private static SwapMove FirstInvalidAdjacentMove(GameSession session)
        {
            Board board = session.Board;
            foreach (GridPosition position in board.AllPositions())
            {
                GridPosition right = position + GridPosition.Right;
                if (board.Contains(right) && !MoveFinder.IsMatchingSwap(board, position, right))
                {
                    return new SwapMove(position, right);
                }
            }

            Assert.Fail("Board has no invalid adjacent swap.");
            return default;
        }

        [Test]
        public void StartNewGame_ResetsScoreAndMoves_AndBecomesIdle()
        {
            GameSession session = CreateSession(moveLimit: 15);
            var states = new List<GameState>();
            session.StateChanged += (_, current) => states.Add(current);

            session.StartNewGame(7);

            Assert.AreEqual(GameState.Idle, session.State);
            Assert.AreEqual(0, session.Score);
            Assert.AreEqual(15, session.MovesRemaining);
            Assert.AreEqual(7, session.Seed);
            Assert.IsTrue(session.Board.IsFull());
            CollectionAssert.AreEqual(new[] { GameState.Initializing, GameState.Idle }, states);
        }

        [Test]
        public void ValidSwap_ConsumesMove_AddsScore_AndLocksInputUntilResolved()
        {
            GameSession session = CreateSession();
            session.StartNewGame(3);
            int scoreEvents = 0;
            session.ScoreChanged += _ => scoreEvents++;
            SwapMove move = FirstValidMove(session);

            SwapResult result = session.RequestSwap(move.From, move.To);

            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual(19, session.MovesRemaining);
            Assert.AreEqual(result.ScoreGained, session.Score);
            Assert.AreEqual(1, scoreEvents);
            Assert.AreEqual(GameState.Resolving, session.State);
            Assert.IsFalse(session.AcceptsInput);

            SwapMove next = FirstValidMove(session);
            SwapResult locked = session.RequestSwap(next.From, next.To);
            Assert.AreEqual(SwapOutcome.InputLocked, locked.Outcome);
            Assert.AreEqual(19, session.MovesRemaining, "a locked request must not consume a move");

            session.CompleteResolution();
            Assert.AreEqual(GameState.Idle, session.State);
        }

        [Test]
        public void InvalidSwap_DoesNotConsumeMove()
        {
            GameSession session = CreateSession();
            session.StartNewGame(3);
            SwapMove move = FirstInvalidAdjacentMove(session);

            SwapResult result = session.RequestSwap(move.From, move.To);

            Assert.AreEqual(SwapOutcome.NoMatch, result.Outcome);
            Assert.AreEqual(20, session.MovesRemaining);
            Assert.AreEqual(0, session.Score);
            Assert.AreEqual(GameState.Resolving, session.State, "the swap-back animation also locks input");

            session.CompleteResolution();
            Assert.AreEqual(GameState.Idle, session.State);
        }

        [Test]
        public void NonAdjacentRequest_IsRejectedWithoutStateChange()
        {
            GameSession session = CreateSession();
            session.StartNewGame(3);

            SwapResult result = session.RequestSwap(new GridPosition(0, 0), new GridPosition(5, 5));

            Assert.AreEqual(SwapOutcome.NotAdjacent, result.Outcome);
            Assert.AreEqual(GameState.Idle, session.State);
        }

        [Test]
        public void RunningOutOfMoves_BelowTarget_Loses()
        {
            GameSession session = CreateSession(moveLimit: 1);
            session.StartNewGame(4);
            SwapMove move = FirstValidMove(session);

            session.RequestSwap(move.From, move.To);
            session.CompleteResolution();

            Assert.AreEqual(GameState.Lost, session.State);
            Assert.IsTrue(session.IsGameOver);
            Assert.AreEqual(SwapOutcome.InputLocked, session.RequestSwap(move.From, move.To).Outcome);
        }

        [Test]
        public void ReachingTargetScore_Wins()
        {
            GameSession session = CreateSession(moveLimit: 5, targetScore: 1);
            session.StartNewGame(4);
            SwapMove move = FirstValidMove(session);

            session.RequestSwap(move.From, move.To);
            session.CompleteResolution();

            Assert.AreEqual(GameState.Won, session.State);
        }

        [Test]
        public void Restart_AfterGameOver_StartsFreshGame()
        {
            GameSession session = CreateSession(moveLimit: 1);
            session.StartNewGame(4);
            SwapMove move = FirstValidMove(session);
            session.RequestSwap(move.From, move.To);
            session.CompleteResolution();

            session.StartNewGame(5);

            Assert.AreEqual(GameState.Idle, session.State);
            Assert.AreEqual(0, session.Score);
            Assert.AreEqual(1, session.MovesRemaining);
        }

        [Test]
        public void Restart_WhileResolving_Throws()
        {
            GameSession session = CreateSession();
            session.StartNewGame(4);
            SwapMove move = FirstValidMove(session);
            session.RequestSwap(move.From, move.To);

            Assert.Throws<InvalidOperationException>(() => session.StartNewGame(5));
        }

        [Test]
        public void CompleteResolution_WhenNotResolving_Throws()
        {
            GameSession session = CreateSession();
            session.StartNewGame(4);

            Assert.Throws<InvalidOperationException>(() => session.CompleteResolution());
        }

        [Test]
        public void SameSeedAndMoves_ReplayIdentically()
        {
            GameSession first = CreateSession();
            GameSession second = CreateSession();
            first.StartNewGame(777);
            second.StartNewGame(777);

            for (int turn = 0; turn < 10; turn++)
            {
                SwapMove move = FirstValidMove(first);
                first.RequestSwap(move.From, move.To);
                second.RequestSwap(move.From, move.To);
                first.CompleteResolution();
                second.CompleteResolution();

                Assert.AreEqual(first.Board.ToString(), second.Board.ToString(), $"boards diverged at turn {turn}");
                Assert.AreEqual(first.Score, second.Score);
            }
        }

        [Test]
        public void InvalidSettings_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameSessionSettings(2, 8, 6, 20, 1000, 10));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameSessionSettings(8, 8, 2, 20, 1000, 10));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameSessionSettings(8, 8, 6, 0, 1000, 10));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameSessionSettings(8, 8, 6, 20, 0, 10));
        }
    }
}
