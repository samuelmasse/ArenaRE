namespace ArenaRE;

/// <summary>Core 256-scale combat attributes and innate spell flags carried by an actor Ent.</summary>
public struct ActorAttributes
{
    public byte Strength;
    public byte Intel;
    public byte Willpower;
    public byte Agility;
    public byte Speed;
    public byte CombatStrength;
    public byte CombatAgility;
    public ushort SpellFlags;
}
