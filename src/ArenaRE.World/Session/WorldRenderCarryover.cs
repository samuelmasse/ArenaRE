namespace ArenaRE;

/// <summary>Persistent cross-level classic renderer cache, light-table, and floor-row carryover state.</summary>
public class WorldRenderCarryover
{
    /// <summary>Byte offset into the shared scratch buffer overlapping creature tier tables.</summary>
    public const int ScratchTierBaseOffset = 0x26D2;
    /// <summary>Total byte span of the three 24-entry creature tier tables.</summary>
    public const int ScratchTierWindowBytes = 72;
    /// <summary>Byte offset into the shared scratch buffer overlapping armor quality rolls.</summary>
    public const int ScratchArmorBaseOffset = 0x3C7E;
    /// <summary>Total byte span of the carried-over scratch armor quality window.</summary>
    public const int ScratchArmorWindowBytes = 16;
    /// <summary>Byte offset inside the shared sky/text page where the primary moon bitmap starts.</summary>
    public const int Moon1SkyPageOffset = 0x02E1;
    /// <summary>Byte offset inside the shared sky/text page where the secondary moon bitmap starts.</summary>
    public const int Moon2SkyPageOffset = 0x06D1;
    /// <summary>Total byte size of the secondary moon bitmap (36x28).</summary>
    public const int Moon2SkyResidueBytes = 1008;
    /// <summary>Total byte span of the shared sky/text carryover page through the end of the secondary moon bitmap.</summary>
    public const int SkyTextPageBytes = Moon2SkyPageOffset + Moon2SkyResidueBytes;
    /// <summary>Byte offset inside decoded overland travel artwork overlapping the scratch tier window.</summary>
    public const int TravelHorseTierOffset = 0x1292;
    /// <summary>Byte offset inside decoded paperdoll shirt artwork overlapping the scratch tier window.</summary>
    public const int PaperdollShirtTierOffset = 0x0D6E;

    private const int GridDim = 128;
    private const ushort MarginSentinel = 0xE000;
    private const int RelocatedSampleRow = 21;
    private const int RelocatedSampleCol = 44;
    private const int StandardSampleRow = 83;
    private const int StandardSampleCol = 116;

    private WaterBackdropCarryoverState waterBackdrop;
    private FogCarryoverState fogCarryover;
    private LightTableRemapState lightRemap;
    private FloorRowCarryoverState floorRow;
    private LightRowCarryoverState lightRow = new() { Limit = 14, Dark = 13, Far = 14 };
    private HurtShakeCarryoverState hurtShake;
    private ScratchCarryoverState scratch;

    /// <summary>Gets the carried-over unpopulated floor row span endpoints (left U/V, right U/V).</summary>
    public (short LeftU, short LeftV, short RightU, short RightV) UnpopulatedFloorRowSpan =>
        (floorRow.LeftU, floorRow.LeftV, floorRow.RightU, floorRow.RightV);

    /// <summary>Gets the persistent 9-point top ceiling light row buffer preserved across subscreens.</summary>
    public int[] GetLastCeilingTopRowLights() => lightRow.LastCeilingTopRowLights ??= new int[9];

    /// <summary>Gets the carried-over shading row cutoff limits preserved across indoor level loads.</summary>
    public (int Limit, int Dark, int Far) CarriedLightRowLimits => (lightRow.Limit, lightRow.Dark, lightRow.Far);

