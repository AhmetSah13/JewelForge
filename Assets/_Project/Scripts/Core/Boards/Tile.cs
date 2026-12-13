namespace JewelForge.Core
{
    /// <summary>Power a tile carries in addition to (or, for the colour bomb, instead of) its colour.</summary>
    public enum SpecialKind
    {
        None,
        /// <summary>Clears its whole row. Created by a horizontal match of four.</summary>
        RocketHorizontal,
        /// <summary>Clears its whole column. Created by a vertical match of four.</summary>
        RocketVertical,
        /// <summary>Clears the surrounding area. Created by a T or L shaped match.</summary>
        Bomb,
        /// <summary>Colourless; clears every tile of one colour. Created by a match of five in a row.</summary>
        ColorBomb
    }

    /// <summary>
    /// A single gem on the board. The <see cref="Id"/> is unique per game session so the
    /// presentation layer can track which visual belongs to which tile while it moves.
    /// Tiles are immutable: a match that creates a special gem replaces the tiles with a new one.
    /// </summary>
    public sealed class Tile
    {
        /// <summary><see cref="Type"/> of a colourless tile (the colour bomb); it never forms a match.</summary>
        public const int NoType = -1;

        public Tile(int id, int type, SpecialKind special = SpecialKind.None)
        {
            Id = id;
            Type = special == SpecialKind.ColorBomb ? NoType : type;
            Special = special;
        }

        public int Id { get; }

        /// <summary>Zero-based gem type (colour/shape), or <see cref="NoType"/>. Tiles of equal type match.</summary>
        public int Type { get; }

        public SpecialKind Special { get; }

        public bool IsSpecial => Special != SpecialKind.None;

        public bool IsMatchable => Type != NoType;

        public override string ToString() => IsSpecial ? $"Tile#{Id}(T{Type},{Special})" : $"Tile#{Id}(T{Type})";
    }
}
