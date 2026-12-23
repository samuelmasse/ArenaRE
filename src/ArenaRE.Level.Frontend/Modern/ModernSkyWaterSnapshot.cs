namespace ArenaRE;

/// <summary>Pre-tick sky, water shade rows, player light radius, dungeon chasm backdrop kind, and ceiling plane height.</summary>
public readonly record struct ModernSkyWaterSnapshot(
    int CachedWaterShadeRow,
    int ActiveSkyShadeRow,
    int PlayerLightRadius,
    byte BackdropChasmKind,
    short CeilingPlaneHeight);
