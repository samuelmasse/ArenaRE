namespace ArenaRE;

/// <summary>Active Yes/No stage of a provincial palace radiant quest audience over 3D play.</summary>
public enum PlayPalaceQuestPhase
{
    /// <summary>No provincial palace radiant quest Yes/No prompt is active.</summary>
    None = 0,

    /// <summary>Presenting the initial royal favor inquiry prompt.</summary>
    IntroYesNo = 1,

    /// <summary>Presenting the detailed palace quest offer prompt.</summary>
    OfferYesNo = 2,
}
