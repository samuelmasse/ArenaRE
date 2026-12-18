namespace ArenaRE;

/// <summary>All world and province travel map assets, tables, and format strings unpacked from the executable.</summary>
public readonly record struct TravelMapCatalog(
    TravelMapAssets Assets,
    TravelMapIcons Icons,
    TravelMapGuardMessages GuardMessages,
    TravelMapArrivalFormats ArrivalFormats,
    TravelMapRouteFormats RouteFormats);
