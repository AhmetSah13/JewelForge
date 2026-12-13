using System;
using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>
    /// Fills boards that start without matches and with at least one valid move.
    /// </summary>
    public sealed class BoardGenerator
    {
        public const int DefaultMaxAttempts = 100;

        private readonly TileFactory _factory;
        private readonly int _maxAttempts;

        public BoardGenerator(TileFactory factory, int maxAttempts = DefaultMaxAttempts)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            if (maxAttempts < 1) throw new ArgumentOutOfRangeException(nameof(maxAttempts));
            _maxAttempts = maxAttempts;
        }

        public Board Create(int width, int height) => Create(width, height, null);

        /// <summary>
        /// Creates a board whose <paramref name="presets"/> cells hold the given gem types and whose
        /// other cells are random. Presets must not form a match themselves (see <see cref="GameSessionSettings"/>).
        /// </summary>
        public Board Create(int width, int height, IReadOnlyList<TilePreset> presets)
        {
            var board = new Board(width, height);
            Fill(board, presets);
            return board;
        }

        /// <summary>
        /// Replaces every cell of <paramref name="board"/> with fresh tiles.
        /// Each cell excludes the types that would complete a run with tiles already placed, so no
        /// match can exist after the pass. A board without a valid move is rejected and refilled,
        /// which consumes more random numbers but stays deterministic.
        /// </summary>
        public void Fill(Board board) => Fill(board, null);

        public void Fill(Board board, IReadOnlyList<TilePreset> presets)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));

            for (int attempt = 0; attempt < _maxAttempts; attempt++)
            {
                FillWithoutMatches(board, presets);
                if (MoveFinder.HasValidMove(board)) return;
            }

            throw new InvalidOperationException(
                $"Could not generate a playable {board.Width}x{board.Height} board with {_factory.TileTypeCount} tile types " +
                $"in {_maxAttempts} attempts. Use a larger board, more tile types or fewer starting tiles.");
        }

        private void FillWithoutMatches(Board board, IReadOnlyList<TilePreset> presets)
        {
            board.Clear();
            var isPreset = new bool[board.Width, board.Height];
            if (presets != null)
            {
                foreach (TilePreset preset in presets)
                {
                    board[preset.Position] = _factory.Create(preset.Type);
                    isPreset[preset.Position.X, preset.Position.Y] = true;
                }
            }

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (isPreset[x, y]) continue;

                    // Without presets the cells to the right and above are still empty, so only the
                    // "two left" and "two below" pairs can exclude a type (the Phase 1 behaviour).
                    long excluded =
                        TileFactory.TypeBit(RunTypeOfTwo(board, x - 1, y, x - 2, y)) |
                        TileFactory.TypeBit(RunTypeOfTwo(board, x - 1, y, x + 1, y)) |
                        TileFactory.TypeBit(RunTypeOfTwo(board, x + 1, y, x + 2, y)) |
                        TileFactory.TypeBit(RunTypeOfTwo(board, x, y - 1, x, y - 2)) |
                        TileFactory.TypeBit(RunTypeOfTwo(board, x, y - 1, x, y + 1)) |
                        TileFactory.TypeBit(RunTypeOfTwo(board, x, y + 1, x, y + 2));
                    board[x, y] = _factory.CreateRandomExcludingMask(excluded);
                }
            }
        }

        /// <summary>Type shared by the two cells, or -1 when they differ, are empty or are outside the board.</summary>
        private static int RunTypeOfTwo(Board board, int x1, int y1, int x2, int y2)
        {
            if (!board.Contains(x1, y1) || !board.Contains(x2, y2)) return -1;

            Tile first = board[x1, y1];
            Tile second = board[x2, y2];
            if (first == null || second == null || first.Type != second.Type) return -1;
            return first.Type;
        }
    }
}
