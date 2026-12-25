namespace ArenaRE;

/// <summary>Executes Artifact Quest Map Chest reveals, Oghma Infinium bonus allocation, and artifact claiming.</summary>
public class LevelPlayArtifactChestFlow(
    AppArenaContent content,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayLootHub loot,
    LevelPlayRuntime runtime,
    LevelPlayMessageBoxController messageBox,
    Action? onOghmaCharSheet)
{
    private const byte ArtifactMagicRollLevel = 0x14;
    private const byte SpecialMagicAccessorySubKind = 3;

    /// <summary>Attempts to process <paramref name="ent"/> as the active Artifact Quest Map or Artifact Chest.</summary>
    public bool TryOpenArtifactQuestChest(EntMutIdx ent)
    {
        if (sim.Grid.Meta.AreaKind != ArenaAreaKind.Dungeon || !IsChestFlat(ent.FlatIndex))
            return false;

        var flow = CreateArtifactQuestFlow();
        var geo = session.Geography.Location;
        var posX = (ushort)ent.Position.X;
        var posY = (ushort)ent.Position.Y;

        if (!flow.TryMatchQuestChest(
            sim.Grid.Meta.AreaKind,
            posX,
            posY,
            geo.ProvinceIndex,
            (byte)(geo.LocationId & 0xFF),
            out var isPrimaryMapChest))
        {
            return false;
        }

        if (isPrimaryMapChest)
        {
            OpenMapDungeonChest(ent, posX, posY, flow);
            return true;
        }

        if (flow.IsOghmaFinaleActive())
        {
            OpenOghmaFinaleChest(ent, posX, posY, flow);
            return true;
        }

        if (ItemQueryRules.FindFreeSlot(session.Player.Pack.Inventory) >= 0)
        {
            OpenPhysicalArtifactChest(ent, posX, posY, flow);
            return true;
        }

        var fullMessage = content.Catalog.Tables.Domains.WorldDomain.Quests.Assets.InventoryFullMessage;
        messageBox.OpenMessageBox(fullMessage, PlayMessageBoxOptions.FontA(runtime.Core.CursorSave.ActiveClipBottom, null));
        return true;
    }

    private bool IsChestFlat(int flatIndex)
    {
        var inf = sim.Grid.Meta.Inf;

        if (inf == null)
            return false;

        if (inf.ItemFlats.TryGetValue(QuestRules.ArtifactChestItemId, out var lockedFlat) && flatIndex == lockedFlat)
            return true;

        return inf.ItemFlats.TryGetValue(QuestRules.OpenChestItemId, out var openFlat) && flatIndex == openFlat;
    }

    private WorldArtifactQuestFlow CreateArtifactQuestFlow() =>
        new(content, session.Rng, session.Player, session.Quests, new WorldQuestRolls(content, session.Rng, session.Quests, session.State));

    private void ClearChestEntAndTile(EntMutIdx ent, ushort posX, ushort posY)
    {
        QuestMapRules.ClearQuestChestTile(posX, posY, sim.Grid.WallPlane);
        var rawPile = loot.LootRegistry.TryGetRaw(ent.LootBagIndex);

        if (rawPile != null)
        {
            rawPile.IsUnrolledMapPile = false;
            rawPile.IsLockedChest = false;
        }

        loot.LootRegistry.RemovePileEnt(ent.LootBagIndex);
    }

    private void OpenMapDungeonChest(EntMutIdx ent, ushort posX, ushort posY, WorldArtifactQuestFlow flow)
    {
        ClearChestEntAndTile(ent, posX, posY);
        var ctx = BuildArtifactTextContext();
        var body = ExpandAndWrapTemplate(MainQuestCatalog.ArtifactRevealIntroTextId, ctx);

        void FinishMapReveal()
        {
            var binder = new WorldQuestTextBinder(content, session.Rng, session.Quests, session.TextEngine);
            var revealCtx = BuildArtifactTextContext();
            var dungeonName = binder.ExpandQuestText(revealCtx, "%adn");
            flow.CompletePrimaryMapChestReveal(session.ActiveCityData, dungeonName, out var updatedCityData);

            if (updatedCityData != null)
                session.SetActiveCityData(updatedCityData);

            var logCtx = BuildArtifactTextContext();
            var dateHeader = session.TextEngine.FormatOrdinalDate(session.Clock.TotalMinutes, includeYear: true);
            var logBody = session.TextEngine.IsLoaded
                ? session.TextEngine.GetRandomExpandedText(MainQuestCatalog.ArtifactRevealLogTextId, session.Rng, logCtx)
                : string.Empty;

            if (!string.IsNullOrEmpty(logBody))
                QuestRules.AppendQuestLogEntry(session.State.Archive.Logbook, dateHeader, logBody);
        }

        messageBox.OpenMessageBox(body, CreateArtifactMessageOptions(FinishMapReveal));
    }

    private void OpenOghmaFinaleChest(EntMutIdx ent, ushort posX, ushort posY, WorldArtifactQuestFlow flow)
    {
        ClearChestEntAndTile(ent, posX, posY);
        var ctx = BuildArtifactTextContext();
        var body = ExpandAndWrapTemplate(MainQuestCatalog.ArtifactFinaleTextId, ctx);

        void FinishOghmaFinale()
        {
            flow.CompleteOghmaFinaleState();
            runtime.Core.CursorSave.IsLiveLevelUpReturn = true;
            runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
            onOghmaCharSheet?.Invoke();
        }

        runtime.Modal.DissolveFlags.ModalPresentShakenOnDismiss = false;
        messageBox.OpenMessageBox(body, CreateArtifactMessageOptions(FinishOghmaFinale));
    }

    private void OpenPhysicalArtifactChest(EntMutIdx ent, ushort posX, ushort posY, WorldArtifactQuestFlow flow)
    {
        ClearChestEntAndTile(ent, posX, posY);
        var activeStep = session.Quests.ArtifactQuest.Step;
        var ctx = BuildArtifactTextContext();
        var body = ExpandAndWrapTemplate(MainQuestCatalog.ArtifactAwardTextId, ctx);

        void FinishArtifactClaim()
        {
            var artifact = BuildQuestArtifactWithRolls(activeStep);
            flow.CompleteArtifactAward(artifact);
        }

        messageBox.OpenMessageBox(body, CreateArtifactMessageOptions(FinishArtifactClaim));
    }

    private InventoryItem BuildQuestArtifactWithRolls(byte step)
    {
        var gameTables = content.Catalog.Tables;
        var questTables = gameTables.Domains.WorldDomain.Quests;
        var pieces = questTables.Main.ArtifactQuestPieces;
        var rawPiece = step < pieces.Length ? pieces[step] : (byte)0x80;
        var pieceKind = (byte)(rawPiece & 0x7F);
        var tag = (byte)(InventoryItem.SpecialTypeBit | pieceKind);
        var baseType = gameTables.Items.MagicBaseTypes[pieceKind];

        if (tag <= 0x83)
        {
            var roller = new LevelLootEquipmentRoller(content);

            if (roller.TryGenerateLootArmor(tag, baseType, LevelLootRules.NoForcedByte, session.Rng, out var rolledArmor))
                return QuestRules.FinalizeQuestArtifact(pieceKind, rolledArmor, gameTables);
        }
        else if (tag <= 0x88)
        {
            var roller = new LevelLootEquipmentRoller(content);

            if (roller.TryGenerateLootWeapon(tag, baseType, session.Rng, out var rolledWeapon))
                return QuestRules.FinalizeQuestArtifact(pieceKind, rolledWeapon, gameTables);
        }
        else if (tag <= 0x8C)
        {
            var forcedSub = tag == 0x8C ? SpecialMagicAccessorySubKind : baseType;
            var roller = new LevelLootAccessoryRoller(content, session);

            if (roller.TryRollMagicItem(ArtifactMagicRollLevel, forcedSub, session.Rng, out var rolledMagic, out var created)
                && created)
            {
                return QuestRules.FinalizeQuestArtifact(pieceKind, rolledMagic, gameTables);
            }
        }

        return ItemMagicFactory.CreateArtifactByIndex(pieceKind, gameTables);
    }

    private TextExpansionContext BuildArtifactTextContext()
    {
        var ctx = new TextExpansionContext();
        ctx.Npc.SubjectGender = session.Player.Identity.IsFemale ? SubjectGender.Female : SubjectGender.Male;
        ctx.World.CityRulerSeed = session.Geography.Place.LocationNameSeed != 0
            ? session.Geography.Place.LocationNameSeed
            : session.Geography.Location.LocationSeed;
        var binder = new WorldQuestTextBinder(content, session.Rng, session.Quests, session.TextEngine);
        binder.PopulateArtifactQuestTextContext(ctx, session.Clock.TotalMinutes);
        return ctx;
    }

    private string ExpandAndWrapTemplate(ushort textId, TextExpansionContext ctx)
    {
        if (!session.TextEngine.IsLoaded)
            return string.Empty;

        var expanded = session.TextEngine.GetRandomExpandedText(textId, session.Rng, ctx);
        return TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);
    }

    private PlayMessageBoxOptions CreateArtifactMessageOptions(Action onDismiss) =>
        new(
            QuestRules.DefaultQuestTextColor,
            runtime.Core.CursorSave.ActiveClipBottom,
            5,
            onDismiss,
            true,
            PlayMessageFont.Arena,
            null,
            false);
}
