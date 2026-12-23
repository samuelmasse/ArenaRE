namespace ArenaRE;

/// <summary>Mutable subscreen and dissolve transition state for <see cref="LevelCharSheetSpellbookController"/>.</summary>
public struct CharSheetSpellbookState
{
    /// <summary>Whether the full-screen <c>CHARSPEL.IMG</c> spellbook parchment viewer is currently active.</summary>
    public bool IsOpen;

    /// <summary>Whether the transition pixel buffer is being presented during a palette upload or fade.</summary>
    public bool UseTransitionPixels;

    /// <summary>Whether cleared black VRAM is being presented during the exit palette hold.</summary>
    public bool ShowClearedBlack;

    /// <summary>Index into the player's known spell list currently displayed on the parchment.</summary>
    public int SpellIndex;

    /// <summary>Active Yes/No spell-erasure confirmation prompt, if any.</summary>
    public string? DeleteConfirmPrompt;

    /// <summary>Screen hitboxes of the most recently drawn Yes/No confirmation options.</summary>
    public Box2i[] ConfirmRects;

    /// <summary>Callback invoked when an active pixel dissolve finishes.</summary>
    public Action? PendingDissolveAction;

    /// <summary>Inline rename and delete-confirm sub-state.</summary>
    public CharSheetSpellbookEditState Edit;
}
