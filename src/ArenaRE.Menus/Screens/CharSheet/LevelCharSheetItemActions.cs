namespace ArenaRE;

/// <summary>Executes Character Sheet Page 2 equip, spell selection, inspection, item use, and floor-drop rules.</summary>
[Level]
public class LevelCharSheetItemActions(
    AppArenaContent content,
    WorldSession session,
    WorldPlayerEquipment equipment,
    WorldCharSheetQuestLines questLines,
    LevelMagicSystem magic,
    LevelLootRegistry lootRegistry,
    LevelPlayerMotor motor,
    LevelCharSheetItemInspector inspector)
{
    /// <summary>Rebuilds the quest and Staff of Chaos lines appended below occupied inventory slots.</summary>
    public void RebuildQuestLines(List<CharSheetQuestLine> lines) => questLines.RebuildQuestLines(lines);

    /// <summary>Builds the formatted Quest and Staff of Chaos progress summary popup text.</summary>
    public string BuildQuestStaffProgressText() => questLines.BuildQuestStaffProgressText();

    /// <summary>Writes wall-plane loot flats for newly dropped piles when closing the Character Sheet.</summary>
    public int MarkDroppedPilesOnMap() => lootRegistry.MarkDroppedPilesOnMap();

    /// <summary>Builds the full modal inspection description for the selected Page 2 row.</summary>
    public string? InspectRow(bool showSpells, int selectedRow, IReadOnlyList<CharSheetQuestLine> lines) =>
        inspector.InspectRow(showSpells, selectedRow, lines);

    /// <summary>Builds the classic bottom-panel inspection description for a Page 2 equipment or quest row.</summary>
    public string? InspectEquipmentRow(
        int selectedRow,
        IReadOnlyList<CharSheetQuestLine> lines,
        out bool isPlainColor,
        out bool isSpecialPopup) =>
        inspector.InspectEquipmentRow(selectedRow, lines, out isPlainColor, out isSpecialPopup);

    /// <summary>Returns whether the player's class can toggle into the spellbook view, outputting any refusal notice.</summary>
    public bool CanToggleSpellbook(out string? refusalNotice)
    {
        if (session.Player.Identity.CanCastSpells)
        {
            refusalNotice = null;
            return true;
        }

        var msg = content.IsLoaded ? content.Catalog.Tables.Domains.UiScreens.CharSheet.Extra.CantCastSpells : string.Empty;
        refusalNotice = msg.Length > 0 ? msg : "Your class cannot cast spells.";
        return false;
    }

    /// <summary>Activates (selects spell or toggles equipment) the selected Page 2 row.</summary>
    public CharSheetActionFeedback ActivateRow(bool showSpells, int selectedRow)
    {
        if (selectedRow < 0)
            return CharSheetActionFeedback.Clear;

        var p = session.Player;

        if (showSpells)
            return SelectSpellRow(p, selectedRow);

        var occupiedCount = ItemQueryRules.CountOccupiedSlots(p.Pack.Inventory);

        if (selectedRow >= occupiedCount)
        {
            var msg = inspector.GetCantUseHereText();
            return CharSheetActionFeedback.Single(msg, CharSheetLayout.SheetTextAlert, CharSheetLayout.SheetTextAlert);
        }

        var slotIdx = LevelCharSheetItemInspector.GetNthOccupiedSlot(p.Pack.Inventory, selectedRow);

        if (slotIdx < 0)
            return CharSheetActionFeedback.Clear;

        var item = p.Pack.Inventory[slotIdx];
        var cls = content.Catalog.Characters.Classes[p.Identity.ClassIndex];

        if (!ItemQueryRules.CanClassEquip(item, cls, out var fallbackReason))
        {
            var msg = inspector.BuildCantUseMessage(in item, cls, fallbackReason);
            return CharSheetActionFeedback.Single(msg, CharSheetLayout.SheetTextAlert, CharSheetLayout.SheetTextAlert);
        }

        if (ItemQueryRules.HasAccessoryClash(item, p.Pack.Inventory))
        {
            var msg = inspector.BuildAccessoryClashMessage(in item);
            return CharSheetActionFeedback.Single(msg, CharSheetLayout.SheetTextAlert, CharSheetLayout.SheetTextAlert);
        }

        var combatFlags = session.State.Flags.PendingFlags;
        byte specialWorn = 0;
        equipment.ToggleEquipped(slotIdx, ref combatFlags, ref specialWorn);
        session.State.Flags.PendingFlags = combatFlags;
        p.RecomputeDerived(cls);
        p.ComputeEncumbranceByte();

        if (!p.Pack.GetEquippedWeapon().IsOccupied)
            motor.IsWeaponDrawn = false;

        return CharSheetActionFeedback.Clear;
    }

    /// <summary>Uses the selected Page 2 inventory item, reporting Oghma Infinium bonus activation and panel feedback.</summary>
    public CharSheetActionFeedback UseSelectedItem(int selectedRow, out bool triggeredOghma)
    {
        triggeredOghma = false;

        if (selectedRow < 0)
            return CharSheetActionFeedback.Clear;

        var p = session.Player;
        var occupiedCount = ItemQueryRules.CountOccupiedSlots(p.Pack.Inventory);

        if (selectedRow >= occupiedCount)
        {
            var msg = inspector.GetCantUseHereText();
            return CharSheetActionFeedback.Single(msg, CharSheetLayout.SheetTextAlert, CharSheetLayout.SheetTextAlert);
        }

        var slotIdx = LevelCharSheetItemInspector.GetNthOccupiedSlot(p.Pack.Inventory, selectedRow);

        if (slotIdx < 0)
            return CharSheetActionFeedback.Clear;

        var outcome = magic.TryUseInventoryItem(slotIdx);

        if (outcome == MagicUseItemOutcome.OghmaUsed)
        {
            p.Pack.SortInventory();
            p.ComputeEncumbranceByte();
            triggeredOghma = true;
            return CharSheetActionFeedback.Clear;
        }

        if (outcome is MagicUseItemOutcome.NoEffect or MagicUseItemOutcome.InvalidCategory)
        {
            var cantUse = content.IsLoaded ? content.Catalog.Tables.Domains.UiScreens.CharSheet.Messages.CantUseHere : string.Empty;
            var msg = cantUse.Length > 0 ? cantUse : "This item has no usable effect.";
            return CharSheetActionFeedback.Single(msg, CharSheetLayout.SheetTextAlert, CharSheetLayout.SheetTextAlert);
        }

        p.Pack.SortInventory();
        p.ComputeEncumbranceByte();
        var feedback = !string.IsNullOrEmpty(motor.Messages.HudMessage)
            ? motor.Messages.HudMessage
            : FormatUseItemOutcome(outcome);
        return CharSheetActionFeedback.Single(feedback, CharSheetLayout.SheetTextDesc, CharSheetLayout.SheetTextBright);
    }

    private static string FormatUseItemOutcome(MagicUseItemOutcome outcome) => outcome switch
    {
        MagicUseItemOutcome.Drunk => "Potion consumed.",
        MagicUseItemOutcome.Broke => "The item broke!",
        MagicUseItemOutcome.AlreadyUsedToday => "Already used today.",
        _ => "Item used.",
    };

    /// <summary>Validates drop eligibility and builds a Yes/No confirmation prompt or refusal feedback.</summary>
    public CharSheetActionFeedback RequestDropSelectedItem(
        int selectedRow,
        out int dropSlot,
        out bool dropWillBeLost,
        out string? confirmPrompt)
    {
        dropSlot = -1;
        dropWillBeLost = false;
        confirmPrompt = null;
        var p = session.Player;
        var occupiedCount = ItemQueryRules.CountOccupiedSlots(p.Pack.Inventory);
        var cam = motor.CameraPosition;

        if (!lootRegistry.CanDropAt(cam.X >> 7, cam.Y >> 7, true, out var itemWillBeLost))
        {
            var noRoom = content.IsLoaded ? content.Catalog.Tables.Domains.UiScreens.CharSheet.Messages.NoRoomToDrop : string.Empty;
            var msg = noRoom.Length > 0 ? noRoom : "There is no room to drop that here.";
            return CharSheetActionFeedback.Single(msg, CharSheetLayout.SheetTextAlert, CharSheetLayout.SheetTextAlert);
        }

        if (selectedRow < 0 || occupiedCount == 0)
        {
            var dropWhat = content.IsLoaded ? content.Catalog.Tables.Domains.UiScreens.CharSheet.Extra.DropWhat : string.Empty;
            var msg = dropWhat.Length > 0 ? dropWhat : "Drop what?";
            return CharSheetActionFeedback.Single(msg, CharSheetLayout.SheetTextBright, CharSheetLayout.SheetTextBright);
        }

        if (selectedRow >= occupiedCount)
        {
            var cantDrop = content.IsLoaded ? content.Catalog.Tables.Domains.UiScreens.CharSheet.Extra.CantDropQuest : string.Empty;
            var msg = cantDrop.Length > 0 ? cantDrop : "You cannot drop a quest item.";
            return CharSheetActionFeedback.Single(msg, CharSheetLayout.SheetTextAlert, CharSheetLayout.SheetTextAlert);
        }

        var slotIdx = LevelCharSheetItemInspector.GetNthOccupiedSlot(p.Pack.Inventory, selectedRow);

        if (slotIdx < 0)
            return CharSheetActionFeedback.Clear;

        dropSlot = slotIdx;
        dropWillBeLost = itemWillBeLost;
        confirmPrompt = inspector.BuildDropConfirmPrompt(p.Pack.Inventory[slotIdx], itemWillBeLost);
        return CharSheetActionFeedback.Clear;
    }

    /// <summary>Removes <paramref name="slotIdx"/> from inventory and spawns a floor loot pile when indoors/dungeons.</summary>
    public void CommitPendingDrop(int slotIdx, bool itemWillBeLost)
    {
        var p = session.Player;

        if ((uint)slotIdx >= (uint)p.Pack.Inventory.Length || !p.Pack.Inventory[slotIdx].IsOccupied)
            return;

        var dropped = p.Pack.Inventory[slotIdx];
        dropped.IsEquipped = false;

        if (dropped.DosCategory == InventoryItem.DosCategoryStack)
            dropped.Metrics.WeightOrStack = 0;

        magic.RemovePlayerItem(slotIdx);
        p.Pack.SortInventory();
        p.RecomputeDerived(content.Catalog.Characters.Classes[p.Identity.ClassIndex]);

        if (!p.Pack.GetEquippedWeapon().IsOccupied)
            motor.IsWeaponDrawn = false;

        if (!itemWillBeLost)
            lootRegistry.DropItemToFloor(motor.Position, dropped);
    }

    private CharSheetActionFeedback SelectSpellRow(WorldPlayer p, int selectedRow)
    {
        if ((uint)selectedRow >= (uint)p.Pack.KnownSpellIds.Count)
            return CharSheetActionFeedback.Clear;

        var spellId = p.Pack.KnownSpellIds[selectedRow];
        magic.SelectedSpellId = spellId;
        var spell = session.State.Archive.TryGetSpell(spellId);

        if (spell == null)
            return CharSheetActionFeedback.Clear;

        var costLine = $"Ready to cast ({magic.GetCastingCost(spell.Value)} SP)";
        return CharSheetActionFeedback.Pair(spell.Value.Name, costLine, CharSheetLayout.SheetTextDesc, CharSheetLayout.SheetTextBright);
    }
}
