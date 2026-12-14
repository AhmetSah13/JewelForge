using System;
using System.IO;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Player preferences kept between sessions.</summary>
    [Serializable]
    public sealed class GameSettings
    {
        public bool musicEnabled = true;
        public bool soundEnabled = true;

        public GameSettings Clone() => new GameSettings { musicEnabled = musicEnabled, soundEnabled = soundEnabled };
    }

    /// <summary>Loads and saves <see cref="GameSettings"/>. Implementations never throw for missing or damaged data.</summary>
    public interface ISettingsStore
    {
        GameSettings Load();

        /// <summary>Returns false when the settings could not be written (the game keeps running).</summary>
        bool Save(GameSettings settings);
    }

    /// <summary>
    /// Stores settings as JSON (by default "settings.json" under <see cref="Application.persistentDataPath"/>).
    /// A missing or unreadable file gives the defaults (everything on); settings are not worth a backup.
    /// </summary>
    public sealed class JsonSettingsStore : ISettingsStore
    {
        public const string DefaultFileName = "settings.json";

        public JsonSettingsStore(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("A file path is required.", nameof(filePath));
            FilePath = filePath;
        }

        public string FilePath { get; }

        public static JsonSettingsStore CreateDefault() => new JsonSettingsStore(Path.Combine(Application.persistentDataPath, DefaultFileName));

        public GameSettings Load()
        {
            if (!File.Exists(FilePath)) return new GameSettings();

            try
            {
                return JsonUtility.FromJson<GameSettings>(File.ReadAllText(FilePath)) ?? new GameSettings();
            }
            catch (Exception exception) when (exception is ArgumentException || exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Settings at '{FilePath}' could not be read ({exception.Message}); using defaults.");
                return new GameSettings();
            }
        }

        public bool Save(GameSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            return AtomicFile.TryWriteAllText(FilePath, JsonUtility.ToJson(settings, prettyPrint: true), "settings");
        }
    }
}
