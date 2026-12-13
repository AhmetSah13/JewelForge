using System;
using System.Collections.Generic;

namespace JewelForge.Core
{
    /// <summary>Best result of one level. A record exists only once the level has been won.</summary>
    public sealed class LevelRecord
    {
        internal LevelRecord(string levelId, int bestStars, int bestScore)
        {
            LevelId = levelId;
            BestStars = bestStars;
            BestScore = bestScore;
        }

        public string LevelId { get; }
        public int BestStars { get; internal set; }
        public int BestScore { get; internal set; }
    }

    /// <summary>
    /// The player's saved progress: the best stars and score of every won level, keyed by the
    /// level's stable id (not its position in the list, so reordering levels keeps progress).
    /// Storage format is the persistence layer's concern; this class only enforces the rules.
    /// </summary>
    public sealed class PlayerProgress
    {
        private readonly Dictionary<string, LevelRecord> _records = new Dictionary<string, LevelRecord>(StringComparer.Ordinal);

        public IEnumerable<LevelRecord> Records => _records.Values;
        public int RecordCount => _records.Count;

        /// <summary>
        /// Rebuilds progress from stored values, dropping entries that cannot be valid (empty id, no
        /// stars) and clamping out-of-range values, so a hand-edited or damaged save cannot break the game.
        /// Duplicate ids keep their best values.
        /// </summary>
        public static PlayerProgress FromStored(IEnumerable<(string levelId, int stars, int score)> entries)
        {
            var progress = new PlayerProgress();
            if (entries == null) return progress;

            foreach ((string levelId, int stars, int score) in entries)
            {
                if (string.IsNullOrWhiteSpace(levelId) || stars < 1) continue;
                progress.RecordWin(levelId, Math.Max(0, score), Math.Min(stars, StarThresholds.MaxStars));
            }

            return progress;
        }

        public LevelRecord GetRecord(string levelId)
        {
            return levelId != null && _records.TryGetValue(levelId, out LevelRecord record) ? record : null;
        }

        public bool IsCompleted(string levelId) => GetRecord(levelId) != null;

        public int GetStars(string levelId) => GetRecord(levelId)?.BestStars ?? 0;

        public int TotalStars
        {
            get
            {
                int total = 0;
                foreach (LevelRecord record in _records.Values) total += record.BestStars;
                return total;
            }
        }

        /// <summary>
        /// Records a won game. Best stars and best score are kept independently and never decrease.
        /// Returns true when either improved (including the first win).
        /// </summary>
        public bool RecordWin(string levelId, int score, int stars)
        {
            if (string.IsNullOrWhiteSpace(levelId)) throw new ArgumentException("A level id is required.", nameof(levelId));
            if (stars < 1 || stars > StarThresholds.MaxStars)
            {
                throw new ArgumentOutOfRangeException(nameof(stars), stars, $"A win earns 1 to {StarThresholds.MaxStars} stars.");
            }

            if (score < 0) throw new ArgumentOutOfRangeException(nameof(score), score, "Score cannot be negative.");

            if (!_records.TryGetValue(levelId, out LevelRecord record))
            {
                _records.Add(levelId, new LevelRecord(levelId, stars, score));
                return true;
            }

            bool improved = stars > record.BestStars || score > record.BestScore;
            record.BestStars = Math.Max(record.BestStars, stars);
            record.BestScore = Math.Max(record.BestScore, score);
            return improved;
        }
    }

    /// <summary>Sequential unlocking: the first level is always open, each other one opens when the previous level is won.</summary>
    public static class LevelProgression
    {
        public static bool IsUnlocked(IReadOnlyList<string> levelIdsInOrder, PlayerProgress progress, int index)
        {
            if (levelIdsInOrder == null) throw new ArgumentNullException(nameof(levelIdsInOrder));
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            if (index < 0 || index >= levelIdsInOrder.Count) return false;

            return index == 0 || progress.IsCompleted(levelIdsInOrder[index - 1]);
        }

        /// <summary>Index of the last unlocked level (the one a player would continue from).</summary>
        public static int HighestUnlocked(IReadOnlyList<string> levelIdsInOrder, PlayerProgress progress)
        {
            int highest = 0;
            for (int i = 1; i < levelIdsInOrder.Count && IsUnlocked(levelIdsInOrder, progress, i); i++) highest = i;
            return highest;
        }
    }
}
