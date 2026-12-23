namespace ArenaRE;

/// <summary>RNG-driven quest dungeon picks, reward rolls, ambush rows, and active NPC face selection.</summary>
[World]
public class WorldQuestRolls(AppArenaContent content, ArenaRng rng, WorldQuests quests, WorldSessionState state)
{
    private const byte DailyPayFlagThreshold = 0x1E;

    private QuestCatalog Tables => content.Catalog.Tables.Domains.WorldDomain.Quests;

    /// <summary>Picks and/or marks a province dungeon discovered inside <paramref name="cityData"/> (modes 1..4).</summary>
    public DungeonRevealResult PickAndRevealDungeonEntry(
        CityDataTable cityData,
        int provinceIndex,
        int mode,
        int dungeonIndex,
        string? customName)
    {
        state.Flags.CharSheetPointsOffered = false;
        var provIdx = Math.Clamp(provinceIndex, 0, cityData.Provinces.Count - 1);

        if (mode == 2)
            return QuestMapRules.RevealDungeonEntry(cityData, provIdx, 0, true, customName);
        if (mode == 3)
            return QuestMapRules.RevealDungeonEntry(cityData, provIdx, 1, true, customName);
        if (mode == 4)
            return QuestMapRules.RevealDungeonEntry(cityData, provIdx, dungeonIndex, true, customName);

        var pickedLocal = RollRandomUnusedDungeonIndex(cityData.Provinces[provIdx]);
        return QuestMapRules.RevealDungeonEntry(cityData, provIdx, pickedLocal, false, customName);
    }

    /// <summary>Computes procedural dungeon floor count (4 for active Artifact dungeons, else 1..2).</summary>
    public ushort RollDungeonLevelCount(int provinceIndex, byte locationId)
    {
        var rolled = (ushort)rng.Range(1, 3);
        var local = (byte)(locationId & 0x1F);
        ref readonly var art = ref quests.ArtifactQuest;

        if (provinceIndex == art.Primary.Province && local == art.Primary.Local)
            return 4;

        if (provinceIndex == art.Second.Province && local == art.Second.Local)
            return 4;

        return rolled;
    }

    /// <summary>Rolls a settlement ID inside <paramref name="currentProvince"/> distinct from the current one.</summary>
    public byte? RollOtherProvincePlace(int currentProvince, byte currentLocationId)
    {
        var provinceBase = (ushort)((currentProvince & 0x07) << 5);

        for (var guard = 0; guard < 1024; guard++)
        {
            var candidate = (byte)(((ushort)rng.Range(0, 32) + provinceBase) & 0xFF);

            if (candidate != currentLocationId)
                return candidate;
        }

        return null;
    }

    /// <summary>Rolls Palace Find quest (Stages 0 and 1) reward gold.</summary>
    public uint RollFindQuestReward(ref PalaceQuestRecord rec, byte playerLevel, int settlementKind)
    {
        var amount = rec.Header.SubValue;
        var lo = (ushort)((byte)(amount + 1) * 100);
        var span = (ushort)((byte)(amount + 2) * 25);
        var rolled = (ushort)rng.Range(lo, (ushort)(span + lo + 1));
        var scaledBase = (ushort)(rolled * (ushort)(playerLevel + 1));
        var kindScale = settlementKind == 0 ? 0x0140u : settlementKind == 1 ? 0x00E6u : 0x00C0u;
        var reward = (uint)(ushort)((scaledBase * kindScale) >> 8);
        rec.Endpoints.RewardGold = reward;
        return reward;
    }

