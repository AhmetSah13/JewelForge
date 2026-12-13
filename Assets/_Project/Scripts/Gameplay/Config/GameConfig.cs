using System;
using JewelForge.Core;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Animation timings, in seconds unless noted.</summary>
    [Serializable]
    public sealed class AnimationSettings
    {
        [Min(0.01f)] public float swapDuration = 0.16f;
        [Min(0.01f)] public float clearDuration = 0.2f;
        [Min(0.01f)] public float fallDurationPerCell = 0.07f;
        [Min(0.01f)] public float minFallDuration = 0.16f;
        [Min(0.01f)] public float shuffleDuration = 0.45f;
        [Min(0f)] public float cascadePause = 0.04f;
        [Tooltip("Scale multiplier applied to the selected gem.")]
        [Min(1f)] public float selectedScale = 1.12f;
    }

    /// <summary>
    /// Top-level game rules and references. The Unity-side source of truth that is converted
    /// into an engine-independent <see cref="GameSessionSettings"/> for the domain layer.
    /// </summary>
    [CreateAssetMenu(menuName = "JewelForge/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [SerializeField] private BoardConfig board;
        [SerializeField] private TileTheme tileTheme;

        [Header("Rules")]
        [SerializeField, Min(1)] private int moveLimit = 20;
        [SerializeField, Min(1)] private int targetScore = 1500;
        [SerializeField, Min(0)] private int pointsPerTile = 10;

        [Header("Presentation")]
        [SerializeField] private AnimationSettings animationSettings = new AnimationSettings();

        public BoardConfig Board => board;
        public TileTheme TileTheme => tileTheme;
        public int MoveLimit => moveLimit;
        public int TargetScore => targetScore;
        public int PointsPerTile => pointsPerTile;
        public AnimationSettings Animation => animationSettings;

        /// <summary>Validates references and builds domain settings. Throws with a clear message on bad config.</summary>
        public GameSessionSettings CreateSessionSettings()
        {
            if (board == null) throw new InvalidOperationException($"{name}: Board config is not assigned.");
            if (tileTheme == null) throw new InvalidOperationException($"{name}: Tile theme is not assigned.");
            if (tileTheme.Count < board.TileTypeCount)
            {
                throw new InvalidOperationException(
                    $"{name}: Tile theme '{tileTheme.name}' has {tileTheme.Count} entries but the board uses {board.TileTypeCount} types.");
            }

            return new GameSessionSettings(board.Width, board.Height, board.TileTypeCount, moveLimit, targetScore, pointsPerTile);
        }

        /// <summary>The configured fixed seed, or a fresh one for each game.</summary>
        public int NextSeed()
        {
            return board != null && board.UseFixedSeed ? board.FixedSeed : Environment.TickCount;
        }
    }
}
