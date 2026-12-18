namespace ArenaRE;

/// <summary>Exact multiplicative 32-bit LCG (0x006D002D) and dice/scaling math for Arena.</summary>
[World]
public class ArenaRng
{
    /// <summary>Multiplicative LCG constant.</summary>
    public const uint Multiplier = 0x006D002Du;
    /// <summary>Exact modular inverse of <see cref="Multiplier"/> modulo 2^32.</summary>
    public const uint InverseMultiplier = 0x3F154FA5u;

    private uint seed = 1u;

    /// <summary>Gets a reference to the 32-bit internal LCG seed.</summary>
    public ref uint Seed => ref seed;

    /// <summary>Creates an RNG initialized to seed 1.</summary>
    public ArenaRng() { }

    private ArenaRng(uint initialSeed) => seed = initialSeed;

    /// <summary>Creates a deterministic local RNG seeded with <paramref name="initialSeed"/>.</summary>
    public static ArenaRng FromSeed(uint initialSeed) => new(initialSeed);

    /// <summary>Initializes the seed from a tick value, forcing bit 0 set for maximal LCG period.</summary>
    public void SeedFromTicks(uint ticks) => seed = ticks | 1u;

    /// <summary>Advances the LCG by one step and returns the upper 16 bits.</summary>
    public ushort Next()
    {
        seed = (uint)((ulong)seed * Multiplier);
        return (ushort)(seed >> 16);
    }

    /// <summary>Steps the LCG backward by one transition modulo 2^32 using <see cref="InverseMultiplier"/>.</summary>
    public uint StepBackward()
    {
        seed = (uint)((ulong)seed * InverseMultiplier);
        return seed;
    }

    /// <summary>Rolls a value in the half-open interval [<paramref name="minInclusive"/>, <paramref name="maxExclusive"/>).</summary>
    public ushort Range(int minInclusive, int maxExclusive)
    {
        var span = (ushort)(maxExclusive - minInclusive);

        if (span == 0)
            return (ushort)minInclusive;

        return (ushort)((Next() % span) + minInclusive);
    }

    /// <summary>Rolls a uniform integer in [0, <paramref name="exclusiveMax"/>).</summary>
    public int RollExclusive(int exclusiveMax) => exclusiveMax <= 0 ? 0 : Range(0, exclusiveMax);

    /// <summary>Bell-curved capped dice roll with Brent cycle-detection guard.</summary>
    public int RollCappedDice(int maxVal) => TryRollCappedDice(maxVal, out var result) ? result : Math.Max(0, maxVal);

    /// <summary>Attempts a bell-curved capped dice roll, returning false if a degenerate LCG cycle occurs.</summary>
    public bool TryRollCappedDice(int maxVal, out int result)
    {
        if (maxVal <= 0)
        {
            result = 0;
            return true;
        }

        if (maxVal <= 8)
        {
            result = Range(0, maxVal);
            return true;
        }

        var (count, sides) = SplitDicePool(maxVal);
        return TryRollDicePool(count, sides, maxVal, out result);
    }

    /// <summary>Decomposes <paramref name="target"/> into (diceCount, sides).</summary>
    public static (int Count, int Sides) SplitDicePool(int target)
    {
        var m = target;

        while (m % 6 != 0 && m % 5 != 0)
            m++;

        return m % 6 == 0 ? (m / 6, 7) : (m / 5, 6);
    }

    /// <summary>Converts an unsigned 256-scale byte to 0..100 percent.</summary>
    public static int Scale256ToPercentUnsigned(int value256)
    {
        var prod = value256 * 100;
        return (prod >> 8) + ((prod & 0xFF) >= 0x80 ? 1 : 0);
    }

    /// <summary>Converts a signed 256-scale value to percent, rounding half away from zero.</summary>
    public static int Scale256ToPercentSigned(int value256)
    {
        var num = value256 * 100;
        var quot = num / 256;
        var rem = num % 256;

        if (rem >= 128)
            quot++;
        else if (rem <= -128)
            quot--;

        return quot;
    }

    /// <summary>Converts a signed percent value to 256-scale, rounding half away from zero.</summary>
    public static int ScalePercentTo256Signed(int percent)
    {
        var num = percent * 256;
        var quot = num / 100;
        var rem = num % 100;

        if (rem >= 50)
            quot++;
        else if (rem <= -50)
            quot--;

        return quot;
    }

    /// <summary>Converts an attribute percentage (0..100) to Arena's 256-scale storage byte.</summary>
    public static byte AttrPercentTo256(int percent)
    {
        if (percent >= 100)
            return 0xFF;

        return (byte)Math.Clamp(ScalePercentTo256Signed(percent), 0, 255);
    }

    /// <summary>Converts an Arena 256-scale attribute byte to display percentage (0..100).</summary>
    public static int Attr256ToPercent(byte value256) => Math.Clamp(Scale256ToPercentSigned(value256), 0, 100);

    private bool TryRollDicePool(int count, int sides, int maxVal, out int result)
    {
        var savedSeed = seed;
        var power = 1u;
        var stepCount = 0u;

        while (true)
        {
            var total = 0;

            for (var i = 0; i < count; i++)
                total += Range(0, sides);

            if (total <= maxVal)
            {
                result = total;
                return true;
            }

            stepCount++;

            if (seed == savedSeed)
            {
                result = Math.Clamp(total, 0, maxVal);
                return false;
            }

            if (stepCount == power)
            {
                savedSeed = seed;
                power <<= 1;
                stepCount = 0;
            }
        }
    }
}
