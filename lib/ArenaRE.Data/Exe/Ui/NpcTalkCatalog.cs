namespace ArenaRE;

/// <summary>All NPC conversation messages, menus, and tables unpacked from the executable.</summary>
public readonly record struct NpcTalkCatalog(
    NpcTalkMessages Messages,
    NpcTalkMenus Menus,
    NpcTalkTables Tables);
