namespace ArenaRE;

/// <summary>Carried-over shared scratch tier/armor windows and sky/text carryover page.</summary>
public class WorldScratchCarryover
{
    private const int DefaultArmorTableBaseOffset = 0x5D7E - 0x5B54;
    private const int ScratchArmorTierDelta =
        WorldRenderCarryover.ScratchArmorBaseOffset - WorldRenderCarryover.ScratchTierBaseOffset;

    private byte[]? tierWindow;
    private byte[]? armorWindow;
    private byte[]? skyTextPage;
    private byte[]? handsEmsBank;

    private const int HandsEmsBankBytes = 0x10000;
    private const int CastHandsHeaderBytes = 0x014C;
    private const int CastHandsTierDelta = WorldRenderCarryover.ScratchTierBaseOffset - CastHandsHeaderBytes;

    /// <summary>Gets whether the 72-byte shared scratch tier window has been populated in this session.</summary>
    public bool HasTierWindow => tierWindow != null;
    /// <summary>Gets whether the 16-byte shared scratch armor quality window has been populated in this session.</summary>
    public bool HasArmorWindow => armorWindow != null;
    /// <summary>Gets the carried-over secondary moon sky-page text residue bytes.</summary>
    public ReadOnlySpan<byte> Moon2SkyResidue => skyTextPage != null
        ? skyTextPage.AsSpan(WorldRenderCarryover.Moon2SkyPageOffset, WorldRenderCarryover.Moon2SkyResidueBytes)
        : [];

    /// <summary>Reads byte <paramref name="index"/> (0..71) from the carried-over scratch tier window.</summary>
    public byte ReadTierByte(int index) =>
        tierWindow != null && (uint)index < (uint)tierWindow.Length ? tierWindow[index] : (byte)0;

    /// <summary>Reads byte <paramref name="index"/> (0..15) from the carried-over scratch armor quality window.</summary>
    public byte ReadArmorByte(int index) =>
        armorWindow != null && (uint)index < (uint)armorWindow.Length ? armorWindow[index] : (byte)0;

    /// <summary>Updates the scratch tier window with any bytes of <paramref name="source"/> past <paramref name="sourceOffset"/>.</summary>
    public void CaptureTierWindow(ReadOnlySpan<byte> source, int sourceOffset)
    {
        if (sourceOffset < 0 || source.Length <= sourceOffset)
            return;

        tierWindow ??= new byte[WorldRenderCarryover.ScratchTierWindowBytes];
        var copyLen = Math.Min(WorldRenderCarryover.ScratchTierWindowBytes, source.Length - sourceOffset);
        source.Slice(sourceOffset, copyLen).CopyTo(tierWindow);

        var armorOff = sourceOffset + ScratchArmorTierDelta;

        if (armorOff >= 0 && source.Length > armorOff)
            CaptureArmorWindow(source, armorOff);
    }

    /// <summary>Updates the scratch armor window with bytes from <paramref name="source"/> past <paramref name="sourceOffset"/>.</summary>
    public void CaptureArmorWindow(ReadOnlySpan<byte> source, int sourceOffset)
    {
        if (sourceOffset < 0 || source.Length <= sourceOffset)
            return;

        armorWindow ??= new byte[WorldRenderCarryover.ScratchArmorWindowBytes];
        var copyLen = Math.Min(WorldRenderCarryover.ScratchArmorWindowBytes, source.Length - sourceOffset);
        source.Slice(sourceOffset, copyLen).CopyTo(armorWindow);
    }

    /// <summary>Zeroes the scratch tier window and copies <paramref name="imagePixels"/> past <paramref name="sourceOffset"/>.</summary>
    public void WriteTierWindowFromImage(ReadOnlySpan<byte> imagePixels, int sourceOffset)
    {
        tierWindow ??= new byte[WorldRenderCarryover.ScratchTierWindowBytes];
        tierWindow.AsSpan().Clear();

        if (sourceOffset < 0 || imagePixels.Length <= sourceOffset)
            return;

        var copyLen = Math.Min(WorldRenderCarryover.ScratchTierWindowBytes, imagePixels.Length - sourceOffset);
        imagePixels.Slice(sourceOffset, copyLen).CopyTo(tierWindow);

        var armorOff = sourceOffset + ScratchArmorTierDelta;

        if (armorOff >= 0 && imagePixels.Length > armorOff)
            CaptureArmorWindow(imagePixels, armorOff);
    }

    /// <summary>Zeroes the 72-byte scratch tier window when a full-screen cutscene buffer overwrites scratch storage.</summary>
    public void ClearTierWindow()
    {
        tierWindow ??= new byte[WorldRenderCarryover.ScratchTierWindowBytes];
        tierWindow.AsSpan().Clear();
    }

