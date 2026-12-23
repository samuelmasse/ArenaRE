namespace ArenaRE;

/// <summary>Artifact Quest rumor offers, step rolls, Map/Artifact dungeon reveals, awarding, and quest chest looting.</summary>
[World]
public class WorldArtifactQuestFlow(
    AppArenaContent content,
    ArenaRng rng,
    WorldPlayer player,
    WorldQuests quests,
    WorldQuestRolls rolls)
{
    private const int CityDataMaxNameLength = 19;

    private ExeGameTables GameTables => content.Catalog.Tables;
    private QuestCatalog Tables => content.Catalog.Tables.Domains.WorldDomain.Quests;

    /// <summary>Returns whether the player already carries any legendary artifact (enforcing the max-1-artifact rule).</summary>
    public bool HasHeldQuestPiece()
    {
        var inv = player.Pack.Inventory;

        for (var i = 0; i < inv.Length; i++)
        {
            if (inv[i].IsOccupied && (inv[i].RawType & 0x80) != 0)
                return true;
        }

        return false;
    }

    /// <summary>Returns whether the currently rolled artifact quest step belongs to <paramref name="currentProvince"/>.</summary>
    public bool IsArtifactStepInCurrentProvince(int currentProvince)
    {
        var provinces = Tables.Main.ArtifactQuestProvinces;
        var step = quests.ArtifactQuest.Step;

        if (step >= provinces.Length)
            return false;

        var stepProvince = provinces[step];
        return stepProvince == currentProvince;
    }

    /// <summary>Rolls an uncompleted, class-usable artifact quest step (0..15).</summary>
    public bool RollArtifactQuestStep(ClassDef classDef)
    {
        var pieces = Tables.Main.ArtifactQuestPieces;
        var gameTables = GameTables;
        ref var art = ref quests.ArtifactQuest;
        ushort tries = QuestRules.QuestStepRollMaxTries;

        while (true)
        {
            var step = (ushort)rng.Range(0, MainQuestCatalog.ArtifactStepCount);

            if (((art.DoneMask >> step) & 1) != 0)
            {
                tries--;

                if (tries > 0)
                    continue;

                art.DoneMask = 0;
                tries = 1;
                continue;
            }

            if (QuestRules.CanClassUseQuestPiece(pieces[step], classDef, gameTables))
            {
                art.Step = (byte)step;
                art.DoneMask |= (ushort)(1 << step);
                return true;
            }

            tries--;

            if (tries == 0)
                return false;
        }
    }

    /// <summary>Computes signed remaining days on the artifact informant timer.</summary>
    public short RemainingArtifactQuestDays(uint currentMinutes)
    {
        ref readonly var art = ref quests.ArtifactQuest;
        var elapsedMinutes = currentMinutes - art.Timing.StartTime;
        var elapsedDays = elapsedMinutes / MainQuestCatalog.MinutesPerDay;
        return (short)(ushort)(art.Timing.WaitDays - (ushort)(elapsedDays & 0xFFFFu));
    }

    /// <summary>Attempts to start a new Artifact Quest rumor in a tavern of the current city.</summary>
    public bool TryOfferArtifactQuest(
        int currentProvince,
        uint currentMinutes,
        ReadOnlySpan<uint> cityTavernRecords,
        ClassDef classDef)
    {
        if (HasHeldQuestPiece())
            return false;

        ref var art = ref quests.ArtifactQuest;

        if (art.IsTold)
            return false;

        art.Flags = (byte)(art.Flags & ~(ArtifactQuestState.FlagMet | ArtifactQuestState.FlagPriceNamed));

        if (!RollArtifactQuestStep(classDef) || IsArtifactStepInCurrentProvince(currentProvince) || cityTavernRecords.Length == 0)
            return false;

        art.TavernSeed = cityTavernRecords[rng.Range(0, cityTavernRecords.Length)];
        var primaryProvince = Tables.Main.ArtifactQuestProvinces[art.Step];
        var secondaryProvince = RollSecondaryProvince(primaryProvince);

        if (secondaryProvince == primaryProvince)
            return false;

        art.Primary.Province = primaryProvince;
        art.Second = new() { Local = ArtifactQuestState.UnsetByte, Province = secondaryProvince };
        art.Flags |= ArtifactQuestState.FlagActive;
        art.TargetOrPrice = (ushort)(art.Step * 0x001E + 0x01F4);
        art.Timing = new() { StartTime = currentMinutes, WaitDays = (byte)rng.Range(2, 8) };
        return true;
    }

    /// <summary>Picks and reveals an unused random Map Dungeon in the primary artifact province.</summary>
    public DungeonRevealResult? InformantRevealDungeon(
        CityDataTable? cityData,
        string mapDungeonName,
        out CityDataTable? updatedCityData)
    {
        updatedCityData = cityData;
        ref var art = ref quests.ArtifactQuest;
        art.Flags |= ArtifactQuestState.FlagTold;

        if (cityData == null)
            return null;

        var province = (int)art.Primary.Province;
        var storedName = TruncateCityDataName(mapDungeonName);
        var picked = rolls.PickAndRevealDungeonEntry(cityData, province, 1, 0, storedName);
        art.Primary.Local = (byte)picked.DungeonLocalIndex;
        var saved = rolls.PickAndRevealDungeonEntry(
            picked.UpdatedCityData,
            province,
            4,
            picked.DungeonLocalIndex,
            storedName);
        updatedCityData = saved.UpdatedCityData;
        return saved;
    }

    /// <summary>Reveals the Artifact Dungeon in the secondary province when opening the Map Dungeon chest.</summary>
    public DungeonRevealResult? RevealNextArtifactDungeon(
        CityDataTable? cityData,
        string artifactDungeonName,
        out CityDataTable? updatedCityData)
    {
        updatedCityData = cityData;

        if (cityData == null)
            return null;

        ref var art = ref quests.ArtifactQuest;
        var secondProvince = (int)art.Second.Province;
        var storedName = TruncateCityDataName(artifactDungeonName);
        var picked = rolls.PickAndRevealDungeonEntry(cityData, secondProvince, 1, 0, storedName);
        art.Second.Local = (byte)picked.DungeonLocalIndex;
        var saved = rolls.PickAndRevealDungeonEntry(
            picked.UpdatedCityData,
            secondProvince,
            4,
            picked.DungeonLocalIndex,
            storedName);
        updatedCityData = saved.UpdatedCityData;
        return saved;
    }

    /// <summary>Awards the current artifact quest item and resets artifact state while keeping DoneMask.</summary>
    public InventoryItem? AwardArtifactQuestPiece()
    {
        var tables = Tables;
        ref var art = ref quests.ArtifactQuest;

        if (IsOghmaFinaleActive())
            return null;

        var artifact = QuestRules.BuildQuestArtifact(art.Step, GameTables, tables);
        return CompleteArtifactAward(artifact);
    }

    /// <summary>Returns whether the active artifact quest targets the Oghma Infinium finale.</summary>
    public bool IsOghmaFinaleActive()
    {
        var finaleStep = (byte)(QuestTableRules.FindQuestStepForPiece(MainQuestCatalog.OghmaInfiniumPieceByte, Tables) & 0xFF);
        return quests.ArtifactQuest.Step == finaleStep;
    }

    /// <summary>Checks whether a dungeon chest at (<paramref name="chestPosX"/>, <paramref name="chestPosY"/>) is active.</summary>
    public bool TryMatchQuestChest(
        ArenaAreaKind areaKind,
        ushort chestPosX,
        ushort chestPosY,
        int currentProvince,
        byte currentLocalLocationId,
        out bool isPrimaryMapChest)
    {
        isPrimaryMapChest = false;

        if (areaKind != ArenaAreaKind.Dungeon)
            return false;

        ref readonly var art = ref quests.ArtifactQuest;

        if (QuestTableRules.RecordSquare(chestPosX, chestPosY) != art.TargetOrPrice)
            return false;

        var curLocal = (byte)(currentLocalLocationId & 0x1F);

        if (currentProvince == art.Primary.Province && curLocal == art.Primary.Local)
        {
            isPrimaryMapChest = true;
            return true;
        }

        return currentProvince == art.Second.Province && curLocal == art.Second.Local;
    }

    /// <summary>Completes revealing the Artifact Dungeon after the Map Chest message is dismissed.</summary>
    public DungeonRevealResult? CompletePrimaryMapChestReveal(
        CityDataTable? cityData,
        string artifactDungeonName,
        out CityDataTable? updatedCityData)
    {
        var reveal = RevealNextArtifactDungeon(cityData, artifactDungeonName, out updatedCityData);
        quests.ArtifactQuest.Primary.Province = ArtifactQuestState.UnsetByte;
        return reveal;
    }

    /// <summary>Clears active artifact quest tracking after the Oghma Infinium finale chest is opened.</summary>
    public void CompleteOghmaFinaleState()
    {
        ref var art = ref quests.ArtifactQuest;
        art.Second.Province = ArtifactQuestState.UnsetByte;
        art.Flags = (byte)(art.Flags & ~ArtifactQuestState.FlagTold);
        art.Step = 0;
    }

    /// <summary>Adds <paramref name="artifact"/> to player inventory, sorts the pack, and resets artifact quest state.</summary>
    public InventoryItem CompleteArtifactAward(InventoryItem artifact)
    {
        var freeSlot = ItemQueryRules.FindFreeSlot(player.Pack.Inventory);

        if (freeSlot >= 0)
        {
            player.Pack.Inventory[freeSlot] = artifact;
            player.Pack.SortInventory();
        }

        ref var art = ref quests.ArtifactQuest;
        var savedDone = art.DoneMask;
        art = new()
        {
            DoneMask = savedDone,
            Primary = new() { Local = ArtifactQuestState.UnsetByte, Province = ArtifactQuestState.UnsetByte },
            Second = new() { Local = ArtifactQuestState.UnsetByte, Province = ArtifactQuestState.UnsetByte },
        };
        return artifact;
    }

    /// <summary>Handles interacting with a chest inside a procedural dungeon against the active Artifact Quest.</summary>
    public QuestChestResult OpenQuestChest(
        ArenaAreaKind areaKind,
        ushort chestPosX,
        ushort chestPosY,
        int currentProvince,
        byte currentLocalLocationId,
        CityDataTable? cityData,
        string artifactDungeonName,
        Span<ushort> wallPlane,
        out CityDataTable? updatedCityData)
    {
        updatedCityData = cityData;

        if (!TryMatchQuestChest(areaKind, chestPosX, chestPosY, currentProvince, currentLocalLocationId, out var isPrimary))
            return new(QuestChestOutcome.NotQuestChest, null, null, null, null, null, false, null);

        if (isPrimary)
            return OpenPrimaryMapChest(chestPosX, chestPosY, cityData, artifactDungeonName, wallPlane, out updatedCityData);

        return OpenSecondaryArtifactChest(chestPosX, chestPosY, wallPlane);
    }

    private QuestChestResult OpenPrimaryMapChest(
        ushort chestPosX,
        ushort chestPosY,
        CityDataTable? cityData,
        string artifactDungeonName,
        Span<ushort> wallPlane,
        out CityDataTable? updatedCityData)
    {
        QuestMapRules.ClearQuestChestTile(chestPosX, chestPosY, wallPlane);
        var reveal = CompletePrimaryMapChestReveal(cityData, artifactDungeonName, out updatedCityData);
        ref readonly var art = ref quests.ArtifactQuest;
        return new(
            QuestChestOutcome.RevealedArtifactDungeon,
            MainQuestCatalog.ArtifactRevealIntroTextId,
            MainQuestCatalog.ArtifactRevealLogTextId,
            reveal?.ProvinceIndex ?? art.Second.Province,
            reveal?.DungeonLocalIndex ?? art.Second.Local,
            null,
            false,
            null);
    }

    private QuestChestResult OpenSecondaryArtifactChest(ushort chestPosX, ushort chestPosY, Span<ushort> wallPlane)
    {
        if (IsOghmaFinaleActive())
        {
            QuestMapRules.ClearQuestChestTile(chestPosX, chestPosY, wallPlane);
            CompleteOghmaFinaleState();
            return new(QuestChestOutcome.TriggeredOghmaFinale, MainQuestCatalog.ArtifactFinaleTextId, null, null, null, null, true, null);
        }

        if (ItemQueryRules.FindFreeSlot(player.Pack.Inventory) >= 0)
        {
            QuestMapRules.ClearQuestChestTile(chestPosX, chestPosY, wallPlane);
            var awarded = AwardArtifactQuestPiece();
            return new(QuestChestOutcome.AwardedArtifact, MainQuestCatalog.ArtifactAwardTextId, null, null, null, awarded, false, null);
        }

        return new(QuestChestOutcome.InventoryFull, null, null, null, null, null, false, Tables.Assets.InventoryFullMessage);
    }

    private byte RollSecondaryProvince(byte primaryProvince)
    {
        for (var guard = 0; guard < 1024; guard++)
        {
            var candidate = (byte)rng.Range(0, 8);

            if (candidate != primaryProvince)
                return candidate;
        }

        return primaryProvince;
    }

    private static string TruncateCityDataName(string name) =>
        name.Length > CityDataMaxNameLength ? name[..CityDataMaxNameLength] : name;
}
