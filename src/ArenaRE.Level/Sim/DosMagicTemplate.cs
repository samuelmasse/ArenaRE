namespace ArenaRE;

/// <summary>Intermediate magic accessory generation template populated before building an <see cref="InventoryItem"/>.</summary>
public struct DosMagicTemplate
{
    /// <summary>Magic accessory kind (0=Spell trinket, 1=Attribute accessory, 2=Armor accessory).</summary>
    public byte Kind;

    /// <summary>Sub-kind index (0..3: Mark/Crystal/Bracers/Ring or Bracelet/Belt/Torc/Amulet).</summary>
    public byte SubKind;

    /// <summary>Kind-0 spell variant group (0..2).</summary>
    public byte Variant;

    /// <summary>Spell or attribute suffix index (0xFF for Kind-2 armor accessories).</summary>
    public byte ItemType;

    /// <summary>Kind-0 charge count or Kind-2 grade index (0..4).</summary>
    public byte RolledValue;

    /// <summary>Pre-3/4 gold valuation.</summary>
    public uint Price;

    /// <summary>Target attribute index (0..7 or 0xFF).</summary>
    public byte Spell1Attr;

    /// <summary>Spell ID payload byte.</summary>
    public byte Spell2Value;
}
