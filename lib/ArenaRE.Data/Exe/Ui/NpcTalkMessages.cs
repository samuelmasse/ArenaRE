namespace ArenaRE;

/// <summary>NPC conversation, boat, and wilderness refusal strings unpacked from the executable.</summary>
public readonly record struct NpcTalkMessages(
    string WildNoClue,
    string BoatExit,
    string BoatProwImageName,
    string ChestOpened,
    string NoItemHere,
    string WildCityOnly,
    string WildNoIdea,
    string TalkNotSure);
