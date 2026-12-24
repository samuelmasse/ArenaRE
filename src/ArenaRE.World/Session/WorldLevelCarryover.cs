namespace ArenaRE;

/// <summary>Persistent cross-level actor frame, motor, weapon-ready, stale column-list, and render carryover state.</summary>
public class WorldLevelCarryover
{
    private readonly int[] actorSlotFrames = new int[23];
    private readonly List<StaleColumnListActor> staleColumnListActors = [];
    private readonly WorldMotorCarryover motor = new();
    private readonly WorldRenderCarryover render = new();
    private bool isWeaponDrawn;
    private int previousAreaCeilingHeight;
    private byte flatCreatureNumber;
    private byte savedFlatCreatureByte;
    private bool preserveClassicInGameLoadQuirks;
    private int dosSlot0CreatureType;

    /// <summary>Gets persistent actor animation frame bytes per active actor slot (0..22).</summary>
    public int[] ActorSlotFrames => actorSlotFrames;
    /// <summary>Gets stale actor column-list entries carried over across transitions.</summary>
    public List<StaleColumnListActor> StaleColumnListActors => staleColumnListActors;
    /// <summary>Gets persistent player vertical physics and bob-cycle carryover state.</summary>
    public WorldMotorCarryover Motor => motor;
    /// <summary>Gets classic renderer water-cache and light-table carryover state.</summary>
    public WorldRenderCarryover Render => render;

    /// <summary>Gets a reference to whether the player's weapon is currently drawn.</summary>
    public ref bool IsWeaponDrawn => ref isWeaponDrawn;
    /// <summary>Gets a reference to the previous level's ceiling height used during initial entry framing.</summary>
    public ref int PreviousAreaCeilingHeight => ref previousAreaCeilingHeight;
    /// <summary>Gets a reference to the most recently inspected creature flat index.</summary>
    public ref byte FlatCreatureNumber => ref flatCreatureNumber;
    /// <summary>Gets a reference to the latched flat creature byte restored when an out-of-range creature despawns.</summary>
    public ref byte SavedFlatCreatureByte => ref savedFlatCreatureByte;
    /// <summary>Gets a reference to whether classic in-game save-load carryover quirks apply to the pending level load.</summary>
    public ref bool PreserveClassicInGameLoadQuirks => ref preserveClassicInGameLoadQuirks;
    /// <summary>Gets a reference to the persistent slot-0 encounter creature type carried across level transitions.</summary>
    public ref int DosSlot0CreatureType => ref dosSlot0CreatureType;
}
