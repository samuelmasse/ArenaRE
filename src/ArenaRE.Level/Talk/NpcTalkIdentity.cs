namespace ArenaRE;

/// <summary>Immutable-per-conversation identity fields describing the addressed street townsperson or indoor patron.</summary>
public struct NpcTalkIdentity
{
    /// <summary>Backed live level Ent, or default for synthetic or indoor flat patrons.</summary>
    public EntMutIdx NpcActor;
    /// <summary>16-bit deterministic NPC name and occupation seed.</summary>
    public ushort NpcSeed;
    /// <summary>Actor slot offset passed to macro expansion when backed by a live actor slot.</summary>
    public ushort ClickedActorSlotOffset;
    /// <summary>Whether the addressed NPC is female.</summary>
    public bool NpcIsFemale;
    /// <summary>NPC 0..7 race index.</summary>
    public int NpcRaceIndex;
    /// <summary>NPC 0..17 class index.</summary>
    public int NpcClassIndex;
    /// <summary>Map tile coordinate where the NPC stands.</summary>
    public Vec2i NpcTile;
    /// <summary>Matched indoor patron flat index (0..15), or -1 for street townsfolk.</summary>
    public int FlatKind;
}