    /// <summary>Resets the 16-byte scratch armor quality window to the default level-load table pattern.</summary>
    public void ResetArmorWindowToDefaultTable()
    {
        armorWindow ??= new byte[WorldRenderCarryover.ScratchArmorWindowBytes];

        for (var i = 0; i < WorldRenderCarryover.ScratchArmorWindowBytes; i++)
        {
            var entryOff = DefaultArmorTableBaseOffset + i;
            var tableWord = (ushort)(entryOff & ~1);
            armorWindow[i] = (entryOff & 1) == 0 ? (byte)(tableWord & 0xFF) : (byte)(tableWord >> 8);
        }
    }

    /// <summary>Samples city wall words into the 72-byte scratch tier window during city level unload.</summary>
    public void CaptureCityWallTierWindow(ReadOnlySpan<ushort> wallPlane, Vec2i mapSize, bool useMarginSentinel)
    {
        tierWindow ??= new byte[WorldRenderCarryover.ScratchTierWindowBytes];

        for (var i = 0; i < WorldRenderCarryover.ScratchTierWindowBytes; i++)
        {
            var byteOff = WorldRenderCarryover.ScratchTierBaseOffset + i;
            var col = (byteOff & 0xFF) >> 1;
            var row = (byteOff >> 8) & 0x7F;
            var word = WorldFloorRowCarryover.SampleWallWord(wallPlane, mapSize, row, col, useMarginSentinel);
            tierWindow[i] = (byteOff & 1) == 0 ? (byte)(word & 0xFF) : (byte)(word >> 8);
        }
    }

    /// <summary>Copies the carried-over scratch tier window into a fresh array, or returns null if uninitialized.</summary>
    public byte[]? SnapshotTierWindow() => tierWindow != null ? [.. tierWindow] : null;

    /// <summary>Copies the carried-over scratch armor quality window into a fresh array, or returns null if uninitialized.</summary>
    public byte[]? SnapshotArmorWindow() => armorWindow != null ? [.. armorWindow] : null;

    /// <summary>Copies the carried-over secondary moon sky-page residue into a fresh array, or returns null if uninitialized.</summary>
    public byte[]? SnapshotMoon2SkyResidue() =>
        skyTextPage != null && Moon2SkyResidue.IndexOfAnyExcept((byte)0) >= 0 ? Moon2SkyResidue.ToArray() : null;

    /// <summary>Copies the carried-over shared sky/text page into a fresh array, or returns null if uninitialized.</summary>
    public byte[]? SnapshotSkyTextPage() => skyTextPage != null ? [.. skyTextPage] : null;

    /// <summary>Restores the 72-byte scratch tier window from a checkpoint snapshot.</summary>
    public void RestoreTierWindow(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length == 0)
        {
            tierWindow = null;
            return;
        }

