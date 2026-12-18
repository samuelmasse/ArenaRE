namespace ArenaRE;

/// <summary>Centered line layout entry for the endgame HOUSE.IMG epilogue screen.</summary>
/// <param name="CenterX">Horizontal screen center X coordinate (160).</param>
/// <param name="Y">Vertical screen Y coordinate starting at 50 with step 10.</param>
/// <param name="Color">VGA text color index (0x5C).</param>
/// <param name="Text">Line text extracted from TEMPLATE.DAT.</param>
public readonly record struct EndgameHouseLine(ushort CenterX, ushort Y, byte Color, string Text);
