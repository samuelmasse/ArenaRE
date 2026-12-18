namespace ArenaRE;

/// <summary>Outcome of processing one queued quest talk entry.</summary>
public enum QuestTalkOutcome
{
    /// <summary>No queued entries remain outside a palace.</summary>
    QueueEmpty,

    /// <summary>No queued entries remain inside a palace.</summary>
    QueueEmptyPalaceNotice,

    /// <summary>Palace ruler scolded the player for a recently failed quest.</summary>
    ScoldedFailedQuest,

    /// <summary>Displayed a completion or round-trip turn-in message.</summary>
    ShowedMessage,

    /// <summary>Skipped offer in a non-palace interior when not speaking to a tavernkeeper.</summary>
    SkippedNonPalaceInterior,

    /// <summary>Player declined the Palace audience intro yes/no prompt.</summary>
    DeclinedPalacePrompt,

    /// <summary>Offer was presented and accepted.</summary>
    OfferAccepted,

    /// <summary>Offer was presented and declined.</summary>
    OfferDeclined,

    /// <summary>Offer presentation failed.</summary>
    Faulted,
}
