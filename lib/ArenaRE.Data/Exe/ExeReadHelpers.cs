namespace ArenaRE;

/// <summary>Shared low-level segment array and table readers for executable data extractors.</summary>
internal static class ExeReadHelpers
{
    private const int ControlRecordStride = 0x0062;

    internal static sbyte[] ReadSBytes(AcdImage image, ushort seg, ushort off, int length)
    {
        var slice = image.ReadSlice(seg, off, length);
        var result = new sbyte[length];

        for (var i = 0; i < length; i++)
            result[i] = (sbyte)slice[i];

        return result;
    }

    internal static uint[] ReadU32Array(AcdImage image, ushort seg, ushort off, int count)
    {
        var result = new uint[count];

        for (var i = 0; i < count; i++)
            result[i] = image.ReadU32(seg, (ushort)(off + i * 4));

        return result;
    }

    internal static byte[][] ReadNearPtrFixedByteTables(
        AcdImage image,
        ushort seg,
        ushort ptrTableOff,
        int tableCount,
        int entryLength)
    {
        var tables = new byte[tableCount][];

        for (var i = 0; i < tableCount; i++)
        {
            var tableOff = image.ReadU16(seg, (ushort)(ptrTableOff + i * 2));
            tables[i] = image.ReadBytes(seg, tableOff, entryLength);
        }

        return tables;
    }

    internal static byte[][] ReadNearPtrTerminatedByteLists(AcdImage image, ushort seg, ushort ptrTableOff, int count)
    {
        var lists = new byte[count][];

        for (var i = 0; i < count; i++)
        {
            var listOff = image.ReadU16(seg, (ushort)(ptrTableOff + i * 2));
            lists[i] = [.. ReadTerminatedByteList(image, seg, listOff)];
        }

        return lists;
    }

    internal static byte[][] ReadNullTerminatedByteLists(AcdImage image, ushort seg, ushort startOff, int count)
    {
        var lists = new byte[count][];
        var cursor = startOff;

        for (var i = 0; i < count; i++)
        {
            var items = new List<byte>();

            while (true)
            {
                var value = image.ReadU8(seg, cursor++);

                if (value == 0)
                    break;

                items.Add(value);
            }

            lists[i] = [.. items];
        }

        return lists;
    }

    internal static string[][] ReadNearPtrNullSeparatedStringLists(
        AcdImage image,
        ushort seg,
        ushort ptrTableOff,
        int tableCount,
        int stringsPerTable)
    {
        var lists = new string[tableCount][];

        for (var i = 0; i < tableCount; i++)
        {
            var listOff = image.ReadU16(seg, (ushort)(ptrTableOff + i * 2));
            lists[i] = image.ReadNullSeparatedStrings(seg, listOff, stringsPerTable);
        }

        return lists;
    }

    internal static Vec2i[] ReadBytePairsAsVec2i(AcdImage image, ushort seg, ushort off, int count)
    {
        var result = new Vec2i[count];

        for (var i = 0; i < count; i++)
        {
            var col = image.ReadU8(seg, (ushort)(off + i * 2));
            var row = image.ReadU8(seg, (ushort)(off + i * 2 + 1));
            result[i] = new(col, row);
        }

        return result;
    }

    internal static byte[][] ReadByteGrid(AcdImage image, ushort seg, ushort off, int rows, int cols)
    {
        var grid = new byte[rows][];

        for (var r = 0; r < rows; r++)
            grid[r] = image.ReadBytes(seg, (ushort)(off + r * cols), cols);

        return grid;
    }

    internal static string[] ReadFixedAsciiStrings(AcdImage image, ushort seg, ushort off, int count, int stride)
    {
        var result = new string[count];

        for (var i = 0; i < count; i++)
            result[i] = Encoding.ASCII.GetString(image.ReadSlice(seg, (ushort)(off + i * stride), stride));

        return result;
    }

    internal static List<byte> ReadTerminatedByteList(AcdImage image, ushort seg, ushort startOff)
    {
        var list = new List<byte>();
        var cursor = startOff;

        for (var i = 0; i < 64; i++)
        {
            var val = image.ReadU8(seg, cursor++);

            if (val == 0xFF)
                break;

            list.Add(val);
        }

        return list;
    }

    internal static List<Box2i> ReadControlRegionBounds(AcdImage image, ushort baseOff, int count)
    {
        var list = new List<Box2i>(count);

        for (var i = 0; i < count; i++)
        {
            var off = (ushort)(baseOff + i * ControlRecordStride);
            var x = image.ReadU16(AcdImage.DataSegment, off);
            var y = image.ReadU16(AcdImage.DataSegment, (ushort)(off + 2));
            var w = image.ReadU16(AcdImage.DataSegment, (ushort)(off + 4));
            var h = image.ReadU16(AcdImage.DataSegment, (ushort)(off + 6));
            list.Add(new(new(x, y), new(x + w, y + h)));
        }

        return list;
    }
}
