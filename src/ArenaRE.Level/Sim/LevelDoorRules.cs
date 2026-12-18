namespace ArenaRE;

/// <summary>Pure door sound tables, lockpick/business-hour rules, interior filename formatting, and riddle parsing.</summary>
public static class LevelDoorRules
{
    /// <summary>Pending flag bit arming pilfering/lockpicking mode.</summary>
    public const ushort PendingLockpickArmedFlag = 0b0000_0000_0000_0001;
    /// <summary>Pending flag bit marking pre-broken-in interior entry.</summary>
    public const ushort PendingBrokenInFlag = 0b0000_1000_0000_0000;
    /// <summary>UI flag bit indicating an active break-in state.</summary>
    public const ushort UiFlagBreakIn = 0b0000_0000_1000_0000;
    /// <summary>Game flag bit selecting wilderness dungeon seed and return path.</summary>
    public const ushort GameFlagWildDungeon = 0b0000_0000_1000_0000;
    /// <summary>Game flag bit marking return to wilderness on interior exit.</summary>
    public const ushort GameFlagReturnToWild = 0b0100_0000_0000_0000;
    /// <summary>Level flag bit disabling downward stairs.</summary>
    public const ushort LevelFlagNoDescend = 0b0000_0001_0000_0000;
    /// <summary>Level flag bit marking wilderness area mode.</summary>
    public const ushort LevelFlagWilderness = 0b0000_0010_0000_0000;
    /// <summary>Sky-time value when shops and palaces open (06:00).</summary>
    public const int BusinessOpenSkyTime = 0x0100;
    /// <summary>Sky-time value when shops and palaces close (18:00).</summary>
    public const int BusinessCloseSkyTime = 0x0300;
    /// <summary>Open spell power sentinel that always opens locks below <see cref="OpenSpellAlwaysMaxLock"/>.</summary>
    public const int OpenSpellAlwaysPower = 0x07D0;
    /// <summary>Exclusive maximum lock level opened by an always-open Open spell.</summary>
    public const int OpenSpellAlwaysMaxLock = 25;
    /// <summary>Minimum lock level considered magically held and unpickable by hand.</summary>
    public const int MagicLockMinLevel = 20;
    /// <summary>Default exclusive upper roll bound for building door lock levels (1..10).</summary>
    public const int DefaultMaxLockLevel = 10;
    /// <summary>Crime-witness chance used on repeat failed lockpick attempts.</summary>
    public const int RepeatFailedLockpickChance = 50;
    /// <summary>Special one-shot +code trigger ID fired on step-on (123).</summary>
    public const int SpecialTriggerTextCode = 123;
    /// <summary>Maximum octagonal world distance for *MENU wall triggers (220).</summary>
    public const int WallTriggerMaxApproxDist = 0x00DC;
    /// <summary>.INF *ITEM ID identifying interior shopkeepers and wilderness dungeon mounds (15).</summary>
    public const int KeeperFlatItemId = 15;
    /// <summary>Default auto-close delay ticks for opened doors (120).</summary>
    public const int AutoCloseDelayTicks = 120;
    /// <summary>Province index of the Imperial Province (8).</summary>
    public const int ImperialProvinceId = 8;
    /// <summary>Staff piece count triggering the final Imperial Palace cutscene (8).</summary>
    public const int QuestStageEmperorAudience = 8;
    /// <summary>Quest stage after completing the main quest (9).</summary>
    public const int QuestStageArtifactAudience = 9;
    /// <summary>Imperial Palace interior .MIF filename.</summary>
    public const string ImperialPalaceMif = "IMPPAL.MIF";

