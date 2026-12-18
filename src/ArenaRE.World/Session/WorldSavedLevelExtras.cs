namespace ArenaRE;

/// <summary>Extended level metadata and actor slots staged across save/load transitions.</summary>
public class WorldSavedLevelExtras
{
    private struct ScalarFields
    {
        public ushort PlayerLightRadius;
        public ushort BuildingSongOffset;
        public ushort ActiveQuestPtr;
    }

    private readonly List<MifLight> savedLights = [];
    private readonly List<Vec2i> savedTargets = [];
    private DosActorSlotRecord[]? loadedActorSlots;
    private byte[]? savedMifHeader;
    private string? savedLevelFile;
    private string? savedLevelName;
    private ScalarFields scalars;

    /// <summary>Gets static level light sources restored from SAVEGAME engine state (up to 256).</summary>
    public List<MifLight> SavedLights => savedLights;
    /// <summary>Gets MIF target coordinates restored from SAVEGAME engine state (up to 64).</summary>
    public List<Vec2i> SavedTargets => savedTargets;

    /// <summary>Gets or sets the 13-byte engine level file name (e.g. <c>mage6.mif</c>, <c>wild.mif</c>, <c>#</c>).</summary>
    public string SavedLevelFile
    {
        get => savedLevelFile ?? string.Empty;
        set => savedLevelFile = value;
    }

    /// <summary>Gets or sets the 33-byte engine level display name.</summary>
    public string SavedLevelName
    {
        get => savedLevelName ?? string.Empty;
        set => savedLevelName = value;
    }

    /// <summary>Gets a reference to the 23 DOS actor slots staged from SAVEENGN.</summary>
    public ref DosActorSlotRecord[]? LoadedActorSlots => ref loadedActorSlots;
    /// <summary>Gets a reference to the 21-byte embedded MIF header slice from SAVEGAME engine state.</summary>
    public ref byte[]? SavedMifHeader => ref savedMifHeader;
    /// <summary>Gets a reference to the player's personal light radius saved in NearLights[0].</summary>
    public ref ushort SavedPlayerLightRadius => ref scalars.PlayerLightRadius;
    /// <summary>Gets a reference to the DOS DGROUP interior building song offset.</summary>
    public ref ushort SavedBuildingSongOffset => ref scalars.BuildingSongOffset;
    /// <summary>Gets a reference to the DOS DGROUP active quest pointer.</summary>
    public ref ushort SavedActiveQuestPtr => ref scalars.ActiveQuestPtr;
}
