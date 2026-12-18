namespace ArenaRE;

/// <summary>Renders floor loot windows, HUD spell picker bar-lists, and HUD usable item bar-lists.</summary>
[Level]
public class LevelPlayPickerModalRenderer(
    AppArenaContent content,
    AppMenuHost menuHost,
    WorldSession session,
    LevelLootRegistry lootRegistry,
    LevelMagicSystem magic)
{
    /// <summary>Returns whether player inventory slot <paramref name="slotIndex"/> appears in the Use Item bar-list.</summary>
    public bool IsInventorySlotUsable(int slotIndex) => magic.ItemHasEffect(slotIndex);

    /// <summary>Draws the scrollable floor loot window for <paramref name="activeLootIndex"/>.</summary>
    public ArenaListWindowLayout DrawLootWindow(int activeLootIndex, int scroll, int selected, Vec2i cursorPos)
    {
        var pile = lootRegistry.TryGet(activeLootIndex);
        var rows = new List<string>();

        if (pile != null)
        {
            if (pile.Gold > 0)
                rows.Add($"{pile.Gold} Gold Pieces");

            for (var i = 0; i < pile.Items.Count; i++)
                rows.Add(ItemNamingRules.GetDisplayName(pile.Items[i], content.Catalog.Tables));
        }

        if (rows.Count == 0)
            rows.Add("(Empty)");

        return menuHost.Ui.DrawListWindow(
            menuHost.Screen,
            ArenaListKind.NewPopList,
            null,
            rows,
            scroll,
            selected,
            cursorPos);
    }

    /// <summary>Draws the HUD corner known-spells bar-list.</summary>
    public ArenaListWindowLayout DrawSpellBarList(int scroll, int selected, Vec2i cursorPos)
    {
        var known = session.Player.Pack.KnownSpellIds;
        var rows = new List<string>(known.Count);

        for (var i = 0; i < known.Count; i++)
        {
            var sp = session.State.Archive.TryGetSpell(known[i]);
            rows.Add(sp != null ? sp.Value.Name : $"Spell {known[i]}");
        }

        return menuHost.Ui.DrawHudBarList(menuHost.Screen, rows, scroll, selected, cursorPos);
    }

    /// <summary>Draws the HUD corner usable potions and enchanted items bar-list.</summary>
    public ArenaListWindowLayout DrawUseItemBarList(int scroll, int selected, Vec2i cursorPos)
    {
        var inv = session.Player.Pack.Inventory;
        var rows = new List<string>();

        for (var i = 0; i < inv.Length; i++)
        {
            if (IsInventorySlotUsable(i))
                rows.Add(ItemNamingRules.GetDisplayName(inv[i], content.Catalog.Tables));
        }

        if (rows.Count == 0)
            rows.Add("(No usable items)");

        return menuHost.Ui.DrawHudBarList(menuHost.Screen, rows, scroll, selected, cursorPos);
    }
}
