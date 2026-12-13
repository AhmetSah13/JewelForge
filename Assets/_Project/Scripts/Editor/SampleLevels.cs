using System;
using JewelForge.Core;
using JewelForge.Gameplay;

namespace JewelForge.Editor
{
    /// <summary>Data of one shipped sample level, written to a <see cref="LevelConfig"/> asset by the content builder.</summary>
    public sealed class SampleLevelDefinition
    {
        public string FileName;
        public string DisplayName;
        public int Width = 8;
        public int Height = 8;
        public int TileTypes = 6;
        public int MoveLimit;
        public LevelConfig.GoalEntry[] Goals = Array.Empty<LevelConfig.GoalEntry>();
        public string[] BlockerRows = Array.Empty<string>();
        public string[] TileRows = Array.Empty<string>();
        public int TwoStarScore;
        public int ThreeStarScore;

        /// <summary>The sample's file name doubles as its stable progress id.</summary>
        public string LevelId => FileName;
    }

    /// <summary>
    /// The fifteen shipped levels, in play order. Levels 1-3 are the Phase 2 samples (unchanged).
    /// Difficulty rises through board size, fewer moves, layered blockers, starting-tile patterns
    /// and combined goals; moves and stars were tuned with <see cref="LevelSimulator"/> (see
    /// docs/PROJECT_STATUS.md). Gem types: 0 Ember, 1 Amber, 2 Leaf, 3 Tide, 4 Orchid, 5 Frost.
    /// </summary>
    public static class SampleLevels
    {
        public static SampleLevelDefinition[] Create()
        {
            return new[]
            {
                new SampleLevelDefinition
                {
                    FileName = "Level01_FirstSparks", DisplayName = "First Sparks", MoveLimit = 20,
                    Goals = new[] { Score(1500), Collect(0, 15) },
                    TwoStarScore = 1750, ThreeStarScore = 2250,
                },
                new SampleLevelDefinition
                {
                    FileName = "Level02_FrozenGarden", DisplayName = "Frozen Garden", MoveLimit = 30,
                    Goals = new[] { Blockers(), Score(1500) },
                    BlockerRows = new[]
                    {
                        "........",
                        "........",
                        "..1111..",
                        ".112211.",
                        ".112211.",
                        "..1111..",
                        "........",
                        "........",
                    },
                    TwoStarScore = 3850, ThreeStarScore = 4950,
                },
                new SampleLevelDefinition
                {
                    FileName = "Level03_CrystalVault", DisplayName = "Crystal Vault", MoveLimit = 30,
                    Goals = new[] { Blockers(), Collect(3, 18), Score(2500) },
                    BlockerRows = new[]
                    {
                        "........",
                        "..1..1..",
                        "...11...",
                        ".1.22.1.",
                        ".1.22.1.",
                        "...11...",
                        "..1..1..",
                        "........",
                    },
                    TwoStarScore = 3750, ThreeStarScore = 4950,
                },
                new SampleLevelDefinition
                {
                    FileName = "Level04_AmberSteps", DisplayName = "Amber Steps", MoveLimit = 21,
                    Goals = new[] { Collect(1, 25), Score(2000) },
                    TwoStarScore = 2500, ThreeStarScore = 3100,
                },
                new SampleLevelDefinition
                {
                    FileName = "Level05_NarrowPass", DisplayName = "Narrow Pass", Width = 7, Height = 9, TileTypes = 5, MoveLimit = 20,
                    Goals = new[] { Blockers(), Collect(2, 25) },
                    BlockerRows = new[]
                    {
                        ".......",
                        ".......",
                        ".......",
                        ".......",
                        ".......",
                        ".......",
                        ".......",
                        "1111111",
                        "1111111",
                    },
                    TwoStarScore = 4100, ThreeStarScore = 6250,
                },
                new SampleLevelDefinition
                {
                    FileName = "Level06_Mosaic", DisplayName = "Mosaic", MoveLimit = 20,
                    Goals = new[] { Collect(0, 30), Collect(3, 30) },
                    TileRows = new[]
                    {
                        "........",
                        "........",
                        "..0303..",
                        "..3030..",
                        "..0303..",
                        "..3030..",
                        "........",
                        "........",
                    },
                    TwoStarScore = 2950, ThreeStarScore = 3650,
                },
                new SampleLevelDefinition
                {
                    FileName = "Level07_DeepFreeze", DisplayName = "Deep Freeze", MoveLimit = 35,
                    Goals = new[] { Blockers(), Score(2500) },
                    BlockerRows = new[]
                    {
                        "........",
                        "........",
                        "........",
                        "........",
                        "1......1",
                        "11....11",
                        "11111111",
                        "11111111",
                    },
                    TwoStarScore = 4300, ThreeStarScore = 5700,
                },
                new SampleLevelDefinition
                {
                    FileName = "Level08_TwinTowers", DisplayName = "Twin Towers", Width = 9, Height = 9, MoveLimit = 34,
                    Goals = new[] { Blockers(), Collect(4, 20) },
                    BlockerRows = new[]
                    {
                        ".1.....1.",
                        ".1.....1.",
                        ".1.....1.",
                        ".1.....1.",
                        ".2.....2.",
                        ".1.....1.",
                        ".1.....1.",
                        ".1.....1.",
                        ".1.....1.",
                    },
                    TwoStarScore = 5450, ThreeStarScore = 7100,
                },
                new SampleLevelDefinition
                {
                    FileName = "Level09_EmberCore", DisplayName = "Ember Core", MoveLimit = 27,
                    Goals = new[] { Blockers(), Collect(0, 24), Score(3000) },
                    BlockerRows = new[]
                    {
                        "........",
                        "........",
                        "..1111..",
                        "..1331..",
                        "..1331..",
                        "..1111..",
                        "........",
                        "........",
                    },
                    TileRows = new[]
                    {
                        "........",
                        ".0....0.",
                        "........",
                        "........",
                        "........",
                        "........",
                        ".0....0.",
                        "........",
                    },
                    TwoStarScore = 3650, ThreeStarScore = 4750,
                },
                new SampleLevelDefinition
                {
                    FileName = "Level10_Checkerboard", DisplayName = "Checkerboard", Width = 9, Height = 9, TileTypes = 5, MoveLimit = 27,
                    Goals = new[] { Blockers(), Score(3500) },
                    BlockerRows = new[]
                    {
                        "1.1.1.1.1",
                        ".2.2.2.2.",
                        "1.1.1.1.1",
                        ".2.2.2.2.",
                        "1.1.1.1.1",
                        ".2.2.2.2.",
                        "1.1.1.1.1",
                        ".2.2.2.2.",
                        "1.1.1.1.1",
                    },
                    TwoStarScore = 10750, ThreeStarScore = 14400,
                },
                new SampleLevelDefinition
                {
                    FileName = "Level11_TideLocks", DisplayName = "Tide Locks", MoveLimit = 24,
                    Goals = new[] { Blockers(), Collect(3, 25) },
                    BlockerRows = new[]
                    {
                        "........",
                        ".1....1.",
                        "..1..1..",
                        "...22...",
                        "...22...",
                        "..1..1..",
                        ".1....1.",
                        "........",
                    },
                    TileRows = new[]
                    {
                        "........",
                        "........",
                        "..3..3..",
                        "........",
                        "........",
                        "..3..3..",
                        "........",
                        "........",
                    },
                    TwoStarScore = 3600, ThreeStarScore = 4650,
                },
                new SampleLevelDefinition
                {
                    FileName = "Level12_GlacierWall", DisplayName = "Glacier Wall", Width = 9, Height = 8, MoveLimit = 30,
                    Goals = new[] { Blockers(), Score(4000) },
                    BlockerRows = new[]
                    {
                        "....2....",
                        "....3....",
                        "....3....",
                        "...222...",
                        "...222...",
                        "..11111..",
                        "..11111..",
                        "..11111..",
                    },
                    TwoStarScore = 4950, ThreeStarScore = 6100,
                },
                new SampleLevelDefinition
                {
                    FileName = "Level13_PrismField", DisplayName = "Prism Field", Width = 7, Height = 7, MoveLimit = 20,
                    Goals = new[] { Collect(2, 22), Collect(4, 22), Score(2200) },
                    TileRows = new[]
                    {
                        ".......",
                        ".2...4.",
                        ".......",
                        "...2...",
                        ".......",
                        ".4...2.",
                        ".......",
                    },
                    TwoStarScore = 2400, ThreeStarScore = 2750,
                },
                new SampleLevelDefinition
                {
                    FileName = "Level14_FrozenForge", DisplayName = "Frozen Forge", Width = 9, Height = 9, MoveLimit = 34,
                    Goals = new[] { Blockers(), Collect(5, 25), Score(4500) },
                    BlockerRows = new[]
                    {
                        ".........",
                        ".2.....2.",
                        "..2...2..",
                        "...222...",
                        "...232...",
                        "...222...",
                        "..2...2..",
                        ".2.....2.",
                        ".........",
                    },
                    TwoStarScore = 6700, ThreeStarScore = 8750,
                },
                new SampleLevelDefinition
                {
                    FileName = "Level15_HeartOfTheForge", DisplayName = "Heart of the Forge", Width = 9, Height = 9, MoveLimit = 37,
                    Goals = new[] { Blockers(), Collect(0, 30), Score(5000) },
                    BlockerRows = new[]
                    {
                        "1.......1",
                        ".1.....1.",
                        "..22222..",
                        "..2...2..",
                        "..2...2..",
                        "..2...2..",
                        "..32223..",
                        ".1.....1.",
                        "1.......1",
                    },
                    TileRows = new[]
                    {
                        ".........",
                        ".........",
                        ".........",
                        "...0.0...",
                        ".........",
                        "...0.0...",
                        ".........",
                        ".........",
                        ".........",
                    },
                    TwoStarScore = 7400, ThreeStarScore = 9050,
                },
            };
        }

        private static LevelConfig.GoalEntry Score(int target) => new LevelConfig.GoalEntry { kind = GoalKind.Score, amount = target };

        private static LevelConfig.GoalEntry Collect(int tileType, int count) =>
            new LevelConfig.GoalEntry { kind = GoalKind.CollectTiles, tileType = tileType, amount = count };

        private static LevelConfig.GoalEntry Blockers() => new LevelConfig.GoalEntry { kind = GoalKind.ClearBlockers };
    }
}
