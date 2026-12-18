namespace ArenaRE;

/// <summary>Mutable editor sub-overlay, active form slot, and name-entry flags for Spellmaker.</summary>
public struct ShopSpellmakerEditorState
{
    /// <summary>Active sub-overlay on top of <c>SPELLMKR.IMG</c>.</summary>
    public SpellmakerSubOverlayKind SubOverlay;

    /// <summary>Active picker list mode when <see cref="SubOverlay"/> is <see cref="SpellmakerSubOverlayKind.PickerList"/>.</summary>
    public SpellmakerPickerPurpose PickerPurpose;

    /// <summary>Pending effect identifier chosen during multi-step add-effect selection.</summary>
    public int PendingEffectId;

    /// <summary>Pending effect kind chosen during multi-step add-effect selection.</summary>
    public byte PendingKind;

    /// <summary>Active effect slot index being edited in a parameter form (<c>0..2</c>).</summary>
    public int FormSlotIndex;

    /// <summary>Keyboard-selected control index within the active parameter form.</summary>
    public int FormSelectedControl;

    /// <summary>Whether inline spell-name keyboard editing is active.</summary>
    public bool EditingName;

    /// <summary>Whether the spell name should draw at <c>y=48</c> (post-edit offset) instead of <c>y=47</c>.</summary>
    public bool NameDrawnAtEditY;
}
