namespace ArenaRE;

/// <summary>Populates visible right-panel rows and stat strings for <see cref="ModernCharSheetData"/>.</summary>
[App]
public class ModernCharSheetListBuilder(AppArenaContent content)
{
    /// <summary>Rebuilds Equipment, Spells, or Quests visible list rows and returns the populated row count.</summary>
    public int PopulateRows(
        CharSheetState sheet,
        ModernCharSheetTab tab,
        ref int scrollOffset,
        string[] labels,
        bool[] equipped,
        bool[] magic,
        int[] rawIndices)
    {
        var maxRows = labels.Length;
        var p = sheet.Session.Player;

        if (tab == ModernCharSheetTab.Quests)
        {
            var lines = sheet.Runtime.QuestLines;
            scrollOffset = Math.Clamp(scrollOffset, 0, Math.Max(0, lines.Count - maxRows));
            var count = Math.Min(maxRows, Math.Max(0, lines.Count - scrollOffset));

            for (var i = 0; i < count; i++)
            {
                var idx = scrollOffset + i;
                rawIndices[i] = idx;
                labels[i] = lines[idx].Label;
                equipped[i] = false;
                magic[i] = true;
            }

            return count;
        }

        if (tab == ModernCharSheetTab.Spells)
        {
            var spells = p.Pack.KnownSpellIds;
            scrollOffset = Math.Clamp(scrollOffset, 0, Math.Max(0, spells.Count - maxRows));
            var count = Math.Min(maxRows, Math.Max(0, spells.Count - scrollOffset));

            for (var i = 0; i < count; i++)
            {
                var idx = scrollOffset + i;
                var sp = sheet.Session.State.Archive.TryGetSpell(spells[idx]);
                rawIndices[i] = idx;
                labels[i] = sp != null ? sp.Value.Name : $"Spell #{spells[idx]}";
                equipped[i] = idx == p.Hud.LastCastSpellSlot;
                magic[i] = true;
            }

            return count;
        }

        var inv = p.Pack.Inventory;
        var occ = ItemQueryRules.CountOccupiedSlots(inv);
        scrollOffset = Math.Clamp(scrollOffset, 0, Math.Max(0, occ - maxRows));
        var visCount = Math.Min(maxRows, Math.Max(0, occ - scrollOffset));

        for (var i = 0; i < visCount; i++)
        {
            var occIdx = scrollOffset + i;
            var slotIdx = LevelCharSheetItemInspector.GetNthOccupiedSlot(inv, occIdx);
            rawIndices[i] = occIdx;

            if (slotIdx >= 0)
            {
                var item = inv[slotIdx];
                var tables = content.IsLoaded ? content.Catalog.Tables : default;
                var name = ItemNamingRules.GetDisplayName(item, tables);
                var stack = item.DosCategory == InventoryItem.DosCategoryStack && !item.IsUnidentified
                    ? $" ({item.StackCount})"
                    : string.Empty;
                labels[i] = item.IsEquipped ? $"[E] {name}{stack}" : $"{name}{stack}";
                equipped[i] = item.IsEquipped;
                magic[i] = item.IsEnchanted;
            }
            else
            {
                labels[i] = string.Empty;
                equipped[i] = false;
                magic[i] = false;
            }
        }

        return visCount;
    }

    /// <summary>Computes the player's total carried inventory weight in kilograms.</summary>
    public static float ComputeCarriedWeightKg(ReadOnlySpan<InventoryItem> inv)
    {
        var total = 0;

        for (var i = 0; i < inv.Length; i++)
        {
            if (inv[i].IsOccupied && inv[i].DosCategory != InventoryItem.DosCategoryStack)
                total += inv[i].Metrics.WeightOrStack;
        }

        return total / 256f;
    }

    /// <summary>Resolves race and class display string for <paramref name="player"/>.</summary>
    public string ResolveRaceClass(WorldPlayer player)
    {
        var cls = content.Catalog.Characters.Classes[player.Identity.ClassIndex];
        var race = content.Catalog.Characters.Races[player.Identity.RaceIndex];
        return $"{race.Name} {cls.Name}";
    }
}
