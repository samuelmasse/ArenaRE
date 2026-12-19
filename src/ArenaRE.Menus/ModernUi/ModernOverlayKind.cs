namespace ArenaRE;

/// <summary>Top-level Modern UI overlay modal launched from Escape Menu, Title Menu, or <c>F10</c>.</summary>
public enum ModernOverlayKind
{
    /// <summary>No Modern settings overlay is active.</summary>
    None = 0,
    /// <summary>Independent Modern / Classic Controls rebinding screen.</summary>
    Controls = 1,
    /// <summary>Retro-2D Display &amp; Audio Settings screen.</summary>
    DisplayAudio = 2,
}