    /// <summary>Maps an interior building kind code (1, 4, 5, 6, 7) to its corresponding <see cref="ArenaShopKind"/>.</summary>
    public static ArenaShopKind BuildingKindToShopKind(int buildingKind) => buildingKind switch
    {
        WorldGeography.BuildingKindPalace => ArenaShopKind.Palace,
        WorldGeography.BuildingKindTavern => ArenaShopKind.Tavern,
        WorldGeography.BuildingKindTemple => ArenaShopKind.Temple,
        WorldGeography.BuildingKindEquipmentStore => ArenaShopKind.EquipmentStore,
        WorldGeography.BuildingKindMagesGuild => ArenaShopKind.MagesGuild,
        _ => ArenaShopKind.None,
    };

    /// <summary>Packs tile coordinates into the 16-bit square offset ((ty &lt;&lt; 8) | (tx &lt;&lt; 1)).</summary>
    public static ushort PackSquare(int tx, int ty) => (ushort)(((ty & 0x7F) << 8) | ((tx & 0x7F) << 1));

    /// <summary>Returns the center world position of tile (<paramref name="tx"/>, <paramref name="ty"/>) at door sound height.</summary>
    public static Vec3i TileCenter(int tx, int ty) => new(tx * 128 + 64, ty * 128 + 64, 48);

    /// <summary>Returns whether the player is within wall-trigger reach of (<paramref name="tx"/>, <paramref name="ty"/>).</summary>
    public static bool WithinTriggerDistance(Vec3i playerPos, int tx, int ty)
    {
        var dx = Math.Abs((tx << 7) - playerPos.X);
        var dy = Math.Abs((ty << 7) - playerPos.Y);
        var approx = (Math.Min(dx, dy) >> 2) + Math.Max(dx, dy);
        return approx <= WallTriggerMaxApproxDist;
    }

    /// <summary>Computes signed-clamped lockpick probability in [0, 100].</summary>
    public static int ComputeLockpickChance(
        int lockLevel,
        int intelligence256,
        int agility256,
        int playerLevel,
        byte classDivisor)
    {
        var lockScaled = (uint)(Math.Max(1, lockLevel) * 100);
        var scaledStat = (uint)(ushort)ArenaRng.Scale256ToPercentSigned(intelligence256 + agility256);
        var baseSkill = (uint)((scaledStat / Math.Max((byte)1, classDivisor)) & 0xFFu);
        var scaledLevel = (ushort)(baseSkill * (uint)(playerLevel + 1));
        var signedChance = (short)(ushort)(((uint)scaledLevel * 100u) / lockScaled);
        return Math.Clamp((int)signedChance, 0, 100);
    }

