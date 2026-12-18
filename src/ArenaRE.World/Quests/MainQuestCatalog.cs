namespace ArenaRE;

/// <summary>Static main-quest, travel, climate INF, tavern, and spellmaker constants and pure lookup helpers.</summary>
public static class MainQuestCatalog
{
    /// <summary>Tamriel minutes per game day (1440).</summary>
    public const uint MinutesPerDay = 1440u;
    /// <summary>Noon offset inside a Tamriel day (720 minutes).</summary>
    public const uint NoonMinuteOffset = 720u;
    /// <summary>Number of artifact quest steps (0..15).</summary>
    public const int ArtifactStepCount = 16;
    /// <summary>Number of Staff of Chaos stages (0..7).</summary>
    public const int MainQuestStageCount = 8;
    /// <summary>Byte stride per row in the ambush encounter table (69 bytes = 23 triples).</summary>
    public const int AmbushRowStride = 0x45;
    /// <summary>TEMPLATE.DAT text ID for the level-2 opening dream vision.</summary>
    public const ushort OpeningDreamTextId = 0x05DC;
    /// <summary>Base TEMPLATE.DAT text ID for the 8 Staff of Chaos dreams.</summary>
    public const ushort StaffDreamBaseTextId = 0x050E;
    /// <summary>Base TEMPLATE.DAT text ID for Jagar Tharn milestone warnings.</summary>
    public const ushort JagarWarningBaseTextId = 0x0570;
    /// <summary>Base TEMPLATE.DAT text ID for Main Quest contact dialogues.</summary>
    public const ushort MainQuestContactBaseTextId = 0x0523;
    /// <summary>Stride in text IDs per Main Quest stage (6).</summary>
    public const ushort MainQuestContactStride = 6;
    /// <summary>Base TEMPLATE.DAT text ID logged when accepting a Part 1 clue quest.</summary>
    public const ushort MainQuestAcceptLogBaseId = 0x0217;
    /// <summary>Base TEMPLATE.DAT text ID logged when turning in a Part 1 clue.</summary>
    public const ushort MainQuestFoundLogBaseId = 0x020D;
    /// <summary>Base TEMPLATE.DAT text ID shown on picking up a Part 1 clue item.</summary>
    public const ushort StaffCluePickupBaseTextId = 0x0553;
    /// <summary>Base TEMPLATE.DAT text ID shown on recovering a Staff of Chaos piece.</summary>
    public const ushort StaffPiecePickupBaseTextId = 0x055B;
    /// <summary>TEMPLATE.DAT text ID for Emperor Uriel Septim VII's Imperial Palace vision.</summary>
    public const ushort EmperorAudienceVisionTextId = 0x05A7;
    /// <summary>TEMPLATE.DAT text ID for the HOUSE.IMG endgame victory epilogue.</summary>
    public const ushort EndgameHouseTextId = 0x0579;
    /// <summary>TEMPLATE.DAT text ID for Ria Silmane's first endgame speech.</summary>
    public const ushort EndgameSpeech1TextId = 0x057C;
    /// <summary>TEMPLATE.DAT text ID for the Emperor's endgame speech part 1.</summary>
    public const ushort EndgameSpeech2TextId = 0x057D;
    /// <summary>TEMPLATE.DAT text ID for the Emperor's endgame speech part 2.</summary>
    public const ushort EndgameSpeech3TextId = 0x057F;
    /// <summary>TEMPLATE.DAT text ID for the artifact map chest intro.</summary>
    public const ushort ArtifactRevealIntroTextId = 0x01F4;
    /// <summary>TEMPLATE.DAT text ID for claiming a regular artifact.</summary>
    public const ushort ArtifactAwardTextId = 0x01F5;
    /// <summary>TEMPLATE.DAT text ID logged when an informant reveals a Map Dungeon.</summary>
    public const ushort InformantRevealLogTextId = 0x01F6;
    /// <summary>TEMPLATE.DAT text ID logged when a Map Dungeon chest reveals an Artifact Dungeon.</summary>
    public const ushort ArtifactRevealLogTextId = 0x01F7;
    /// <summary>TEMPLATE.DAT text ID for the Oghma Infinium +50 attribute finale.</summary>
    public const ushort ArtifactFinaleTextId = 0x01FA;
    /// <summary>Raw item type byte of Oghma Infinium (0x8E).</summary>
    public const byte OghmaInfiniumPieceByte = 0x8E;
    /// <summary>Maximum level-scaled hint chance percentage for Main Quest rumors (90).</summary>
    public const ushort HintChanceCap = 90;
    /// <summary>Default number of lines per page in paginated Main Quest prompts (10).</summary>
    public const byte DefaultQuestLinesPerPage = 10;
    /// <summary>Staff piece XP multiplier per (level + 1) (1000).</summary>
    public const ushort StaffPieceXpStep = 1000;
    /// <summary>Maximum XP awarded for collecting a single Staff of Chaos piece (65000).</summary>
    public const ushort MaxStaffPieceXp = 65000;
    /// <summary>Screen center X coordinate for centered endgame epilogue lines.</summary>
    public const ushort ScreenCenterX = 0x00A0;
    /// <summary>Initial vertical Y coordinate for centered endgame epilogue lines.</summary>
    public const ushort EndgameStartY = 0x0032;
    /// <summary>Vertical Y line step for centered endgame epilogue lines.</summary>
    public const ushort EndgameLineStepY = 0x000A;
    /// <summary>VGA palette text color index for centered endgame epilogue lines.</summary>
    public const byte EndgameTextColor = 0x5C;