    /// <summary>Gets a reference to the persistent 0..4 animated water/lava chasm backdrop frame counter.</summary>
    public ref int ChasmAnimFrame => ref waterBackdrop.ChasmAnimFrame;
    /// <summary>Gets a reference to the cached LIGHT.TAB shade row (0..15) baked into cached water frames.</summary>
    public ref int CachedWaterShadeRow => ref waterBackdrop.CachedWaterShadeRow;
    /// <summary>Gets a reference to whether water backdrop frames are currently cached across indoor entries.</summary>
    public ref bool WaterBackdropCached => ref waterBackdrop.WaterBackdropCached;
    /// <summary>Gets a reference to column-major overflow wall texture bytes spilled over cached water frame 0.</summary>
    public ref byte[]? WaterFrame0OverflowOverlay => ref waterBackdrop.WaterFrame0OverflowOverlay;
    /// <summary>Gets a reference to the active LIGHT.TAB row-14 translucent remap byte (Ghost/Wraith eyes).</summary>
    public ref byte ActiveLightTableRemapPrimary => ref lightRemap.Primary;
    /// <summary>Gets a reference to the active LIGHT.TAB row-15 translucent remap byte.</summary>
    public ref byte ActiveLightTableRemapSecondary => ref lightRemap.Secondary;
    /// <summary>Gets a reference to the LIGHT.TAB row-15 odd-index byte preserved across indoor subscreens.</summary>
    public ref byte ActiveLightTableRow15OddByte => ref lightRemap.Row15OddByte;
    /// <summary>Gets a reference to the most recently loaded non-humanoid monster sprite type ID (0 = none).</summary>
    public ref byte LastLoadedMonsterSpriteTypeId => ref lightRemap.LastLoadedMonsterSpriteTypeId;
    /// <summary>Gets a reference to whether the prior area left fog lighting active before frame 0 clears it.</summary>
    public ref bool StaleFogActiveFromPreviousArea => ref fogCarryover.StaleFogActiveFromPreviousArea;
    /// <summary>Gets a reference to whether the prior area exited with fog player light radius active for frame 0.</summary>
    public ref bool CarriedFogLightRadius => ref fogCarryover.CarriedFogLightRadius;
    /// <summary>Gets a reference to the carried-over level fog flag preserved across areas lacking a ceiling directive.</summary>
    public ref byte CarriedLevelFogFlags => ref fogCarryover.CarriedLevelFogFlags;
    /// <summary>Gets a reference to the persistent outdoor fog horizontal scroll coordinate.</summary>
    public ref ushort FogScrollX => ref fogCarryover.FogScrollX;
    /// <summary>Gets a reference to the persistent outdoor fog vertical scroll coordinate.</summary>
    public ref ushort FogScrollY => ref fogCarryover.FogScrollY;
    /// <summary>Gets a reference to the persistent combat hurt-shake table kind (0 inactive, 1 light, 2 heavy).</summary>
    public ref byte HurtTableKind => ref hurtShake.HurtTableKind;
    /// <summary>Gets a reference to the persistent 0..15 combat hurt-shake step index.</summary>
    public ref int HurtFlashStep => ref hurtShake.HurtFlashStep;
    /// <summary>Gets a reference to the persistent slanted-roll combat view shake offset.</summary>
    public ref short HurtViewBobOffset => ref hurtShake.ViewBobOffset;
    /// <summary>Gets a reference to whether a full-screen subscreen relocated active map planes.</summary>
    public ref bool SubscreenRelocatedPlanes => ref floorRow.SubscreenRelocatedPlanes;
    /// <summary>Gets a reference to whether the player is leaving a city through an exterior city gate.</summary>
    public ref bool ExitedCityThroughGate => ref floorRow.ExitedCityThroughGate;
    /// <summary>Gets a reference to whether a spell-preview backdrop block remains pinned for the session.</summary>
    public ref bool SpellPreviewPinnedBlock => ref floorRow.SpellPreviewPinnedBlock;
    /// <summary>Gets whether the 72-byte shared scratch tier window has been populated in this session.</summary>
    public bool HasScratchTierWindow => scratch.TierWindow != null;
    /// <summary>Gets whether the 16-byte shared scratch armor quality window has been populated in this session.</summary>
    public bool HasScratchArmorWindow => scratch.ArmorWindow != null;
    /// <summary>Gets the carried-over secondary moon sky-page text residue bytes.</summary>
    public ReadOnlySpan<byte> Moon2SkyResidue =>
        scratch.SkyTextPage != null ? scratch.SkyTextPage.AsSpan(Moon2SkyPageOffset, Moon2SkyResidueBytes) : [];

