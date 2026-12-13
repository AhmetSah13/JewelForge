using System;
using System.Collections.Generic;
using JewelForge.Core;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>
    /// One level: board size and gem variety, move budget, goals, star thresholds, optional fixed
    /// seed, and the readable blocker and starting-tile layouts. Edited with the Level Editor window
    /// (JewelForge > Level Editor) or the Inspector.
    /// </summary>
    [CreateAssetMenu(menuName = "JewelForge/Level Config", fileName = "Level")]
    public sealed class LevelConfig : ScriptableObject
    {
        public const int MinBoardSize = GameSessionSettings.MinBoardSize;
        public const int MaxBoardSize = 12;

        [Serializable]
        public struct GoalEntry
        {
            public GoalKind kind;
            [Tooltip("Score: target points. Collect: number of gems. Clear Blockers: ignored (every blocker).")]
            [Min(0)] public int amount;
            [Tooltip("Gem type to collect (Collect goals only).")]
            [Min(0)] public int tileType;
        }

        [Tooltip("Stable identifier used by saved progress. Assigned automatically; never reuse it for another level.")]
        [SerializeField] private string levelId = string.Empty;
        [SerializeField] private string displayName = "Level";

        [Header("Board")]
        [SerializeField, Range(MinBoardSize, MaxBoardSize)] private int width = 8;
        [SerializeField, Range(MinBoardSize, MaxBoardSize)] private int height = 8;
        [Tooltip("Number of distinct gem types in play. Must not exceed the tile theme's entries.")]
        [SerializeField, Range(GameSessionSettings.MinTileTypes, 6)] private int tileTypeCount = 6;
        [Tooltip("Start every attempt from the same board (and refills). Otherwise a new seed is drawn per attempt.")]
        [SerializeField] private bool useFixedSeed;
        [SerializeField] private int fixedSeed = 1;

        [Header("Rules")]
        [SerializeField, Min(1)] private int moveLimit = 20;
        [SerializeField] private GoalEntry[] goals = { new GoalEntry { kind = GoalKind.Score, amount = 1500 } };

        [Header("Stars (0 and 0 = not set: a win earns one star)")]
        [SerializeField, Min(0)] private int twoStarScore;
        [SerializeField, Min(0)] private int threeStarScore;

        [Header("Layouts (one row per board row, top row first)")]
        [Tooltip("'.' = no blocker, '1'-'3' = blocker layers. Leave empty for no blockers.")]
        [SerializeField] private string[] blockerRows = Array.Empty<string>();
        [Tooltip("'.' = random gem, '0'-'9' = gem of that type. Leave empty for a fully random board.")]
        [SerializeField] private string[] tileRows = Array.Empty<string>();

        public string LevelId => levelId;
        public string DisplayName => displayName;
        public int Width => width;
        public int Height => height;
        public int TileTypeCount => tileTypeCount;
        public bool UseFixedSeed => useFixedSeed;
        public int FixedSeed => fixedSeed;
        public int MoveLimit => moveLimit;
        public IReadOnlyList<GoalEntry> Goals => goals;
        public int TwoStarScore => twoStarScore;
        public int ThreeStarScore => threeStarScore;
        public IReadOnlyList<string> BlockerRows => blockerRows;
        public IReadOnlyList<string> TileRows => tileRows;

        public List<LevelGoal> CreateGoals()
        {
            var result = new List<LevelGoal>(goals.Length);
            foreach (GoalEntry entry in goals)
            {
                switch (entry.kind)
                {
                    case GoalKind.Score: result.Add(LevelGoal.Score(entry.amount)); break;
                    case GoalKind.CollectTiles: result.Add(LevelGoal.CollectTiles(entry.tileType, entry.amount)); break;
                    case GoalKind.ClearBlockers: result.Add(LevelGoal.ClearBlockers()); break;
                    default: throw new InvalidOperationException($"{name}: unknown goal kind {entry.kind}.");
                }
            }

            return result;
        }

        public List<BlockerPlacement> CreateBlockers()
        {
            try
            {
                return BlockerLayout.Parse(blockerRows, width, height);
            }
            catch (FormatException exception)
            {
                throw new InvalidOperationException($"{name}: {exception.Message}", exception);
            }
        }

        public List<TilePreset> CreateInitialTiles()
        {
            try
            {
                return TileLayout.Parse(tileRows, width, height);
            }
            catch (FormatException exception)
            {
                throw new InvalidOperationException($"{name}: {exception.Message}", exception);
            }
        }

        /// <summary>
        /// Converts the level into validated domain settings. Throws <see cref="InvalidOperationException"/>
        /// naming the level when its data is inconsistent.
        /// </summary>
        public GameSessionSettings CreateSessionSettings(ScoringRules scoring)
        {
            try
            {
                return new GameSessionSettings(width, height, tileTypeCount, moveLimit, CreateGoals(), scoring, CreateBlockers(),
                    CreateInitialTiles(), StarThresholds.FromLevelData(twoStarScore, threeStarScore));
            }
            catch (ArgumentException exception)
            {
                throw new InvalidOperationException($"{name}: {exception.Message}", exception);
            }
        }
    }
}
