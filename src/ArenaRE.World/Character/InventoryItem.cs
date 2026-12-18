namespace ArenaRE;

/// <summary>Single 19-byte item record stored in a player inventory slot or floor loot pile.</summary>
public struct InventoryItem
{
    /// <summary>Exact byte length of a serialized 19-byte inventory slot record.</summary>
    public const int DosRecordBytes = 19;
    /// <summary>High bit on <see cref="RawType"/> indicating a unique artifact or special item.</summary>
    public const byte SpecialTypeBit = 0b1000_0000;
    /// <summary>Flag bit: item has magical material, enchantment, or potion/accessory properties.</summary>
    public const byte FlagEnchanted = 0b0000_0001;
    /// <summary>Flag bit: item magical properties are unidentified.</summary>
    public const byte FlagUnidentified = 0b0000_0010;
    /// <summary>Flag mask: 2-bit item category field (shift 2).</summary>
    public const byte FlagCategoryMask = 0b0000_1100;
    /// <summary>Bit shift for the 2-bit item category field in <see cref="DosFlags"/>.</summary>
    public const int FlagCategoryShift = 2;
    /// <summary>Flag mask: 2-bit armor kind (Plate/Chain/Leather) or accessory kind (Spell/Attribute/Armor).</summary>
    public const byte FlagKindMask = 0b0011_0000;
    /// <summary>Bit shift for the 2-bit armor or accessory kind field in <see cref="DosFlags"/>.</summary>
    public const int FlagKindShift = 4;
    /// <summary>Flag bit: inventory slot is occupied.</summary>
    public const byte FlagOccupied = 0b0100_0000;
    /// <summary>Flag bit: item is currently equipped.</summary>
    public const byte FlagEquipped = 0b1000_0000;
    /// <summary>2-bit category 0: armor or shield.</summary>
    public const byte DosCategoryArmor = 0;
    /// <summary>2-bit category 1: weapon.</summary>
    public const byte DosCategoryWeapon = 1;
    /// <summary>2-bit category 2: accessory or trinket.</summary>
    public const byte DosCategoryAccessory = 2;
    /// <summary>2-bit category 3: potion or stackable consumable.</summary>
    public const byte DosCategoryStack = 3;
    /// <summary>Armor kind 0: Plate.</summary>
    public const byte ArmorKindPlate = 0;
    /// <summary>Armor kind 1: Chain.</summary>
    public const byte ArmorKindChain = 1;
    /// <summary>Armor kind 2: Leather.</summary>
    public const byte ArmorKindLeather = 2;
    /// <summary>Accessory kind 0: Spell-casting (Mark, Crystal, Bracers, Ring).</summary>
    public const byte AccessoryKindSpell = 0;
    /// <summary>Accessory kind 1: Attribute-enhancing (Bracelet, Belt, Torc, Amulet).</summary>
    public const byte AccessoryKindAttribute = 1;
    /// <summary>Accessory kind 2: Armor-enhancing (Elven..Ebony Bracelet/Belt/Torc/Amulet).</summary>
    public const byte AccessoryKindArmor = 2;
    /// <summary>Sentinel value (0xFF) meaning no material or no enchantment suffix.</summary>
    public const byte EnchantNone = 0xFF;
    /// <summary>Sentinel value (0xFF) meaning no attribute enchantment target.</summary>
    public const byte EnchantAttrNone = 0xFF;
    /// <summary>Maximum item condition cap for magic items.</summary>
    public const ushort MaxMagicCondition = 50000;
    /// <summary>Minimum shield base type (7 = Buckler).</summary>
    public const int ShieldTypeMin = 7;
    /// <summary>Maximum shield base type (10 = Tower Shield).</summary>
    public const int ShieldTypeMax = 10;
    /// <summary>Maximum shield armor rating after material bonus.</summary>
    public const byte MaxShieldRating = 45;
    /// <summary>Knight class index (17) subject to leather armor restriction.</summary>
    public const int KnightClassIndex = 0x11;
    /// <summary>Minimum raw type byte for non-equippable daily or special charms (0x8D = King Orgnum's Coffer).</summary>
    public const byte SpecialTypeGoldCharm = 0x8D;
    /// <summary>Special artifact raw type 0x85 granting +15 flat bonus armor when equipped.</summary>
    public const byte SpecialTypeBonusArmor = 0x85;
    /// <summary>Special artifact raw type 0x88 excluded from the usable-effect list.</summary>
    public const byte SpecialTypeUnusableEffect = 0x88;
    /// <summary>First special artifact accessory (0x8A = Ring of Phynaster) exempt from type-3 clash.</summary>
    public const byte SpecialTypeAccA = 0x8A;
    /// <summary>Second special artifact accessory (0x8B = Ring of Khajiit) exempt from type-3 clash.</summary>
    public const byte SpecialTypeAccB = 0x8B;
    /// <summary>Third special artifact accessory (0x8C = Necromancer's Amulet) granting bonus armor.</summary>
    public const byte SpecialTypeAccC = 0x8C;
    /// <summary>Special enchantment payload byte 0xC1 toggling combat flag 0x1000 (of Jumping).</summary>
    public const byte EnchantValueSpecialC1 = 0xC1;
    /// <summary>Combat flag bit 0x1000 set while wearing an item with <see cref="EnchantValueSpecialC1"/>.</summary>
    public const ushort CombatFlagSpecialC1 = 0b0001_0000_0000_0000;
    /// <summary>Maximum stored stack count word (0x007F = 128 stacked items).</summary>
    public const ushort MaxStackCountWord = 0x007F;
    /// <summary>Canonical gold valuation written to all quest artifacts (100,000 gp).</summary>
    public const uint ArtifactGoldValue = 0x000186A0u;
    /// <summary>Canonical condition and max condition for standard quest artifacts (25,000).</summary>
    public const ushort ArtifactDefaultCondition = 0x61A8;
    /// <summary>Canonical starting gold reserve stored in Condition for King Orgnum's Coffer (0x8D).</summary>
    public const ushort ArtifactCofferCondition = 0x2710;

