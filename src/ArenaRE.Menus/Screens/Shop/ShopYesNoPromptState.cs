namespace ArenaRE;

/// <summary>Mutable state for the shop Yes/No (or 3-choice) confirmation modal.</summary>
public struct ShopYesNoPromptState
{
    /// <summary>Confirmation purpose.</summary>
    public ShopYesNoPurpose Purpose;

    /// <summary>Associated slot, cost, room tier, or quest stage payload.</summary>
    public int PayloadIndex;

    /// <summary>Modal heading title.</summary>
    public string Title;

    /// <summary>Body message wrapped inside the dialog box.</summary>
    public string Body;

    /// <summary>Primary accept button label.</summary>
    public string YesLabel;

    /// <summary>Secondary decline button label.</summary>
    public string NoLabel;

    /// <summary>Optional third button label.</summary>
    public string? ThirdLabel;

    /// <summary>Auxiliary expanded text carried across confirmation (for example dungeon name).</summary>
    public string AuxText;
}
