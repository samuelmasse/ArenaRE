namespace ArenaRE;

/// <summary>Gameplay HUD, camp modal, save/load, and logbook catalogs unpacked from the executable.</summary>
public readonly record struct PlayUiCatalog(
    PlayHudMessages Hud,
    PlayModalStrings Modals,
    SaveAndLogMessages SaveAndLog);
