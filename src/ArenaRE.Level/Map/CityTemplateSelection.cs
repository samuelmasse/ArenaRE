namespace ArenaRE;

/// <summary>Selected city MIF template family, settlement class, variant, reserve list, and procedural block origin.</summary>
public readonly record struct CityTemplateSelection(
    bool IsImperial,
    bool IsWalled,
    int LocationKind,
    int GridDimension,
    int VariantIndex,
    int ReserveListIndex,
    string TemplateMifName,
    Vec2i BlockStartTile);