    /// <summary>Formats a 3D building interior .MIF filename from catalog prefix and format strings.</summary>
    public static string FormatInteriorFilename(
        int buildingKind,
        int variantIndex,
        int locationKind,
        DoorAndLockCatalog doorsCat)
    {
        var variantNumber = variantIndex + 1;
        var nameIndex = buildingKind;

        if (nameIndex == WorldGeography.BuildingKindPalace && locationKind != WorldGeography.LocationKindCity)
            nameIndex = locationKind == WorldGeography.LocationKindTown ? 9 : 10;

        var prefixIdx = Math.Max(0, nameIndex - 1);
        var prefix = (uint)prefixIdx < (uint)doorsCat.InteriorPrefixes.Length
            ? doorsCat.InteriorPrefixes[prefixIdx]
            : string.Empty;

        if (prefix.Length == 0)
            return string.Empty;

        var fmt = doorsCat.InteriorFilenameFormat;
        var raw = fmt.Contains("%s", StringComparison.Ordinal) && fmt.Contains("%d", StringComparison.Ordinal)
            ? fmt.Replace("%s", prefix, StringComparison.Ordinal)
                .Replace("%d", variantNumber.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            : $"{prefix}{variantNumber}.mif";
        return raw.ToUpperInvariant();
    }

    /// <summary>Formats a key pickup or door-unlock message from catalog key names and format strings.</summary>
    public static string FormatKeyMessage(int keyId, bool isFound, string[] keyNames, DoorAndLockCatalog doorsCat)
    {
        var keyNameIdx = keyId > 0 ? (keyId - 1) % 12 : 0;
        var keyName = (uint)keyNameIdx < (uint)keyNames.Length ? keyNames[keyNameIdx] : "a";
        var fmt = isFound ? doorsCat.KeyFoundFormat : doorsCat.KeyOpenDoorFormat;
        return fmt.Contains("%s", StringComparison.Ordinal) ? fmt.Replace("%s", keyName, StringComparison.Ordinal) : keyName;
    }

    /// <summary>Returns whether a building of <paramref name="buildingKind"/> is closed due to type, holiday, or time of day.</summary>
    public static bool IsBuildingClosed(int buildingKind, int skyTime, int holidayIdx, byte[] holidayData)
    {
        if (buildingKind is WorldGeography.BuildingKindHouse or WorldGeography.BuildingKindNobleHouse)
            return true;

        if (holidayIdx >= 0 && holidayIdx * WorldTables.HolidayEntryBytes + 1 < holidayData.Length)
        {
            var off = holidayIdx * WorldTables.HolidayEntryBytes;

            if (holidayData[off] == buildingKind && holidayData[off + 1] == 0)
                return true;
        }

        if (buildingKind is WorldGeography.BuildingKindPalace
            or WorldGeography.BuildingKindTemple
            or WorldGeography.BuildingKindEquipmentStore
            or WorldGeography.BuildingKindMagesGuild)
        {
            return skyTime < BusinessOpenSkyTime || skyTime >= BusinessCloseSkyTime;
        }

        return false;
    }

    /// <summary>Expands 4-character % macros in @TEXT floor trigger text using <paramref name="playerName"/>.</summary>
    public static string ExpandLevelText(string raw, string playerName)
    {
        if (raw.Length == 0 || !raw.Contains('%', StringComparison.Ordinal))
            return raw;

        var sb = new StringBuilder(raw.Length + 16);
        var i = 0;

        while (i < raw.Length)
        {
            if (raw[i] == '%')
            {
                sb.Append(playerName);
                i = Math.Min(raw.Length, i + 4);
                continue;
            }

            sb.Append(raw[i]);
            i++;
        }

        return sb.ToString();
    }

    /// <summary>Parses a signed integer at <paramref name="startIndex"/> and advances <paramref name="nextIndex"/>.</summary>
    public static int ParseSignedPrefixInt(string text, int startIndex, out int nextIndex)
    {
        var i = startIndex;
        var negative = false;

        if (i < text.Length && text[i] == '-')
        {
            negative = true;
            i++;
        }
        else if (i < text.Length && text[i] == '+')
        {
            i++;
        }

        var value = 0;

        while (i < text.Length && text[i] is >= '0' and <= '9')
        {
            value = value * 10 + (text[i] - '0');
            i++;
        }

        nextIndex = i;
        return negative ? -value : value;
    }

    /// <summary>Parses a '^' riddle @TEXT payload into a <see cref="RiddlePromptState"/>.</summary>
    public static bool TryParseRiddleText(Vec2i tile, string rawText, string playerName, out RiddlePromptState riddle)
    {
        riddle = default;
        var rightTag = ParseSignedPrefixInt(rawText, 1, out var cursor);

        while (cursor < rawText.Length && rawText[cursor] <= ' ')
            cursor++;

        var wrongTag = ParseSignedPrefixInt(rawText, cursor, out cursor);
        var headerEnd = rawText.IndexOf('\r', Math.Min(cursor, rawText.Length));

        if (headerEnd < 0 || headerEnd + 1 >= rawText.Length)
            return false;

        var questionStart = headerEnd + 1;
        var answersStart = FindRiddleAnswersStart(rawText, questionStart);

        if (answersStart < 0)
            return false;

        var crCount = 0;

        for (var i = questionStart; i < answersStart; i++)
        {
            if (rawText[i] == '\r')
                crCount++;
        }

        var shownTextHeightPx = (1 + crCount) * 10;
        var questionEnd = answersStart > questionStart && rawText[answersStart - 1] == '\r' ? answersStart - 1 : answersStart;
        var questionText = ExpandLevelText(rawText[questionStart..questionEnd], playerName);
        var firstBacktick = rawText.IndexOf('`', answersStart);
        var accepted = ParseRiddleAnswers(rawText, answersStart, firstBacktick);
        ParseRiddleResponses(rawText, firstBacktick, playerName, out var correctText, out var wrongText);

        riddle = new(tile, rightTag, wrongTag, questionText, accepted, correctText, wrongText, shownTextHeightPx);
        return true;
    }

    /// <summary>Returns the initial door-open sound asset and ID for a door MAP1 word.</summary>
    public static (string? AssetName, int DosSoundId) GetDoorInitialOpenSound(ushort wall) => ((wall >> 6) & 0x03) switch
    {
        0 => ("OPENDOOR.VOC", 6),
        1 => ("PORTC.VOC", 14),
        2 => ("GRIND.VOC", 15),
        _ => (null, -1),
    };

    /// <summary>Returns the per-tick opening sound asset and ID while opening away from the player.</summary>
    public static (string? AssetName, int DosSoundId) GetDoorStepOpenSound(ushort wall) => ((wall >> 6) & 0x03) switch
    {
        1 => ("PORTC.VOC", 14),
        2 => ("GRIND.VOC", 15),
        _ => (null, -1),
    };

    /// <summary>Returns the door-close sound asset and ID when a door reaches closed state.</summary>
    public static (string? AssetName, int DosSoundId) GetDoorCloseSoundEntry(ushort wall) => ((wall >> 6) & 0x03) switch
    {
        0 => ("CLOSDOOR.VOC", 5),
        _ => (null, -1),
    };

    /// <summary>Returns the default spatial open sound asset for a door MAP1 word.</summary>
    public static string GetDoorOpenSound(ushort wall) => ((wall >> 6) & 0x03) switch
    {
        1 => "PORTC.VOC",
        2 => "GRIND.VOC",
        _ => "OPENDOOR.VOC",
    };

    private static int FindRiddleAnswersStart(string rawText, int startIndex)
    {
        for (var i = startIndex; i < rawText.Length; i++)
        {
            if (rawText[i] == ':' && (i == startIndex || rawText[i - 1] == '\r'))
                return i;
        }

        return -1;
    }

    private static List<string> ParseRiddleAnswers(string rawText, int answersStart, int firstBacktick)
    {
        var slice = firstBacktick >= 0 ? rawText[answersStart..firstBacktick] : rawText[answersStart..];
        var accepted = new List<string>();

        foreach (var line in slice.Split('\r'))
        {
            if (line.Length > 1 && line[0] == ':')
                accepted.Add(line[1..].Trim());
        }

        return accepted;
    }

    private static void ParseRiddleResponses(
        string rawText,
        int firstBacktick,
        string playerName,
        out string correctText,
        out string wrongText)
    {
        correctText = string.Empty;
        wrongText = string.Empty;
        var tickPos = firstBacktick;

        while (tickPos >= 0 && tickPos < rawText.Length)
        {
            var nextTick = rawText.IndexOf('`', tickPos + 1);
            var isCorrect = tickPos + 1 < rawText.Length && rawText[tickPos + 1] is 'C' or 'c';
            var lineBreak = rawText.IndexOf('\r', tickPos + 1);

            if (lineBreak >= 0)
            {
                var bodyStart = lineBreak + 1;
                var bodyEnd = nextTick >= 0 ? nextTick : rawText.Length;

                if (bodyStart <= bodyEnd)
                {
                    var expanded = ExpandLevelText(rawText[bodyStart..bodyEnd].TrimEnd('\r'), playerName);

                    if (isCorrect)
                        correctText = expanded;
                    else wrongText = expanded;
                }
            }

            tickPos = nextTick;
        }
    }
}
