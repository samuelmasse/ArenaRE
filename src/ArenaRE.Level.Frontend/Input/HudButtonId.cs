namespace ArenaRE;

/// <summary>Identifies one of the 9 clickable bottom-bar HUD buttons in <c>P1.IMG</c>.</summary>
public enum HudButtonId
{
    /// <summary>No HUD button hit.</summary>
    None = 0,
    /// <summary>Character portrait and character sheet button.</summary>
    Portrait = 1,
    /// <summary>Weapon draw and sheathe button.</summary>
    Weapon = 2,
    /// <summary>Automap and world map button.</summary>
    Map = 3,
    /// <summary>Thief, pilfer, and lockpick button.</summary>
    Thief = 4,
    /// <summary>Status summary button.</summary>
    Status = 5,
    /// <summary>Cast spell and quick recast button.</summary>
    Spell = 6,
    /// <summary>Logbook button.</summary>
    Logbook = 7,
    /// <summary>Use item button.</summary>
    UseItem = 8,
    /// <summary>Camp and rest button.</summary>
    Camp = 9,
}
