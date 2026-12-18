namespace ArenaRE;

/// <summary>Building trigger maps and combat status formats unpacked from the Arena executable.</summary>
public readonly record struct CombatMessagesAndTriggers(
    byte[] CityTriggerKinds,
    byte[] WildTriggerKinds,
    string CritMessage,
    string BrokenItemFormat,
    string GoldLootFormat);
