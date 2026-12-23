namespace ArenaRE;

/// <summary>Pure classic Arena quest constants, deterministic reward/deadline math, and artifact helpers.</summary>
public static class QuestRules
{
    /// <summary>Total number of Staff of Chaos pieces to recover before the Imperial Palace finale.</summary>
    public const int TotalStaffPieces = 8;

    /// <summary>Staff stage sentinel indicating Jagar Tharn has been defeated and the game is won.</summary>
    public const byte GameCompletedStageSentinel = 9;

    /// <summary>Number of Palace radiant quest slots (4) and Tavern errand slots (4).</summary>
    public const int QuestSlotCount = 4;

    /// <summary>Number of failed Palace quest history slots (8).</summary>
    public const int FailedQuestSlotCount = 8;

    /// <summary>Number of active quest face/item slots (9).</summary>
    public const int ActiveFaceSlotCount = 9;

    /// <summary>Unused active face/item slot sentinel.</summary>
    public const byte NoQuestItem = 0xFF;

    /// <summary>Wildcard stage parameter matching any failed quest stage.</summary>
    public const ushort WildcardStage = 0xFFFF;

    /// <summary>Palace quest XP awarded per (level + 1).</summary>
    public const ushort PalaceQuestXpPerLevel = 500;

    /// <summary>Tavern errand XP awarded per (level + 1).</summary>
    public const ushort TavernErrandXpPerLevel = 50;

    /// <summary>CITYDATA location flag marking a dungeon as discovered on the travel map.</summary>
    public const byte CityDataDiscoveredFlag = 0b0000_0010;

    /// <summary>First dungeon index inside <see cref="ProvinceRecord.Locations"/> (32).</summary>
    public const int CityDataDungeonBaseIndex = 32;

    /// <summary>Number of fixed Main Quest dungeons per province (Staff + Clue).</summary>
    public const int FixedDungeonEntryCount = 2;

    /// <summary>Number of random procedural quest/artifact dungeons per province (indices 2..15).</summary>
    public const int RandomDungeonEntryCount = 14;

    /// <summary>BSA intro text ID shown before presenting a Tavern errand offer.</summary>
    public const ushort TavernOfferIntroTextId = 0x0056;

    /// <summary>BSA intro Yes/No text ID shown before presenting a Palace quest offer.</summary>
    public const ushort PalaceOfferIntroTextId = 0x000E;

    /// <summary>Default quest text color.</summary>
    public const byte DefaultQuestTextColor = 0x60;

    /// <summary>Alternate quest text color when the wide/alt quest text flag is set.</summary>
    public const byte AltQuestTextColor = 0xEE;

    /// <summary>Notice popup screen X coordinate.</summary>
    public const ushort NoticeTextX = 0x0023;

    /// <summary>Notice popup screen Y coordinate.</summary>
    public const ushort NoticeTextY = 0x0091;

    /// <summary>Notice popup VGA text color.</summary>
    public const byte NoticeTextColor = 0xC0;