    /// <summary>Province travel map image filenames indexed by Tamriel province (0..8).</summary>
    public static readonly IReadOnlyList<string> ProvinceMapImages =
    [
        "HIGHROCK.IMG", "HAMERFEL.IMG", "SKYRIM.IMG", "MOROWIND.IMG",
        "SUMERSET.IMG", "VALNWOOD.IMG", "ELSWEYR.IMG", "BLAKMRSH.IMG", "IMPERIAL.IMG",
    ];

    /// <summary>City climate and weather .INF filenames.</summary>
    public static readonly IReadOnlyList<string> CityInfFiles =
    [
        "MCN.INF", "MCR.INF", "MCS.INF", "MCW.INF",
        "DCN.INF", "DCR.INF", "DCN.INF", "DCW.INF",
        "TCN.INF", "TCR.INF", "TCS.INF", "TCW.INF",
    ];

    /// <summary>Wilderness climate and weather .INF filenames.</summary>
    public static readonly IReadOnlyList<string> WildInfFiles =
    [
        "MWN.INF", "MWR.INF", "MWS.INF",
        "DWN.INF", "DWR.INF", "MWS.INF",
        "TWN.INF", "TWR.INF", "TWS.INF",
    ];

    /// <summary>Static definitions for all 8 Staff of Chaos Main Quest stages (0..7).</summary>
    public static readonly IReadOnlyList<StaffStageDef> StaffStages =
    [
        new(0, 1, "Rihad", "Palace", "Parchment", "Fang Lair", "FANGLAIR.IMG", 0x050E),
        new(1, 2, "Winterhold", "Mages Guild", "Tablet piece", "Labyrinthian", "LABRINTH.IMG", 0x050F),
        new(2, 5, "Eldenroot", "Palace", "Selene's heart", "Elden Grove", "GROVE.IMG", 0x0510),
        new(3, 6, "Corinth", "Mages Guild", "Tablet", "Halls of Colossus", "COLOSSUS.IMG", 0x0511),
        new(4, 4, "Lillandril", "Mages Guild", "Diamond", "Crystal Tower", "TOWER.IMG", 0x0512),
        new(5, 0, "Camlorn", "Temple", "Map", "Crypt of Hearts", "CRYPT.IMG", 0x0513),
        new(6, 7, "Stormhold", "Temple", "Tablet", "Murkwood", "MIRKWOOD.IMG", 0x0514),
        new(7, 3, "Ebonheart", "Palace", "Hammer of Gharen", "Dagoth-Ur", "DAGOTHUR.IMG", 0x0515),
    ];

