namespace ArenaRE;

/// <summary>Player hit points, spell points, fatigue, underwater breath, magic shield, and derived modifiers.</summary>
public class PlayerVitals
{
    private int hp;
    private int maxHp = 1;
    private int sp;
    private int maxSp;
    private int fatigue;
    private int breath = WorldPlayer.DefaultBreath;
    private int magicShield;
    private PlayerDerivedStats derived;

    /// <summary>Gets the 0..255 fatigue depletion byte used for walk speed scaling.</summary>
    public int FatigueDepletionByte
    {
        get
        {
            var maxF = Math.Max(1, derived.Tiers.MaxFatigue);
            var missing = Math.Clamp(maxF - fatigue, 0, maxF);
            return (missing * 255) / maxF;
        }
    }

    /// <summary>Gets or sets current hit points.</summary>
    public int Hp
    {
        get => hp;
        set => hp = Math.Clamp(value, -999, maxHp);
    }

    /// <summary>Gets or sets maximum hit points.</summary>
    public int MaxHp
    {
        get => maxHp;
        set => maxHp = Math.Max(1, value);
    }

    /// <summary>Gets or sets current spell points.</summary>
    public int Sp
    {
        get => sp;
        set => sp = Math.Clamp(value, 0, maxSp);
    }

    /// <summary>Gets or sets maximum spell points.</summary>
    public int MaxSp
    {
        get => maxSp;
        set => maxSp = Math.Max(0, value);
    }

    /// <summary>Gets or sets current fatigue (full = Derived.Tiers.MaxFatigue).</summary>
    public int Fatigue
    {
        get => fatigue;
        set => fatigue = Math.Clamp(value, 0, Math.Max(1, derived.Tiers.MaxFatigue));
    }

    /// <summary>Gets or sets underwater breath reserve for drowning checks.</summary>
    public int Breath
    {
        get => breath;
        set => breath = Math.Max(0, value);
    }

    /// <summary>Gets or sets active Magic Shield spell damage-absorption reserve.</summary>
    public int MagicShield
    {
        get => magicShield;
        set => magicShield = Math.Max(0, value);
    }

    /// <summary>Gets a reference to the latest computed derived modifiers and level-tier saving throws.</summary>
    public ref PlayerDerivedStats Derived => ref derived;

    /// <summary>Assigns raw unclamped fatigue when restoring exact classic calculation results.</summary>
    public void SetFatigueRaw(int rawFatigue) => fatigue = rawFatigue;

    /// <summary>Resets all vitals to an empty level-1 slate with default breath.</summary>
    public void Reset()
    {
        hp = 0;
        maxHp = 1;
        sp = 0;
        maxSp = 0;
        fatigue = 0;
        breath = WorldPlayer.DefaultBreath;
        magicShield = 0;
        derived = default;
    }
}
