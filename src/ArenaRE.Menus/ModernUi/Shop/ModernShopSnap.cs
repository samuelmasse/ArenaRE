namespace ArenaRE;

/// <summary>Cached per-frame display snapshot for <see cref="ModernShopData"/>.</summary>
internal struct ModernShopSnap
{
    public ShopServiceState? Shop;
    public ShopOverlayKind Overlay;
    public ShopOverlayKind LastOverlay;
    public string LastMenuTitle;
    public string SignboardTitle;
    public string GoldText;
    public string LeftHeading;
    public string Spec1Header;
    public string Spec2Header;
    public string PriceHeader;
    public string ScrollLabel;
    public string DialogueText;
    public string HaggleTitle;
    public string HaggleAskText;
    public string HaggleOfferText;
    public string SpellPreviewTitle;
    public string SpellPreviewBody;
    public string ModalTitle;
    public string ModalBody;
    public string ModalPrimaryLabel;
    public string ModalSecondaryLabel;
    public string ModalThirdLabel;
    public uint HaggleAskPrice;
    public uint HaggleOffer;
    public uint LastHaggleAsk;
    public int TotalRowCount;
    public int VisibleRowCount;
    public int SelectedSlot;
    public int ScrollOffset;
    public bool IsGamepadActive;
    public bool HaggleCanCounter;
    public bool HasModal;
    public bool HasTableColumns;

    public static ModernShopSnap CreateEmpty() => new()
    {
        SignboardTitle = string.Empty,
        GoldText = "0 GP",
        LeftHeading = string.Empty,
        Spec1Header = string.Empty,
        Spec2Header = string.Empty,
        PriceHeader = string.Empty,
        ScrollLabel = string.Empty,
        DialogueText = string.Empty,
        HaggleTitle = string.Empty,
        HaggleAskText = string.Empty,
        HaggleOfferText = string.Empty,
        SpellPreviewTitle = string.Empty,
        SpellPreviewBody = string.Empty,
        ModalTitle = string.Empty,
        ModalBody = string.Empty,
        ModalPrimaryLabel = string.Empty,
        ModalSecondaryLabel = string.Empty,
        ModalThirdLabel = string.Empty,
        LastMenuTitle = string.Empty,
        LastHaggleAsk = uint.MaxValue,
    };
}
