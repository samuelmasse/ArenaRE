namespace ArenaRE;

/// <summary>Pure deterministic building seed, coordinate, price, and formatting helpers for classic shops.</summary>
public static class ShopContextSeedRules
{
    /// <summary>
    /// Classic interior witness threshold offset left in the lockpick-chance register after dismissing a failed
    /// steal or tavern-sneak message box (effective guard alert chance is <c>100 - 0x11 = 83%</c>).
    /// </summary>
    public const byte ClassicStealMessageBoxWitnessBias = 0x11;

    /// <summary>Maps a UI <see cref="ArenaShopKind"/> to its <see cref="WorldGeography"/> building kind code.</summary>
    public static int MapShopKindToBuildingKind(ArenaShopKind kind) => kind switch
    {
        ArenaShopKind.EquipmentStore => WorldGeography.BuildingKindEquipmentStore,
        ArenaShopKind.MagesGuild => WorldGeography.BuildingKindMagesGuild,
        ArenaShopKind.Tavern => WorldGeography.BuildingKindTavern,
        ArenaShopKind.Temple => WorldGeography.BuildingKindTemple,
        ArenaShopKind.Palace => WorldGeography.BuildingKindPalace,
        _ => 0,
    };

    /// <summary>Computes the packed location key for the currently active building.</summary>
    public static uint ComputeCurrentLocationKey(WorldGeography geo) =>
        (uint)((geo.Location.ProvinceIndex << 16)
            | (geo.Location.LocationId << 8)
            | (Math.Max(0, geo.Place.ActiveBuildingIndex) & 0xFF));

    /// <summary>Computes the raw talker identifier for a building or current outdoor tile.</summary>
    public static ushort ComputeBuildingRawTalkerId(WorldGeography geo, int buildingIndex)
    {
        if ((uint)buildingIndex < (uint)geo.CityBuildings.Count)
        {
            var tile = geo.CityBuildings[buildingIndex].Tile;
            return (ushort)(((tile.Y & 0xFF) << 8) | ((tile.X & 0x7F) << 1));
        }

        var tx = Math.Clamp(geo.Outdoor.Position.X >> 7, 0, 127);
        var ty = Math.Clamp(geo.Outdoor.Position.Y >> 7, 0, 255);
        return (ushort)(((ty & 0xFF) << 8) | ((tx & 0x7F) << 1));
    }

    /// <summary>Derives deterministic fallback seeds for synthetic buildings that lack a city place seed.</summary>
    public static void DeriveSyntheticBuildingSeeds(
        uint baseSeed,
        int buildingIndex,
        int buildingKind,
        out uint shopSeed,
        out uint shopkeeperSeed)
    {
        Span<byte> payload = stackalloc byte[12];
        BinaryPrimitives.WriteUInt32LittleEndian(payload.Slice(0, 4), baseSeed);
        BinaryPrimitives.WriteInt32LittleEndian(payload.Slice(4, 4), buildingIndex);
        BinaryPrimitives.WriteInt32LittleEndian(payload.Slice(8, 4), buildingKind);
        var hash = XxHash3.HashToUInt64(payload);
        shopSeed = (uint)hash;
        shopkeeperSeed = (uint)(hash >> 32);

        if (shopSeed == 0u)
            shopSeed = 1u;

        if (shopkeeperSeed == 0u)
            shopkeeperSeed = 1u;
    }

    /// <summary>Computes the packed 32-bit Mages Guild location dword (packed location ID and map row).</summary>
    public static uint ComputeDosGuildLocationDword(WorldSession session)
    {
        var geo = session.Geography;
        var provIdx = geo.Location.ProvinceIndex;
        var localIdx = geo.Location.LocationId & 0x1F;
        var packedLocId = provIdx == 8
            ? (ushort)0x0100
            : (ushort)(((provIdx & 0x07) << 5) | localIdx);
        ushort mapRow = 0;
        var cityData = session.ActiveCityData;

        if (cityData != null && (uint)provIdx < (uint)cityData.Provinces.Count)
        {
            var prov = cityData.Provinces[provIdx];
            var slotIdx = provIdx == 8 ? 0 : localIdx;

            if ((uint)slotIdx < (uint)prov.Locations.Count)
            {
                var bounds = prov.MapBounds;
                var localY = (uint)prov.Locations[slotIdx].Position.Y;
                var scaleY = ((uint)bounds.Size.Y * 100u) / 200u;
                var scaledY = (localY * scaleY) / 100u;
                var globalY = (ushort)((scaledY + (uint)bounds.Min.Y) & 0xFFFFu);
                var shiftedY = (ushort)(((uint)globalY + 0x10000u - 100u) & 0xFFFFu);
                mapRow = (ushort)((0x10200u - shiftedY) & 0x01FFu);
            }
        }

        return ((uint)mapRow << 16) | packedLocId;
    }

