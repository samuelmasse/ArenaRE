namespace ArenaRE;

/// <summary>Nearest visible location hit on a province map.</summary>
/// <param name="LocationIndex">0..47 index inside <see cref="ProvinceRecord.Locations"/> (0 for Imperial Province).</param>
/// <param name="Distance">Octagonal pixel distance to cursor.</param>
/// <param name="DosLabelKind">Label-offset table index (1=City, 0=Town, 2=Village, 3=Dungeon).</param>
/// <param name="LocationKind">Canonical location kind (0=City, 1=Town, 2=Village, 3=Dungeon).</param>
public readonly record struct NearestLocationHit(
    int LocationIndex,
    int Distance,
    int DosLabelKind,
    int LocationKind);
