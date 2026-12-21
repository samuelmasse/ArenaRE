namespace ArenaRE;

/// <summary>Preserves classic cursor save-under and movement-stack Y state across a dungeon-exit travel map round-trip.</summary>
/// <param name="SavedHudCursorPos">Classic 320x200 bar cursor coordinate active when entering the travel map.</param>
/// <param name="SavedHudCursorPatch">Optional 16x16 saved HUD backdrop pixels restored behind transparent map borders.</param>
/// <param name="ArrowMoveSavedMouseY">Optional saved mouse Y coordinate restored when exiting travel back to movement.</param>
/// <param name="RawCursorAtDeparture">Raw classic cursor coordinate recorded when applying <paramref name="ArrowMoveSavedMouseY"/>.</param>
public readonly record struct TravelMapCursorHandoff(
    Vec2i SavedHudCursorPos,
    byte[]? SavedHudCursorPatch,
    int? ArrowMoveSavedMouseY,
    Vec2i RawCursorAtDeparture);
