using System.Collections;
using System.Linq;
using JewelForge.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace JewelForge.Gameplay.Tests
{
    /// <summary>
    /// Integration tests against the real Game scene: domain, views, input lock and HUD together.
    /// Animations run at an accelerated time scale to keep the suite fast.
    /// </summary>
    public class GameSceneTests
    {
        private const string SceneName = "Game";
        private const float TestTimeScale = 8f;
        private const float PlaybackTimeoutSeconds = 20f;
        private const int BootSeed = 2026;

        private GameController _controller;
        private float _previousTimeScale;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _previousTimeScale = Time.timeScale;
            Time.timeScale = TestTimeScale;

            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            _controller = Object.FindAnyObjectByType<GameController>();
            Assert.IsNotNull(_controller, "Game scene must contain a GameController.");

            // Before Start(): tests never read or write the player's real save file.
            _controller.SetProgressStore(new MemoryProgressStore());
            _controller.SetSettingsStore(new MemorySettingsStore());
            yield return null; // let Start() run (it opens the level selection)
            Assert.IsTrue(_controller.LoadLevel(0, BootSeed));
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _previousTimeScale;
        }

        [Test]
        public void Scene_BootsIntoPlayableState()
        {
            GameSession session = _controller.Session;
            Board board = session.Board;

            Assert.AreEqual(GameState.Idle, session.State);
            Assert.AreEqual(board.Width * board.Height, _controller.BoardView.ActiveTileCount);
            Assert.IsFalse(MatchFinder.HasAnyMatch(board));
            Assert.IsTrue(MoveFinder.HasValidMove(board));
            Assert.IsFalse(_controller.Hud.IsGameOverVisible);
            AssertViewsMatchBoard();
        }

        [Test]
        public void Camera_ShowsTheWholeBoard()
        {
            Camera camera = Camera.main;
            Bounds bounds = _controller.BoardView.GetWorldBounds();

            foreach (Vector3 corner in new[] { bounds.min, bounds.max, new Vector3(bounds.min.x, bounds.max.y), new Vector3(bounds.max.x, bounds.min.y) })
            {
                Vector3 viewport = camera.WorldToViewportPoint(corner);
                Assert.That(viewport.x, Is.InRange(0f, 1f), $"corner {corner} is off-screen horizontally");
                Assert.That(viewport.y, Is.InRange(0f, 1f), $"corner {corner} is off-screen vertically");
            }
        }

        [UnityTest]
        public IEnumerator ValidSwap_ConsumesMove_LocksInput_AndKeepsViewsInSync()
        {
            GameSession session = _controller.Session;
            int movesBefore = session.MovesRemaining;
            Assert.IsTrue(MoveFinder.TryFindMove(session.Board, out SwapMove move));

            SwapResult result = _controller.RequestSwap(move.From, move.To);

            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual(GameState.Resolving, session.State);
            Assert.IsTrue(_controller.IsPlayingBack);
            Assert.AreEqual(SwapOutcome.InputLocked, _controller.RequestSwap(move.From, move.To).Outcome,
                "a second request during playback must be rejected");

            yield return WaitForPlayback();

            Assert.AreEqual(movesBefore - 1, session.MovesRemaining);
            Assert.Greater(session.Score, 0);
            Assert.That(session.State, Is.EqualTo(GameState.Idle).Or.EqualTo(GameState.Won).Or.EqualTo(GameState.Lost));
            AssertViewsMatchBoard();
        }

        [UnityTest]
        public IEnumerator InvalidSwap_AnimatesBack_WithoutConsumingMove()
        {
            GameSession session = _controller.Session;
            Board board = session.Board;
            SwapMove invalid = FindInvalidAdjacentSwap(board);
            int idFrom = board[invalid.From].Id;
            int idTo = board[invalid.To].Id;
            int movesBefore = session.MovesRemaining;

            SwapResult result = _controller.RequestSwap(invalid.From, invalid.To);

            Assert.AreEqual(SwapOutcome.NoMatch, result.Outcome);
            Assert.IsTrue(_controller.IsPlayingBack, "the rejected swap is still animated");
            yield return WaitForPlayback();

            Assert.AreEqual(GameState.Idle, session.State);
            Assert.AreEqual(movesBefore, session.MovesRemaining);
            Assert.AreEqual(idFrom, board[invalid.From].Id);
            Assert.AreEqual(idTo, board[invalid.To].Id);
            AssertViewsMatchBoard();
        }

        [UnityTest]
        public IEnumerator Restart_WithSameSeed_RebuildsIdenticalBoard()
        {
            const int seed = 4242;
            Assert.IsTrue(MoveFinder.TryFindMove(_controller.Session.Board, out SwapMove move));
            _controller.RequestSwap(move.From, move.To);
            yield return WaitForPlayback();

            Assert.IsTrue(_controller.StartNewGame(seed));

            var reference = new GameSession(_controller.Session.Settings);
            reference.StartNewGame(seed);
            Assert.AreEqual(reference.Board.ToString(), _controller.Session.Board.ToString());
            Assert.AreEqual(0, _controller.Session.Score);
            Assert.AreEqual(_controller.Session.Settings.MoveLimit, _controller.Session.MovesRemaining);
            AssertViewsMatchBoard();
        }

        [UnityTest]
        public IEnumerator Restart_IsIgnoredDuringPlayback()
        {
            Assert.IsTrue(MoveFinder.TryFindMove(_controller.Session.Board, out SwapMove move));
            _controller.RequestSwap(move.From, move.To);

            Assert.IsFalse(_controller.StartNewGame(1), "restart must not interrupt a cascade");
            yield return WaitForPlayback();
            Assert.IsTrue(_controller.StartNewGame(1));
        }

        [UnityTest]
        public IEnumerator PlayingUntilGameOver_ShowsGameOverPanel()
        {
            GameSession session = _controller.Session;
            int guard = session.Settings.MoveLimit + 1;

            while (!session.IsGameOver && guard-- > 0)
            {
                Assert.IsTrue(MoveFinder.TryFindMove(session.Board, out SwapMove move));
                _controller.RequestSwap(move.From, move.To);
                yield return WaitForPlayback();
            }

            Assert.IsTrue(session.IsGameOver, "the game must end within the move limit");
            Assert.IsTrue(_controller.Hud.IsGameOverVisible);
            Assert.AreEqual(SwapOutcome.InputLocked, _controller.RequestSwap(new GridPosition(0, 0), new GridPosition(1, 0)).Outcome);

            _controller.Hud.RetryButton.onClick.Invoke();
            Assert.AreEqual(GameState.Idle, session.State);
            Assert.AreEqual(0, _controller.LevelIndex, "Retry replays the same level");
            Assert.AreEqual(session.Settings.MoveLimit, session.MovesRemaining);
            Assert.IsFalse(_controller.Hud.IsGameOverVisible);
        }

        [UnityTest]
        public IEnumerator ReshufflePlayback_MovesEveryViewToItsNewCell()
        {
            // Show a deadlocked board, reshuffle it in the domain, then replay only the shuffle.
            Board board = CreateDeadlockedBoard(8, 8);
            BoardView view = _controller.BoardView;
            view.Build(board);

            var random = new Pcg32Random(17);
            var factory = new TileFactory(6, random);
            ShuffleResult shuffle = new BoardShuffler(random, new BoardGenerator(factory)).Shuffle(board);
            SwapResult result = SwapResult.Succeeded(new SwapMove(new GridPosition(0, 0), new GridPosition(1, 0)),
                System.Array.Empty<CascadeStep>(), shuffle, 0);

            yield return view.PlaySwap(result);

            Assert.IsFalse(shuffle.Regenerated);
            AssertViewsMatchBoard(board);
        }

        [UnityTest]
        public IEnumerator ColourBombSwap_ClearsAColour_AndKeepsViewsInSync()
        {
            Board board = _controller.Session.Board;
            var bombCell = new GridPosition(3, 3);
            var partnerCell = new GridPosition(4, 3);
            board[bombCell] = new Tile(900001, Tile.NoType, SpecialKind.ColorBomb);
            _controller.BoardView.Build(board);
            Assert.AreEqual(SpecialKind.ColorBomb, _controller.BoardView.GetViewAt(bombCell).Special);

            SwapResult result = _controller.RequestSwap(bombCell, partnerCell);

            Assert.IsTrue(result.IsSuccess, "a colour bomb swap needs no match");
            Assert.IsTrue(result.Cascades[0].Activations[0].Source.Special == SpecialKind.ColorBomb);
            yield return WaitForPlayback();
            AssertViewsMatchBoard();
        }

        [UnityTest]
        public IEnumerator RocketAndBombCombo_PlaysBack_AndKeepsViewsInSync()
        {
            Board board = _controller.Session.Board;
            board[2, 4] = new Tile(900002, 0, SpecialKind.RocketHorizontal);
            board[3, 4] = new Tile(900003, 1, SpecialKind.Bomb);
            _controller.BoardView.Build(board);
            int scoreBefore = _controller.Session.Score;

            SwapResult result = _controller.RequestSwap(new GridPosition(2, 4), new GridPosition(3, 4));

            Assert.IsTrue(result.IsSuccess);
            Assert.IsTrue(result.Cascades[0].Activations[0].IsCombo);
            yield return WaitForPlayback();
            Assert.Greater(_controller.Session.Score, scoreBefore);
            AssertViewsMatchBoard();
        }

        [UnityTest]
        public IEnumerator BlockerLevel_ShowsBlockers_AndUpdatesThemAfterPlay()
        {
            int blockerLevel = FindLevelWithBlockers();
            Assert.IsTrue(_controller.LoadLevel(blockerLevel, 31));
            Board board = _controller.Session.Board;
            Assert.Greater(board.CountBlockers(), 0);
            AssertBlockersShown(board);
            Assert.AreEqual(_controller.Config.GetLevel(blockerLevel).Goals.Count, _controller.Hud.GoalLabels.Count);

            // Play until a blocker is hit, then the view must show the new layer counts.
            int startBlockers = TotalLayers(board);
            for (int turn = 0; turn < 10 && TotalLayers(board) == startBlockers && !_controller.Session.IsGameOver; turn++)
            {
                Assert.IsTrue(_controller.Session.TryGetHint(out SwapMove move));
                _controller.RequestSwap(move.From, move.To);
                yield return WaitForPlayback();
            }

            Assert.Less(TotalLayers(board), startBlockers, "ten hinted moves should hit at least one blocker");
            AssertBlockersShown(board);
            AssertViewsMatchBoard();
        }

        [UnityTest]
        public IEnumerator Hint_IsShownWhenIdle_AndHiddenBySwap()
        {
            Assert.IsTrue(_controller.ShowHint());
            Assert.IsTrue(_controller.BoardView.IsHintVisible);

            Assert.IsTrue(_controller.Session.TryGetHint(out SwapMove move));
            _controller.RequestSwap(move.From, move.To);
            Assert.IsFalse(_controller.BoardView.IsHintVisible, "starting playback hides the hint");
            yield return WaitForPlayback();
        }

        [Test]
        public void GameOverAfterWin_ShowsStars_AndOffersTheNextLevel_ButNotOnTheLastOne()
        {
            HudView hud = _controller.Hud;
            hud.SetLevel(0, 3, "First");
            hud.ShowGameOver(true, 100, 2, true);
            Assert.IsTrue(hud.IsNextLevelOfferedOnGameOver);
            Assert.AreEqual(2, hud.ShownStars);
            Assert.IsTrue(hud.IsNewBestShown);

            hud.ShowGameOver(false, 100, 0, false);
            Assert.IsFalse(hud.IsNextLevelOfferedOnGameOver, "no next level after a loss");
            Assert.AreEqual(0, hud.ShownStars);
            Assert.IsFalse(hud.IsNewBestShown);
            Assert.IsTrue(hud.RetryButton.gameObject.activeInHierarchy);
            Assert.IsTrue(hud.GameOverLevelsButton.gameObject.activeInHierarchy);

            hud.SetLevel(2, 3, "Last");
            hud.ShowGameOver(true, 100, 3, false);
            Assert.IsFalse(hud.IsNextLevelOfferedOnGameOver, "the last level has no next one");
            hud.HideGameOver();
        }

        private int FindLevelWithBlockers()
        {
            for (int i = 0; i < _controller.Config.LevelCount; i++)
            {
                if (_controller.Config.GetLevel(i).BlockerRows.Count > 0) return i;
            }

            Assert.Fail("No level with blockers is configured.");
            return -1;
        }

        private static int TotalLayers(Board board) => board.AllPositions().Sum(board.GetBlockerLayers);

        private void AssertBlockersShown(Board board)
        {
            foreach (GridPosition position in board.AllPositions())
            {
                Assert.AreEqual(board.GetBlockerLayers(position), _controller.BoardView.GetShownBlockerLayers(position),
                    $"blocker layers at {position}");
            }
        }

        private IEnumerator WaitForPlayback()
        {
            float deadline = Time.realtimeSinceStartup + PlaybackTimeoutSeconds;
            while (_controller.IsPlayingBack)
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Swap playback did not finish in time.");
                yield return null;
            }
        }

        private void AssertViewsMatchBoard(Board board = null)
        {
            board ??= _controller.Session.Board;
            BoardView boardView = _controller.BoardView;
            Assert.AreEqual(board.Width * board.Height, boardView.ActiveTileCount, "stray or missing tile views");

            foreach (GridPosition position in board.AllPositions())
            {
                TileView view = boardView.GetViewAt(position);
                Assert.IsNotNull(view, $"no view at {position}");
                Assert.AreEqual(board[position].Id, view.TileId, $"wrong tile view at {position}");
                Assert.AreEqual(board[position].Type, view.TileType);
                Assert.AreEqual(board[position].Special, view.Special, $"wrong special at {position}");
                Vector3 expected = boardView.GetCellWorldPosition(position);
                Assert.Less((view.transform.position - expected).sqrMagnitude, 1e-6f, $"view at {position} is not on its cell");
                Assert.IsTrue(view.gameObject.activeInHierarchy);
            }
        }

        private static SwapMove FindInvalidAdjacentSwap(Board board)
        {
            foreach (GridPosition position in board.AllPositions())
            {
                GridPosition right = position + GridPosition.Right;
                if (board.Contains(right) && !MoveFinder.IsValidSwap(board, position, right))
                {
                    return new SwapMove(position, right);
                }
            }

            Assert.Fail("No invalid adjacent swap on the board.");
            return default;
        }

        private static Board CreateDeadlockedBoard(int width, int height)
        {
            var board = new Board(width, height);
            int id = 10000;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    board[x, y] = new Tile(id++, (x + 2 * y) % 6);
                }
            }

            Assert.IsFalse(MoveFinder.HasValidMove(board));
            return board;
        }
    }
}
