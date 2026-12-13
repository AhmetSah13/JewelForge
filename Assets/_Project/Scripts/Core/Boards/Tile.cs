namespace JewelForge.Core
{
    /// <summary>
    /// A single gem on the board. The <see cref="Id"/> is unique per game session so the
    /// presentation layer can track which visual belongs to which tile while it moves.
    /// </summary>
    public sealed class Tile
    {
        public Tile(int id, int type)
        {
            Id = id;
            Type = type;
        }

        public int Id { get; }

        /// <summary>Zero-based gem type (colour/shape). Tiles of equal type match.</summary>
        public int Type { get; }

        public override string ToString() => $"Tile#{Id}(T{Type})";
    }
}
