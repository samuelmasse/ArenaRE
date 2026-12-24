namespace ArenaRE;

/// <summary>Triggers guard alerts and closes the active building screen when a theft or sneak attempt fails loudly.</summary>
[Level]
public class LevelShopCrimeHandler(
    WorldSession session,
    LevelAiSystem ai,
    LevelBreakInRules breakInRules,
    LevelShopRuntime runtime,
    LevelShopTransitions transitions)
{
    /// <summary>Schedules city guard arrival, flags break-in, clears shopkeeper flats, and exits to level gameplay.</summary>
    public void TriggerCrimeGuardsAndClose(string alertMessage)
    {
        runtime.Data.Nav.StatusMessage = alertMessage;
        ai.ScheduleGuardArrival(false);
        session.Geography.Place.IsBrokenIn = true;
        session.State.Flags.UiFlags |= LevelDoorRules.UiFlagBreakIn;
        breakInRules.ClearBreakInShopkeeperFlats();
        transitions.ExitShopToLevel();
    }
}
