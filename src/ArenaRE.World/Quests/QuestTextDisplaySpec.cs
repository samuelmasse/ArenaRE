namespace ArenaRE;

/// <summary>Display parameters resolved for quest text boxes and Yes/No prompts.</summary>
/// <param name="TextId">TEMPLATE.DAT text ID.</param>
/// <param name="WrapWidth">Line wrap width byte (0 = default, 0x32 = wide dialog).</param>
/// <param name="TextColor">VGA palette text color.</param>
/// <param name="UseAltTiles">Whether alternate box tiles are active.</param>
public readonly record struct QuestTextDisplaySpec(ushort TextId, byte WrapWidth, byte TextColor, bool UseAltTiles);
