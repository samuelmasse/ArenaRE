namespace ArenaRE;

/// <summary>Facade grouping Palace quest, Tavern errand, talk queue, deadline, turn-in, and text binding services.</summary>
[World]
public class WorldSideQuestServices(
    WorldPalaceQuestGenerator palaceGenerator,
    WorldPalaceQuests palace,
    WorldQuestTurnIn turnIn,
    WorldTavernErrands errands,
    WorldQuestTalkQueue talkQueue,
    WorldQuestDeadlines deadlines,
    WorldQuestTextBinder textBinder)
{
    /// <summary>Gets the Palace radiant quest generator.</summary>
    public WorldPalaceQuestGenerator PalaceGenerator => palaceGenerator;

    /// <summary>Gets Palace quest offer preparation, acceptance/refusal, and combat/rescue progress.</summary>
    public WorldPalaceQuests Palace => palace;

    /// <summary>Gets active Palace quest and Tavern errand progression and turn-in flow.</summary>
    public WorldQuestTurnIn TurnIn => turnIn;

    /// <summary>Gets Tavern errand generation, queuing, acceptance, and refusal flow.</summary>
    public WorldTavernErrands Errands => errands;

    /// <summary>Gets quest talk queue dispatch and place cleanup.</summary>
    public WorldQuestTalkQueue TalkQueue => talkQueue;

    /// <summary>Gets Palace failure history, hourly/daily deadlines, and ambush resolution.</summary>
    public WorldQuestDeadlines Deadlines => deadlines;

    /// <summary>Gets the quest-to-text-expansion binder.</summary>
    public WorldQuestTextBinder TextBinder => textBinder;
}
