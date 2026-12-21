namespace ArenaRE;

/// <summary>Persistent cross-level classic renderer cache and light-table carryover state.</summary>
public class WorldRenderCarryover
{
    private int chasmAnimFrame;
    private int cachedWaterShadeRow;
    private bool waterBackdropCached;
    private byte[]? waterFrame0OverflowOverlay;
    private byte activeLightTableRemapPrimary;
    private byte activeLightTableRemapSecondary;
    private byte activeLightTableRow15OddByte;
    private bool staleFogActiveFromPreviousArea;

    /// <summary>Gets a reference to the persistent 0..4 animated water/lava chasm backdrop frame counter.</summary>
    public ref int ChasmAnimFrame => ref chasmAnimFrame;
    /// <summary>Gets a reference to the cached LIGHT.TAB shade row (0..15) baked into cached water frames.</summary>
    public ref int CachedWaterShadeRow => ref cachedWaterShadeRow;
    /// <summary>Gets a reference to whether water backdrop frames are currently cached across indoor entries.</summary>
    public ref bool WaterBackdropCached => ref waterBackdropCached;
    /// <summary>Gets a reference to column-major overflow wall texture bytes spilled over cached water frame 0.</summary>
    public ref byte[]? WaterFrame0OverflowOverlay => ref waterFrame0OverflowOverlay;
    /// <summary>Gets a reference to the active LIGHT.TAB row-14 translucent remap byte (Ghost/Wraith eyes).</summary>
    public ref byte ActiveLightTableRemapPrimary => ref activeLightTableRemapPrimary;
    /// <summary>Gets a reference to the active LIGHT.TAB row-15 translucent remap byte.</summary>
    public ref byte ActiveLightTableRemapSecondary => ref activeLightTableRemapSecondary;
    /// <summary>Gets a reference to the LIGHT.TAB row-15 odd-index byte preserved across indoor subscreens.</summary>
    public ref byte ActiveLightTableRow15OddByte => ref activeLightTableRow15OddByte;
    /// <summary>Gets a reference to whether the prior area left fog lighting active before frame 0 clears it.</summary>
    public ref bool StaleFogActiveFromPreviousArea => ref staleFogActiveFromPreviousArea;
}
