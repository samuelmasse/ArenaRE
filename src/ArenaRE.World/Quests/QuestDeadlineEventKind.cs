namespace ArenaRE;

/// <summary>Kind of deadline notification emitted by hourly Palace or daily Errand checks.</summary>
public enum QuestDeadlineEventKind
{
    /// <summary>Stage 3 escort deadline warning emitted once.</summary>
    EscortWarning,

    /// <summary>Palace quest failed on deadline.</summary>
    PalaceQuestFailed,

    /// <summary>Tavern errand expired past daily deadline.</summary>
    TavernErrandExpired,
}
