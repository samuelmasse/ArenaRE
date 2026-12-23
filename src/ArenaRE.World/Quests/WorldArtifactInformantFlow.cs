namespace ArenaRE;

/// <summary>Artifact Quest tavern informant negotiation, haggle completion, paid dialog choice, and line selection.</summary>
[World]
public class WorldArtifactInformantFlow(
    AppArenaContent content,
    ArenaRng rng,
    WorldPlayer player,
    WorldQuests quests,
    WorldArtifactQuestFlow artifacts)
{
    private QuestCatalog Tables => content.Catalog.Tables.Domains.WorldDomain.Quests;

    /// <summary>Initiates an Artifact Quest tavern informant interaction with default game flags.</summary>
    public InformantTalkResult BeginInformantTalk(ushort rawTalkerId, uint currentMinutes, byte playerPersonality256) =>
        BeginInformantTalk(rawTalkerId, currentMinutes, playerPersonality256, 0);

    /// <summary>Initiates an Artifact Quest tavern informant interaction.</summary>
    public InformantTalkResult BeginInformantTalk(
        ushort rawTalkerId,
        uint currentMinutes,
        byte playerPersonality256,
        ushort gameFlags)
    {
        var talker = QuestRules.DecodeTalkerId(rawTalkerId);
        ref var art = ref quests.ArtifactQuest;

        if ((gameFlags & QuestRules.GameFlagDisableTalkQuests) != 0
            || art.IsTold
            || !art.IsActive
            || talker != art.InformantTalkerId)
        {
            quests.Runtime.InformantActiveFlag = QuestRules.NoQuestItem;
            return new(InformantTalkOutcome.NotInformant, art.TargetOrPrice, 0, default, null, default, null, null);
        }

        quests.Runtime.InformantActiveFlag = 0;
        var daysLeft = artifacts.RemainingArtifactQuestDays(currentMinutes);

        if (daysLeft <= 0)
        {
            art.Flags = (byte)(art.Flags & ~(ArtifactQuestState.FlagActive | ArtifactQuestState.FlagTold | ArtifactQuestState.FlagMet));
            quests.Runtime.InformantActiveFlag = QuestRules.NoQuestItem;
            return new(InformantTalkOutcome.Expired, art.TargetOrPrice, daysLeft, default, null, default, null, null);
        }

        if (art.IsPriceNamed)
        {
            quests.Runtime.InformantDialogueDaysByte = (byte)(daysLeft & 0xFF);
            return new(InformantTalkOutcome.NeedPaidConfirm, art.TargetOrPrice, daysLeft, default, null, default, null, null);
        }

        var personalityPct = QuestTableRules.Scale256ToPercentSigned(playerPersonality256) ?? 0;
        var mode = art.IsMet ? QuestRules.InformantHaggleModeRepeat : QuestRules.InformantHaggleModeFirst;
        var haggle = new InformantHaggleParams(mode, QuestRules.InformantHaggleQuality, QuestRules.InformantHaggleMood, personalityPct);
        return new(InformantTalkOutcome.NeedHaggle, art.TargetOrPrice, daysLeft, haggle, null, default, null, null);
    }

    /// <summary>Completes an Artifact Quest informant haggle negotiation and reveals the Map Dungeon on acceptance.</summary>
    public InformantTalkResult CompleteInformantHaggle(
        bool accepted,
        ushort finalPrice,
        CityDataTable? cityData,
        string mapDungeonName,
        out CityDataTable? updatedCityData) =>
        CompleteInformantHaggle(accepted, finalPrice, cityData, mapDungeonName, null, out updatedCityData);

    /// <summary>
    /// Completes an Artifact Quest informant haggle negotiation, running <paramref name="beforeReveal"/> before picking
    /// and revealing the Map Dungeon on acceptance.
    /// </summary>
    public InformantTalkResult CompleteInformantHaggle(
        bool accepted,
        ushort finalPrice,
        CityDataTable? cityData,
        string mapDungeonName,
        Action? beforeReveal,
        out CityDataTable? updatedCityData)
    {
        updatedCityData = cityData;
        ref var art = ref quests.ArtifactQuest;

        if (finalPrice > 0)
            art.TargetOrPrice = finalPrice;

        InformantTalkResult result;

        if (accepted)
        {
            art.Flags |= ArtifactQuestState.FlagMet | ArtifactQuestState.FlagTold;
            beforeReveal?.Invoke();
            var reveal = artifacts.InformantRevealDungeon(cityData, mapDungeonName, out updatedCityData);
            var unlock = new QuestDungeonUnlock(
                reveal?.ProvinceIndex ?? art.Primary.Province,
                reveal?.DungeonLocalIndex ?? art.Primary.Local,
                false);
            result = new(
                InformantTalkOutcome.DealAccepted,
                art.TargetOrPrice,
                0,
                default,
                MainQuestCatalog.InformantRevealLogTextId,
                unlock,
                null,
                null);
        }
        else result = new(InformantTalkOutcome.NoDeal, art.TargetOrPrice, 0, default, null, default, null, null);

        art.Flags |= ArtifactQuestState.FlagMet;
        quests.Runtime.InformantActiveFlag = QuestRules.NoQuestItem;
        return result;
    }

    /// <summary>Updates the saved informant fixed-price flag and gold amount from haggle state.</summary>
    public void SyncInformantHagglePrice(bool priceNamed, ushort price)
    {
        ref var art = ref quests.ArtifactQuest;

        if (priceNamed)
        {
            art.Flags |= ArtifactQuestState.FlagPriceNamed;

            if (price > 0)
                art.TargetOrPrice = price;
        }
        else art.Flags = (byte)(art.Flags & ~ArtifactQuestState.FlagPriceNamed);
    }

    /// <summary>Resolves the player's choice inside the fixed-price informant dialog (0 = Yes, 1 = No, 2 = Leave).</summary>
    public InformantTalkResult ResolveInformantPaidChoice(
        int choice,
        uint currentMinutes,
        CityDataTable? cityData,
        string mapDungeonName,
        out CityDataTable? updatedCityData) =>
        ResolveInformantPaidChoice(choice, currentMinutes, cityData, mapDungeonName, null, out updatedCityData);

    /// <summary>
    /// Resolves the player's choice inside the fixed-price informant dialog, running <paramref name="beforeReveal"/>
    /// before revealing the Map Dungeon when payment succeeds.
    /// </summary>
    public InformantTalkResult ResolveInformantPaidChoice(
        int choice,
        uint currentMinutes,
        CityDataTable? cityData,
        string mapDungeonName,
        Action? beforeReveal,
        out CityDataTable? updatedCityData)
    {
        updatedCityData = cityData;
        ref var art = ref quests.ArtifactQuest;
        var daysLeft = artifacts.RemainingArtifactQuestDays(currentMinutes);

        if (daysLeft <= 0)
        {
            art.Flags = (byte)(art.Flags & ~(ArtifactQuestState.FlagActive | ArtifactQuestState.FlagTold));
            art.Flags |= ArtifactQuestState.FlagMet;
            quests.Runtime.InformantActiveFlag = QuestRules.NoQuestItem;
            return new(InformantTalkOutcome.Expired, art.TargetOrPrice, daysLeft, default, null, default, null, null);
        }

        quests.Runtime.InformantDialogueDaysByte = (byte)(daysLeft & 0xFF);
        return choice == 0
            ? ResolveInformantPayment(daysLeft, cityData, mapDungeonName, beforeReveal, out updatedCityData)
            : ResolveInformantDecline(choice, daysLeft);
    }

    /// <summary>Computes the artfact2.dat string index for an informant paid-dialog line using standard RNG.</summary>
    public ushort SelectInformantLineIndex(byte row) => SelectInformantLineIndex(row, true, default);

    /// <summary>Computes the artfact2.dat string index for an informant paid-dialog line.</summary>
    public ushort SelectInformantLineIndex(byte row, bool fixInformantRng, ReadOnlySpan<byte> dialogueFileBytes)
    {
        var lineIndex = (ushort)(quests.ArtifactQuest.Step * 15 + row * 3);

        if (row != 1)
        {
            ushort variant;

            if (!fixInformantRng && dialogueFileBytes.Length >= 0x91FA)
            {
                var seed = BinaryPrimitives.ReadUInt32LittleEndian(dialogueFileBytes.Slice(0x91F6, 4));
                var nextSeed = seed * 0x006D_002Du;
                variant = (ushort)((ushort)(nextSeed >> 16) % 3u);
            }
            else
            {
                variant = (ushort)rng.Range(0, 3);
            }

            lineIndex = (ushort)(lineIndex + variant);
        }

        return lineIndex;
    }

    private InformantTalkResult ResolveInformantPayment(
        short daysLeft,
        CityDataTable? cityData,
        string mapDungeonName,
        Action? beforeReveal,
        out CityDataTable? updatedCityData)
    {
        updatedCityData = cityData;
        ref var art = ref quests.ArtifactQuest;
        var fee = (uint)art.TargetOrPrice;

        if (player.Status.Gold < fee)
        {
            art.Flags |= ArtifactQuestState.FlagMet;
            quests.Runtime.InformantActiveFlag = QuestRules.NoQuestItem;
            return new(
                InformantTalkOutcome.NotEnoughGold,
                art.TargetOrPrice,
                daysLeft,
                default,
                null,
                default,
                Tables.Assets.NotEnoughGoldMessage,
                null);
        }

        player.Status.Gold -= fee;
        art.Flags |= ArtifactQuestState.FlagMet | ArtifactQuestState.FlagTold;
        beforeReveal?.Invoke();
        var reveal = artifacts.InformantRevealDungeon(cityData, mapDungeonName, out updatedCityData);
        quests.Runtime.InformantActiveFlag = QuestRules.NoQuestItem;
        var unlock = new QuestDungeonUnlock(
            reveal?.ProvinceIndex ?? art.Primary.Province,
            reveal?.DungeonLocalIndex ?? art.Primary.Local,
            false);
        return new(
            InformantTalkOutcome.DealAccepted,
            art.TargetOrPrice,
            daysLeft,
            default,
            MainQuestCatalog.InformantRevealLogTextId,
            unlock,
            null,
            1);
    }

    private InformantTalkResult ResolveInformantDecline(int choice, short daysLeft)
    {
        ref var art = ref quests.ArtifactQuest;
        art.Flags |= ArtifactQuestState.FlagMet;
        quests.Runtime.InformantActiveFlag = QuestRules.NoQuestItem;
        return new(InformantTalkOutcome.NoDeal, art.TargetOrPrice, daysLeft, default, null, default, null, choice == 2 ? null : (byte)3);
    }
}
