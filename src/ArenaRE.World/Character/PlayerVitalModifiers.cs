namespace ArenaRE;

/// <summary>Derived carry, magic, healing, and social modifiers computed from 256-scale attributes.</summary>
public readonly record struct PlayerVitalModifiers(
    int MaxWeight,
    int IntMod,
    int MagicDef,
    int WilModHalf,
    int HpMod,
    int EnduranceX2,
    int HealMod,
    int PersonalityMod)
{
    /// <summary>Gets maximum carry capacity in kilograms (STR% * 2).</summary>
    public int MaxWeightKg => ArenaRng.Scale256ToPercentUnsigned(MaxWeight);
}
