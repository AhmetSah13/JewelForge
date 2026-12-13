using JewelForge.Core;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Maps grid cells to board-local positions. The board is centred on its transform.</summary>
    public readonly struct BoardLayout
    {
        public BoardLayout(int width, int height, float cellSize)
        {
            Width = width;
            Height = height;
            CellSize = cellSize;
        }

        public int Width { get; }
        public int Height { get; }
        public float CellSize { get; }
        public Vector2 Size => new Vector2(Width * CellSize, Height * CellSize);

        public Vector3 ToLocal(GridPosition position)
        {
            return ToLocal(position.X, position.Y);
        }

        /// <summary>Accepts fractional/out-of-board rows, e.g. spawn points above the top edge.</summary>
        public Vector3 ToLocal(float x, float y)
        {
            return new Vector3((x - (Width - 1) * 0.5f) * CellSize, (y - (Height - 1) * 0.5f) * CellSize, 0f);
        }

        public bool TryToGrid(Vector2 local, out GridPosition position)
        {
            int x = Mathf.FloorToInt(local.x / CellSize + Width * 0.5f);
            int y = Mathf.FloorToInt(local.y / CellSize + Height * 0.5f);
            position = new GridPosition(x, y);
            return x >= 0 && x < Width && y >= 0 && y < Height;
        }
    }
}
