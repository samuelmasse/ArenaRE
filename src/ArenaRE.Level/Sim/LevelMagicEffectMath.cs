namespace ArenaRE;

/// <summary>Pure bounded delta clamping arithmetic shared by active effect stepping and restoration opcodes.</summary>
public static class LevelMagicEffectMath
{
    /// <summary>Clamps <paramref name="candidate"/> against <paramref name="bound"/> and updates applied/bounded counters.</summary>
    public static ushort ClampEffectValue(
        uint candidate,
        ushort bound,
        ushort directionDelta,
        ref ushort appliedFieldCount,
        ref ushort boundedCount)
    {
        if (directionDelta == 0)
            return (ushort)candidate;

        appliedFieldCount++;
        var low16 = (ushort)candidate;
        var hitBound = (short)directionDelta > 0 ? candidate >= bound : (short)low16 < 0 || low16 <= bound;

        if (hitBound)
        {
            boundedCount++;
            return bound;
        }

        return low16;
    }

    /// <summary>Applies a percentage delta to an attribute byte with Phase A / Phase B boundary clamping.</summary>
    public static byte ApplyAttributeDelta(
        sbyte deltaPercent,
        ushort snapshotVal,
        byte currentAttr,
        bool restoringPhaseB,
        ref ushort appliedFieldCount,
        ref ushort boundedCount)
    {
        var scaledSigned = ArenaRng.ScalePercentTo256Signed(deltaPercent);

        if (scaledSigned == 0)
            return currentAttr;

        var bound = restoringPhaseB ? snapshotVal : (ushort)0;

        if (scaledSigned > 0 && !restoringPhaseB)
            bound = 0xFF;

        var candidate = (uint)(int)(short)(ushort)(currentAttr + scaledSigned);
        return (byte)ClampEffectValue(candidate, bound, (ushort)scaledSigned, ref appliedFieldCount, ref boundedCount);
    }

    /// <summary>Adjusts <paramref name="currentAttr"/> toward <paramref name="baseAttr"/> during Phase B or restoration.</summary>
    public static byte AdjustAttributeToward(
        byte currentAttr, byte baseAttr, sbyte deltaPercent, bool restoringPhaseB, ref ushort appliedFieldCount)
    {
        ushort dummyBounded = 0;
        return ApplyAttributeDelta(
            deltaPercent, baseAttr, currentAttr, restoringPhaseB, ref appliedFieldCount, ref dummyBounded);
    }
}
