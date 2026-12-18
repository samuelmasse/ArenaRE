namespace ArenaRE;

/// <summary>Light and fog shading lookup table (.LGT) mapping (shadeRow, paletteIndex) to shaded palette index.</summary>
public class LightTable
{
    /// <summary>Number of VGA palette entries per shading row (256).</summary>
    public const int Columns = 256;
    /// <summary>Number of shading rows stored in a standard .LGT file (13).</summary>
    public const int SourceRowCount = 13;
    /// <summary>Total shading rows after synthesizing DOS dark/fog rows 13 and 14 (15).</summary>
    public const int ExpandedRowCount = 15;
    /// <summary>Default clear/dark fill color for rows 13 and 14 (0x70).</summary>
    public const byte DefaultDarkFillColor = 0x70;
    /// <summary>Fog fill color for rows 13 and 14 when using FOG.LGT (0x64).</summary>
    public const byte FogFillColor = 0x64;

    private const int DarkZeroPrefix = 16;

    private readonly int rowCount;
    private readonly byte[] entries;
    private readonly byte[] emsEntries;

    /// <summary>Initializes a light table with matching base and polygon-bank shading tables.</summary>
    public LightTable(int rowCount, byte[] entries)
        : this(rowCount, entries, BuildEmsEntries(rowCount, entries))
    {
    }

    private LightTable(int rowCount, byte[] entries, byte[] emsEntries)
    {
        this.rowCount = rowCount;
        this.entries = entries;
        this.emsEntries = emsEntries;
    }

    /// <summary>Gets the number of 256-byte shade rows in the table.</summary>
    public int RowCount => rowCount;
    /// <summary>Gets the base lookup table bytes (rows 13..14 zeroed on indices 0..15).</summary>
    public ReadOnlySpan<byte> Entries => entries;
    /// <summary>
    /// Gets the texture-bank shade table bytes used by wall, floor, and ceiling polygon rasterizers
    /// (rows 13..14 filled with <c>fogFillColor</c> across all 256 palette entries).
    /// </summary>
    public ReadOnlySpan<byte> EmsEntries => emsEntries;

    /// <summary>Parses a .LGT shading table using the default dark fill color (0x70) for synthesized DOS rows 13 and 14.</summary>
    public static LightTable Parse(ReadOnlySpan<byte> data) => Parse(data, DefaultDarkFillColor);

    /// <summary>Parses a .LGT shading table and synthesizes DOS rows 13 and 14 for standard 13-row tables.</summary>
    public static LightTable Parse(ReadOnlySpan<byte> raw, byte fogFillColor)
    {
        if (raw.Length == 0 || raw.Length % Columns != 0)
            throw new InvalidDataException($"Invalid .LGT length {raw.Length} (expected multiple of {Columns}).");

        var sourceRows = raw.Length / Columns;

        if (sourceRows == SourceRowCount)
        {
            // Base shade table zeroes indices 0..15 on rows 13..14; polygon bank fills all 256 entries with fogFillColor.
            var expanded = new byte[ExpandedRowCount * Columns];
            raw.CopyTo(expanded);
            FillDarkRows(expanded, fogFillColor);

            var ems = new byte[ExpandedRowCount * Columns];
            raw.CopyTo(ems);
            FillEmsDarkRows(ems, fogFillColor);
            return new(ExpandedRowCount, expanded, ems);
        }

        var copy = raw.ToArray();
        return new(sourceRows, copy, BuildEmsEntries(sourceRows, copy));
    }

    /// <summary>Returns a copy of this light table with DOS dark/fog rows 13 and 14 filled with <paramref name="fogFillColor"/>.</summary>
    public LightTable WithFogFillColor(byte fogFillColor)
    {
        var targetRows = rowCount == SourceRowCount ? ExpandedRowCount : rowCount;
        var copy = new byte[targetRows * Columns];
        entries.AsSpan(0, Math.Min(entries.Length, copy.Length)).CopyTo(copy);

        var ems = new byte[targetRows * Columns];
        entries.AsSpan(0, Math.Min(entries.Length, ems.Length)).CopyTo(ems);

        if (targetRows >= ExpandedRowCount)
        {
            FillDarkRows(copy, fogFillColor);
            FillEmsDarkRows(ems, fogFillColor);
        }

        return new(targetRows, copy, ems);
    }

    /// <summary>
    /// Returns a copy of this light table with all 512 bytes of dark/fog rows 13..14 filled with <paramref name="fogFillColor"/>
    /// (including indices 0..15), used when resetting the clear or fog lighting tables.
    /// </summary>
    public LightTable WithFullDarkRows(byte fogFillColor)
    {
        var targetRows = rowCount == SourceRowCount ? ExpandedRowCount : rowCount;
        var copy = new byte[targetRows * Columns];
        entries.AsSpan(0, Math.Min(entries.Length, copy.Length)).CopyTo(copy);

        if (targetRows >= ExpandedRowCount)
            FillEmsDarkRows(copy, fogFillColor);

        return new(targetRows, copy, (byte[])copy.Clone());
    }

    /// <summary>Maps <paramref name="colorIndex"/> through shading level <paramref name="shadeRow"/>.</summary>
    public byte Shade(int shadeRow, byte colorIndex) => entries[shadeRow * Columns + colorIndex];

    private static void FillDarkRows(byte[] table, byte fogFillColor)
    {
        for (var row = SourceRowCount; row < ExpandedRowCount; row++)
        {
            var rowSpan = table.AsSpan(row * Columns, Columns);
            rowSpan[..DarkZeroPrefix].Clear();
            rowSpan[DarkZeroPrefix..].Fill(fogFillColor);
        }
    }

    private static void FillEmsDarkRows(byte[] table, byte fogFillColor)
    {
        for (var row = SourceRowCount; row < ExpandedRowCount; row++)
            table.AsSpan(row * Columns, Columns).Fill(fogFillColor);
    }

    private static byte[] BuildEmsEntries(int rowCount, byte[] entries)
    {
        var ems = new byte[entries.Length];
        entries.CopyTo(ems, 0);

        if (rowCount >= ExpandedRowCount && entries.Length >= ExpandedRowCount * Columns)
        {
            var fogFill = entries[SourceRowCount * Columns + DarkZeroPrefix];
            FillEmsDarkRows(ems, fogFill);
        }

        return ems;
    }
}
