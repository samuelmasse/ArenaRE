namespace ArenaRE;

/// <summary>Computes holiday-scaled shop prices and identify fees for the active world.</summary>
[World]
public class WorldShopPricing(AppArenaContent content, WorldClock clock)
{
    /// <summary>Applies any active Tamriel holiday multiplier to <paramref name="basePrice"/>.</summary>
    public uint ApplyHolidayPrice(uint basePrice, byte shopLocationType, int holidayServiceOffset)
    {
        if (!content.IsLoaded)
            return basePrice;

        return clock.ApplyShopHolidayPrice(content.Catalog, basePrice, shopLocationType, holidayServiceOffset);
    }

    /// <summary>Computes the Mages Guild Detect Magic identify fee for <paramref name="itemValue"/>.</summary>
    public uint ComputeIdentifyFee(uint itemValue)
    {
        var baseFee = itemValue > 10u ? itemValue / 10u : 1u;
        return ApplyHolidayPrice(baseFee, HaggleRules.ShopTypeMagesGuild, 3);
    }
}