    private static readonly sbyte[] ArtifactBaseTypes = [0, 0, 9, 10, 9, 17, 6, 0, 13, 3, 3, 3, 3, -1, -2, -3];

    /// <summary>Raw item type byte (bit 0x80 = artifact/special, low 7 bits = subtype).</summary>
    public byte RawType;
    /// <summary>Packed item flags byte (occupied, equipped, category, armor/accessory kind, unidentified, enchanted).</summary>
    public byte DosFlags;
    /// <summary>Item value or price in gold pieces.</summary>
    public uint Value;
    /// <summary>Physical weight/stack, hand count/charges, rating/min damage, and max damage/seed.</summary>
    public ItemMetrics Metrics;
    /// <summary>Current and maximum item durability.</summary>
    public ItemDurability Durability;
    /// <summary>Material tier, suffix index, spell or bonus payload, and target attribute.</summary>
    public ItemEnchantment Enchant;

    /// <summary>Gets or sets whether this inventory slot is occupied.</summary>
    public bool IsOccupied
    {
        readonly get => (DosFlags & FlagOccupied) != 0;
        set => DosFlags = value ? (byte)(DosFlags | FlagOccupied) : (byte)(DosFlags & ~FlagOccupied);
    }

    /// <summary>Gets or sets whether this item is currently equipped.</summary>
    public bool IsEquipped
    {
        readonly get => (DosFlags & FlagEquipped) != 0;
        set => DosFlags = value ? (byte)(DosFlags | FlagEquipped) : (byte)(DosFlags & ~FlagEquipped);
    }

    /// <summary>Gets or sets whether this item carries the magical or enchanted flag.</summary>
    public bool IsEnchanted
    {
        readonly get => (DosFlags & FlagEnchanted) != 0;
        set => DosFlags = value ? (byte)(DosFlags | FlagEnchanted) : (byte)(DosFlags & ~FlagEnchanted);
    }

    /// <summary>Gets or sets whether this item is currently unidentified.</summary>
    public bool IsUnidentified
    {
        readonly get => (DosFlags & FlagUnidentified) != 0;
        set => DosFlags = value ? (byte)(DosFlags | FlagUnidentified) : (byte)(DosFlags & ~FlagUnidentified);
    }

    /// <summary>Gets or sets the 2-bit item category (0=Armor, 1=Weapon, 2=Accessory, 3=Stack/Potion).</summary>
    public byte DosCategory
    {
        readonly get => (byte)((DosFlags & FlagCategoryMask) >> FlagCategoryShift);
        set => DosFlags = (byte)((DosFlags & ~FlagCategoryMask) | ((value & 0x03) << FlagCategoryShift));
    }

    /// <summary>Gets or sets the 2-bit armor kind (0=Plate, 1=Chain, 2=Leather).</summary>
    public byte ArmorKind
    {
        readonly get => (byte)((DosFlags & FlagKindMask) >> FlagKindShift);
        set => DosFlags = (byte)((DosFlags & ~FlagKindMask) | ((value & 0x03) << FlagKindShift));
    }

    /// <summary>Gets or sets the 2-bit accessory kind (0=Spell, 1=Attribute, 2=Armor).</summary>
    public byte AccessoryKind
    {
        readonly get => ArmorKind;
        set => ArmorKind = value;
    }

