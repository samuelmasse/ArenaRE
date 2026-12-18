namespace ArenaRE;

/// <summary>Callback invoked whenever <see cref="AppVulkanPresenter"/> presents a 320x200 indexed frame and RGBA8 palette.</summary>
/// <param name="indexedPixels">320x200 8-bit palette indices.</param>
/// <param name="paletteRgba8">256x4 RGBA8 palette entries after any active palette fade.</param>
public delegate void HeadlessPresentCallback(ReadOnlySpan<byte> indexedPixels, ReadOnlySpan<byte> paletteRgba8);
