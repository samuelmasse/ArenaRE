namespace ArenaRE;

/// <summary>Groups mutable building, stock, navigation, haggle, and text-input state for an open shop session.</summary>
[Level]
public class LevelShopSessionData
{
    private readonly ShopStockState stock = new();
    private readonly StringBuilder inputBuffer = new(SpellmakerDraft.MaxSpellNameLength);
    private ShopBuildingIdentityState buildingIdentity;
    private ShopBuildingProfileState buildingProfile = new()
    {
        BuildingTitle = string.Empty,
        MerchantName = "Merchant",
    };
    private ShopNavigationState nav = new()
    {
        StatusMessage = string.Empty,
        CursorPos = new(160, 100),
    };
    private ShopHaggleModalState haggleModal = new()
    {
        Title = string.Empty,
        Dialogue = string.Empty,
        InformantDungeonName = string.Empty,
    };
    private ShopHaggleFlowState haggleFlow;

    /// <summary>Gets the active generated building stock catalogs and inventory mapping.</summary>
    public ShopStockState Stock => stock;

    /// <summary>Gets the shared typed ASCII text/digit input buffer.</summary>
    public StringBuilder InputBuffer => inputBuffer;

    /// <summary>Gets a mutable reference to the active building identity and seeds.</summary>
    public ref ShopBuildingIdentityState BuildingIdentity => ref buildingIdentity;

    /// <summary>Gets a mutable reference to the active building title, merchant, and profile.</summary>
    public ref ShopBuildingProfileState BuildingProfile => ref buildingProfile;

    /// <summary>Gets a mutable reference to the active menu, list, overlay, and cursor state.</summary>
    public ref ShopNavigationState Nav => ref nav;

    /// <summary>Gets a mutable reference to the active haggle target and dialogue strings.</summary>
    public ref ShopHaggleModalState HaggleModal => ref haggleModal;

    /// <summary>Gets a mutable reference to the active haggle flow flags and pending step.</summary>
    public ref ShopHaggleFlowState HaggleFlow => ref haggleFlow;
}
