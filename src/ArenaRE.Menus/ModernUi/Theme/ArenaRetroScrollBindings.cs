namespace ArenaRE;

/// <summary>Callbacks and fractions binding a retro vertical scrollbar to a list or text viewport.</summary>
public readonly record struct ArenaRetroScrollBindings(
    Func<bool> CanScroll,
    Func<bool> CanScrollUp,
    Func<bool> CanScrollDown,
    Func<float> ThumbSizeFrac,
    Func<float> ThumbOffsetFrac,
    Action<int> OnStep,
    Action<float> OnScrub);
