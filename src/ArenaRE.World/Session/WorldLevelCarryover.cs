namespace ArenaRE;

/// <summary>Persistent cross-level actor frame, motor, weapon-ready, stale column-list, and render carryover state.</summary>
public class WorldLevelCarryover
{
    private readonly int[] actorSlotFrames = new int[23];
    private readonly List<StaleColumnListActor> staleColumnListActors = [];
    private readonly List<CarriedProjectile> carriedProjectiles = [];
    private readonly WorldMotorCarryover motor = new();
    private readonly WorldRenderCarryover render = new();
    private LevelCarryoverScalars scalars;

    /// <summary>Gets persistent actor animation frame bytes per active actor slot (0..22).</summary>
    public int[] ActorSlotFrames => actorSlotFrames;
    /// <summary>Gets stale actor column-list entries carried over across transitions.</summary>
    public List<StaleColumnListActor> StaleColumnListActors => staleColumnListActors;
    /// <summary>Gets active in-flight projectiles carried across a classic building exit transition.</summary>
    public List<CarriedProjectile> CarriedProjectiles => carriedProjectiles;
    /// <summary>Gets persistent player vertical physics and bob-cycle carryover state.</summary>
    public WorldMotorCarryover Motor => motor;
    /// <summary>Gets classic renderer water-cache and light-table carryover state.</summary>
    public WorldRenderCarryover Render => render;

    /// <summary>Gets a reference to whether the player's weapon is currently drawn.</summary>
    public ref bool IsWeaponDrawn => ref scalars.IsWeaponDrawn;
    /// <summary>Gets a reference to the previous level's ceiling height used during initial entry framing.</summary>
    public ref int PreviousAreaCeilingHeight => ref scalars.PreviousAreaCeilingHeight;
    /// <summary>Gets a reference to the most recently inspected creature flat index.</summary>
    public ref byte FlatCreatureNumber => ref scalars.FlatCreatureNumber;
    /// <summary>Gets a reference to the latched flat creature byte restored when an out-of-range creature despawns.</summary>
    public ref byte SavedFlatCreatureByte => ref scalars.SavedFlatCreatureByte;
    /// <summary>Gets a reference to whether classic in-game save-load carryover quirks apply to the pending level load.</summary>
    public ref bool PreserveClassicInGameLoadQuirks => ref scalars.PreserveClassicInGameLoadQuirks;
    /// <summary>Gets a reference to the persistent slot-0 encounter creature type carried across level transitions.</summary>
    public ref int DosSlot0CreatureType => ref scalars.DosSlot0CreatureType;
    /// <summary>Gets a reference to the pre-load active townsfolk count preserved across in-game save loads.</summary>
    public ref int PreviousPeopleActiveCount => ref scalars.PreviousPeopleActiveCount;
    /// <summary>Gets a reference to the persistent classic shop/rest regeneration index (<c>DGROUP:0x13C8</c>).</summary>
    public ref byte RestRegenKind => ref scalars.RestRegenKind;

    private struct LevelCarryoverScalars
    {
        public bool IsWeaponDrawn;
        public int PreviousAreaCeilingHeight;
        public byte FlatCreatureNumber;
        public byte SavedFlatCreatureByte;
        public bool PreserveClassicInGameLoadQuirks;
        public int DosSlot0CreatureType;
        public int PreviousPeopleActiveCount;
        public byte RestRegenKind;
    }
}
