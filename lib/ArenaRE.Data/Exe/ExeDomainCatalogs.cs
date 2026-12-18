namespace ArenaRE;

/// <summary>Domain-grouped read-only catalogs unpacked from the Arena executable.</summary>
public readonly record struct ExeDomainCatalogs(
    MediaCatalog Media,
    WorldDomainCatalog WorldDomain,
    LevelSimCatalog LevelSim,
    UiScreenCatalog UiScreens);