    /// <summary>Static tavern room rental options and base prices.</summary>
    public static readonly IReadOnlyList<TavernOptionDef> TavernRooms =
    [
        new("Single Room", 10),
        new("Double Room", 20),
        new("Suite", 35),
        new("King's Suite", 50),
        new("Emperor's Suite", 75),
    ];

    /// <summary>Static tavern drink menu options and base prices.</summary>
    public static readonly IReadOnlyList<TavernOptionDef> TavernDrinks =
    [
        new("Beer", 1), new("Ale", 1), new("Stout", 1), new("Bock", 1),
        new("Bitters", 1), new("Lager", 1), new("Pilsner", 1), new("Red Wine", 2),
        new("Port", 2), new("White Wine", 2), new("Grog", 2), new("Cider", 2),
        new("Guttgeist", 2), new("Sulphurwater", 2), new("Orcgut", 3), new("Djinn 'n Tonic", 3),
    ];

    /// <summary>Wilderness normal terrain block IDs.</summary>
    public static readonly IReadOnlyList<int> WildNormalBlocks =
        [5, 6, 11, 12, 13, 14, 20, 24, 26, 28, 29, 32, 33, 34, 35, 39, 42, 43, 44, 45, 46, 47, 48, 49];
    /// <summary>Wilderness ruin block IDs.</summary>
    public static readonly IReadOnlyList<int> WildRuinBlocks = [7, 15, 19, 21, 23, 28, 29, 31, 38, 53, 62, 63];
    /// <summary>Wilderness dungeon entrance block IDs.</summary>
    public static readonly IReadOnlyList<int> WildDungeonBlocks = [10, 17, 49, 51, 55, 57, 64, 65, 66, 67, 68, 69];
    /// <summary>Wilderness tavern block IDs.</summary>
    public static readonly IReadOnlyList<int> WildTavernBlocks = [9, 16, 25, 30, 32, 37, 52, 58, 59, 60];
    /// <summary>Wilderness temple block IDs.</summary>
    public static readonly IReadOnlyList<int> WildTempleBlocks = [8, 18, 22, 27, 30, 34, 36, 40, 54, 61, 70];

    /// <summary>Computes fast-travel days between two world locations (class 14 = Ranger discount).</summary>
    public static int ComputeTravelDays(Vec2i srcWorld, Vec2i dstWorld, int classIndex, int playerLevel)
    {
        var dx = Math.Abs(srcWorld.X - dstWorld.X);
        var dy = Math.Abs(srcWorld.Y - dstWorld.Y);
        var approx = Math.Max(dx, dy) + (Math.Min(dx, dy) >> 2);
        var days = Math.Clamp((approx * 20) / 42, 1, 2000);

        if (classIndex == 14)
            days = Math.Max(1, days - (((days * 6) >> 8) * (playerLevel + 1)));

        return days;
    }

    /// <summary>Computes Spellmaker base SP cost and gold purchase price for a custom spell.</summary>
    public static (ushort BaseCost, int GoldPrice) ComputeSpellmakerCost(
        int effectKind,
        int targetType,
        int magnitude,
        int duration,
        int classIndex)
    {
        var raw = effectKind switch
        {
            4 => magnitude * 12,
            12 => magnitude * 10,
            2 => magnitude * 14,
            15 or 16 => duration * 15,
            19 => magnitude * 12,
            _ => magnitude * 10 + duration * 8,
        };
        var classScale = classIndex switch
        {
            4 when effectKind is 3 or 12 => 1,
            2 when effectKind is 4 or 1 => 1,
            5 when effectKind is 15 or 19 => 1,
            _ => 2,
        };
        var scaled = Math.Max(4, (raw * classScale) >> 1);
        var targetMul = Math.Max(2, targetType + 2);
        var baseCost = (ushort)Math.Clamp((scaled * targetMul) >> 1, 5, 65000);
        return (baseCost, baseCost * 2);
    }

