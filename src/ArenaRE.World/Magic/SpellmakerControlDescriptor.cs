namespace ArenaRE;

/// <summary>Single Spellmaker form control descriptor unpacked from executable data.</summary>
/// <param name="Index">0-based control index within the form.</param>
/// <param name="CtrlPos">Control arrow/checkbox position relative to form origin.</param>
/// <param name="ValPos">Value display position relative to form origin.</param>
/// <param name="MinOrKind">Minimum value for numeric controls (&gt;= 0), or negative sentinel for checkboxes/toggles.</param>
/// <param name="MaxOrMask">Maximum value for numeric controls, or bitmask for checkbox/toggle controls.</param>
/// <param name="FieldOffset">Byte offset inside the 85-byte work spell record (shifted by slot * 2).</param>
/// <param name="LinkWord">Signed control index delta linking paired min/max controls or checkbox polarity.</param>
/// <param name="Step">Increment/decrement step magnitude per click.</param>
public readonly record struct SpellmakerControlDescriptor(
    int Index,
    Vec2i CtrlPos,
    Vec2i ValPos,
    short MinOrKind,
    ushort MaxOrMask,
    ushort FieldOffset,
    short LinkWord,
    ushort Step)
{
    /// <summary>Gets whether this control is a boolean checkbox or flag toggle.</summary>
    public bool IsCheckbox => MinOrKind < 0;

    /// <summary>Gets whether this checkbox draws the 3x3 checkmark glyph versus recoloring a label rect.</summary>
    public bool IsCheckmarkGlyph => MinOrKind == -1;
}
