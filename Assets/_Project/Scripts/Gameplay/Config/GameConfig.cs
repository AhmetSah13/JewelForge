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
        [Tooltip("Defaults for new levels and a debug seed override.")]
        [SerializeField] private BoardConfig board;
        [SerializeField] private TileTheme tileTheme;
        [Tooltip("Levels in play order. Each one unlocks when the previous one is won.")]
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
        public ScoringRules Scoring => new ScoringRules(pointsPerTile, pointsPerBlockerLayer, pointsPerSpecialCreated);

        public LevelConfig GetLevel(int index)
        {
            if (index < 0 || index >= levels.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, $"{name} has {levels.Length} levels.");
            }

            return levels[index] != null ? levels[index] : throw new InvalidOperationException($"{name}: level {index} is not assigned.");
        }

        /// <summary>Stable ids of the levels in play order (for progress and unlocks).</summary>
        public List<string> GetLevelIds()
        {
            var ids = new List<string>(levels.Length);
            foreach (LevelConfig level in levels) ids.Add(level != null ? level.LevelId : string.Empty);
            return ids;
        }

        /// <summary>Validates references and builds domain settings for a level. Throws with a clear message on bad config.</summary>
        public GameSessionSettings CreateSessionSettings(int levelIndex) => CreateSessionSettings(GetLevel(levelIndex));

        public GameSessionSettings CreateSessionSettings(LevelConfig level)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));
            if (tileTheme == null) throw new InvalidOperationException($"{name}: Tile theme is not assigned.");
            if (tileTheme.Count < level.TileTypeCount)
            {
                throw new InvalidOperationException(
                    $"{level.name}: uses {level.TileTypeCount} gem types but tile theme '{tileTheme.name}' has {tileTheme.Count} entries.");
            }

            return level.CreateSessionSettings(Scoring);
        }

        /// <summary>
        /// Seed for the next attempt at a level: the board config's debug seed if enabled, else the
        /// level's fixed seed if it has one, else a fresh seed.
        /// </summary>
        public int NextSeed(int levelIndex)
        {
            if (board != null && board.UseFixedSeed) return board.FixedSeed;

            LevelConfig level = levelIndex >= 0 && levelIndex < levels.Length ? levels[levelIndex] : null;
            return level != null && level.UseFixedSeed ? level.FixedSeed : Environment.TickCount;
        }

        /// <summary>
        /// Validates one level: identity (id set and unique in this config), structure (anything that
        /// stops the level from loading) and the domain checks of <see cref="LevelValidator"/>.
        /// </summary>
        public List<ValidationIssue> ValidateLevel(LevelConfig level, int sampledGames = LevelValidator.DefaultSampledGames)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));

            var issues = new List<ValidationIssue>();
            if (string.IsNullOrWhiteSpace(level.LevelId))
            {
                issues.Add(new ValidationIssue(IssueSeverity.Error, "The level has no id; saved progress cannot refer to it."));
            }
            else
            {
                foreach (LevelConfig other in levels)
                {
                    if (other != null && other != level && other.LevelId == level.LevelId)
                    {
                        issues.Add(new ValidationIssue(IssueSeverity.Error, $"Level id '{level.LevelId}' is also used by '{other.name}'."));
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(level.DisplayName))
            {
                issues.Add(new ValidationIssue(IssueSeverity.Warning, "The level has no display name."));
            }

            GameSessionSettings settings;
            try
            {
                settings = CreateSessionSettings(level);
            }
            catch (InvalidOperationException exception)
            {
                issues.Add(new ValidationIssue(IssueSeverity.Error, exception.Message));
                return issues;
            }

            issues.AddRange(LevelValidator.Validate(settings, level.UseFixedSeed ? level.FixedSeed : (int?)null, sampledGames));
            return issues;
        }
    }
}