    /// <summary>Gets or sets whether this item is a unique artifact or special item.</summary>
    public bool IsArtifact
    {
        readonly get => (RawType & SpecialTypeBit) != 0;
        set => RawType = value ? (byte)(RawType | SpecialTypeBit) : (byte)(RawType & ~SpecialTypeBit);
    }

    /// <summary>Gets or sets the low 7-bit item subtype.</summary>
    public byte SubType
    {
        readonly get => (byte)(RawType & 0x7F);
        set => RawType = (byte)((RawType & SpecialTypeBit) | (value & 0x7F));
    }

    /// <summary>Gets or sets the stack count for potions and consumables (stored as low byte = StackCount - 1).</summary>
    public int StackCount
    {
        readonly get => DosCategory == DosCategoryStack ? (Metrics.WeightOrStack & 0xFF) + 1 : 1;
        set => Metrics.WeightOrStack = (ushort)Math.Clamp(value - 1, 0, 255);
    }

    /// <summary>Gets or sets the signed armor rating byte stored in <see cref="ItemMetrics.RatingOrMinDmg"/>.</summary>
    public sbyte ArmorRating
    {
        readonly get => (sbyte)Metrics.RatingOrMinDmg;
        set => Metrics.RatingOrMinDmg = (byte)value;
    }

    /// <summary>Gets or sets the high-level <see cref="ItemCategory"/> mapped onto <see cref="DosFlags"/>.</summary>
    public ItemCategory Category
    {
        readonly get => !IsOccupied
            ? ItemCategory.None
            : DosCategory switch
            {
                DosCategoryArmor => ItemCategory.Armor,
                DosCategoryWeapon => ItemCategory.Weapon,
                DosCategoryAccessory => ItemCategory.Trinket,
                DosCategoryStack => ItemCategory.Potion,
                _ => ItemCategory.None,
            };
        set
        {
            switch (value)
            {
                case ItemCategory.None:
                    IsOccupied = false;
                    break;
                case ItemCategory.Armor:
                    IsOccupied = true;
                    DosCategory = DosCategoryArmor;
                    break;
                case ItemCategory.Weapon:
                    IsOccupied = true;
                    DosCategory = DosCategoryWeapon;
                    break;
                case ItemCategory.Trinket:
                case ItemCategory.SpellItem:
                    IsOccupied = true;
                    DosCategory = DosCategoryAccessory;
                    break;
                case ItemCategory.Potion:
                    IsOccupied = true;
                    DosCategory = DosCategoryStack;
                    break;
                case ItemCategory.QuestArtifact:
                    IsOccupied = true;
                    IsArtifact = true;
                    break;
                default:
                    IsOccupied = true;
                    break;
            }
        }
    }

    /// <summary>Returns whether <paramref name="baseType"/> is a shield base type (7..10 inclusive).</summary>
    public static bool IsShieldBaseType(int baseType) => baseType is >= ShieldTypeMin and <= ShieldTypeMax;

    /// <summary>Maps <see cref="RawType"/> to its signed base type (resolving artifacts 0x80..0x8F).</summary>
    public readonly int ResolveBaseType()
    {
        if ((RawType & SpecialTypeBit) == 0)
            return RawType;

        var idx = RawType & 0x7F;
        return (uint)idx < (uint)ArtifactBaseTypes.Length ? ArtifactBaseTypes[idx] : -1;
    }

    /// <summary>Maps <see cref="RawType"/> to its signed base type using unpacked <see cref="ItemTables.MagicBaseTypes"/>.</summary>
    public readonly int ResolveBaseType(ItemTables items)
    {
        if ((RawType & SpecialTypeBit) == 0)
            return RawType;

        var idx = RawType & 0x7F;
        var table = items.MagicBaseTypes;

        if (table != null && (uint)idx < (uint)table.Length)
            return (sbyte)table[idx];

        return (uint)idx < (uint)ArtifactBaseTypes.Length ? ArtifactBaseTypes[idx] : -1;
    }

    /// <summary>Returns whether <paramref name="incoming"/> can stack into this slot below the 128-unit cap.</summary>
    public readonly bool CanStackWith(in InventoryItem incoming) =>
        IsOccupied
        && incoming.IsOccupied
        && DosCategory == DosCategoryStack
        && incoming.DosCategory == DosCategoryStack
        && !IsArtifact
        && !incoming.IsArtifact
        && !IsUnidentified
        && ResolveBaseType() == incoming.ResolveBaseType()
        && Metrics.WeightOrStack < MaxStackCountWord;
}
