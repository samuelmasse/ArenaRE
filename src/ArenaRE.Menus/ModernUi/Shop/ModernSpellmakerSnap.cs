namespace ArenaRE;

/// <summary>Cached per-frame display snapshot for <see cref="ModernSpellmakerData"/>.</summary>
public struct ModernSpellmakerSnap
{
    public BindState Bind;
    public WorkbenchState Workbench;
    public SummaryText Summary;
    public ModalText Modal;

    public static ModernSpellmakerSnap CreateEmpty() => new()
    {
        Bind = new() { LastPickerTitle = string.Empty },
        Summary = new()
        {
            GoldText = "Gold: 0 GP",
            CostSummaryText = string.Empty,
            SpellNameDisplay = string.Empty,
            TargetLabel = string.Empty,
            ElementLabel = string.Empty,
            StatusLine = string.Empty,
        },
        Modal = new()
        {
            PickerTitle = string.Empty,
            FormTitle = string.Empty,
            FormCostText = string.Empty,
            MessageBoxText = string.Empty,
        },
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

    public struct BindState
    {
        public ShopServiceState? Shop;
        public SpellmakerSubOverlayKind SubOverlay;
        public SpellmakerSubOverlayKind LastSubOverlay;
        public string LastPickerTitle;
        public ModernListScroll PickerScroll;
        public bool IsGamepadActive;
        public bool IsEditingName;
    }

    public struct WorkbenchState
    {
        public int WorkbenchCol;
        public int WorkbenchRow;
        public int FormControlCount;
        public int SelectedFormControl;
    }

    public struct SummaryText
    {
        public string GoldText;
        public string CostSummaryText;
        public string SpellNameDisplay;
        public string TargetLabel;
        public string ElementLabel;
        public string StatusLine;
    }

    public struct ModalText
    {
        public string PickerTitle;
        public string FormTitle;
        public string FormCostText;
        public string MessageBoxText;
    }
}
