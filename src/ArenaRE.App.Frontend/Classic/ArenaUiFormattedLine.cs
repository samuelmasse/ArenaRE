namespace ArenaRE;

/// <summary>Parsed formatted message line containing colored spans and horizontal centering flag.</summary>
/// <param name="Segments">Ordered colored text spans on this line.</param>
/// <param name="Centered">Whether this line is horizontally centered inside the box.</param>
public readonly record struct ArenaUiFormattedLine(List<ArenaUiFormattedSegment> Segments, bool Centered);
