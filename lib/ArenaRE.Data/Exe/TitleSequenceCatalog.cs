namespace ArenaRE;

/// <summary>Title screen, intro movie, opening story, and palette asset descriptors extracted from ACD.EXE.</summary>
public readonly record struct TitleSequenceCatalog(
    string IntroMovieName,
    string IntroSongName,
    string TitleImageName,
    string QuoteImageName,
    string ScrollMovieName,
    string MainMenuImageName,
    string OpeningStorySongName,
    string WorldPaletteName,
    int TitleHoldRetraces,
    int QuoteHoldRetraces,
    IReadOnlyList<DissolveSlideEntry> IntroScrollSlides,
    IReadOnlyList<DissolveSlideEntry> OpeningStorySlides,
    IReadOnlyList<TitleMenuRegion> MainMenuRegions);
