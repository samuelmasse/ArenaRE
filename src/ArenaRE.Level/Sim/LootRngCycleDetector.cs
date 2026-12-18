namespace ArenaRE;

/// <summary>Brent's cycle detector guarding rejection-sampling loops over <see cref="ArenaRng"/>.</summary>
public struct LootRngCycleDetector(ArenaRng rng)
{
    private uint savedSeed = rng.Seed;
    private uint power = 1;
    private uint steps;

    /// <summary>Advances the cycle detector by one step and returns <c>true</c> if the RNG sequence repeated.</summary>
    public bool CheckCycled(ArenaRng current)
    {
        steps++;

        if (current.Seed == savedSeed)
            return true;

        if (steps == power)
        {
            savedSeed = current.Seed;
            power <<= 1;
            steps = 0;
        }

        return false;
    }
}
