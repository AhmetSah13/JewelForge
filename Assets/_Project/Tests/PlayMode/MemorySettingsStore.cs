namespace JewelForge.Gameplay.Tests
{
    /// <summary>Keeps settings in memory so scene tests never touch the player's settings file.</summary>
    public sealed class MemorySettingsStore : ISettingsStore
    {
        public GameSettings Stored { get; private set; } = new GameSettings();
        public int SaveCount { get; private set; }

        public GameSettings Load() => Stored.Clone();

        public bool Save(GameSettings settings)
        {
            Stored = settings.Clone();
            SaveCount++;
            return true;
        }
    }
}