    /// <summary>Reads byte <paramref name="index"/> (0..71) from the carried-over scratch tier window.</summary>
    public byte ReadScratchTierByte(int index) =>
        scratch.TierWindow != null && (uint)index < (uint)scratch.TierWindow.Length ? scratch.TierWindow[index] : (byte)0;

    /// <summary>Reads byte <paramref name="index"/> (0..15) from the carried-over scratch armor quality window.</summary>
    public byte ReadScratchArmorByte(int index) =>
        scratch.ArmorWindow != null && (uint)index < (uint)scratch.ArmorWindow.Length ? scratch.ArmorWindow[index] : (byte)0;

    /// <summary>Updates the scratch tier window with any bytes of <paramref name="source"/> past <paramref name="sourceOffset"/>.</summary>
    public void CaptureScratchTierWindow(ReadOnlySpan<byte> source, int sourceOffset)
    {
        if (sourceOffset < 0 || source.Length <= sourceOffset)
            return;

        scratch.TierWindow ??= new byte[ScratchTierWindowBytes];
        var copyLen = Math.Min(ScratchTierWindowBytes, source.Length - sourceOffset);
        source.Slice(sourceOffset, copyLen).CopyTo(scratch.TierWindow);

        var armorOff = sourceOffset + (ScratchArmorBaseOffset - ScratchTierBaseOffset);

        if (armorOff >= 0 && source.Length > armorOff)
            CaptureScratchArmorWindow(source, armorOff);
    }

    /// <summary>Updates the scratch armor quality window with any bytes of <paramref name="source"/> past <paramref name="sourceOffset"/>.</summary>
    public void CaptureScratchArmorWindow(ReadOnlySpan<byte> source, int sourceOffset)
    {
        if (sourceOffset < 0 || source.Length <= sourceOffset)
            return;

        scratch.ArmorWindow ??= new byte[ScratchArmorWindowBytes];
        var copyLen = Math.Min(ScratchArmorWindowBytes, source.Length - sourceOffset);
        source.Slice(sourceOffset, copyLen).CopyTo(scratch.ArmorWindow);
    }

    /// <summary>Updates the scratch tier window for a travel transition, preserving it across the outgoing level unload.</summary>
    public void CaptureScratchTierWindowForTransition(ReadOnlySpan<byte> source, int sourceOffset)
    {
        floorRow.PreserveScratchOnNextUnload = true;
        CaptureScratchTierWindow(source, sourceOffset);
    }

    /// <summary>Zeroes the scratch tier window and copies available bytes from <paramref name="imagePixels"/> past <paramref name="sourceOffset"/>.</summary>
    public void WriteScratchTierWindowFromImage(ReadOnlySpan<byte> imagePixels, int sourceOffset)
    {
        scratch.TierWindow ??= new byte[ScratchTierWindowBytes];
        scratch.TierWindow.AsSpan().Clear();

        if (sourceOffset < 0 || imagePixels.Length <= sourceOffset)
            return;

        var copyLen = Math.Min(ScratchTierWindowBytes, imagePixels.Length - sourceOffset);
        imagePixels.Slice(sourceOffset, copyLen).CopyTo(scratch.TierWindow);

        var armorOff = sourceOffset + (ScratchArmorBaseOffset - ScratchTierBaseOffset);

        if (armorOff >= 0 && imagePixels.Length > armorOff)
            CaptureScratchArmorWindow(imagePixels, armorOff);
    }

    /// <summary>Zeroes the 72-byte scratch tier window when a full-screen cutscene buffer overwrites scratch storage.</summary>
    public void ClearScratchTierWindow()
    {
        scratch.TierWindow ??= new byte[ScratchTierWindowBytes];
        scratch.TierWindow.AsSpan().Clear();
    }

    /// <summary>Resets the 16-byte scratch armor quality window to the default level-load table pattern.</summary>
    public void ResetScratchArmorWindowToDefaultTable()
    {
        scratch.ArmorWindow ??= new byte[ScratchArmorWindowBytes];

        for (var i = 0; i < ScratchArmorWindowBytes; i++)
        {
            var entryOff = (0x5D7E - 0x5B54) + i;
            var tableWord = (ushort)(entryOff & ~1);
            scratch.ArmorWindow[i] = (entryOff & 1) == 0 ? (byte)(tableWord & 0xFF) : (byte)(tableWord >> 8);
        }
    }

