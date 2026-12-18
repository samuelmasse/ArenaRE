namespace ArenaRE;

/// <summary>Pure quest table lookup, roll, pagination, square-packing, and endgame layout functions.</summary>
public static class QuestTableRules
{
    /// <summary>Finds the 0..15 artifact quest step index for <paramref name="pieceByte"/>, or 16 if absent.</summary>
    public static ushort FindQuestStepForPiece(byte pieceByte, QuestCatalog catalog)
    {
        var pieces = catalog.Main.ArtifactQuestPieces;

        for (ushort i = 0; i < pieces.Length; i++)
        {
            if (pieces[i] == pieceByte)
                return i;
        }

        return (ushort)pieces.Length;
    }

    /// <summary>Returns settlement size tier (2 = city, 1 = town, 0 = village) or null on 8-bit divide overflow.</summary>
    public static ushort? PlaceSizeTier(ushort locationId)
    {
        if (locationId >= 0x2000)
            return null;

        var local = (byte)(locationId % 0x20);

        if (local <= 8)
            return 2;

        return local <= 16 ? (ushort)1 : (ushort)0;
    }

    /// <summary>Rolls an ambush odds step index for <paramref name="size"/>.</summary>
    public static ushort RollQuestOddsStep(ArenaRng rng, ushort size, QuestCatalog catalog)
    {
        var rolled = (byte)(rng.Range(0, 20) & 0xFF);
        var table = size == 7 ? catalog.Misc.OddsTableSize7 : catalog.Misc.OddsTableDefault;

        for (ushort i = 0; i < table.Length; i++)
        {
            if (rolled < table[i])
                return i;
        }

        return 0;
    }

    /// <summary>Picks a weighted index from a NUL-terminated rising cumulative threshold list.</summary>
    public static ushort? PickWeightedTableIndex(ArenaRng rng, ReadOnlySpan<byte> thresholds)
    {
        var nulIndex = thresholds.IndexOf((byte)0);

        if (nulIndex <= 0)
            return null;

        var upperBound = (int)thresholds[nulIndex - 1];

        if (upperBound <= 0)
            return null;

        var target = (byte)(rng.Range(0, upperBound) & 0xFF);

        for (ushort i = 0; i < nulIndex; i++)
        {
            if (target <= thresholds[i])
                return i;
        }

        return null;
    }

    /// <summary>Rolls the level-scaled Main Quest rumor hint chance preserving 8-bit level wrap.</summary>
    public static HintChanceResult RollMainQuestHintChance(ArenaRng rng, byte playerLevel)
    {
        var levelPlusOne = (byte)(playerLevel + 1);
        var rawLimit = (ushort)(levelPlusOne * 10);
        var limit = Math.Min(rawLimit, MainQuestCatalog.HintChanceCap);
        var roll = (ushort)rng.Range(1, 0x65);
        return new(roll, limit, roll <= limit);
    }

    /// <summary>Splits quest text into pages using the default 10 lines per page.</summary>
    public static QuestPagesSplit SplitQuestPages(string text) =>
        SplitQuestPages(text, MainQuestCatalog.DefaultQuestLinesPerPage);

    /// <summary>Splits quest text into pages separated at every <paramref name="linesPerPage"/> CR/LF line break.</summary>
    public static QuestPagesSplit SplitQuestPages(string text, byte linesPerPage)
    {
        if (string.IsNullOrEmpty(text))
            return new(1, 1, [string.Empty]);

        var pages = new List<string>();
        var pageStart = 0;
        ushort lineCount = 0;
        ushort pageCount = 1;
        byte pageLines = 0;

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is not ('\r' or '\n'))
                continue;

            lineCount++;
            pageLines++;