    internal const ushort TextPalaceOfferBase = 0x0005;
    internal const ushort TextEscortWarning = 0x0019;
    internal const ushort TextEscortFailed = 0x001A;
    internal const ushort TextFetchFailed = 0x001B;
    internal const ushort TextRescueFailed = 0x001D;
    internal const ushort TextFindRoundTripFailed = 0x001E;
    internal const ushort TextStage1ReturnQuest = 0x002E;
    internal const ushort TextAcceptQuest = 0x056D;
    internal const ushort TextAcceptDungeon = 0x056C;
    internal const ushort TextPalaceQueueEmpty = 0x000D;
    internal const ushort TextPalaceRefused = 0x000F;
    internal const ushort TextPalaceScoldBase = 0x0010;
    /// <summary>Base TEMPLATE.DAT text ID for Tavern errand offers (stage offset added).</summary>
    public const ushort TextErrandOfferBase = 0x0057;
    internal const ushort TextStage1ReturnErrand = 0x005D;
    internal const ushort TextAcceptErrand = 0x056F;
    internal const ushort TextNonPalaceRefused = 0x005B;
    internal const ushort TextQuestLogBase = 0x0027;
    internal const ushort TextErrandLogDelta = 0x04D6;
    internal const ushort TextDailyStageBase = 0x04FA;
    internal const ushort TextAmbushBase = 0x0506;
    internal const ushort TextMainQuestWrongProvince = 0x0519;
    internal const ushort TextMainQuestWrongTown = 0x051A;
    internal const ushort TextMainQuestRightTownBase = 0x051B;
    internal const ushort TextDailyRestExpire = 0x0595;
    internal const byte AmbushNewQuestCountdown = 0x0A;
    internal const ushort AmbushCountdownMin = 10;
    internal const ushort AmbushCountdownMaxExcl = 30;
    internal const byte DailyPayFlagThreshold = 0x1E;
    internal const byte QuestItemIdBase = 0x18;
    internal const ushort QuestItemIdRange = 0x12;
    internal const ushort QuestStepRollMaxTries = 50;
    internal const byte InformantHaggleQuality = 0x1E;
    internal const byte InformantHaggleMood = 0x28;
    internal const byte InformantHaggleModeFirst = 5;
    internal const byte InformantHaggleModeRepeat = 6;
    internal const byte EmperorVisionTextColor = 0x39;
    internal const byte OpeningDreamColor = 0x33;
    internal const byte StaffDreamColor = 0x2F;
    internal const byte KeySlotEmpty = 0xC5;
    internal const ushort GameFlagAltQuestText = 0b0000_0000_0010_0000;
    /// <summary>Game-flag bit suppressing shop talk quest offers, turn-ins, and dungeon quest flat placement.</summary>
    public const ushort GameFlagDisableTalkQuests = 0b0100_0000_0000_0000;
    /// <summary>Pending-flag bit indicating a Palace quest flat was placed on the current dungeon floor.</summary>
    public const ushort PendingFlagQuestFlatPlaced = 0b0000_0100_0000_0000;
    /// <summary>Map flat item ID for a locked or artifact quest chest.</summary>
    public const int ArtifactChestItemId = 7;
    /// <summary>Map flat item ID for an open chest.</summary>
    public const int OpenChestItemId = 8;
    /// <summary>Bonus attribute points awarded by the Oghma Infinium artifact.</summary>
    public const int OghmaBonusAttributePoints = 50;
    internal const byte QuestWideWrapWidth = 0x32;
    internal const int QuestPersonFlatBaseIndex = 0x0B;

    /// <summary>Decodes raw talker ID word by halving the low byte.</summary>
    public static ushort DecodeTalkerId(ushort rawTalkerId) =>
        (ushort)((rawTalkerId & 0xFF00) | ((rawTalkerId & 0x00FF) >> 1));

    /// <summary>Computes today's noon timestamp, returning null on 16-bit day overflow.</summary>
    public static uint? ComputeQuestStartNoon(uint currentMinutes)
    {
        var days = currentMinutes / MainQuestCatalog.MinutesPerDay;
        return days > ushort.MaxValue
            ? null
            : days * MainQuestCatalog.MinutesPerDay + MainQuestCatalog.NoonMinuteOffset;
    }

    /// <summary>Computes Palace Guard quest (Stage 6) reward gold and stores it in <paramref name="rec"/>.</summary>
    public static uint ComputeGuardQuestReward(ref PalaceQuestRecord rec, byte playerLevel)
    {
        var sizeTier = QuestTableRules.PlaceSizeTier(rec.Endpoints.GiverLocationId) ?? 0;
        var baseGold = (ushort)((byte)sizeTier * 25u + 50u);
        var reward = (baseGold * ((uint)playerLevel + 1u)) << 1;
        rec.Endpoints.RewardGold = reward;
        return reward;
    }

