namespace ArenaRE;

/// <summary>Pure location visibility, search, nearest-location, and 1-bit hit-mask rules for Tamriel travel maps.</summary>
public static class WorldTravelLocationRules
{
    /// <summary>Imperial Province index.</summary>
    public const int ImperialProvinceIndex = 8;
    /// <summary>Packed location ID for the Imperial City.</summary>
    public const int ImperialCityLocationId = 0x0100;
    /// <summary>Number of non-dungeon settlements per province (8 cities, 8 towns, 16 villages).</summary>
    public const int ProvincePlaceCount = 32;
    /// <summary>Number of dungeon slots per province (indices 32..47).</summary>
    public const int ProvinceDungeonCount = 16;
    /// <summary>CITYDATA flags bit marking a discovered dungeon visible on the province map.</summary>
    public const byte DungeonKnownBit = 0x02;

    /// <summary>Returns whether location <paramref name="locationIndex"/> (0..47) is visible, clickable, and searchable.</summary>
    public static bool IsLocationVisibleOnMap(int provinceIndex, int locationIndex, byte flags, string? name)
    {
        if (name != null && string.IsNullOrWhiteSpace(name))
            return false;

        if ((uint)locationIndex >= CityDataTable.LocationsPerProvince)
            return false;

        if (locationIndex >= ProvincePlaceCount)
            return (flags & DungeonKnownBit) != 0;

        if (provinceIndex == ImperialProvinceIndex)
            return locationIndex == 0;

        return true;
    }

