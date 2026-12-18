namespace ArenaRE;

/// <summary>Rest, exhaustion, dream vision, and magic simulation catalogs unpacked from the Arena executable.</summary>
public readonly record struct RestAndVisionCatalog(
    RestMessagesCatalog RestMessages,
    ExhaustMessagesCatalog ExhaustMessages,
    RestBannerFormats RestBanners,
    string VisionFirstMovie,
    string VisionDefaultMovie,
    byte[] ElementFlagMasks,
    byte[] CurseDiseaseIds,
    MagicMessagesCatalog MagicMessages);
