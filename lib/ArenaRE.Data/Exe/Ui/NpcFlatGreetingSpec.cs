namespace ArenaRE;

/// <summary>Patron flat greeting template offset and gender byte unpacked from the executable.</summary>
/// <param name="TextOffset">Greeting template ID offset.</param>
/// <param name="GenderByte">Non-zero when the patron flat represents a female speaker.</param>
public readonly record struct NpcFlatGreetingSpec(
    byte TextOffset,
    byte GenderByte);