    /// <summary>Computes Palace Fetch quest (Stage 4) reward gold and stores it in <paramref name="rec"/>.</summary>
    public static uint ComputeFetchQuestReward(ref PalaceQuestRecord rec, byte playerLevel)
    {
        var sizeTier = QuestTableRules.PlaceSizeTier(rec.Endpoints.GiverLocationId) ?? 0;
        var reward = (uint)(byte)(sizeTier + 3) * 10u * (byte)(playerLevel + 1);
        rec.Endpoints.RewardGold = reward;
        return reward;
    }

    /// <summary>Computes Palace Escort/Rescue daily reward gold and stores it in <paramref name="rec"/>.</summary>
    public static uint? ComputeQuestDailyReward(ref PalaceQuestRecord rec, byte playerLevel)
    {
        var daysRem = QuestTableRules.MinutesToDays(rec.Header.DeadlineMinutes - rec.Header.StartMinutes);

        if (!daysRem.HasValue)
            return null;

        var reward = (uint)daysRem.Value.Days * rec.PayPerDay * (ushort)(playerLevel + 1);
        rec.Endpoints.RewardGold = reward;
        return reward;
    }

    /// <summary>Sets a Palace quest deadline from travel days and player level.</summary>
    public static void SetPalaceQuestDeadline(
        ref PalaceQuestRecord rec,
        bool roundTrip,
        Vec2i currentWorldPos,
        byte playerLevel,
        int playerClassIndex,
        CityDataTable? cityData)
    {
        var days = QuestMapRules.TravelDaysToPlace(
            cityData,
            currentWorldPos,
            rec.Endpoints.TargetLocationId,
            playerClassIndex,
            playerLevel);

        if (roundTrip)
            days = (ushort)(days + days);

        var totalDays = (ushort)(days + playerLevel + 1);
        rec.Header.DeadlineMinutes = rec.Header.StartMinutes + QuestTableRules.DaysToMinutes(totalDays);
    }

    /// <summary>Sets a Tavern errand's 1-day deadline.</summary>
    public static uint SetErrandDeadline(ref TavernErrandRecord rec)
    {
        var deadline = rec.Header.StartMinutes + MainQuestCatalog.MinutesPerDay;
        rec.Header.DeadlineMinutes = deadline;
        return deadline;
    }

    /// <summary>Builds the ordered victory speech and epilogue plan from <paramref name="tables"/>.</summary>
    public static EndgameSequencePlan BuildEndgameSequencePlan(QuestCatalog tables)
    {
        EndgameSequenceStep[] steps =
        [
            new(MainQuestCatalog.EndgameSpeech1TextId, 0x64, false),
            new(MainQuestCatalog.EndgameSpeech2TextId, 0x99, true),
            new(MainQuestCatalog.EndgameSpeech3TextId, 0x99, true),
        ];
        return new(
            steps,
            tables.Assets.Endgame.EndgameHouseAsset,
            MainQuestCatalog.EndgameHouseTextId,
            MainQuestCatalog.EndgameTextColor,
            MainQuestCatalog.EndgameStartY,
            MainQuestCatalog.EndgameLineStepY);
    }

    /// <summary>Builds the legendary <see cref="InventoryItem"/> for artifact quest <paramref name="step"/>.</summary>
    public static InventoryItem BuildQuestArtifact(ushort step, ExeGameTables gameTables, QuestCatalog tables)
    {
        var rawPiece = step < tables.Main.ArtifactQuestPieces.Length ? tables.Main.ArtifactQuestPieces[step] : (byte)0x80;
        return ItemMagicFactory.CreateArtifactByIndex((byte)(rawPiece & 0x7F), gameTables);
    }

