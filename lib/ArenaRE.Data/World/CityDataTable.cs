namespace ArenaRE;

/// <summary>Parsed CITYDATA.64 / CITYDATA.65 province and location catalog (9 provinces x 0x4CC bytes).</summary>
public class CityDataTable(IReadOnlyList<ProvinceRecord> provinces)
{
    public const int ProvinceCount = 9;
    public const int ProvinceBlockBytes = 0x04CC;
    public const int LocationEntryBytes = 25;
    public const int LocationsPerProvince = 48;

    /// <summary>Gets all provinces loaded from CITYDATA.</summary>
    public IReadOnlyList<ProvinceRecord> Provinces => provinces;

    /// <summary>Parses a CITYDATA.64 or CITYDATA.65 file buffer.</summary>
    public static CityDataTable Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < ProvinceCount * ProvinceBlockBytes)
            throw new InvalidDataException(
                $"Truncated CITYDATA file: expected at least {ProvinceCount * ProvinceBlockBytes} bytes, got {data.Length}.");

        var provinces = new List<ProvinceRecord>(ProvinceCount);

        for (var p = 0; p < ProvinceCount; p++)
            provinces.Add(ParseProvince(data.Slice(p * ProvinceBlockBytes, ProvinceBlockBytes)));

        return new(provinces);
    }

    private static ProvinceRecord ParseProvince(ReadOnlySpan<byte> block)
    {
        var name = ReadNullTerminated(block.Slice(0, 20));
        var x = BinaryPrimitives.ReadUInt16LittleEndian(block.Slice(20, 2));
        var y = BinaryPrimitives.ReadUInt16LittleEndian(block.Slice(22, 2));
        var width = BinaryPrimitives.ReadUInt16LittleEndian(block.Slice(24, 2));
        var height = BinaryPrimitives.ReadUInt16LittleEndian(block.Slice(26, 2));
        var bounds = new Box2i(new(x, y), new(x + width, y + height));
        var locations = new List<CityLocationRecord>(LocationsPerProvince);

        for (var i = 0; i < LocationsPerProvince; i++)
        {
            var entry = block.Slice(28 + i * LocationEntryBytes, LocationEntryBytes);
            var locName = ReadNullTerminated(entry.Slice(0, 20));
            var locX = BinaryPrimitives.ReadUInt16LittleEndian(entry.Slice(20, 2));
            var locY = BinaryPrimitives.ReadUInt16LittleEndian(entry.Slice(22, 2));
            var flags = entry[24];
            locations.Add(new(locName, new(locX, locY), flags));
        }

        return new(name, bounds, locations);
    }

    private static string ReadNullTerminated(ReadOnlySpan<byte> raw)
    {
        var len = raw.IndexOf((byte)0);
        var slice = len >= 0 ? raw[..len] : raw;
        return Encoding.ASCII.GetString(slice);
    }
}
