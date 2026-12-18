namespace ArenaRE;

/// <summary>Playthrough-lifetime DI scope owning player, calendar, geography, quests, and saves.</summary>
[World]
public class WorldScope : InjectorScope<WorldAttribute>;
