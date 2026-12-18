namespace ArenaRE;

/// <summary>Location place category selecting floor pile drop chances, gold tables, and item level curves.</summary>
public enum PilePlaceKind : byte
{
    /// <summary>Generic building interior (houses, taverns, stores, temples, guilds).</summary>
    BuildingOther = 0,
    /// <summary>Royal palace interior (building kind 1).</summary>
    BuildingKind1 = 1,
    /// <summary>Noble house interior (building kind 3).</summary>
    BuildingKind3 = 2,
    /// <summary>Outdoors, cities, or dungeons.</summary>
    Outdoors = 3,
    /// <summary>Crypt or tower interior (building kinds 8 and 11).</summary>
    PalaceOrSpecial = 4,
    /// <summary>Streaming wilderness.</summary>
    Wilderness = 5,
}
