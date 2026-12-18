namespace ArenaRE;

/// <summary>Audio, paperdoll, renderer, and texture tables unpacked from the Arena executable.</summary>
public readonly record struct MediaCatalog(
    AudioCatalog Audio,
    PaperdollCatalog Paperdoll,
    RendererCatalog Renderer,
    TextureCatalog Textures);
