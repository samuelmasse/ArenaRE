namespace ArenaRE;

/// <summary>Kind of 3D rendered object hit by a viewport cursor pick.</summary>
public enum Classic3DPickKind
{
    /// <summary>No rendered wall, door, or sprite matched.</summary>
    None = 0,
    /// <summary>Solid, raised, fence, or interactive wall face.</summary>
    Wall = 1,
    /// <summary>Door face.</summary>
    Door = 2,
    /// <summary>Interactive loot pile, key, chest, or dropped bag Ent.</summary>
    LootPile = 3,
    /// <summary>Creature, corpse, townsperson, or guard actor Ent.</summary>
    Actor = 4,
    /// <summary>Static map flat sprite.</summary>
    StaticFlat = 5,
}
