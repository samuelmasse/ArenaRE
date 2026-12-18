namespace ArenaRE;

/// <summary>Decoded holiday shop closure and service price-factor record.</summary>
/// <param name="HolidayIndex">0..14 Tamriel holiday index.</param>
/// <param name="ShopLocationType">Location or building type code affected by this holiday.</param>
/// <param name="ServiceFactor0">Service price factor quarter-multiplier for service slot 1.</param>
/// <param name="ServiceFactor1">Service price factor quarter-multiplier for service slot 2.</param>
/// <param name="ServiceFactor2">Service price factor quarter-multiplier for service slot 3.</param>
/// <param name="ServiceFactor3">Service price factor quarter-multiplier for service slot 4.</param>
/// <param name="ServiceFactor4">Service price factor quarter-multiplier for service slot 5.</param>
public readonly record struct HolidayShopRecord(
    int HolidayIndex,
    byte ShopLocationType,
    byte ServiceFactor0,
    byte ServiceFactor1,
    byte ServiceFactor2,
    byte ServiceFactor3,
    byte ServiceFactor4)
{
    /// <summary>Returns the quarter-multiplier price factor at <paramref name="serviceOffset"/> (1..5).</summary>
    public byte GetServiceFactor(int serviceOffset) => serviceOffset switch
    {
        1 => ServiceFactor0,
        2 => ServiceFactor1,
        3 => ServiceFactor2,
        4 => ServiceFactor3,
        5 => ServiceFactor4,
        _ => 4,
    };
}
