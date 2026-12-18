namespace ArenaRE;

/// <summary>Class-group level saving-throw tier byte tables unpacked from the Arena executable.</summary>
public readonly record struct LevelTierTables(
    byte[] DataTierA,
    byte[] DataTierB,
    byte[] DataTierC,
    byte[] PlayerTierA,
    byte[] PlayerTierB,
    byte[] PlayerTierC);