    /// <summary>Copies the carried-over scratch tier window into a fresh array, or returns null if uninitialized.</summary>
    public byte[]? SnapshotScratchTierWindow() => scratch.TierWindow != null ? [.. scratch.TierWindow] : null;

    /// <summary>Copies the carried-over scratch armor quality window into a fresh array, or returns null if uninitialized.</summary>
    public byte[]? SnapshotScratchArmorWindow() => scratch.ArmorWindow != null ? [.. scratch.ArmorWindow] : null;

    /// <summary>Copies the carried-over secondary moon sky-page residue into a fresh array, or returns null if uninitialized.</summary>
    public byte[]? SnapshotMoon2SkyResidue() =>
        scratch.SkyTextPage != null && Moon2SkyResidue.IndexOfAnyExcept((byte)0) >= 0
            ? Moon2SkyResidue.ToArray()
            : null;

    /// <summary>Copies the carried-over shared sky/text page into a fresh array, or returns null if uninitialized.</summary>
    public byte[]? SnapshotSkyTextPage() => scratch.SkyTextPage != null ? [.. scratch.SkyTextPage] : null;

    /// <summary>Restores the 72-byte scratch tier window from a checkpoint snapshot.</summary>
    public void RestoreScratchTierWindow(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length == 0)
        {
            scratch.TierWindow = null;
            return;
        }

