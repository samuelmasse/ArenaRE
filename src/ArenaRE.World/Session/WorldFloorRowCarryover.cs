namespace ArenaRE;

/// <summary>Carried-over floor row span endpoints, plane relocation flags, and wall-plane sampling.</summary>
public class WorldFloorRowCarryover
{
    private const int GridDim = 128;
    private const ushort MarginSentinel = 0xE000;
    private const int RelocatedSampleRow = 21;
    private const int RelocatedSampleCol = 44;
    private const int StandardSampleRow = 83;
    private const int StandardSampleCol = 116;

    private short leftU;
    private short leftV;
    private short rightU;
    private short rightV;
    private bool subscreenRelocatedPlanes;
    private bool exitedCityThroughGate;
    private bool spellPreviewPinnedBlock;
    private bool preserveScratchOnNextUnload;

    /// <summary>Gets the carried-over unpopulated floor row span endpoints (left U/V, right U/V).</summary>
    public (short LeftU, short LeftV, short RightU, short RightV) UnpopulatedFloorRowSpan =>
        (leftU, leftV, rightU, rightV);

    /// <summary>Gets a reference to whether a full-screen subscreen relocated active map planes.</summary>
    public ref bool SubscreenRelocatedPlanes => ref subscreenRelocatedPlanes;
    /// <summary>Gets a reference to whether the player is leaving a city through an exterior city gate.</summary>
    public ref bool ExitedCityThroughGate => ref exitedCityThroughGate;
    /// <summary>Gets a reference to whether a spell-preview backdrop block remains pinned for the session.</summary>
    public ref bool SpellPreviewPinnedBlock => ref spellPreviewPinnedBlock;

    /// <summary>Marks scratch storage to be preserved across the upcoming outgoing level unload.</summary>
    public void MarkPreserveScratchOnNextUnload() => preserveScratchOnNextUnload = true;

    /// <summary>Consumes the preserve-scratch flag and reports whether city wall words should populate scratch storage.</summary>
    public bool ConsumeCityWallScratchCapture(ArenaAreaKind areaKind, out bool useMarginSentinel)
    {
        if (preserveScratchOnNextUnload)
        {
            preserveScratchOnNextUnload = false;
            useMarginSentinel = false;
            return false;
        }

        if (areaKind != ArenaAreaKind.City)
        {
            useMarginSentinel = false;
            return false;
        }

        useMarginSentinel = !subscreenRelocatedPlanes || spellPreviewPinnedBlock;
        return true;
    }

    /// <summary>Samples outgoing floor row endpoints and resets per-transition plane relocation flags.</summary>
    public void CaptureSpanAndResetFlags(ArenaAreaKind areaKind, ReadOnlySpan<ushort> wallPlane, Vec2i mapSize)
    {
        if (areaKind is ArenaAreaKind.City or ArenaAreaKind.Dungeon)
        {
            if (subscreenRelocatedPlanes || (spellPreviewPinnedBlock && areaKind == ArenaAreaKind.City))
                SampleFloorRowSpan(areaKind, wallPlane, mapSize, RelocatedSampleRow, RelocatedSampleCol);
            else SampleFloorRowSpan(areaKind, wallPlane, mapSize, StandardSampleRow, StandardSampleCol);
        }

        subscreenRelocatedPlanes = false;
        exitedCityThroughGate = false;
    }

    /// <summary>Updates floor row carryover when a full-screen subscreen relocates active map planes.</summary>
    public void MarkSubscreenRelocatedPlanes(
        ArenaAreaKind areaKind,
        ReadOnlySpan<ushort> wallPlane,
        Vec2i mapSize,
        bool clearDungeonFloorRow)
    {
        subscreenRelocatedPlanes = true;

        if (areaKind == ArenaAreaKind.Interior)
        {
            leftU = unchecked((short)MarginSentinel);
            leftV = unchecked((short)MarginSentinel);
            rightU = unchecked((short)MarginSentinel);
            rightV = unchecked((short)MarginSentinel);
            return;
        }

        if (areaKind != ArenaAreaKind.Dungeon)
            return;

        if (clearDungeonFloorRow)
        {
            leftU = 0;
            leftV = 0;
            rightU = 0;
            rightV = 0;
            return;
        }

        SampleFloorRowSpan(areaKind, wallPlane, mapSize, RelocatedSampleRow, RelocatedSampleCol);
    }

    /// <summary>Restores carried-over unpopulated floor row span endpoints and transition flags.</summary>
    public void Restore(
        short leftU,
        short leftV,
        short rightU,
        short rightV,
        bool subscreenRelocatedPlanes,
        bool exitedCityThroughGate)
    {
        this.leftU = leftU;
        this.leftV = leftV;
        this.rightU = rightU;
        this.rightV = rightV;
        this.subscreenRelocatedPlanes = subscreenRelocatedPlanes;
        this.exitedCityThroughGate = exitedCityThroughGate;
    }

    /// <summary>Samples a single wall-plane word with optional margin sentinel substitution outside <paramref name="mapSize"/>.</summary>
    public static ushort SampleWallWord(
        ReadOnlySpan<ushort> wallPlane,
        Vec2i mapSize,
        int row,
        int col,
        bool useMarginSentinel)
    {
        if (useMarginSentinel && (col >= mapSize.X || row >= mapSize.Y))
            return MarginSentinel;

        var index = (row * GridDim) + col;
        return (uint)index < (uint)wallPlane.Length ? wallPlane[index] : (ushort)0;
    }

    private void SampleFloorRowSpan(
        ArenaAreaKind areaKind,
        ReadOnlySpan<ushort> wallPlane,
        Vec2i mapSize,
        int row,
        int colBase)
    {
        var useMarginSentinel = areaKind == ArenaAreaKind.City && !exitedCityThroughGate;
        leftU = (short)SampleWallWord(wallPlane, mapSize, row, colBase, useMarginSentinel);
        leftV = (short)SampleWallWord(wallPlane, mapSize, row, colBase + 1, useMarginSentinel);
        rightU = (short)SampleWallWord(wallPlane, mapSize, row, colBase + 2, useMarginSentinel);
        rightV = (short)SampleWallWord(wallPlane, mapSize, row, colBase + 3, useMarginSentinel);
    }
}
