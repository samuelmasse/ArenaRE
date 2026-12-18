namespace ArenaRE;

/// <summary>Resolved city location identity, coordinates/seeds, and base MIF template specification.</summary>
public readonly record struct CityLocationInfo(
    CityLocationIdentity Identity,
    CityLocationCoords Coords,
    CityTemplateSelection Template);