        tierWindow ??= new byte[WorldRenderCarryover.ScratchTierWindowBytes];
        tierWindow.AsSpan().Clear();
        bytes[..Math.Min(WorldRenderCarryover.ScratchTierWindowBytes, bytes.Length)].CopyTo(tierWindow);
    }

    /// <summary>Restores the 16-byte scratch armor quality window from a checkpoint snapshot.</summary>
    public void RestoreArmorWindow(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length == 0)
        {
            armorWindow = null;
            return;
        }

        armorWindow ??= new byte[WorldRenderCarryover.ScratchArmorWindowBytes];
        armorWindow.AsSpan().Clear();
        bytes[..Math.Min(WorldRenderCarryover.ScratchArmorWindowBytes, bytes.Length)].CopyTo(armorWindow);
    }

    /// <summary>Captures packed level text bytes onto the shared sky/text page without clearing trailing bytes.</summary>
    public void CaptureSkyPageTextResidue(ReadOnlySpan<byte> packedTextBytes)
    {
        if (packedTextBytes.Length == 0)
            return;

        skyTextPage ??= new byte[WorldRenderCarryover.SkyTextPageBytes];
        var copyLen = Math.Min(WorldRenderCarryover.SkyTextPageBytes, packedTextBytes.Length);
        packedTextBytes[..copyLen].CopyTo(skyTextPage);
    }

    /// <summary>Writes outdoor celestial asset bytes into the shared sky/text page without clearing surrounding bytes.</summary>
    public void CaptureSkyPageCelestialBytes(int offset, ReadOnlySpan<byte> bytes)
    {
        if (offset < 0 || offset >= WorldRenderCarryover.SkyTextPageBytes || bytes.Length == 0)
            return;

        skyTextPage ??= new byte[WorldRenderCarryover.SkyTextPageBytes];
        var copyLen = Math.Min(WorldRenderCarryover.SkyTextPageBytes - offset, bytes.Length);
        bytes[..copyLen].CopyTo(skyTextPage.AsSpan(offset));
    }

    /// <summary>Scans the shared sky/text page for null-terminated <paramref name="textIndex"/>, skipping backtick lines.</summary>
    public bool TryReadCarriedLevelText(int textIndex, out string text)
    {
        text = string.Empty;
        var page = skyTextPage;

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
            skyTextPage = null;
            return;
        }

        skyTextPage ??= new byte[WorldRenderCarryover.SkyTextPageBytes];
        skyTextPage.AsSpan().Clear();
        bytes[..Math.Min(WorldRenderCarryover.SkyTextPageBytes, bytes.Length)].CopyTo(skyTextPage);
    }

    /// <summary>Restores the secondary moon sky-page residue from a checkpoint snapshot.</summary>
    public void RestoreMoon2SkyResidue(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length == 0)
        {
            if (skyTextPage != null)
                skyTextPage.AsSpan(WorldRenderCarryover.Moon2SkyPageOffset, WorldRenderCarryover.Moon2SkyResidueBytes).Clear();

            return;
        }

        skyTextPage ??= new byte[WorldRenderCarryover.SkyTextPageBytes];
        var dst = skyTextPage.AsSpan(WorldRenderCarryover.Moon2SkyPageOffset, WorldRenderCarryover.Moon2SkyResidueBytes);
        dst.Clear();
        bytes[..Math.Min(WorldRenderCarryover.Moon2SkyResidueBytes, bytes.Length)].CopyTo(dst);
    }

    /// <summary>Writes raw weapon or spell-hand asset bytes into the carried-over 64 KB hands EMS bank.</summary>
    public void WriteHandsEmsBank(ReadOnlySpan<byte> assetBytes)
    {
        if (assetBytes.Length == 0)
            return;

        handsEmsBank ??= new byte[HandsEmsBankBytes];
        assetBytes[..Math.Min(HandsEmsBankBytes, assetBytes.Length)].CopyTo(handsEmsBank);
    }

    /// <summary>Captures any scratch tier window bytes written during a spell-casting hands frame copy.</summary>
    public void CaptureCastHandsScratchTier(int frameIndex)
    {
        var bank = handsEmsBank;

        if (bank == null || frameIndex < 0 || 0x0C + frameIndex * 2 + 2 > bank.Length)
            return;

        var height = BinaryPrimitives.ReadUInt16LittleEndian(bank.AsSpan(2, 2));
        var rowBytes = BinaryPrimitives.ReadUInt16LittleEndian(bank.AsSpan(4, 2));
        var frameSize = (ushort)(rowBytes * height);
        var copyBytes = ((frameSize + 3) >> 2) << 2;

        if (CastHandsHeaderBytes + copyBytes <= WorldRenderCarryover.ScratchTierBaseOffset)
            return;

        var packedSrcOff = BinaryPrimitives.ReadUInt16LittleEndian(bank.AsSpan(0x0C + frameIndex * 2, 2));
        var avail = Math.Min(
            WorldRenderCarryover.ScratchTierWindowBytes,
            CastHandsHeaderBytes + copyBytes - WorldRenderCarryover.ScratchTierBaseOffset);
        tierWindow ??= new byte[WorldRenderCarryover.ScratchTierWindowBytes];

        for (var i = 0; i < avail; i++)
            tierWindow[i] = bank[(packedSrcOff + CastHandsTierDelta + i) & 0xFFFF];
    }

    /// <summary>Copies the trimmed non-zero prefix of the carried-over hands EMS bank, or returns null if unused.</summary>
    public byte[]? SnapshotHandsEmsBank()
    {
        var bank = handsEmsBank;

        if (bank == null)
            return null;

        var lastNonZero = bank.AsSpan().LastIndexOfAnyExcept((byte)0);
        return lastNonZero >= 0 ? bank[..(lastNonZero + 1)] : null;
    }

    /// <summary>Restores the carried-over hands EMS bank from a checkpoint snapshot.</summary>
    public void RestoreHandsEmsBank(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length == 0)
        {
            handsEmsBank = null;
            return;
        }

        handsEmsBank ??= new byte[HandsEmsBankBytes];
        handsEmsBank.AsSpan().Clear();
        bytes[..Math.Min(HandsEmsBankBytes, bytes.Length)].CopyTo(handsEmsBank);
    }
}
