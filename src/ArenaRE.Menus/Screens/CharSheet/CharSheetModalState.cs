namespace ArenaRE;

/// <summary>Modal notice, confirmation prompt, pending drop, and panel color state for <see cref="CharSheetState"/>.</summary>
public struct CharSheetModalState
{
    /// <summary>VGA color index for line 0 of the lower-left Page 2 info panel.</summary>
    public byte PanelFirstLineColor;

    /// <summary>VGA color index for lines 1+ of the lower-left Page 2 info panel.</summary>
    public byte PanelBodyColor;

    /// <summary>Active modal message text, if any.</summary>
    public string? ModalMessage;

    /// <summary>Active Yes/No confirmation prompt text, if any.</summary>
    public string? ConfirmPrompt;

    /// <summary>Pending inventory slot index awaiting drop confirmation, or -1.</summary>
    public int PendingDropSlot;

    /// <summary>Whether confirming the pending drop will destroy the item permanently.</summary>
    public bool PendingDropWillBeLost;

    /// <summary>Bonus points configured prior to <see cref="CharSheetState.Load"/>.</summary>
    public int PendingInitialBonusPoints;

    /// <summary>VGA color index override for the active modal notice, or 0 for default Page 1 styling.</summary>
    public byte ModalTextColor;

    /// <summary>Whether the active modal notice is a Page 2 special/artifact lore popup.</summary>
    public bool ModalIsSpecialItemPopup;
}
