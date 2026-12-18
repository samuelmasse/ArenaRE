namespace ArenaRE;

/// <summary>NPC conversation menu titles, options, and location category lists unpacked from the executable.</summary>
public readonly record struct NpcTalkMenus(
    string TalkMenuTitle,
    string[] TalkMenuEntries,
    string RumorMenuTitle,
    string[] RumorMenuEntries,
    string[] WhereIsCityLabels,
    string[] WhereIsWildLabels,
    string[] MainQuestPlaceNames);