    /// <summary>Rolls Escort/Rescue daily pay rate and pay-rank byte.</summary>
    public QuestDailyPayResult? RollQuestDailyPay(ref PalaceQuestRecord rec, byte playerLevel)
    {
        var t = Tables;
        var flag = (ushort)(rng.Next() % 100) >= DailyPayFlagThreshold ? (byte)1 : (byte)0;
        rec.PersonSex = flag;
        var row = FindPayLevelRow(t.Rolls.QuestPayLevels, playerLevel);

        if (row < 0)
            return null;

        var payIdx = row * 3 + rng.Range(0, 3);
        var pay = payIdx < t.Rolls.QuestPayPerDay.Length ? t.Rolls.QuestPayPerDay[payIdx] : (byte)1;
        rec.PayPerDay = pay;

        var doubled = (ushort)((byte)payIdx * 2);
        var rankByte = (byte)((byte)(doubled & 0xFF) + flag);
        var amountWord = (ushort)((doubled & 0xFF00) | rankByte);
        rec.Header.SubValue = amountWord;
        rec.RelationIndex = rankByte;
        return new(pay, flag, rankByte, amountWord);
    }

    /// <summary>Picks Palace quest ambush encounter row and stores it on <paramref name="rec"/>.</summary>
    public ushort RollQuestAmbushRow(ref PalaceQuestRecord rec)
    {
        var t = Tables;
        var size = (ushort)rec.Detail.TargetKind;
        var step = QuestTableRules.RollQuestOddsStep(rng, size, t);
        var idx = size * 3 + step;
        var row = idx < t.Misc.AmbushRowTable.Length ? t.Misc.AmbushRowTable[idx] : (byte)0;
        rec.Endpoints.PlaceKind = row;
        return row;
    }

    /// <summary>Picks Palace Guard quest monster rank using level thresholds and seed-parity tiebreaks.</summary>
    public byte? PickGuardQuestRank(ref PalaceQuestRecord rec, byte playerLevel)
    {
        var clampedLevel = (sbyte)(byte)(playerLevel + 1);

        if (clampedLevel >= 0x14)
            clampedLevel = 0x13;

        var table = Tables.Rolls.QuestRankTable;
        var pairIdx = -1;

        for (var i = 0; i + 1 < table.Length; i += 2)
        {
            var threshold = (sbyte)table[i];

            if (clampedLevel <= threshold)
            {
                pairIdx = i;

                if (clampedLevel == threshold && (BitOperations.PopCount((byte)(rng.Seed & 0xFFu)) & 1) != 0 && pairIdx + 3 < table.Length)
                    pairIdx += 2;

                break;
            }
        }

        if (pairIdx < 0 || pairIdx + 1 >= table.Length)
            return null;

        var rankVal = table[pairIdx + 1];
        rec.Detail.MonsterType = rankVal;
        return rankVal;
    }

    /// <summary>Rolls a Fetch/Rescue item kind byte from the odd entries of the quest rank table.</summary>
    public byte RollQuestItemKind(ref PalaceQuestRecord rec)
    {
        var table = Tables.Rolls.QuestRankTable;
        var offset = rng.Range(0, 14) * 2 + 1;
        var itemKind = offset < table.Length ? table[offset] : (byte)0;
        rec.Detail.MonsterType = itemKind;
        return itemKind;
    }

    /// <summary>Initializes Person/Dungeon goal metadata on <paramref name="rec"/>.</summary>
    public ushort InitQuestPersonGoal(ref PalaceQuestRecord rec)
    {
        rec.Header.GoalKind = QuestGoalKind.Person;
        rec.Detail.AreaSubType = (byte)(rng.Range(0, 8) & 0xFF);
        var variant = (rng.Seed & 2u) == 0 ? (ushort)1 : (ushort)0;
        rec.Detail.PersonVariant = variant;
        return variant;
    }

    /// <summary>Picks a weighted Palace quest size index (0..7) and stores it on <paramref name="rec"/>.</summary>
    public bool PickQuestSize(ref PalaceQuestRecord rec)
    {
        var picked = QuestTableRules.PickWeightedTableIndex(rng, Tables.Rolls.QuestSizesTable);

        if (!picked.HasValue)
            return false;

        rec.Detail.TargetKind = (byte)(picked.Value & 0xFF);
        return true;
    }

