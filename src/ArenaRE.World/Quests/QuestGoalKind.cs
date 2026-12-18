namespace ArenaRE;

/// <summary>Quest destination building or area kind encoded in bits 12..15 of quest flags.</summary>
public enum QuestGoalKind : byte
{
    /// <summary>Tavern or inn.</summary>
    Tavern = 0,

    /// <summary>Equipment Store.</summary>
    EquipmentStore = 1,

    /// <summary>Palace.</summary>
    Palace = 2,

    /// <summary>Temple.</summary>
    Temple = 3,

    /// <summary>Unspecified or noble destination.</summary>
    None = 6,

    /// <summary>Procedural dungeon or person lair.</summary>
    Person = 7,
}