    /// <summary>Applies legendary artifact overrides onto a freshly rolled base item for <paramref name="pieceKind"/>.</summary>
    public static InventoryItem FinalizeQuestArtifact(byte pieceKind, InventoryItem rolledBase, ExeGameTables gameTables)
    {
        var idx = (byte)(pieceKind & 0x0F);
        var items = gameTables.Items;
        var tag = (byte)(InventoryItem.SpecialTypeBit | idx);
        var item = rolledBase;

        if (tag <= 0x88)
            item.Enchant.Material = items.ArtifactMaterials[idx];
        else if (tag <= 0x8C)
        {
            item.DosFlags = (byte)(item.DosFlags & 0b1100_1111);
            item.Enchant.Material = InventoryItem.EnchantNone;

            if (idx is >= 0x0A and <= 0x0C)
            {
                item.DosFlags = (byte)(item.DosFlags | (InventoryItem.AccessoryKindArmor << InventoryItem.FlagKindShift));
                item.Metrics.RatingOrMinDmg = items.ArtifactAccessoryRatings[idx - 0x0A];
            }
        }

        item.DosFlags |= InventoryItem.FlagEnchanted;
        item.Enchant.TargetAttr = InventoryItem.EnchantAttrNone;
        item.Enchant.Payload = items.ArtifactBonusTable[idx];
        item.RawType = tag;
        item.Value = InventoryItem.ArtifactGoldValue;

        if (idx != 0x0D)
        {
            item.Durability.Condition = InventoryItem.ArtifactDefaultCondition;
            item.Durability.MaxCondition = InventoryItem.ArtifactDefaultCondition;
        }

        return item;
    }

    /// <summary>Checks whether <paramref name="classDef"/> can equip or use artifact <paramref name="pieceWord"/>.</summary>
    public static bool CanClassUseQuestPiece(ushort pieceWord, ClassDef classDef, ExeGameTables gameTables)
    {
        if (pieceWord >= 0x0089)
            return true;

        var pieceLow = (byte)(pieceWord & 0xFF);
        var scratch = ItemMagicFactory.CreateArtifactByIndex((byte)(pieceLow & 0x7F), gameTables);
        var category = pieceLow <= 0x83 ? (byte)0 : pieceLow <= 0x88 ? (byte)1 : (byte)2;
        scratch.DosFlags = (byte)((scratch.DosFlags & 0b1111_0011) | (category << 2));
        scratch.Durability.Condition = 1;
        return ItemQueryRules.CanClassEquip(scratch, classDef, out _);
    }

    /// <summary>Computes classic display parameters for a quest dialogue text box with default wrap width.</summary>
    public static QuestTextDisplaySpec ResolveQuestTextDisplay(ushort textId, ushort gameFlags) =>
        ResolveQuestTextDisplay(textId, gameFlags, 0);

    /// <summary>Computes classic display parameters for a quest dialogue text box.</summary>
    public static QuestTextDisplaySpec ResolveQuestTextDisplay(ushort textId, ushort gameFlags, byte wrapWidth)
    {
        var alt = (gameFlags & GameFlagAltQuestText) != 0;
        return new(textId, wrapWidth, alt ? AltQuestTextColor : DefaultQuestTextColor, alt);
    }

    /// <summary>Computes classic display parameters for a quest Yes/No prompt box.</summary>
    public static QuestTextDisplaySpec ResolveQuestPromptDisplay(ushort textId, ushort gameFlags)
    {
        var wide = (gameFlags & GameFlagAltQuestText) != 0;
        return new(textId, wide ? QuestWideWrapWidth : (byte)0, DefaultQuestTextColor, wide);
    }

    /// <summary>Appends a classic 60-column wrapped quest log entry to <paramref name="logbook"/>.</summary>
    public static void AppendQuestLogEntry(LogbookDocument logbook, string dateHeader, string entryBody)
    {
        var clean = TextFormattingRules.CollapseTextSpaces(TextFormattingRules.ReplaceNewlinesWithSpaces(entryBody ?? string.Empty));
        var wrapped = TextFormattingRules.WrapDosText(clean, TextFormattingRules.DefaultWrapWidth);
        logbook.AddEntry(dateHeader, wrapped);
    }

    /// <summary>Checks whether the player can enter an equipment store while enemies or guards are nearby.</summary>
    public static bool CanEnterEquipmentStore(bool enemiesNear, byte guardDelayFrames) =>
        !enemiesNear && guardDelayFrames == 0;
}
