namespace ArenaRE;

/// <summary>Sub-overlay active on top of the <c>SPELLMKR.IMG</c> Spellmaker canvas.</summary>
public enum SpellmakerSubOverlayKind
{
    /// <summary>Base <c>SPELLMKR.IMG</c> editor canvas.</summary>
    None = 0,

    /// <summary>Effects action submenu (<c>Add</c>, <c>Modify</c>, <c>Delete</c>).</summary>
    EffectsActionMenu = 1,

    /// <summary>Scrollable <see cref="ArenaListKind.Spellmaker"/> effect, kind, sub-kind, slot, target, or element picker.</summary>
    PickerList = 2,

    /// <summary>Interactive parameter form overlay (<c>FORM*.IMG</c> / <c>FORM*A.IMG</c>, all 17 classic forms).</summary>
    EffectForm = 3,

    /// <summary>Centered classic marble message box over Spellmaker (palette color <c>0xD6</c>).</summary>
    MessageBox = 4,

    /// <summary>Classic <c>Are you sure ?</c> (<c>Yes</c>/<c>No</c>) stacked confirmation menu for <c>New Spell</c>.</summary>
    ClearConfirmMenu = 5,
}
