namespace ArenaRE;

/// <summary>Active phase mode of a <see cref="ClassicPaletteFade"/> animation.</summary>
public enum ClassicPaletteFadeMode
{
    /// <summary>Idle at full brightness.</summary>
    Idle = 0,

    /// <summary>Fading in from black to full brightness.</summary>
    FadeIn = 1,

    /// <summary>Fading out from full brightness to black.</summary>
    FadeOut = 2,

    /// <summary>Holding pure black indefinitely until reset or replaced.</summary>
    HoldBlack = 3,

    /// <summary>Holding pure black for a fixed number of retraces.</summary>
    TimedBlackHold = 4,

    /// <summary>Holding full brightness for a fixed number of retraces.</summary>
    TimedFullHold = 5,

    /// <summary>3-retrace split-DAC direct palette upload.</summary>
    DirectUpload = 6,
}
