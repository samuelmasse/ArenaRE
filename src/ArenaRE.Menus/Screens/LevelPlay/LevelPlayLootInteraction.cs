namespace ArenaRE;

/// <summary>Handles corpse looting, key/chest floor pile interaction, nearby loot lookup, and loot collection.</summary>
[Level]
public class LevelPlayLootInteraction(
    AppArenaContent content,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayLootHub loot,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox)
{
    private const int ObjectClickMaxDist = 0x00E6;

    /// <summary>Gets the active floor or corpse loot pile referenced by the modal selection state.</summary>
    public LootPileData? TryGetActiveLootPile() => loot.LootRegistry.TryGet(runtime.Core.Selection.ActiveLootIndex);

    /// <summary>Interacts with a dead creature corpse entity, auto-awarding gold and opening its loot window if items remain.</summary>
    public bool TryInteractCorpseEnt(EntMutIdx ent)
    {
        var corpseName = LevelPlayWorldLookup.ResolveCreatureDisplayName(content, ent.CreatureTypeId);
        sim.Motor.ShowMessage($"You see a {corpseName}...", 15);

        if (TryCollectCorpseTriggerMark(ent))
            return true;

        var pile = ent.LootBagIndex >= 0 ? loot.LootRegistry.TryGet(ent.LootBagIndex) : null;

        if (pile == null || !pile.IsCorpse || pile.IsEmpty)
        {
            messageBox.OpenMessageBox(
                loot.LootRegistry.FormatCorpseEmptyMessage(corpseName),
                PlayMessageBoxOptions.Standard(runtime.Core.CursorSave.ActiveClipBottom, null));
            return true;
        }

        var clickKind = (ent.Flags & LevelEntFlags.Humanoid) != 0 ? LootClickKind.PersonCorpse : LootClickKind.CreatureCorpse;
        loot.LootRegistry.InitLootWindowState(clickKind, (byte)ent.CreatureTypeId, ent.Position.X >> 7, ent.Position.Y >> 7);
        loot.LootRegistry.OpenCorpseLoot(ent.LootBagIndex, out _, out var statusMsg, out var itemLabels);

        if (itemLabels.Count > 0 && !pile.IsEmpty)
        {
            if (!string.IsNullOrEmpty(statusMsg))
            {
                if (!renderHelper.MenuHost.IsModernUiActive)
                {
                    runtime.Modal.DissolveFlags.ModalDrawHudOnDismiss = false;
                    messageBox.OpenMessageBox(
                        statusMsg,
                        PlayMessageBoxOptions.Standard(
                            runtime.Core.CursorSave.ActiveClipBottom,
                            () =>
                            {
                                runtime.Core.Selection.ActiveLootIndex = ent.LootBagIndex;
                                renderHelper.OpenModal(ActivePlayModal.LootWindow);
                            }));
                    return true;
                }

                sim.Motor.ShowMessage(statusMsg, 55);
            }

            runtime.Core.Selection.ActiveLootIndex = ent.LootBagIndex;
            renderHelper.OpenModal(ActivePlayModal.LootWindow);
        }
        else if (!string.IsNullOrEmpty(statusMsg))
        {
            messageBox.OpenMessageBox(
                statusMsg, PlayMessageBoxOptions.Standard(runtime.Core.CursorSave.ActiveClipBottom, null));
        }

        return true;
    }

    /// <summary>Interacts with a floor key, artifact quest chest, locked chest, or open treasure pile Ent.</summary>
    public bool TryInteractLootPileEnt(EntMutIdx ent) => TryInteractLootPileEnt(ent, null);

    /// <summary>Interacts with a floor key, artifact quest chest, locked chest, or open treasure pile Ent.</summary>
    public bool TryInteractLootPileEnt(EntMutIdx ent, Action? onOghmaCharSheet)
    {
        var artifactChest = new LevelPlayArtifactChestFlow(
            content,
            session,
            sim,
            loot,
            runtime,
            messageBox,
            onOghmaCharSheet);

        if (artifactChest.TryOpenArtifactQuestChest(ent))
            return true;

        var pile = loot.LootRegistry.TryGetRaw(ent.LootBagIndex);

        if (pile == null || (!pile.IsUnrolledMapPile && pile.IsEmpty))
            return false;

        if (pile.KeyId > 0)
        {
            var tile = new Vec2i(ent.Position.X >> 7, ent.Position.Y >> 7);

            if (sim.Doors.TryCollectKeyPileAt(tile))
            {
                var keyMsg = sim.Doors.ConsumePendingModalMessage();

                if (!string.IsNullOrEmpty(keyMsg))
                    messageBox.OpenMessageBox(
                        keyMsg, PlayMessageBoxOptions.Standard(runtime.Core.CursorSave.ActiveClipBottom, null));
            }

            return true;
        }

        if (pile.IsLockedChest)
        {
            sim.Doors.TryUnlockChestAt(ent, pile);
            return true;
        }

        pile = loot.LootRegistry.TryGet(ent.LootBagIndex);

        if (pile == null || pile.IsEmpty)
            return false;

        runtime.Core.Selection.ActiveLootIndex = ent.LootBagIndex;
        renderHelper.OpenModal(ActivePlayModal.LootWindow);
        return true;
    }

    /// <summary>Finds and opens the closest floor loot pile or corpse within octagonal interaction distance.</summary>
    public bool TryOpenNearbyLootPile() => TryOpenNearbyLootPile(null);

    /// <summary>Finds and opens the closest floor loot pile or corpse within octagonal interaction distance.</summary>
    public bool TryOpenNearbyLootPile(Action? onOghmaCharSheet)
    {
        var bestDist = ObjectClickMaxDist + 1;
        var bestEnt = FindNearestLootPile(ref bestDist);
        var bestCorpse = FindNearestCorpse(ref bestDist);

        if (bestCorpse != default)
            return TryInteractCorpseEnt(bestCorpse);

        return bestEnt != default && TryInteractLootPileEnt(bestEnt, onOghmaCharSheet);
    }

    /// <summary>Collects the selected gold or item row from <paramref name="pile"/> and disposes the pile if emptied.</summary>
    public void CollectLootRow(LootPileData pile, int chosen)
    {
        if (pile.Gold > 0 && chosen == 0)
        {
            session.Player.Status.Gold += (uint)pile.Gold;
            pile.Gold = 0;
        }
        else
        {
            var itemIdx = chosen - (pile.Gold > 0 ? 1 : 0);

            if ((uint)itemIdx < (uint)pile.Items.Count && session.Player.Pack.AddItem(pile.Items[itemIdx]) >= 0)
                pile.Items.RemoveAt(itemIdx);
        }

        if (pile.IsEmpty)
        {
            loot.LootRegistry.RemovePileEnt(runtime.Core.Selection.ActiveLootIndex);
            runtime.Core.Selection.Modal = ActivePlayModal.None;
        }
    }

    private EntMutIdx FindNearestLootPile(ref int bestDist)
    {
        var ents = loot.LootBag.Ents;
        var playerPos = sim.Motor.Position;
        EntMutIdx bestEnt = default;

        for (var i = 0; i < ents.Length; i++)
        {
            var ent = ents[i];

            if (!ent.IsAlive)
                continue;

            var dist = LevelPlayWorldLookup.ComputeOctagonalDistance(ent.Position.X - playerPos.X, ent.Position.Y - playerPos.Y);

            if (dist >= bestDist)
                continue;

            var pile = loot.LootRegistry.TryGetRaw(ent.LootBagIndex);

            if (pile == null || (!pile.IsUnrolledMapPile && pile.IsEmpty))
                continue;

            bestDist = dist;
            bestEnt = ent;
        }

        return bestEnt;
    }

    private EntMutIdx FindNearestCorpse(ref int bestDist)
    {
        var actorEnts = loot.ActorBag.Ents;
        var playerPos = sim.Motor.Position;
        EntMutIdx bestCorpse = default;

        for (var i = 0; i < actorEnts.Length; i++)
        {
            var ent = actorEnts[i];

            if (!ent.IsAlive || (ent.Flags & LevelEntFlags.Dead) == 0 || ent.LootBagIndex < 0)
                continue;

            var dist = LevelPlayWorldLookup.ComputeOctagonalDistance(ent.Position.X - playerPos.X, ent.Position.Y - playerPos.Y);

            if (dist >= bestDist)
                continue;

            var pile = loot.LootRegistry.TryGet(ent.LootBagIndex);

            if (pile == null || !pile.IsCorpse || pile.IsEmpty)
                continue;

            bestDist = dist;
            bestCorpse = ent;
        }

        return bestCorpse;
    }

    private bool TryCollectCorpseTriggerMark(EntMutIdx ent)
    {
        var origin = ent.ActorSpawnOrigin;
        var markCode = origin.TriggerMarkItemCode;

        if (markCode == 0)
            return false;

        var triggerIndex = origin.TriggerMarkIndex;
        origin.TriggerMarkIndex = -1;
        origin.TriggerMarkItemCode = 0;
        ent.ActorSpawnOrigin = origin;

        if (markCode == LevelDoorRules.SpecialTriggerTextCode)
        {
            sim.Doors.RelocateCorpseTriggerMark(triggerIndex, new(sim.Motor.TileX, sim.Motor.TileY));
            return true;
        }

        var keyMsg = sim.Doors.CollectCorpseKeyMark((byte)markCode);

        if (!string.IsNullOrEmpty(keyMsg))
        {
            if (!renderHelper.MenuHost.IsModernUiActive)
                sim.Motor.Messages.ReplaceActiveMessageText(keyMsg);

            messageBox.OpenMessageBox(keyMsg, PlayMessageBoxOptions.Standard(ClassicFramebuffer.Height, null));
        }

        return true;
    }
}
