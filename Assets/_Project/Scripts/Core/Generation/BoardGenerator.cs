using System;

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

        public Board Create(int width, int height)
        {
            var board = new Board(width, height);
            Fill(board);
            return board;
        }

        /// <summary>
        /// Replaces every cell of <paramref name="board"/> with fresh tiles.
        /// Each cell excludes the type that would complete a run with its two left or two lower
        /// neighbours, so no match can exist after the pass. A board without a valid move is
        /// rejected and refilled, which consumes more random numbers but stays deterministic.
        /// </summary>
        public void Fill(Board board)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));

            for (int attempt = 0; attempt < _maxAttempts; attempt++)
            {
                FillWithoutMatches(board);
                if (MoveFinder.HasValidMove(board)) return;
            }

            throw new InvalidOperationException(
                $"Could not generate a playable {board.Width}x{board.Height} board with {_factory.TileTypeCount} tile types " +
                $"in {_maxAttempts} attempts. Use a larger board or more tile types.");
        }

        private void FillWithoutMatches(Board board)
        {
            board.Clear();
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    int excludedHorizontal = RunTypeOfTwo(board, x - 1, y, x - 2, y);
                    int excludedVertical = RunTypeOfTwo(board, x, y - 1, x, y - 2);
                    board[x, y] = _factory.CreateRandomExcluding(excludedHorizontal, excludedVertical);
                }
            }
        }

        /// <summary>Type shared by the two cells, or -1 when they differ or are outside the board.</summary>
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
