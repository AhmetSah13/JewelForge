using System;
using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>
    /// Resolves deadlocks: rearranges the existing tiles until the board has no matches and at
    /// least one valid move. If that fails (e.g. too few distinct types left), the board is
    /// regenerated with new tiles.
    /// </summary>
    public sealed class BoardShuffler
    {
        public const int DefaultMaxShuffleAttempts = 50;

        private readonly IRandomSource _random;
        private readonly BoardGenerator _fallbackGenerator;
        private readonly int _maxAttempts;

        public BoardShuffler(IRandomSource random, BoardGenerator fallbackGenerator,
            int maxAttempts = DefaultMaxShuffleAttempts)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _fallbackGenerator = fallbackGenerator ?? throw new ArgumentNullException(nameof(fallbackGenerator));
            if (maxAttempts < 1) throw new ArgumentOutOfRangeException(nameof(maxAttempts));
            _maxAttempts = maxAttempts;
        }

        public ShuffleResult Shuffle(Board board)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            if (!board.IsFull()) throw new InvalidOperationException("Only a full board can be shuffled.");

            var tiles = new List<Tile>(board.Width * board.Height);
            foreach (GridPosition position in board.AllPositions())
            {
                tiles.Add(board[position]);
            }

            for (int attempt = 0; attempt < _maxAttempts; attempt++)
            {
                FisherYates(tiles);
                Place(board, tiles);
                if (!MatchFinder.HasAnyMatch(board) && MoveFinder.HasValidMove(board))
                {
                    return new ShuffleResult(CollectPlacements(board), regenerated: false);
                }
            }

            _fallbackGenerator.Fill(board);
            return new ShuffleResult(CollectPlacements(board), regenerated: true);
        }

        private void FisherYates(List<Tile> tiles)
        {
            for (int i = tiles.Count - 1; i > 0; i--)
            {
                int j = _random.NextInt(i + 1);
                (tiles[i], tiles[j]) = (tiles[j], tiles[i]);
            }
        }

        private static void Place(Board board, List<Tile> tiles)
        {
            int index = 0;
            foreach (GridPosition position in board.AllPositions())
            {
                board[position] = tiles[index++];
            }
        }

        private static List<TilePlacement> CollectPlacements(Board board)
        {
            var placements = new List<TilePlacement>(board.Width * board.Height);
            foreach (GridPosition position in board.AllPositions())
            {
                placements.Add(new TilePlacement(board[position], position));
            }

            return placements;
        }
    }
}
