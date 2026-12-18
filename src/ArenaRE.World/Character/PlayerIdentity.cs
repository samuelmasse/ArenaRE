namespace ArenaRE;

/// <summary>Player character name, race, class, gender, level, portrait face, and home province city.</summary>
public class PlayerIdentity
{
    private string? name = "Hero";
    private int raceIndex;
    private int classIndex;
    private byte classByte;
    private bool isFemale;
    private int level;
    private int faceIndex;
    private byte homeLocationId;

    /// <summary>Gets whether the player has spellcasting capability (ClassByte bit 0x20).</summary>
    public bool CanCastSpells => (classByte & 0b0010_0000) != 0;

    /// <summary>Gets the player's first name (before the first space) for HUD and macro expansion.</summary>
    public string FirstName
    {
        get
        {
            var full = Name;
            var space = full.IndexOf(' ');
            return space > 0 ? full[..space] : full;
        }
    }

    /// <summary>Gets or sets the character's full name.</summary>
    public string Name
    {
        get => name ?? "Hero";
        set => name = value;
    }

    /// <summary>Gets or sets the 0..7 race index.</summary>
    public int RaceIndex
    {
        get => raceIndex;
        set => raceIndex = Math.Clamp(value, 0, 7);
    }

    /// <summary>Gets or sets the 0..17 class index.</summary>
    public int ClassIndex
    {
        get => classIndex;
        set => classIndex = Math.Clamp(value, 0, 17);
    }

    /// <summary>Gets or sets the 0-based character level (display = Level + 1).</summary>
    public int Level
    {
        get => level;
        set => level = Math.Max(0, value);
    }

    /// <summary>Gets or sets the 0..9 portrait face index.</summary>
    public int FaceIndex
    {
        get => faceIndex;
        set => faceIndex = Math.Clamp(value, 0, 9);
    }

    /// <summary>Gets a reference to the raw class ID byte (index plus caster/stealth/thief flags).</summary>
    public ref byte ClassByte => ref classByte;
    /// <summary>Gets a reference to whether the character is female.</summary>
    public ref bool IsFemale => ref isFemale;
    /// <summary>Gets a reference to the home city location ID.</summary>
    public ref byte HomeLocationId => ref homeLocationId;

    /// <summary>Returns whether <see cref="ClassByte"/> equals <paramref name="expectedClassByte"/>.</summary>
    public bool IsClass(byte expectedClassByte) => classByte == expectedClassByte;

    /// <summary>Resets all identity fields to a clean level-1 Hero.</summary>
    public void Reset()
    {
        name = "Hero";
        raceIndex = 0;
        classIndex = 0;
        classByte = 0;
        isFemale = false;
        level = 0;
        faceIndex = 0;
        homeLocationId = 0;
    }
}
