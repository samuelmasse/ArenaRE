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
    public ModernListScroll PickerScroll;
    public int WorkbenchCol;
    public int WorkbenchRow;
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

    public static string DescribeControl(in SpellmakerControlDescriptor ctrl, int index) => ctrl.FieldOffset switch
    {
        0x00 => "Base Minimum",
        0x06 => "Base Maximum",
        0x0C => "Per-Level Minimum",
        0x12 => "Per-Level Maximum",
        0x18 => "Level Interval / Chance",
        0x1E => "Duration",
        _ => ctrl.IsCheckbox ? $"Option {index + 1}" : $"Parameter {index + 1}",
    };

    public static string FormatTarget(SpellmakerTargetType target) => target switch
    {
        SpellmakerTargetType.Self => "Caster Only",
        SpellmakerTargetType.Touch => "On Touch",
        SpellmakerTargetType.RangedSingle => "Target at Range",
        SpellmakerTargetType.AreaAroundCaster => "Area Around Caster",
        SpellmakerTargetType.RangedArea => "Area at Range",
        _ => target.ToString(),
    };

    public static string FormatElement(SpellmakerElement elem) => elem switch
    {
        SpellmakerElement.Fire => "Fire",
        SpellmakerElement.Cold => "Cold",
        SpellmakerElement.Poison => "Poison",
        SpellmakerElement.Shock => "Shock",
        SpellmakerElement.Magic => "Magic",
        _ => "None",
    };
}