    /// <summary>Returns the current city's world map pixel coordinate, or center fallback when unavailable.</summary>
    public static Vec2i GetCurrentCityWorldPosition(WorldSession session)
    {
        var geo = session.Geography;
        var cityData = session.ActiveCityData;
        var provIdx = geo.Location.ProvinceIndex;
        var localIdx = geo.Location.LocationId & 0x1F;

        if (cityData != null
            && (uint)provIdx < (uint)cityData.Provinces.Count
            && (uint)localIdx < (uint)cityData.Provinces[provIdx].Locations.Count)
        {
            return cityData.Provinces[provIdx].Locations[localIdx].Position;
        }

        return new(160, 100);
    }

    /// <summary>Computes the condition-adjusted base sell value of an inventory item for Equipment Store haggling.</summary>
    public static uint ComputeItemSellValue(in InventoryItem item)
    {
        if (item.DosCategory is InventoryItem.DosCategoryStack or InventoryItem.DosCategoryAccessory)
        {
            var baseVal = item.DosCategory == InventoryItem.DosCategoryStack && item.Value != 0u ? 100u : item.Value;
            return Math.Max(1u, baseVal >> 2);
        }

        var maxCond = (uint)Math.Max(1, (int)item.Durability.MaxCondition);
        return Math.Max(1u, (uint)((ulong)item.Durability.Condition * item.Value / maxCond));
    }

    /// <summary>Computes the classic 16-bit wrapping potion batch total price.</summary>
    public static ushort ComputePotionBatchTotal(uint unitPrice, int quantity) =>
        (ushort)(((uint)(ushort)unitPrice * (uint)quantity) & 0xFFFFu);

    /// <summary>Strips classic tab-color escape codes and line breaks from a menu entry label.</summary>
    public static string StripColorCodes(string raw)
    {
        var sb = new StringBuilder(raw.Length);

        for (var i = 0; i < raw.Length; i++)
        {
            var ch = raw[i];

            if (ch == '\t' && i + 1 < raw.Length)
            {
                i++;
                continue;
            }

            if (ch is '\r' or '\n')
                continue;

            sb.Append(ch);
        }

        return sb.ToString().Trim();
    }

    /// <summary>Formats an 8.8 fixed-point weapon weight for the Equipment Store weapon list.</summary>
    public static string FormatWeaponWeight(ushort weight88)
    {
        if (weight88 >= 0x0100)
            return (weight88 >> 8).ToString(CultureInfo.InvariantCulture);

        return weight88 switch
        {
            0x0040 => ".25",
            0x0080 => ".5",
            0x00C0 => ".75",
            _ => "0",
        };
    }

    /// <summary>Formats an armor subtype into its Equipment Store body-slot column label.</summary>
    public static string FormatArmorSlot(byte armorSubType) => armorSubType switch
    {
        0 => "Chest",
        1 => "Hands",
        2 => "Legs",
        3 or 4 => "Shoulder",
        5 => "Head",
        6 => "Foot",
        >= 7 and <= 10 => "General",
        _ => "Body",
    };

    /// <summary>Formats remaining repair minutes into a human-readable duration string.</summary>
    public static string FormatRemainingDuration(uint minutes)
    {
        var days = minutes / WorldClock.MinutesPerDay;
        var hours = (minutes % WorldClock.MinutesPerDay) / WorldClock.MinutesPerHour;

        if (days > 0)
            return $"{days} day(s) {hours} hr(s)";

        return $"{Math.Max(1u, hours)} hour(s)";
    }

    /// <summary>Checks whether the player holds an active unexpired room rental at the given building.</summary>
    public static bool HasActiveRentedRoom(WorldSession session, uint locationKey, int buildingIndex)
    {
        var rooms = session.Player.Pack.RentedRooms;
        var now = session.Clock.TotalMinutes;

        for (var i = rooms.Count - 1; i >= 0; i--)
        {
            var r = rooms[i];

            if (r.ExpiresAtMinute <= now)
                continue;

            if (r.LocationKey == locationKey || (buildingIndex >= 0 && r.BuildingIndex == buildingIndex))
                return true;
        }

        return false;
    }
}
