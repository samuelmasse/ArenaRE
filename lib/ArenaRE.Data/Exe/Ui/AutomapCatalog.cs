namespace ArenaRE;

/// <summary>Automap screen assets, visibility stamp, and compass buttons unpacked from the executable.</summary>
public readonly record struct AutomapCatalog(
    string BackdropFilename,
    string PointerFilename,
    byte[] VisibilityMarks9x9,
    AutomapButtonSpec[] CompassButtons);
