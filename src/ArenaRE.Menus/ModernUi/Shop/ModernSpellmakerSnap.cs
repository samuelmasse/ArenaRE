namespace ArenaRE;

/// <summary>Cached per-frame display snapshot for <see cref="ModernSpellmakerData"/>.</summary>
internal struct ModernSpellmakerSnap
{
    public ShopServiceState? Shop;
    public SpellmakerSubOverlayKind SubOverlay;
    public SpellmakerSubOverlayKind LastSubOverlay;
    public string LastPickerTitle;
    public string GoldText;
    public string CostSummaryText;
    public string SpellNameDisplay;
    public string TargetLabel;
    public string ElementLabel;
    public string StatusLine;
    public string PickerTitle;
    public string FormTitle;
    public string FormCostText;
    public string MessageBoxText;
    public int TotalPickerCount;
    public int PickerRowCount;
    public int PickerScroll;
    public int SelectedPickerSlot;
    public int FormControlCount;
    public int SelectedFormControl;
    public bool IsGamepadActive;
    public bool IsEditingName;

    public static ModernSpellmakerSnap CreateEmpty() => new()
    {
        LastPickerTitle = string.Empty,
        GoldText = "Gold: 0 GP",
        CostSummaryText = string.Empty,
        SpellNameDisplay = string.Empty,
        TargetLabel = string.Empty,
        ElementLabel = string.Empty,
        StatusLine = string.Empty,
        PickerTitle = string.Empty,
        FormTitle = string.Empty,
        FormCostText = string.Empty,
        MessageBoxText = string.Empty,
    };
}