        scratch.TierWindow ??= new byte[ScratchTierWindowBytes];
        scratch.TierWindow.AsSpan().Clear();
        bytes[..Math.Min(ScratchTierWindowBytes, bytes.Length)].CopyTo(scratch.TierWindow);
    }

    /// <summary>Restores the 16-byte scratch armor quality window from a checkpoint snapshot.</summary>
    public void RestoreScratchArmorWindow(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length == 0)
        {
            scratch.ArmorWindow = null;
            return;
        }

        scratch.ArmorWindow ??= new byte[ScratchArmorWindowBytes];
        scratch.ArmorWindow.AsSpan().Clear();
        bytes[..Math.Min(ScratchArmorWindowBytes, bytes.Length)].CopyTo(scratch.ArmorWindow);
    }

    /// <summary>Captures packed level text bytes onto the shared sky/text page without clearing trailing bytes.</summary>
    public void CaptureSkyPageTextResidue(ReadOnlySpan<byte> packedTextBytes)
    {
        if (packedTextBytes.Length == 0)
            return;

        scratch.SkyTextPage ??= new byte[SkyTextPageBytes];
        var copyLen = Math.Min(SkyTextPageBytes, packedTextBytes.Length);
        packedTextBytes[..copyLen].CopyTo(scratch.SkyTextPage);
    }

    /// <summary>Writes outdoor celestial asset bytes into the shared sky/text page without clearing surrounding bytes.</summary>
    public void CaptureSkyPageCelestialBytes(int offset, ReadOnlySpan<byte> bytes)
    {
        if (offset < 0 || offset >= SkyTextPageBytes || bytes.Length == 0)
            return;

        scratch.SkyTextPage ??= new byte[SkyTextPageBytes];
        var copyLen = Math.Min(SkyTextPageBytes - offset, bytes.Length);
        bytes[..copyLen].CopyTo(scratch.SkyTextPage.AsSpan(offset));
    }

    /// <summary>Scans the shared sky/text page for null-terminated entry <paramref name="textIndex"/>, skipping backtick-prefixed lines.</summary>
    public bool TryReadCarriedLevelText(int textIndex, out string text)
    {
        text = string.Empty;
        var page = scratch.SkyTextPage;

        if (page == null || textIndex < 0)
            return false;

        var pos = 0;
        var remaining = textIndex;

        while (remaining > 0 && pos < page.Length)
        {
            while (pos < page.Length && page[pos] != 0)
                pos++;

            if (pos >= page.Length)
                return false;

            pos++;

            if (pos < page.Length && page[pos] == (byte)'`')
                continue;

            remaining--;
        }

        if (remaining > 0 || pos >= page.Length)
            return false;

        var end = pos;

        while (end < page.Length && page[end] != 0)
            end++;

        if (end == pos)
            return true;

        text = Encoding.Latin1.GetString(page, pos, end - pos);
        return true;
    }

    /// <summary>Restores the shared sky/text page from a checkpoint snapshot.</summary>
    public void RestoreSkyTextPage(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length == 0)
        {
            scratch.SkyTextPage = null;
            return;
        }

        scratch.SkyTextPage ??= new byte[SkyTextPageBytes];
        scratch.SkyTextPage.AsSpan().Clear();
        bytes[..Math.Min(SkyTextPageBytes, bytes.Length)].CopyTo(scratch.SkyTextPage);
    }

    /// <summary>Restores the secondary moon sky-page residue from a checkpoint snapshot.</summary>
    public void RestoreMoon2SkyResidue(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length == 0)
        {
            if (scratch.SkyTextPage != null)
                scratch.SkyTextPage.AsSpan(Moon2SkyPageOffset, Moon2SkyResidueBytes).Clear();

            return;
        }

        scratch.SkyTextPage ??= new byte[SkyTextPageBytes];
        var dst = scratch.SkyTextPage.AsSpan(Moon2SkyPageOffset, Moon2SkyResidueBytes);
        dst.Clear();
        bytes[..Math.Min(Moon2SkyResidueBytes, bytes.Length)].CopyTo(dst);
    }

    /// <summary>Captures carried-over floor row span endpoints from the outgoing level's wall plane.</summary>
    public void CaptureFloorRowCarryover(ArenaAreaKind areaKind, ReadOnlySpan<ushort> wallPlane, Vec2i mapSize)
    {
        if (floorRow.PreserveScratchOnNextUnload)
            floorRow.PreserveScratchOnNextUnload = false;
        else if (areaKind == ArenaAreaKind.City)
            CaptureCityWallScratchWindow(wallPlane, mapSize);

        if (areaKind is ArenaAreaKind.City or ArenaAreaKind.Dungeon)
        {
            if (floorRow.SubscreenRelocatedPlanes)
                SampleFloorRowSpan(areaKind, wallPlane, mapSize, RelocatedSampleRow, RelocatedSampleCol);
            else SampleFloorRowSpan(areaKind, wallPlane, mapSize, StandardSampleRow, StandardSampleCol);
        }

        floorRow.SubscreenRelocatedPlanes = false;
        floorRow.ExitedCityThroughGate = false;
    }

    /// <summary>Updates floor row carryover when a full-screen subscreen relocates active map planes.</summary>
    public void MarkSubscreenRelocatedPlanes(
        ArenaAreaKind areaKind,
        ReadOnlySpan<ushort> wallPlane,
        Vec2i mapSize,
        bool clearDungeonFloorRow)
    {
        floorRow.SubscreenRelocatedPlanes = true;

        if (areaKind == ArenaAreaKind.Interior)
        {
            floorRow.LeftU = unchecked((short)MarginSentinel);
            floorRow.LeftV = unchecked((short)MarginSentinel);
            floorRow.RightU = unchecked((short)MarginSentinel);
            floorRow.RightV = unchecked((short)MarginSentinel);
            return;
        }

        if (areaKind != ArenaAreaKind.Dungeon)
            return;

        if (clearDungeonFloorRow)
        {
            floorRow.LeftU = 0;
            floorRow.LeftV = 0;
            floorRow.RightU = 0;
            floorRow.RightV = 0;
            return;
        }

        SampleFloorRowSpan(areaKind, wallPlane, mapSize, RelocatedSampleRow, RelocatedSampleCol);
    }

    /// <summary>Updates the carried-over shading row cutoff limits preserved across indoor level loads.</summary>
    public void SetCarriedLightRowLimits(int limit, int dark, int far)
    {
        lightRow.Limit = limit;
        lightRow.Dark = dark;
        lightRow.Far = far;
    }

    /// <summary>Restores carried-over unpopulated floor row span endpoints and transition flags.</summary>
    public void RestoreFloorRowCarryover(
        short leftU,
        short leftV,
        short rightU,
        short rightV,
        bool subscreenRelocatedPlanes,
        bool exitedCityThroughGate)
    {
        floorRow.LeftU = leftU;
        floorRow.LeftV = leftV;
        floorRow.RightU = rightU;
        floorRow.RightV = rightV;
        floorRow.SubscreenRelocatedPlanes = subscreenRelocatedPlanes;
        floorRow.ExitedCityThroughGate = exitedCityThroughGate;
    }

    private void CaptureCityWallScratchWindow(ReadOnlySpan<ushort> wallPlane, Vec2i mapSize)
    {
        scratch.TierWindow ??= new byte[ScratchTierWindowBytes];
        var useMarginSentinel = !floorRow.SubscreenRelocatedPlanes || floorRow.SpellPreviewPinnedBlock;

        for (var i = 0; i < ScratchTierWindowBytes; i++)
        {
            var byteOff = ScratchTierBaseOffset + i;
            var col = (byteOff & 0xFF) >> 1;
            var row = (byteOff >> 8) & 0x7F;
            var word = SampleWallWord(wallPlane, mapSize, row, col, useMarginSentinel);
            scratch.TierWindow[i] = (byteOff & 1) == 0 ? (byte)(word & 0xFF) : (byte)(word >> 8);
        }
    }

    private void SampleFloorRowSpan(
        ArenaAreaKind areaKind,
        ReadOnlySpan<ushort> wallPlane,
        Vec2i mapSize,
        int row,
        int colBase)
    {
        var useMarginSentinel = areaKind == ArenaAreaKind.City && !floorRow.ExitedCityThroughGate;
        floorRow.LeftU = (short)SampleWallWord(wallPlane, mapSize, row, colBase, useMarginSentinel);
        floorRow.LeftV = (short)SampleWallWord(wallPlane, mapSize, row, colBase + 1, useMarginSentinel);
        floorRow.RightU = (short)SampleWallWord(wallPlane, mapSize, row, colBase + 2, useMarginSentinel);
        floorRow.RightV = (short)SampleWallWord(wallPlane, mapSize, row, colBase + 3, useMarginSentinel);
    }

    private static ushort SampleWallWord(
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

    private struct WaterBackdropCarryoverState
    {
        public int ChasmAnimFrame;
        public int CachedWaterShadeRow;
        public bool WaterBackdropCached;
        public byte[]? WaterFrame0OverflowOverlay;
    }

    private struct FogCarryoverState
    {
        public bool StaleFogActiveFromPreviousArea;
        public bool CarriedFogLightRadius;
        public byte CarriedLevelFogFlags;
        public ushort FogScrollX;
        public ushort FogScrollY;
    }

    private struct HurtShakeCarryoverState
    {
        public byte HurtTableKind;
        public int HurtFlashStep;
        public short ViewBobOffset;
    }

    private struct LightTableRemapState
    {
        public byte Primary;
        public byte Secondary;
        public byte Row15OddByte;
        public byte LastLoadedMonsterSpriteTypeId;
    }

    private struct FloorRowCarryoverState
    {
        public short LeftU;
        public short LeftV;
        public short RightU;
        public short RightV;
        public bool SubscreenRelocatedPlanes;
        public bool ExitedCityThroughGate;
        public bool SpellPreviewPinnedBlock;
        public bool PreserveScratchOnNextUnload;
    }

    private struct LightRowCarryoverState
    {
        public int Limit;
        public int Dark;
        public int Far;
        public int[]? LastCeilingTopRowLights;
    }

    private struct ScratchCarryoverState
    {
        public byte[]? TierWindow;
        public byte[]? ArmorWindow;
        public byte[]? SkyTextPage;
    }
}
