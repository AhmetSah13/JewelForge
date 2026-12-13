namespace JewelForge.Core
{
    /// <summary>Random number source abstraction so gameplay can be seeded and replayed in tests.</summary>
    public interface IRandomSource
    {
        /// <summary>Returns a uniformly distributed integer in [0, maxExclusive).</summary>
        int NextInt(int maxExclusive);
    }
}
