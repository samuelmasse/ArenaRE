namespace ArenaRE;

/// <summary>Cached per-frame display snapshot for <see cref="ModernShopData"/>.</summary>
public struct ModernShopSnap
{
    public ShopBindState Bind;
    public ShopChromeText Chrome;
    public ShopHaggleState Haggle;
    public ShopSpellPreviewText Spell;
    public ShopModalState Modal;

    public static ModernShopSnap CreateEmpty() => new()
    {
        Bind = new() { LastMenuTitle = string.Empty },
        Chrome = new()
        {
            SignboardTitle = string.Empty,
            GoldText = "0 GP",
            LeftHeading = string.Empty,
            Spec1Header = string.Empty,
            Spec2Header = string.Empty,
            PriceHeader = string.Empty,
            ScrollLabel = string.Empty,
            DialogueText = string.Empty,
        },
        Haggle = new()
        {
            HaggleTitle = string.Empty,
            HaggleAskText = string.Empty,
            HaggleOfferText = string.Empty,
            LastHaggleAsk = uint.MaxValue,
        },
        Spell = new()
        {
            SpellPreviewTitle = string.Empty,
            SpellPreviewBody = string.Empty,
        },
        Modal = new()
        {
            ModalTitle = string.Empty,
            ModalBody = string.Empty,
            ModalPrimaryLabel = string.Empty,
            ModalSecondaryLabel = string.Empty,
            ModalThirdLabel = string.Empty,
        },
    };

    public struct ShopBindState
    {
        public ShopServiceState? Shop;
        public ShopOverlayKind Overlay;
        public ShopOverlayKind LastOverlay;
        public string LastMenuTitle;
        public ModernListScroll ListScroll;
        public bool IsGamepadActive;
    }

    public struct ShopChromeText
    {
        public string SignboardTitle;
        public string GoldText;
        public string LeftHeading;
        public string Spec1Header;
        public string Spec2Header;
        public string PriceHeader;
        public string ScrollLabel;
        public string DialogueText;
    }

    public struct ShopHaggleState
    {
        public string HaggleTitle;
        public string HaggleAskText;
        public string HaggleOfferText;
        public uint HaggleAskPrice;
        public uint HaggleOffer;
        public uint LastHaggleAsk;
        public bool HaggleTypedActive;
        public bool HaggleCanCounter;
    }

    public struct ShopSpellPreviewText
    {
        public string SpellPreviewTitle;
        public string SpellPreviewBody;
        public bool HasTableColumns;
    }

    public struct ShopModalState
    {
        public string ModalTitle;
        public string ModalBody;
        public string ModalPrimaryLabel;
        public string ModalSecondaryLabel;
        public string ModalThirdLabel;
        public int SelectedModalButton;
        public bool HasModal;
    }
}
