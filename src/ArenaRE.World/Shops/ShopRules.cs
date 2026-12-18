namespace ArenaRE;

/// <summary>Shared classic Arena shop constants, sorting, and pure item/class checks.</summary>
public static class ShopRules
{
    /// <summary>Minimum shop level required for Equipment Stores to stock magic weapons and armor.</summary>
    public const byte MinStoreMagicLevel = 7;

    /// <summary>Minimum shop level required for Mages Guilds to stock magic accessories.</summary>
    public const byte MinGuildStockLevel = 3;

    /// <summary>Minimum shop level required for Kind-1 attribute accessories.</summary>
    public const byte MinGuildKind1Level = 7;

    /// <summary>Maximum standard spell ID purchasable in Mages Guilds.</summary>
    public const int MaxPurchasableGuildSpellId = 0x2E;

    /// <summary>Per-level spell price ceiling multiplier in Mages Guilds (250 gold per guild level).</summary>
    public const int GuildSpellPricePerLevel = 250;

    /// <summary>Class byte spellcaster bitmask gating Mages Guild spell buying and spellmaker access.</summary>
    public const byte ClassSpellcasterMask = 0b0010_0000;

    /// <summary>Maximum retries when rolling unique Equipment Store or Mages Guild magic stock.</summary>
    public const int MaxMagicStockRetries = 200;

    /// <summary>Number of potions in Arena's potion catalog.</summary>
    public const int PotionTypeCount = 15;

    /// <summary>Number of drinks in Arena's tavern pool.</summary>
    public const int TavernDrinkPoolCount = 16;

    /// <summary>Number of drinks listed on a tavern menu.</summary>
    public const int TavernDrinkMenuCount = 10;

    /// <summary>Number of inn room tiers.</summary>
    public const int TavernRoomTierCount = 5;

    /// <summary>Drink timer ticks written upon serving a tavern drink.</summary>
    public const byte DrinkTimerTicks = 0x3C;

    /// <summary>Maximum clamped level for Temple affliction cure pricing.</summary>
    public const byte TempleCureMaxLevel = 20;

    /// <summary>Gold rate per player level for Temple HP healing.</summary>
    public const ushort TempleHealRatePerLevel = 15;

    /// <summary>Minimum gold donation rate per player level for Temple Blessings.</summary>
    public const ushort TempleBlessRatePerLevel = 5;

    /// <summary>Building kind code for Palaces.</summary>
    public const byte BuildingKindPalace = 1;

    /// <summary>Building kind code for Taverns.</summary>
    public const byte BuildingKindTavern = 4;

    /// <summary>Building kind code for Temples.</summary>
    public const byte BuildingKindTemple = 5;

    /// <summary>Building kind code for Equipment Stores.</summary>
    public const byte BuildingKindStore = 6;

    /// <summary>Building kind code for Mages Guilds.</summary>
    public const byte BuildingKindMagesGuild = 7;

    /// <summary>Scans cumulative byte thresholds returning the first index where <paramref name="value"/> is strictly less.</summary>
    public static int FindThresholdIndex(ReadOnlySpan<byte> thresholds, byte value)
    {
        for (var i = 0; i < thresholds.Length; i++)
        {
            if (value < thresholds[i])
                return i;
        }

        return Math.Max(0, thresholds.Length - 1);
    }

    /// <summary>Returns whether <paramref name="item"/> is already at full condition or full spell charges.</summary>
    public static bool IsItemAtFullCondition(in InventoryItem item)
    {
        if (item.DosCategory == InventoryItem.DosCategoryAccessory && item.AccessoryKind == InventoryItem.AccessoryKindSpell)
            return item.Metrics.HandsOrCharges >= (byte)item.Durability.MaxCondition;

        return item.Durability.Condition >= item.Durability.MaxCondition;
    }

    /// <summary>Returns whether <paramref name="classByte"/> grants Mages Guild spell buying and spellmaker access.</summary>
    public static bool CanAccessSpellServices(byte classByte) => (classByte & ClassSpellcasterMask) != 0;

    /// <summary>Returns whether any entry in <paramref name="minTable"/> is allowed at <paramref name="shopLevel"/>.</summary>
    public static bool AnyLevelAllowed(ReadOnlySpan<byte> minTable, int count, byte shopLevel)
    {
        var len = Math.Min(count, minTable.Length);

        for (var i = 0; i < len; i++)
        {
            if (minTable[i] <= shopLevel)
                return true;
        }

        return false;
    }

    /// <summary>Sorts Equipment Store stock ascending by base template price using classic in-place selection order.</summary>
    public static void SortStoreTemplates(List<StoreStockEntry> list)
    {
        for (var outer = 0; outer < list.Count - 1; outer++)
        {
            var lowestPrice = list[outer].BaseTemplatePrice;

            for (var inner = outer + 1; inner < list.Count; inner++)
            {
                if (list[inner].BaseTemplatePrice < lowestPrice)
                {
                    (list[outer], list[inner]) = (list[inner], list[outer]);
                    lowestPrice = list[outer].BaseTemplatePrice;
                }
            }
        }
    }

    /// <summary>Sorts Mages Guild spell options ascending by base price using classic in-place selection order.</summary>
    public static void SortGuildSpells(List<GuildSpellOption> list)
    {
        for (var outer = 0; outer < list.Count - 1; outer++)
        {
            var bestPrice = list[outer].BasePrice;

            for (var inner = outer + 1; inner < list.Count; inner++)
            {
                if (list[inner].BasePrice < bestPrice)
                {
                    (list[outer], list[inner]) = (list[inner], list[outer]);
                    bestPrice = list[outer].BasePrice;
                }
            }
        }
    }

    /// <summary>Registers a tavern drink kind into <paramref name="taken"/> using 0 as the empty sentinel.</summary>
    public static bool IsDrinkTaken(Span<byte> taken, byte drinkKind)
    {
        for (var i = 0; i < taken.Length; i++)
        {
            if (taken[i] == 0)
            {
                taken[i] = drinkKind;
                return false;
            }

            if (taken[i] == drinkKind)
                return true;
        }

        return true;
    }
}
