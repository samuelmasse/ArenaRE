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

    private readonly WorldFloorRowCarryover floorRow = new();
    private readonly WorldScratchCarryover scratch = new();
    private WaterBackdropCarryoverState waterBackdrop;
    private FogCarryoverState fogCarryover;
    private LightTableRemapState lightRemap;
    private LightRowCarryoverState lightRow = new() { Limit = 14, Dark = 13, Far = 14 };
    private HurtShakeCarryoverState hurtShake;
    private ushort carriedEditBlink;
    private bool scalerStackClobbered;

    /// <summary>Gets the carried-over unpopulated floor row span endpoints (left U/V, right U/V).</summary>
    public (short LeftU, short LeftV, short RightU, short RightV) UnpopulatedFloorRowSpan => floorRow.UnpopulatedFloorRowSpan;
    /// <summary>Gets the carried-over shading row cutoff limits preserved across indoor level loads.</summary>
    public (int Limit, int Dark, int Far) CarriedLightRowLimits => (lightRow.Limit, lightRow.Dark, lightRow.Far);
    /// <summary>Gets whether the 72-byte shared scratch tier window has been populated in this session.</summary>
    public bool HasScratchTierWindow => scratch.HasTierWindow;
    /// <summary>Gets whether the 16-byte shared scratch armor quality window has been populated in this session.</summary>
    public bool HasScratchArmorWindow => scratch.HasArmorWindow;
    /// <summary>Gets the carried-over secondary moon sky-page text residue bytes.</summary>
    public ReadOnlySpan<byte> Moon2SkyResidue => scratch.Moon2SkyResidue;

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
    /// <summary>Gets a reference to whether fresh encounter graphics loading clobbered the sprite scaler stack slot.</summary>
    public ref bool ScalerStackClobbered => ref scalerStackClobbered;
    /// <summary>Gets a reference to the shared classic inline-edit blink counter (DGROUP:0xA84C) carried across screens.</summary>
    public ref ushort CarriedEditBlink => ref carriedEditBlink;

    /// <summary>Gets the persistent 9-point top ceiling light row buffer preserved across subscreens.</summary>
    public int[] GetLastCeilingTopRowLights() => lightRow.LastCeilingTopRowLights ??= new int[9];

    /// <summary>Reads byte <paramref name="index"/> (0..71) from the carried-over scratch tier window.</summary>
    public byte ReadScratchTierByte(int index) => scratch.ReadTierByte(index);

    /// <summary>Reads byte <paramref name="index"/> (0..15) from the carried-over scratch armor quality window.</summary>
    public byte ReadScratchArmorByte(int index) => scratch.ReadArmorByte(index);

    /// <summary>Updates the scratch tier window with any bytes of <paramref name="source"/> past <paramref name="sourceOffset"/>.</summary>
    public void CaptureScratchTierWindow(ReadOnlySpan<byte> source, int sourceOffset) =>
        scratch.CaptureTierWindow(source, sourceOffset);

    /// <summary>Updates the scratch armor window with bytes from <paramref name="source"/> past <paramref name="sourceOffset"/>.</summary>
    public void CaptureScratchArmorWindow(ReadOnlySpan<byte> source, int sourceOffset) =>
        scratch.CaptureArmorWindow(source, sourceOffset);

    /// <summary>Updates the scratch tier window for a travel transition, preserving it across the outgoing level unload.</summary>
    public void CaptureScratchTierWindowForTransition(ReadOnlySpan<byte> source, int sourceOffset)
    {
        floorRow.MarkPreserveScratchOnNextUnload();
        scratch.CaptureTierWindow(source, sourceOffset);
    }

    /// <summary>Zeroes the scratch tier window and copies <paramref name="imagePixels"/> past <paramref name="sourceOffset"/>.</summary>
    public void WriteScratchTierWindowFromImage(ReadOnlySpan<byte> imagePixels, int sourceOffset) =>
        scratch.WriteTierWindowFromImage(imagePixels, sourceOffset);

    /// <summary>Zeroes the 72-byte scratch tier window when a full-screen cutscene buffer overwrites scratch storage.</summary>
    public void ClearScratchTierWindow() => scratch.ClearTierWindow();

    /// <summary>Resets the 16-byte scratch armor quality window to the default level-load table pattern.</summary>
    public void ResetScratchArmorWindowToDefaultTable() => scratch.ResetArmorWindowToDefaultTable();

    /// <summary>Copies the carried-over scratch tier window into a fresh array, or returns null if uninitialized.</summary>
    public byte[]? SnapshotScratchTierWindow() => scratch.SnapshotTierWindow();

    /// <summary>Copies the carried-over scratch armor quality window into a fresh array, or returns null if uninitialized.</summary>
    public byte[]? SnapshotScratchArmorWindow() => scratch.SnapshotArmorWindow();

    /// <summary>Copies the carried-over secondary moon sky-page residue into a fresh array, or returns null if uninitialized.</summary>
    public byte[]? SnapshotMoon2SkyResidue() => scratch.SnapshotMoon2SkyResidue();

    /// <summary>Copies the carried-over shared sky/text page into a fresh array, or returns null if uninitialized.</summary>
    public byte[]? SnapshotSkyTextPage() => scratch.SnapshotSkyTextPage();

    /// <summary>Restores the 72-byte scratch tier window from a checkpoint snapshot.</summary>
    public void RestoreScratchTierWindow(ReadOnlySpan<byte> bytes) => scratch.RestoreTierWindow(bytes);

    /// <summary>Restores the 16-byte scratch armor quality window from a checkpoint snapshot.</summary>
    public void RestoreScratchArmorWindow(ReadOnlySpan<byte> bytes) => scratch.RestoreArmorWindow(bytes);

    /// <summary>Captures packed level text bytes onto the shared sky/text page without clearing trailing bytes.</summary>
    public void CaptureSkyPageTextResidue(ReadOnlySpan<byte> packedTextBytes) =>
        scratch.CaptureSkyPageTextResidue(packedTextBytes);

    /// <summary>Writes outdoor celestial asset bytes into the shared sky/text page without clearing surrounding bytes.</summary>
    public void CaptureSkyPageCelestialBytes(int offset, ReadOnlySpan<byte> bytes) =>
        scratch.CaptureSkyPageCelestialBytes(offset, bytes);

    /// <summary>Scans the shared sky/text page for null-terminated <paramref name="textIndex"/>, skipping backtick lines.</summary>
    public bool TryReadCarriedLevelText(int textIndex, out string text) =>
        scratch.TryReadCarriedLevelText(textIndex, out text);

    /// <summary>Restores the shared sky/text page from a checkpoint snapshot.</summary>
    public void RestoreSkyTextPage(ReadOnlySpan<byte> bytes) => scratch.RestoreSkyTextPage(bytes);

    /// <summary>Restores the secondary moon sky-page residue from a checkpoint snapshot.</summary>
    public void RestoreMoon2SkyResidue(ReadOnlySpan<byte> bytes) => scratch.RestoreMoon2SkyResidue(bytes);

    /// <summary>Writes raw weapon or spell-hand asset bytes into the carried-over 64 KB hands EMS bank.</summary>
    public void WriteHandsEmsBank(ReadOnlySpan<byte> assetBytes) => scratch.WriteHandsEmsBank(assetBytes);

    /// <summary>Captures any scratch tier window bytes written during a spell-casting hands frame copy.</summary>
    public void CaptureCastHandsScratchTier(int frameIndex) => scratch.CaptureCastHandsScratchTier(frameIndex);

    /// <summary>Copies the trimmed non-zero prefix of the carried-over hands EMS bank, or returns null if unused.</summary>
    public byte[]? SnapshotHandsEmsBank() => scratch.SnapshotHandsEmsBank();

    /// <summary>Restores the carried-over hands EMS bank from a checkpoint snapshot.</summary>
    public void RestoreHandsEmsBank(ReadOnlySpan<byte> bytes) => scratch.RestoreHandsEmsBank(bytes);

    /// <summary>Captures carried-over floor row span endpoints from the outgoing level's wall plane.</summary>
    public void CaptureFloorRowCarryover(ArenaAreaKind areaKind, ReadOnlySpan<ushort> wallPlane, Vec2i mapSize)
    {
        if (floorRow.ConsumeCityWallScratchCapture(areaKind, out var useMarginSentinel))
            scratch.CaptureCityWallTierWindow(wallPlane, mapSize, useMarginSentinel);

        floorRow.CaptureSpanAndResetFlags(areaKind, wallPlane, mapSize);
    }

    /// <summary>Updates floor row carryover when a full-screen subscreen relocates active map planes.</summary>
    public void MarkSubscreenRelocatedPlanes(
        ArenaAreaKind areaKind,
        ReadOnlySpan<ushort> wallPlane,
        Vec2i mapSize,
        bool clearDungeonFloorRow) =>
        floorRow.MarkSubscreenRelocatedPlanes(areaKind, wallPlane, mapSize, clearDungeonFloorRow);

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
        bool exitedCityThroughGate) =>
        floorRow.Restore(leftU, leftV, rightU, rightV, subscreenRelocatedPlanes, exitedCityThroughGate);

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

    private struct LightRowCarryoverState
    {
        public int Limit;
        public int Dark;
        public int Far;
        public int[]? LastCeilingTopRowLights;
    }
}
