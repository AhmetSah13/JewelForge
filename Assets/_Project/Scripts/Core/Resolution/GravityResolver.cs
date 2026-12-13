using System;
using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>Drops tiles into empty cells below them and refills each column from the top.</summary>
    public static class GravityResolver
    {
        public static GravityResult Apply(Board board, TileFactory factory)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            if (factory == null) throw new ArgumentNullException(nameof(factory));

            var falls = new List<TileMove>();
            var spawns = new List<TileSpawn>();

            for (int x = 0; x < board.Width; x++)
            {
                int writeY = 0;
                for (int y = 0; y < board.Height; y++)
                {
                    Tile tile = board[x, y];
                    if (tile == null) continue;

                    if (y != writeY)
                    {
                        board[x, writeY] = tile;
                        board[x, y] = null;
                        falls.Add(new TileMove(tile, new GridPosition(x, y), new GridPosition(x, writeY)));
                    }

                    writeY++;
                }

                // New tiles stack above the board in the same order they land, so they all fall
                // the same distance: the number of empty cells in this column.
                int dropDistance = board.Height - writeY;
                for (int y = writeY; y < board.Height; y++)
                {
                    Tile spawned = factory.CreateRandom();
                    board[x, y] = spawned;
                    spawns.Add(new TileSpawn(spawned, new GridPosition(x, y), dropDistance));
                }
            }

            return new GravityResult(falls, spawns);
        }
    }
}
