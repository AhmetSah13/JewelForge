using System;
using System.Collections.Generic;
using JewelForge.Core;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>One level: move budget, goals and blocker layout. The board size comes from <see cref="GameConfig"/>.</summary>
    [CreateAssetMenu(menuName = "JewelForge/Level Config", fileName = "Level")]
    public sealed class LevelConfig : ScriptableObject
    {
        [Serializable]
        public struct GoalEntry
        {
            public GoalKind kind;
            [Tooltip("Score: target points. Collect: number of gems. Clear Blockers: ignored (every blocker).")]
            [Min(0)] public int amount;
            [Tooltip("Gem type to collect (Collect goals only).")]
            [Min(0)] public int tileType;
        }

        [SerializeField] private string displayName = "Level";
        [SerializeField, Min(1)] private int moveLimit = 20;
        [SerializeField] private GoalEntry[] goals = { new GoalEntry { kind = GoalKind.Score, amount = 1500 } };

        [Tooltip("One row per board row, top row first. '.' = no blocker, '1'-'3' = blocker layers. Leave empty for no blockers.")]
        [SerializeField] private string[] blockerRows = Array.Empty<string>();

        public string DisplayName => displayName;
        public int MoveLimit => moveLimit;
        public IReadOnlyList<GoalEntry> Goals => goals;
        public IReadOnlyList<string> BlockerRows => blockerRows;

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

        public List<BlockerPlacement> CreateBlockers(int width, int height)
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
    }
}
