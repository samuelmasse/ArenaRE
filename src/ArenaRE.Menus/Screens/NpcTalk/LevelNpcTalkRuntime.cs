namespace ArenaRE;

/// <summary>Level-scoped mutable runtime state shared across NPC dialogue renderer, controller, and state.</summary>
[Level]
public class LevelNpcTalkRuntime
{
    private readonly NpcTalkSpecificList specificList = new();
    private NpcTalkIdentity identity;
    private NpcTalkFlags flags;
    private NpcTalkMenuState menu;
    private NpcTalkUiHits hits = new() { LastMenuRects = [] };
    private Action? pendingAfterDissolve;

    /// <summary>Gets the sorted specific building list buffer.</summary>
    public NpcTalkSpecificList SpecificList => specificList;

    /// <summary>Gets a reference to the addressed NPC's identity metadata.</summary>
    public ref NpcTalkIdentity Identity => ref identity;

    /// <summary>Gets a reference to per-conversation greeting, rumor, and saved RNG flags.</summary>
    public ref NpcTalkFlags Flags => ref flags;

    /// <summary>Gets a reference to active dialogue menu navigation and reply text state.</summary>
    public ref NpcTalkMenuState Menu => ref menu;

    /// <summary>Gets a reference to cached stacked-menu and list-window hit rectangles.</summary>
    public ref NpcTalkUiHits Hits => ref hits;

    /// <summary>Gets or sets the callback invoked when the active pixel dissolve completes.</summary>
    public Action? PendingAfterDissolve
    {
        get => pendingAfterDissolve;
        set => pendingAfterDissolve = value;
    }
}
