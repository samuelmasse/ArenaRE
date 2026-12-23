namespace ArenaRE;

/// <summary>
/// Captures the cleared world tail frame (compass, cursor, and departure outdoor sky flags) drawn after hotkey
/// travel-map departure.
/// </summary>
/// <param name="Pixels">Full 320x200 indexed framebuffer snapshot of the cleared tail frame.</param>
/// <param name="PaletteRgb6">Full 768-byte 6-bit VGA DAC palette active for the tail frame.</param>
/// <param name="IsOutdoor">Whether the departure area had outdoor sky lighting enabled.</param>
/// <param name="IsClearWeather">Whether the departure area used clear daytime sky colors instead of dreary sky colors.</param>
/// <param name="IsOutdoorFog">Whether the departure area had outdoor fog enabled.</param>
public readonly record struct TravelHotkeyTailFrame(
    byte[] Pixels,
    byte[] PaletteRgb6,
    bool IsOutdoor,
    bool IsClearWeather,
    bool IsOutdoorFog);
