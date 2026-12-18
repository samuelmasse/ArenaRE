namespace ArenaRE;

/// <summary>Identity fields chosen during character creation.</summary>
public class CharacterIdentityDraft
{
    private string? name;
    private int classIndex;
    private int raceIndex;
    private bool isFemale;
    private int faceIndex;
    private byte homeLocationId;

    /// <summary>Gets or sets the chosen character name (max 18 characters).</summary>
    public string Name
    {
        get => name ?? string.Empty;
        set => name = value.Length > 18 ? value[..18] : value;
    }

    /// <summary>Gets or sets the 0..17 class index.</summary>
    public int ClassIndex
    {
        get => classIndex;
        set => classIndex = Math.Clamp(value, 0, 17);
    }

    /// <summary>Gets or sets the 0..7 race index.</summary>
    public int RaceIndex
    {
        get => raceIndex;
        set => raceIndex = Math.Clamp(value, 0, 7);
    }

    /// <summary>Gets or sets the 0..9 portrait face index.</summary>
    public int FaceIndex
    {
        get => faceIndex;
        set => faceIndex = ((value % 10) + 10) % 10;
    }

    /// <summary>Gets a reference to whether the character is female.</summary>
    public ref bool IsFemale => ref isFemale;
    /// <summary>Gets a reference to the rolled home city location ID.</summary>
    public ref byte HomeLocationId => ref homeLocationId;
}
