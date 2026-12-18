namespace ArenaRE;

/// <summary>Outcome of speaking to a Main Quest contact NPC or asking for Main Quest rumors.</summary>
public enum MainQuestContactOutcome
{
    /// <summary>Main quest is not active or not relevant to this location.</summary>
    NotRelevant,

    /// <summary>Spoke to an NPC who gave a provincial, town, or building rumor hint.</summary>
    HintShown,

    /// <summary>First meeting with the stage contact: show Part 1 prompt with Yes/No choice.</summary>
    OfferPart1Prompt,

    /// <summary>Re-meeting the stage contact after previously declining: show re-offer prompt.</summary>
    Part1ReofferPrompt,

    /// <summary>Player accepted the Part 1 clue quest and unlocked the Clue Dungeon.</summary>
    Part1Accepted,

    /// <summary>Player declined the Part 1 clue quest.</summary>
    Part1Declined,

    /// <summary>Player returned after leaving the city without the clue: show reminder.</summary>
    Part1Reminder,

    /// <summary>Player returned with the Part 1 clue item and unlocked the Staff Dungeon.</summary>
    Part2StaffDungeonRevealed,

    /// <summary>Already handled in Mages Guild or Temple: pass through to normal service dialogue.</summary>
    Passthrough,

    /// <summary>Already handled in a Palace: show already-met notice.</summary>
    AlreadyMetNotice,
}
