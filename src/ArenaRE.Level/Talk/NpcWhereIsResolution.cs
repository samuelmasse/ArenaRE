namespace ArenaRE;

/// <summary>Resolved direction, distance, template expansion, and automap note status for a <c>Where is...</c> query.</summary>
/// <param name="Found">Whether a matching building, gate, wilderness landmark, or Main Quest contact response was found.</param>
/// <param name="PlaceName">Display name of the resolved destination.</param>
/// <param name="TargetTile">Resolved destination tile or wilderness block coordinate.</param>
/// <param name="CompassDirection">8-way Tamriel compass direction string.</param>
/// <param name="TileDistance">Octagonal tile distance from the player.</param>
/// <param name="TemplateId">Resolved <c>TEMPLATE.DAT</c> text ID, or 0 for literal catalog messages.</param>
/// <param name="ResponseText">Expanded NPC dialogue text to display.</param>
/// <param name="AutomapNoteAdded">Whether a new automap note was recorded.</param>
public readonly record struct NpcWhereIsResolution(
    bool Found,
    string PlaceName,
    Vec2i TargetTile,
    string CompassDirection,
    int TileDistance,
    int TemplateId,
    string ResponseText,
    bool AutomapNoteAdded);
