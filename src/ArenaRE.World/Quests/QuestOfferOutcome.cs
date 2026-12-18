namespace ArenaRE;

/// <summary>Outcome of presenting a generated Palace quest or Tavern errand offer.</summary>
public enum QuestOfferOutcome
{
    /// <summary>Player accepted the quest; slot moved to <see cref="QuestKind.Active"/>.</summary>
    Accepted,

    /// <summary>Player declined the quest; slot cleared to <see cref="QuestKind.Free"/>.</summary>
    Declined,

    /// <summary>Offer setup failed due to missing dungeon slot, city data, or free face slot.</summary>
    Faulted,
}
