namespace ArenaRE;

/// <summary>320x200 indexed screenshot and 256-entry 6-bit VGA palette stored in SAVEGAME.0x.</summary>
public readonly record struct DosSaveScreenData(byte[] Pixels, byte[] PaletteRgb6);