            if (pageLines == linesPerPage)
            {
                pages.Add(text[pageStart..i]);
                pageStart = i + 1;
                pageCount++;
                pageLines = 0;
            }
        }

        pages.Add(pageStart <= text.Length ? text[pageStart..] : string.Empty);
        lineCount++;
        return new(pageCount, lineCount, pages);
    }

    /// <summary>Draws a uniform value in [0, 99] via <c>rng.Next() % 100</c>.</summary>
    public static ushort RollTextD100(ArenaRng rng) => (ushort)(rng.Next() % 100);

    /// <summary>Copies the 4-byte text skip marker into <paramref name="dst"/>.</summary>
    public static void CopyTextMarker4Bytes(Span<byte> dst, QuestCatalog catalog)
    {
        if (dst.Length < 4)
            throw new ArgumentException("Destination span must hold at least 4 bytes.", nameof(dst));

        var marker = catalog.Assets.TextSkipMarker4Bytes;

        for (var i = 0; i < 4; i++)
            dst[i] = i < marker.Length ? marker[i] : (byte)0;
    }

    /// <summary>Packs tile coordinates into a map square byte offset <c>(y &lt;&lt; 8) | byte(x * 2)</c>.</summary>
    public static ushort PackTileSquare(byte tileX, byte tileY) =>
        (ushort)((tileY << 8) | (byte)(tileX + tileX));

    /// <summary>Converts world 7.9 fixed-point coordinates into a packed map square offset.</summary>
    public static ushort RecordSquare(ushort posX, ushort posY)
    {
        var col = (byte)((posX >> 7) & 0xFF);
        var doubledCol = (byte)(col + col);
        var row = (byte)((posY >> 7) & 0xFF);
        return (ushort)((row << 8) | doubledCol);
    }

    /// <summary>Converts <paramref name="days"/> to Tamriel minutes.</summary>
    public static uint DaysToMinutes(ushort days) => days * MainQuestCatalog.MinutesPerDay;

    /// <summary>Converts <paramref name="minutes"/> to whole days and remainder minutes, or null on 16-bit day overflow.</summary>
    public static DaysRemainder? MinutesToDays(uint minutes)
    {
        var quotient = minutes / MainQuestCatalog.MinutesPerDay;
        return quotient > ushort.MaxValue ? null : new((ushort)quotient, (ushort)(minutes % MainQuestCatalog.MinutesPerDay));
    }

    /// <summary>Scales a signed 16-bit 256-scale value to a rounded signed percentage.</summary>
    public static short? Scale256ToPercentSigned(short value)
    {
        var product = value * 100;
        var quotient = product / 256;
        var remainder = Math.Abs(product % 256);

        if (quotient is < short.MinValue or > short.MaxValue)
            return null;

        var rounded = (short)quotient;

        if (remainder >= 128)
            rounded = value < 0 ? (short)(rounded - 1) : (short)(rounded + 1);

        return rounded;
    }

    /// <summary>Looks up a creature ambush triple from <paramref name="catalog"/>.</summary>
    public static QuestAmbushEntry LookupAmbushEntry(ushort row, byte playerLevel, ushort roll, QuestCatalog catalog)
    {
        var data = catalog.Misc.AmbushTable;
        var cappedLevel = Math.Min((int)playerLevel, 20);
        var offset = (cappedLevel + roll) * 3 + row * MainQuestCatalog.AmbushRowStride;
        return (uint)(offset + 2) >= (uint)data.Length ? default : new(data[offset], data[offset + 1], data[offset + 2]);
    }

    /// <summary>Returns whether <paramref name="creatureType"/> is excluded from daytime quest ambushes.</summary>
    public static bool IsDayExcludedCreature(byte creatureType, QuestCatalog catalog)
    {
        var excluded = catalog.Rolls.DayExcludedCreatures;

        for (var i = 0; i < excluded.Length; i++)
        {
            var entry = excluded[i];

            if (entry == 0)
                break;

            if (entry == creatureType)
                return true;
        }

        return false;
    }

    /// <summary>Returns whether equipment store kind byte <paramref name="storeKind"/> is skipped as a quest goal.</summary>
    public static bool IsExcludedStoreKind(byte storeKind, QuestCatalog catalog)
    {
        var excluded = catalog.Misc.ExcludedStoreKinds;

        for (var i = 0; i < excluded.Length; i++)
        {
            if (excluded[i] == storeKind)
                return true;
        }

        return false;
    }

    /// <summary>Tests a 1-based bit flag in <paramref name="value"/>.</summary>
    public static uint TestFlagBit1Based(uint value, byte bitIndex1Based)
    {
        var shift = (byte)(bitIndex1Based - 1) & 0x1F;
        return value & (2u << shift);
    }

    /// <summary>Splits HOUSE.IMG endgame text into centered line descriptors.</summary>
    public static IReadOnlyList<EndgameHouseLine> BuildEndgameHouseLines(string text)
    {
        var result = new List<EndgameHouseLine>();
        var curY = MainQuestCatalog.EndgameStartY;

        if (string.IsNullOrEmpty(text))
        {
            result.Add(new(MainQuestCatalog.ScreenCenterX, curY, MainQuestCatalog.EndgameTextColor, string.Empty));
            return result;
        }

        var lineStart = 0;

        for (var i = 0; i <= text.Length; i++)
        {
            if (i < text.Length && text[i] != '\n')
                continue;

            result.Add(new(MainQuestCatalog.ScreenCenterX, curY, MainQuestCatalog.EndgameTextColor, text[lineStart..i]));
            curY = (ushort)(curY + MainQuestCatalog.EndgameLineStepY);
            lineStart = i + 1;
        }

        return result;
    }
}
