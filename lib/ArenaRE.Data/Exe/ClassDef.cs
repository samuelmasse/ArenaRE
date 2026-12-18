namespace ArenaRE;

/// <summary>Static definition of one of the 18 playable Elder Scrolls: Arena character classes extracted from ACD.EXE.</summary>
public readonly record struct ClassDef(
    int Index,
    byte ClassId,
    string Name,
    int HitDie,
    byte SpellPointsKind,
    ushort BaseXp,
    byte MinArmorKind,
    bool CanCastMagic,
    bool IsStealth,
    bool IsThief,
    IReadOnlyList<byte> AllowedWeapons,
    IReadOnlyList<byte> AllowedShields)
{
    /// <summary>Returns whether this class is permitted to equip weapon type <paramref name="weaponId"/>.</summary>
    public bool CanUseWeapon(byte weaponId)
    {
        if (AllowedWeapons.Count == 0)
            return true;

        for (var i = 0; i < AllowedWeapons.Count; i++)
        {
            if (AllowedWeapons[i] == weaponId)
                return true;
        }

        return false;
    }

    /// <summary>Returns whether this class is permitted to equip shield type <paramref name="shieldId"/>.</summary>
    public bool CanUseShield(byte shieldId)
    {
        for (var i = 0; i < AllowedShields.Count; i++)
        {
            if (AllowedShields[i] == shieldId)
                return true;
        }

        return false;
    }
}
