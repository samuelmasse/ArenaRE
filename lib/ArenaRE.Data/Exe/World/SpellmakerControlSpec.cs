namespace ArenaRE;

/// <summary>Single Spellmaker form control descriptor unpacked from the Arena executable.</summary>
public readonly record struct SpellmakerControlSpec(
    int Index,
    Vec2u16 CtrlPos,
    Vec2u16 ValPos,
    short MinOrKind,
    ushort MaxOrMask,
    ushort FieldOffset,
    short LinkWord,
    ushort Step)
{
    /// <summary>Gets whether this control is a checkbox or flag toggle.</summary>
    public bool IsCheckbox => MinOrKind < 0;

    /// <summary>Gets whether this checkbox draws the 3x3 checkmark glyph rather than recoloring a label.</summary>
    public bool IsCheckmarkGlyph => MinOrKind == -1;
}