    /// <summary>Rolls a Tavern errand NPC name seed.</summary>
    public uint RollErrandNameSeed(ref TavernErrandRecord rec)
    {
        var femaleBit = (ushort)(rng.Next() % 100) <= 0x28 ? 1u : 0u;
        var nameSeed = (rng.Seed << 2) | femaleBit;
        rec.Header.QuestSeed = nameSeed;
        return nameSeed;
    }

    /// <summary>Rolls a Tavern errand gold reward.</summary>
    public uint RollErrandReward(ref TavernErrandRecord rec, byte playerLevel)
    {
        var reward = (uint)rng.Range(0x0F, 0x15) * (byte)(playerLevel + 1);
        rec.Endpoints.RewardGold = reward;
        return reward;
    }

    /// <summary>Rolls a Tavern Stage 3 escort size and sex flag.</summary>
    public ushort RollErrandEscortSize(ref TavernErrandRecord rec)
    {
        var flag = (ushort)(rng.Next() % 100) <= 0x46 ? (byte)1 : (byte)0;
        rec.PersonSex = flag;
        var baseRoll = (ushort)rng.Range(0, 12);
        var value = (ushort)(baseRoll + baseRoll + flag);
        rec.Header.SubValue = value;
        rec.RelationIndex = (byte)(value & 0xFF);
        rec.EscortPay = 0;
        return value;
    }

    /// <summary>Rolls an unused active NPC face ID and finds the first free active face slot.</summary>
    public (byte FaceId, int FreeSlot)? RollNpcFace(ushort raceBase)
    {
        var faceBase = (ushort)(raceBase * 10);
        var faces = quests.Slots.ActiveFaces;

        for (var guard = 0; guard < 256; guard++)
        {
            var candidate = (byte)((ushort)rng.Range(0, 10) + faceBase);

            if (IsFaceTaken(faces, candidate))
                continue;

            return (candidate, FindFreeFaceSlot(faces));
        }

        return null;
    }

    private int RollRandomUnusedDungeonIndex(ProvinceRecord province)
    {
        var anyUnused = false;

        for (var r = 0; r < QuestRules.RandomDungeonEntryCount; r++)
        {
            var abs = QuestRules.CityDataDungeonBaseIndex + QuestRules.FixedDungeonEntryCount + r;

            if (abs < province.Locations.Count && (province.Locations[abs].Flags & QuestRules.CityDataDiscoveredFlag) == 0)
            {
                anyUnused = true;
                break;
            }
        }

        for (var guard = 0; guard < 256; guard++)
        {
            var candLocal = QuestRules.FixedDungeonEntryCount + rng.Range(0, QuestRules.RandomDungeonEntryCount);
            var abs = QuestRules.CityDataDungeonBaseIndex + candLocal;

            if (!anyUnused || (abs < province.Locations.Count && (province.Locations[abs].Flags & QuestRules.CityDataDiscoveredFlag) == 0))
                return candLocal;
        }

        return QuestRules.FixedDungeonEntryCount;
    }

    private static int FindPayLevelRow(byte[] levels, byte playerLevel)
    {
        for (var i = 0; i < levels.Length; i++)
        {
            if (playerLevel >= levels[i])
                return i;
        }

        return -1;
    }

    private static bool IsFaceTaken(byte[] faces, byte candidate)
    {
        for (var i = 0; i < QuestRules.ActiveFaceSlotCount; i++)
        {
            if (faces[i] != QuestRules.NoQuestItem && faces[i] == candidate)
                return true;
        }

        return false;
    }

    private static int FindFreeFaceSlot(byte[] faces)
    {
        for (var i = 0; i < QuestRules.ActiveFaceSlotCount; i++)
        {
            if (faces[i] == QuestRules.NoQuestItem)
                return i;
        }

        return QuestRules.ActiveFaceSlotCount;
    }
}
