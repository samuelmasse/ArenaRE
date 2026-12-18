namespace ArenaRE;

/// <summary>Shared level-scoped AI runtime state holding slot frame history, occupied tiles, timers, and flags.</summary>
[Level]
public class LevelAiState
{
    private readonly int[] dosSlotLastAnimFrame = new int[LevelAiRules.MaxActorSlots];
    private readonly List<int> occupiedSquares = [];
    private AiTickCounters counters;
    private AiRuntimeFlags flags;
    private HumanoidOutfitState activeFightHumanoidOutfit;
    private int lastJagarWarningTextId;

    /// <summary>Gets the last animation frame recorded per 0..22 actor slot.</summary>
    public int[] DosSlotLastAnimFrame => dosSlotLastAnimFrame;

    /// <summary>Gets the active packed tile squares currently occupied by living actors.</summary>
    public List<int> OccupiedSquares => occupiedSquares;

    /// <summary>Gets or sets the shared fight outfit latched from the first active humanoid in an encounter.</summary>
    public HumanoidOutfitState ActiveFightHumanoidOutfit
    {
        get => activeFightHumanoidOutfit;
        set => activeFightHumanoidOutfit = value;
    }

    /// <summary>Gets or sets the last Jagar Tharn main-quest warning text ID (0 if none).</summary>
    public int LastJagarWarningTextId
    {
        get => lastJagarWarningTextId;
        set => lastJagarWarningTextId = value;
    }

    /// <summary>Gets or sets whether any living hostile actor is currently within melee reach.</summary>
    public bool IsHostileClose
    {
        get => (flags & AiRuntimeFlags.HostileClose) != 0;
        set => SetFlag(AiRuntimeFlags.HostileClose, value);
    }

    /// <summary>Gets or sets whether a city crime alert is currently active.</summary>
    public bool IsCrimeAlertActive
    {
        get => (flags & AiRuntimeFlags.CrimeAlertActive) != 0;
        set => SetFlag(AiRuntimeFlags.CrimeAlertActive, value);
    }

    /// <summary>Gets or sets whether scripted or random encounter spawning is locked.</summary>
    public bool EncounterLocked
    {
        get => (flags & AiRuntimeFlags.EncounterLocked) != 0;
        set => SetFlag(AiRuntimeFlags.EncounterLocked, value);
    }

    /// <summary>Gets or sets the night flag carried from the last encounter odds evaluation.</summary>
    public bool LastNightFlag
    {
        get => (flags & AiRuntimeFlags.LastNightFlag) != 0;
        set => SetFlag(AiRuntimeFlags.LastNightFlag, value);
    }

    /// <summary>Gets or sets whether the scheduled city guard arrival was caused by murder.</summary>
    public bool PendingGuardIsMurder
    {
        get => (flags & AiRuntimeFlags.PendingGuardIsMurder) != 0;
        set => SetFlag(AiRuntimeFlags.PendingGuardIsMurder, value);
    }

    /// <summary>Gets a mutable reference to AI tick counters, slot counts, and guard countdown.</summary>
    public ref AiTickCounters Counters => ref counters;

    /// <summary>Consumes and clears the pending Jagar Tharn warning text ID, returning 0 if none.</summary>
    public int ConsumeLastJagarWarningTextId()
    {
        var id = lastJagarWarningTextId;
        lastJagarWarningTextId = 0;
        return id;
    }

    /// <summary>Removes the first matching <paramref name="packedTile"/> from <see cref="OccupiedSquares"/>.</summary>
    public void RemoveOccupiedSquare(int packedTile)
    {
        for (var i = 0; i < occupiedSquares.Count; i++)
        {
            if (occupiedSquares[i] == packedTile)
            {
                occupiedSquares.RemoveAt(i);
                return;
            }
        }
    }

    /// <summary>Returns the latched fight outfit or rolled outfit equipment for humanoid <paramref name="ent"/>.</summary>
    public (bool Found, int ClassIdx, byte WeaponType, byte ArmorQuality, byte ShieldType, bool IsFemale, bool HasDrawnWeaponLayer)
        TryGetHumanoidOutfitInfo(EntMutIdx ent)
    {
        var hasState = ent.IsAlive && ent.HasActorAttributes;
        var hasWeaponLayer = !hasState || (ent.ActorFlags & ActorBehaviorFlags.HasDrawnWeaponLayer) != 0;

        if (activeFightHumanoidOutfit.Valid)
        {
            var o = activeFightHumanoidOutfit;
            return (true, o.ClassIdx, o.WeaponType, o.ArmorQuality, o.ShieldType, o.IsFemale, hasWeaponLayer);
        }

        var classIdx = Math.Clamp(ent.CreatureTypeId - 24, 0, 17);

        if (hasState)
        {
            var equip = ent.ActorEquipment;
            return (true, classIdx, equip.WeaponType, equip.ArmorQuality, equip.ShieldType, ent.ActorIdentity.Sex != 0, hasWeaponLayer);
        }

        return (false, classIdx, 0, 2, 0xFF, (ent.Flags & LevelEntFlags.Female) != 0, true);
    }

    private void SetFlag(AiRuntimeFlags flag, bool value)
    {
        if (value)
            flags |= flag;
        else
            flags &= ~flag;
    }
}
