using JewelForge.Core;

namespace JewelForge.Gameplay.Tests
{
    /// <summary>Keeps progress in memory so scene tests never touch the player's save file.</summary>
    public sealed class MemoryProgressStore : IProgressStore
    {
        public PlayerProgress Stored { get; private set; } = new PlayerProgress();
        public int SaveCount { get; private set; }

        public PlayerProgress Load() => Stored;

        public bool Save(PlayerProgress progress)
        {
            Stored = progress;
            SaveCount++;
            return true;
        }
    }
}
