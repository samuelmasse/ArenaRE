namespace ArenaRE;

/// <summary>Linked-list node placing a level Ent into a 128x128 map tile render bucket.</summary>
public struct CellEntNode
{
    /// <summary>Category of bucketed Ent.</summary>
    public CellEntKind Kind;
    /// <summary>Index into the corresponding level Ent bag.</summary>
    public int BagIndex;
    /// <summary>Next node index in this cell's bucket chain, or -1 at end.</summary>
    public int Next;
}
