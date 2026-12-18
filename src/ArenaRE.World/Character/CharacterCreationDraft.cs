namespace ArenaRE;

/// <summary>Mutable character creation draft held during the new-character wizard.</summary>
public class CharacterCreationDraft
{
    private readonly CharacterIdentityDraft identity = new();
    private readonly int[] basePercent = new int[WorldPlayer.AttributeCount];
    private readonly int[] currentPercent = new int[WorldPlayer.AttributeCount];
    private int bonusPoints;
    private uint startingGold;
    private int rolledMaxHp;

    /// <summary>Gets the character's identity draft (name, class, race, gender, face, home).</summary>
    public CharacterIdentityDraft Identity => identity;
    /// <summary>Gets the rolled base attribute percentages (minimum floor for bonus reduction).</summary>
    public Span<int> BasePercent => basePercent;
    /// <summary>Gets the allocated current attribute percentages (0..100).</summary>
    public Span<int> CurrentPercent => currentPercent;

    /// <summary>Gets or sets unspent bonus attribute points (0..25).</summary>
    public int BonusPoints
    {
        get => bonusPoints;
        set => bonusPoints = Math.Max(0, value);
    }

    /// <summary>Gets or sets pre-finalization rolled HP.</summary>
    public int RolledMaxHp
    {
        get => rolledMaxHp;
        set => rolledMaxHp = Math.Max(1, value);
    }

    /// <summary>Gets a reference to starting rolled gold (50..199).</summary>
    public ref uint StartingGold => ref startingGold;

    /// <summary>Creates a character creation draft initialized with basic identity values.</summary>
    public static CharacterCreationDraft Create(string name, int classIndex, int raceIndex, bool isFemale, int faceIndex)
    {
        var draft = new CharacterCreationDraft();
        draft.identity.Name = name;
        draft.identity.ClassIndex = classIndex;
        draft.identity.RaceIndex = raceIndex;
        draft.identity.IsFemale = isFemale;
        draft.identity.FaceIndex = faceIndex;
        return draft;
    }

    /// <summary>Resets all identity fields, rolled attributes, bonus points, gold, and HP to defaults.</summary>
    public void Reset()
    {
        identity.Name = string.Empty;
        identity.ClassIndex = 0;
        identity.RaceIndex = 0;
        identity.IsFemale = false;
        identity.FaceIndex = 0;
        identity.HomeLocationId = 0;
        bonusPoints = 0;
        startingGold = 0;
        rolledMaxHp = 1;
        basePercent.AsSpan().Clear();
        currentPercent.AsSpan().Clear();
    }

    /// <summary>Copies all identity, stat, bonus-point, gold, and HP fields from <paramref name="source"/>.</summary>
    public void CopyFrom(CharacterCreationDraft source)
    {
        identity.ClassIndex = source.identity.ClassIndex;
        identity.RaceIndex = source.identity.RaceIndex;
        identity.IsFemale = source.identity.IsFemale;
        identity.Name = source.identity.Name;
        identity.FaceIndex = source.identity.FaceIndex;
        identity.HomeLocationId = source.identity.HomeLocationId;
        bonusPoints = source.bonusPoints;
        source.currentPercent.AsSpan().CopyTo(currentPercent);
        source.basePercent.AsSpan().CopyTo(basePercent);
        startingGold = source.startingGold;
        rolledMaxHp = source.rolledMaxHp;
    }

    /// <summary>Increments attribute <paramref name="index"/> if bonus points remain and value is under 100.</summary>
    public bool TryIncrementAttribute(int index)
    {
        if (bonusPoints <= 0 || currentPercent[index] >= 100)
            return false;

        currentPercent[index]++;
        bonusPoints--;
        return true;
    }

    /// <summary>Decrements attribute <paramref name="index"/> down to its rolled base floor, refunding 1 bonus point.</summary>
    public bool TryDecrementAttribute(int index)
    {
        if (currentPercent[index] <= basePercent[index])
            return false;

        currentPercent[index]--;
        bonusPoints++;
        return true;
    }
}