    /// <summary>Finds a visible location matching <paramref name="query"/> (exact, then prefix, then substring).</summary>
    public static int FindMatchingLocation(ProvinceRecord province, int provinceIndex, string? query)
    {
        var trimmed = query?.Trim();

        if (string.IsNullOrEmpty(trimmed))
            return -1;

        var locations = province.Locations;
        var prefixHit = -1;
        var substringHit = -1;

        for (var i = 0; i < locations.Count; i++)
        {
            var loc = locations[i];

            if (!IsLocationVisibleOnMap(provinceIndex, i, loc.Flags, loc.Name))
                continue;

            if (string.Equals(loc.Name, trimmed, StringComparison.OrdinalIgnoreCase))
                return i;

            if (prefixHit < 0 && loc.Name.StartsWith(trimmed, StringComparison.OrdinalIgnoreCase))
                prefixHit = i;
            else if (substringHit < 0 && loc.Name.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
                substringHit = i;
        }

        return prefixHit >= 0 ? prefixHit : substringHit;
    }

    /// <summary>Finds the nearest visible settlement or discovered dungeon using octagonal distance (ties keep later slot).</summary>
    public static NearestLocationHit FindNearestVisibleLocation(
        ProvinceRecord province,
        int provinceIndex,
        int mouseX,
        int mouseY)
    {
        if (provinceIndex == ImperialProvinceIndex)
            return new(0, 0, 1, WorldGeography.LocationKindCity);

        var bestDist = 0x03E8;
        var bestIdx = 0;
        var locations = province.Locations;

        for (var i = 0; i < locations.Count; i++)
        {
            var loc = locations[i];

            if (!IsLocationVisibleOnMap(provinceIndex, i, loc.Flags, loc.Name))
                continue;

            var dx = AbsDiff16((ushort)mouseX, (ushort)loc.Position.X);
            var dy = AbsDiff16((ushort)mouseY, (ushort)loc.Position.Y);
            var minor = dx <= dy ? dx : dy;
            var major = dx <= dy ? dy : dx;
            var dist = (minor >> 2) + major;

            if (dist <= bestDist)
            {
                bestDist = dist;
                bestIdx = i;
            }
        }

        var dosLabelKind = bestIdx >= ProvincePlaceCount ? 3 : bestIdx >= 16 ? 2 : bestIdx < 8 ? 1 : 0;
        var locKind = ClassifyLocationKind(bestIdx);
        return new(bestIdx, bestDist, dosLabelKind, locKind);
    }

    /// <summary>Tests a classic screen point against a region origin/size box and its MSB-first 1-bit pixel hit mask.</summary>
    public static bool HitTestRegionMask(int x, int y, Box2i rectOriginAndSize, ReadOnlySpan<byte> maskBits)
    {
        var rx = rectOriginAndSize.Min.X;
        var ry = rectOriginAndSize.Min.Y;
        var rw = rectOriginAndSize.Max.X;
        var rh = rectOriginAndSize.Max.Y;

        if (rw <= 0 || rh <= 0)
            return false;

        if (x < rx || x > rx + rw || y < ry || y > ry + rh)
            return false;

        if (maskBits.IsEmpty)
            return true;

        var relX = x - rx;
        var relY = y - ry;

        if ((uint)relX >= (uint)rw || (uint)relY >= (uint)rh)
            return false;

        var rowBytes = (rw + 7) >> 3;
        var byteIdx = rowBytes * relY + (relX >> 3);

        if ((uint)byteIdx >= (uint)maskBits.Length)
            return false;

        var bitMask = (byte)(0x80 >> (relX & 7));
        return (maskBits[byteIdx] & bitMask) != 0;
    }

    /// <summary>Resolves the player's current province-local map pixel coordinates from <paramref name="cityData"/>.</summary>
    public static Vec2i ResolveCurrentLocationCoords(WorldGeography geo, CityDataTable? cityData)
    {
        if (cityData == null || (uint)geo.Location.ProvinceIndex >= (uint)cityData.Provinces.Count)
            return new(160, 100);

        var prov = cityData.Provinces[geo.Location.ProvinceIndex];
        int slotIdx;

        if (geo.Location.LocationKind == WorldGeography.LocationKindDungeon)
        {
            slotIdx = geo.Location.LocationId is >= ProvincePlaceCount and < CityDataTable.LocationsPerProvince
                ? geo.Location.LocationId
                : ProvincePlaceCount + (geo.Location.LocationId & 0x0F);
        }
        else if (geo.Location.ProvinceIndex == ImperialProvinceIndex)
            slotIdx = 0;
        else slotIdx = geo.Location.LocationId & 0x1F;

        return (uint)slotIdx < (uint)prov.Locations.Count ? prov.Locations[slotIdx].Position : new(160, 100);
    }

    /// <summary>Classifies a 0..47 province slot index into City, Town, Village, or Dungeon.</summary>
    public static int ClassifyLocationKind(int locationIndex) =>
        locationIndex >= ProvincePlaceCount ? WorldGeography.LocationKindDungeon
        : locationIndex >= 16 ? WorldGeography.LocationKindVillage
        : locationIndex >= 8 ? WorldGeography.LocationKindTown
        : WorldGeography.LocationKindCity;

    /// <summary>Resolves a province's world-map bounding box from <paramref name="cityData"/> or unpacked window rects.</summary>
    public static Box2i GetProvinceBounds(
        CityDataTable? cityData,
        int provinceIndex,
        ReadOnlySpan<Box2i> worldWindowRects)
    {
        if (cityData != null && (uint)provinceIndex < (uint)cityData.Provinces.Count)
            return cityData.Provinces[provinceIndex].MapBounds;

        var idx = Math.Clamp(provinceIndex, 0, Math.Max(0, worldWindowRects.Length - 1));

        if ((uint)idx < (uint)worldWindowRects.Length)
        {
            var r = worldWindowRects[idx];
            return new(r.Min, new(r.Min.X + r.Max.X, r.Min.Y + r.Max.Y));
        }

        return default;
    }

    /// <summary>Computes the 16-bit absolute difference between two unsigned coordinates.</summary>
    public static ushort AbsDiff16(ushort lhs, ushort rhs)
    {
        var diff = (ushort)(lhs - rhs);
        return (short)diff < 0 ? (ushort)(0u - diff) : diff;
    }
}
