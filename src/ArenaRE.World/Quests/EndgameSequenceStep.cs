namespace ArenaRE;

/// <summary>Single speech or movie segment inside the victory endgame sequence.</summary>
/// <param name="TextId">TEMPLATE.DAT speech text ID.</param>
/// <param name="Color">VGA text color byte.</param>
/// <param name="SetHoldFlags">Whether display hold bit is set (true for Emperor speeches, false for Ria).</param>
public readonly record struct EndgameSequenceStep(ushort TextId, byte Color, bool SetHoldFlags);
