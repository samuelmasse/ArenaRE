namespace ArenaRE;

/// <summary>Mutable state for the shop numeric input prompt modal.</summary>
public struct ShopNumericPromptState
{
    /// <summary>Active prompt purpose.</summary>
    public ShopNumericPromptPurpose Purpose;

    /// <summary>Target option index associated with the numeric prompt.</summary>
    public int TargetIndex;

    /// <summary>Modal heading title.</summary>
    public string Title;

    /// <summary>Prompt text drawn above or inside the numeric input field.</summary>
    public string Prompt;

    /// <summary>Optional secondary hint line.</summary>
    public string? Hint;

    /// <summary>Maximum number of typed ASCII digits permitted.</summary>
    public int MaxDigits;

    /// <summary>Whether the prompt renders inline inside <c>MENUSCRN.IMG</c>.</summary>
    public bool IsDosMenuScrnPrompt;
}
