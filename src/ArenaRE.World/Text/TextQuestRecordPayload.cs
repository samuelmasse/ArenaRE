namespace ArenaRE;

/// <summary>Quest record seed, modifier, packed location words, goal tile, place kind, and target/giver location IDs.</summary>
public class TextQuestRecordPayload
{
    private uint seed = 1u;
    private uint seedModifier;
    private ushort placeWordsAlt;
    private Vec2i goalTile;
    private ushort goalWords;
    private ushort placeKind;
    private byte targetLocationId;
    private byte giverLocationId;

    /// <summary>Gets a reference to the 32-bit quest seed.</summary>
    public ref uint Seed => ref seed;
    /// <summary>Gets a reference to the quest seed modifier updated by %o and cleared by %tg.</summary>
    public ref uint SeedModifier => ref seedModifier;
    /// <summary>Gets a reference to the alternate quest tavern word pair.</summary>
    public ref ushort PlaceWordsAlt => ref placeWordsAlt;
    /// <summary>Gets a reference to the quest goal tile coordinates.</summary>
    public ref Vec2i GoalTile => ref goalTile;
    /// <summary>Gets a reference to the packed quest goal prefix/suffix word pair.</summary>
    public ref ushort GoalWords => ref goalWords;
    /// <summary>Gets a reference to the quest organization or place kind index.</summary>
    public ref ushort PlaceKind => ref placeKind;
    /// <summary>Gets a reference to the quest target city packed location ID byte.</summary>
    public ref byte TargetLocationId => ref targetLocationId;
    /// <summary>Gets a reference to the quest giver city packed location ID byte.</summary>
    public ref byte GiverLocationId => ref giverLocationId;
}
