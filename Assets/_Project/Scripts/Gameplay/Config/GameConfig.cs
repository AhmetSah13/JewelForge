using System;
using System.Collections.Generic;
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

        [Header("Specials and blockers")]
        [Tooltip("Flash shown on every cell a special gem clears.")]
        [Min(0.01f)] public float activationFlashDuration = 0.22f;
        [Tooltip("Extra delay per cell of distance from the special, so blasts sweep outwards.")]
        [Min(0f)] public float activationSweepPerCell = 0.025f;
        [Tooltip("Pop-in of a newly created special gem and fade-out of a destroyed blocker.")]
        [Min(0.01f)] public float specialSpawnDuration = 0.18f;

        [Header("Hint")]
        [Tooltip("Seconds of idle play before a move is suggested.")]
        [Min(0.5f)] public float hintDelay = 5f;
        [Tooltip("Pulses per second of the hinted gems.")]
        [Min(0.1f)] public float hintPulseFrequency = 1.6f;
        [Tooltip("Extra scale at the peak of a hint pulse.")]
        [Range(0f, 0.5f)] public float hintPulseAmplitude = 0.1f;
    }

    /// <summary>
    /// Top-level game rules and references. The Unity-side source of truth that is converted
    /// into an engine-independent <see cref="GameSessionSettings"/> for each level.
    /// </summary>
    [CreateAssetMenu(menuName = "JewelForge/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [SerializeField] private BoardConfig board;
        [SerializeField] private TileTheme tileTheme;
        [Tooltip("Levels in play order. The game starts at the first one.")]
        [SerializeField] private LevelConfig[] levels = Array.Empty<LevelConfig>();

        [Header("Scoring")]
        [SerializeField, Min(0)] private int pointsPerTile = 10;
        [SerializeField, Min(0)] private int pointsPerBlockerLayer = 20;
        [SerializeField, Min(0)] private int pointsPerSpecialCreated = 30;

        [Header("Presentation")]
        [SerializeField] private AnimationSettings animationSettings = new AnimationSettings();

        public BoardConfig Board => board;
        public TileTheme TileTheme => tileTheme;
        public IReadOnlyList<LevelConfig> Levels => levels;
        public int LevelCount => levels.Length;
        public int PointsPerTile => pointsPerTile;
        public AnimationSettings Animation => animationSettings;

        public LevelConfig GetLevel(int index)
        {
            if (index < 0 || index >= levels.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, $"{name} has {levels.Length} levels.");
            }

            return levels[index] != null ? levels[index] : throw new InvalidOperationException($"{name}: level {index} is not assigned.");
        }

        /// <summary>Validates references and builds domain settings for a level. Throws with a clear message on bad config.</summary>
        public GameSessionSettings CreateSessionSettings(int levelIndex)
        {
            if (board == null) throw new InvalidOperationException($"{name}: Board config is not assigned.");
            if (tileTheme == null) throw new InvalidOperationException($"{name}: Tile theme is not assigned.");
            if (tileTheme.Count < board.TileTypeCount)
            {
                throw new InvalidOperationException(
                    $"{name}: Tile theme '{tileTheme.name}' has {tileTheme.Count} entries but the board uses {board.TileTypeCount} types.");
            }

            LevelConfig level = GetLevel(levelIndex);
            var scoring = new ScoringRules(pointsPerTile, pointsPerBlockerLayer, pointsPerSpecialCreated);
            try
            {
                return new GameSessionSettings(board.Width, board.Height, board.TileTypeCount, level.MoveLimit,
                    level.CreateGoals(), scoring, level.CreateBlockers(board.Width, board.Height));
            }
            catch (ArgumentException exception)
            {
                throw new InvalidOperationException($"{level.name}: {exception.Message}", exception);
            }
        }

        /// <summary>The configured fixed seed, or a fresh one for each game.</summary>
        public int NextSeed()
        {
            return board != null && board.UseFixedSeed ? board.FixedSeed : Environment.TickCount;
        }
    }
}