    /// <summary>Selects the climate-matched city .INF filename for a province and weather code.</summary>
    public static string GetCityInfName(int provinceIndex, byte weather)
    {
        var climate = provinceIndex is 1 or 6 ? 4 : provinceIndex is 2 or 3 ? 8 : 0;
        var wx = weather switch { 2 => 1, 3 => 2, _ => 0 };
        return CityInfFiles[Math.Clamp(climate + wx, 0, CityInfFiles.Count - 1)];
    }

    /// <summary>Selects the climate-matched wilderness .INF filename for a province and weather code.</summary>
    public static string GetWildInfName(int provinceIndex, byte weather)
    {
        var climate = provinceIndex is 1 or 6 ? 3 : provinceIndex is 2 or 3 ? 6 : 0;
        var wx = weather switch { 2 => 1, 3 => 2, _ => 0 };
        return WildInfFiles[Math.Clamp(climate + wx, 0, WildInfFiles.Count - 1)];
    }

    /// <summary>Computes the base text ID for Main Quest contact NPC dialogue.</summary>
    public static ushort MainQuestStageTextBase(int stage) =>
        (ushort)((ushort)(stage * MainQuestContactStride) + MainQuestContactBaseTextId);

    /// <summary>Computes the logbook text ID for accepting Part 1 of <paramref name="stage"/>.</summary>
    public static ushort GetMainQuestAcceptLogId(int stage) =>
        (ushort)((MainQuestAcceptLogBaseId & 0xFF00) | (byte)((MainQuestAcceptLogBaseId & 0x00FF) + (byte)stage));

    /// <summary>Computes the logbook text ID for turning in the Part 1 clue of <paramref name="stage"/>.</summary>
    public static ushort GetMainQuestFoundLogId(int stage) =>
        (ushort)((MainQuestFoundLogBaseId & 0xFF00) | (byte)((MainQuestFoundLogBaseId & 0x00FF) + (byte)stage));

    /// <summary>Returns Ria Silmane's Staff piece dream text ID for <paramref name="piecesCollected"/>.</summary>
    public static ushort GetStaffDreamTextId(int piecesCollected) =>
        (ushort)((StaffDreamBaseTextId & 0xFF00) | (byte)((StaffDreamBaseTextId & 0x00FF) + (byte)piecesCollected));

    /// <summary>Returns Jagar Tharn's milestone warning text ID for <paramref name="piecesCollected"/>, or null when 0.</summary>
    public static ushort? GetJagarWarningTextId(int piecesCollected)
    {
        if (piecesCollected <= 0)
            return null;

        var low = (byte)((JagarWarningBaseTextId & 0x00FF) + (byte)piecesCollected);
        return (ushort)(((JagarWarningBaseTextId & 0xFF00) | low) - 1);
    }

    /// <summary>Returns the text ID shown on picking up a Part 1 clue item.</summary>
    public static ushort GetStaffCluePickupTextId(int stage) => (ushort)(StaffCluePickupBaseTextId + stage);

    /// <summary>Returns the text ID shown on recovering a Staff of Chaos piece.</summary>
    public static ushort GetStaffPiecePickupTextId(int stage) => (ushort)(StaffPiecePickupBaseTextId + stage);

    /// <summary>Computes the Staff of Chaos piece XP reward capped at <see cref="MaxStaffPieceXp"/>.</summary>
    public static ushort ComputeStaffPieceXp(byte playerLevel)
    {
        var levelPlusOne = (ushort)(playerLevel + 1);
        var xpGain = (ushort)(StaffPieceXpStep * levelPlusOne);
        return xpGain > MaxStaffPieceXp ? MaxStaffPieceXp : xpGain;
    }
}
