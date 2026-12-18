namespace ArenaRE;

/// <summary>Single colored text span within a parsed formatted message line.</summary>
/// <param name="Text">Span text content.</param>
/// <param name="Color">Active palette color index.</param>
public readonly record struct ArenaUiFormattedSegment(string Text, byte Color);
