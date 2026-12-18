namespace ArenaRE;

/// <summary>Location and weather snapshot supplied to <see cref="ArenaMusicContext"/>.</summary>
public readonly record struct ArenaMusicLocation(
    int AreaKind,
    int BuildingKind,
    int LocationKind,
    int DungeonFloor,
    byte DosWeatherCode,
    string? InteriorOverrideTrack);
