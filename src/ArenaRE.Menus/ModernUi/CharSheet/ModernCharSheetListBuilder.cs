namespace ArenaRE;

/// <summary>Populates visible right-panel rows and stat strings for <see cref="ModernCharSheetData"/>.</summary>
[App]
public class ModernCharSheetListBuilder(AppArenaContent content)
{
    /// <summary>Rebuilds Equipment, Spells, or Quests visible list rows and syncs <paramref name="scroll"/>.</summary>
    public void PopulateRows(
        CharSheetState sheet,
        ModernCharSheetTab tab,
        ref ModernListScroll scroll,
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
            scroll.SyncTotal(lines.Count, maxRows);

            for (var i = 0; i < scroll.VisibleCount; i++)
            {
                var idx = scroll.ScrollOffset + i;
                rawIndices[i] = idx;
                labels[i] = lines[idx].Label;
                equipped[i] = false;
                magic[i] = true;
            }

            return;
        }

        if (tab == ModernCharSheetTab.Spells)
        {
            var spells = p.Pack.KnownSpellIds;
            scroll.SyncTotal(spells.Count, maxRows);

            for (var i = 0; i < scroll.VisibleCount; i++)
            {
                var idx = scroll.ScrollOffset + i;
                var sp = sheet.Session.State.Archive.TryGetSpell(spells[idx]);
                rawIndices[i] = idx;
                labels[i] = sp != null ? sp.Value.Name : $"Spell #{spells[idx]}";
                equipped[i] = idx == p.Hud.LastCastSpellSlot;
                magic[i] = true;
            }

            return;
        }

        var inv = p.Pack.Inventory;
        var occ = ItemQueryRules.CountOccupiedSlots(inv);
        scroll.SyncTotal(occ, maxRows);

        for (var i = 0; i < scroll.VisibleCount; i++)
        {
            var occIdx = scroll.ScrollOffset + i;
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
