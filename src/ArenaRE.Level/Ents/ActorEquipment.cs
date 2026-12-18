namespace ArenaRE;

/// <summary>Equipped weapon, armor, and shield parameters carried by a humanoid or guard actor Ent.</summary>
public struct ActorEquipment
{
    public byte WeaponType;
    public byte WeaponMinDmg;
    public byte WeaponMaxDmg;
    public byte ArmorQuality;
    public byte ArmorPieceMask;
    public byte ArmorPieceRating;
    public byte ShieldType;
    public byte ShieldRating;
}
