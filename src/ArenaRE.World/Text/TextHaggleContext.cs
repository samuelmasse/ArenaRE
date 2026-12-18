namespace ArenaRE;

/// <summary>Merchant name, item name, pricing, and category fields for shop haggle dialogue formatting.</summary>
public class TextHaggleContext
{
    private string? merchantName;
    private string? itemName;
    private uint itemCost;
    private uint offerPrice;
    private bool priceHalved;
    private int categoryIndex;
    private string? categoryName;

    /// <summary>Gets a reference to the merchant or shopkeeper name.</summary>
    public ref string? MerchantName => ref merchantName;
    /// <summary>Gets a reference to the item name being bought, sold, or repaired.</summary>
    public ref string? ItemName => ref itemName;
    /// <summary>Gets a reference to the base item cost in gold pieces.</summary>
    public ref uint ItemCost => ref itemCost;
    /// <summary>Gets a reference to the active haggle offer or counter-offer price in gold pieces.</summary>
    public ref uint OfferPrice => ref offerPrice;
    /// <summary>Gets a reference to whether the haggle price was stored halved and must be doubled when displayed.</summary>
    public ref bool PriceHalved => ref priceHalved;
    /// <summary>Gets a reference to the 1-based class or category index for haggle formatting.</summary>
    public ref int CategoryIndex => ref categoryIndex;
    /// <summary>Gets a reference to an explicit override for haggle category text.</summary>
    public ref string? CategoryName => ref categoryName;

    /// <summary>Clears transient haggle overrides for a new conversation.</summary>
    public void ResetForDialogue()
    {
        merchantName = null;
        itemName = null;
        itemCost = 0;
        offerPrice = 0;
        priceHalved = false;
        categoryIndex = 0;
        categoryName = null;
    }
}
