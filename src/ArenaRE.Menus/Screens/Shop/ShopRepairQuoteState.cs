namespace ArenaRE;

/// <summary>Mutable quote state carried across Equipment Store repair confirmation and negotiation steps.</summary>
public struct ShopRepairQuoteState
{
    /// <summary>Player inventory slot index of the item being quoted for repair.</summary>
    public int InventorySlot;
    /// <summary>Display name of the item being quoted for repair.</summary>
    public string ItemName;
    /// <summary>Base item value used to derive custom gold and day counter-offers.</summary>
    public uint AskedPrice;
    /// <summary>Currently quoted repair gold fee.</summary>
    public ushort CostGold;
    /// <summary>Currently quoted repair turnaround duration in days.</summary>
    public ushort Days;
}
