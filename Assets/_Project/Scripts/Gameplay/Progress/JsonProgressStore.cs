using System;
using System.Collections.Generic;
using System.IO;
using JewelForge.Core;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Loads and saves <see cref="PlayerProgress"/>. Implementations never throw for missing or damaged data.</summary>
    public interface IProgressStore
    {
        PlayerProgress Load();

        /// <summary>Returns false when the progress could not be written (the game keeps running).</summary>
        bool Save(PlayerProgress progress);
    }

    /// <summary>
    /// Stores progress as JSON in a single file (by default under <see cref="Application.persistentDataPath"/>).
    /// A missing file means a new player. A file that cannot be read is moved aside to
    /// "&lt;file&gt;.corrupt" (so it can be inspected) and the player starts fresh. Saves go to a
    /// temporary file first and then replace the old one, so an interrupted save cannot leave a
    /// half-written file behind.
    /// </summary>
    public sealed class JsonProgressStore : IProgressStore
    {
        public const string DefaultFileName = "progress.json";
        public const int CurrentVersion = 1;
        public const string CorruptSuffix = ".corrupt";
        private const string TempSuffix = ".tmp";

        [Serializable]
        private sealed class ProgressFile
        {
            public int version;
            public List<LevelEntry> levels = new List<LevelEntry>();
        }

        [Serializable]
        private sealed class LevelEntry
        {
            public string id;
            public int stars;
            public int score;
        }

        public JsonProgressStore(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("A file path is required.", nameof(filePath));
            FilePath = filePath;
        }

        public string FilePath { get; }

        public static JsonProgressStore CreateDefault() => new JsonProgressStore(Path.Combine(Application.persistentDataPath, DefaultFileName));

        public PlayerProgress Load()
        {
            if (!File.Exists(FilePath)) return new PlayerProgress();

            ProgressFile file;
            try
            {
                file = JsonUtility.FromJson<ProgressFile>(File.ReadAllText(FilePath));
            }
            catch (Exception exception) when (exception is ArgumentException || exception is IOException || exception is UnauthorizedAccessException)
            {
                return Recover($"it could not be read ({exception.Message})");
            }

            if (file == null || file.version < 1) return Recover("it is empty or not a progress file");
            if (file.version > CurrentVersion) return Recover($"it was written by a newer version (format {file.version})");

            var entries = new List<(string, int, int)>();
            if (file.levels != null)
            {
                foreach (LevelEntry entry in file.levels)
                {
                    if (entry != null) entries.Add((entry.id, entry.stars, entry.score));
                }
            }

            return PlayerProgress.FromStored(entries);
        }

        public bool Save(PlayerProgress progress)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));

            var file = new ProgressFile { version = CurrentVersion };
            foreach (LevelRecord record in progress.Records)
            {
                file.levels.Add(new LevelEntry { id = record.LevelId, stars = record.BestStars, score = record.BestScore });
            }

            string tempPath = FilePath + TempSuffix;
            try
            {
                string directory = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

                File.WriteAllText(tempPath, JsonUtility.ToJson(file, prettyPrint: true));
                if (File.Exists(FilePath)) File.Replace(tempPath, FilePath, null);
                else File.Move(tempPath, FilePath);
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogError($"Could not save progress to '{FilePath}': {exception.Message}");
                return false;
            }
        }

        private PlayerProgress Recover(string reason)
        {
            string backupPath = FilePath + CorruptSuffix;
            try
            {
                File.Copy(FilePath, backupPath, overwrite: true);
                File.Delete(FilePath);
                Debug.LogWarning($"Saved progress at '{FilePath}' was ignored because {reason}. It was moved to '{backupPath}'; starting with new progress.");
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Saved progress at '{FilePath}' was ignored because {reason}, and could not be backed up: {exception.Message}");
            }

            return new PlayerProgress();
        }
    }
}
