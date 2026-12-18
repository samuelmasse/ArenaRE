namespace ArenaRE;

/// <summary>
/// Faithful 2,000-byte FIFO player logbook managing Tamriel date formatting, '*' entry trimming,
/// binary serialization, and structured header/body parsing.
/// </summary>
public class LogbookDocument
{
    /// <summary>Maximum byte capacity of the FIFO logbook buffer (2,000 bytes).</summary>
    public const int MaxLogbookBytes = DosSaveCodec.MaxLogbookBytes;
    /// <summary>Number of wrapped text lines rendered per logbook page.</summary>
    public const int LinesPerPage = 13;
    /// <summary>VGA palette index for logbook date header lines.</summary>
    public const byte DateColor = 0x10;
    /// <summary>VGA palette index for logbook entry body lines.</summary>
    public const byte BodyColor = 0x49;
    /// <summary>VGA palette index for the empty logbook notice.</summary>
    public const byte EmptyColor = 0x61;
    /// <summary>VGA palette index for the pagination prompt.</summary>
    public const byte MoreColor = 0x0F;

    private string rawText = string.Empty;

    /// <summary>Gets the raw serialized text currently held in this logbook buffer.</summary>
    public string RawText => rawText;
    /// <summary>Gets the current serialized ASCII byte length of the logbook buffer.</summary>
    public int ByteCount => Encoding.ASCII.GetByteCount(rawText);
    /// <summary>Gets whether the logbook currently contains no entries.</summary>
    public bool IsEmpty => string.IsNullOrEmpty(rawText);

    /// <summary>Formats the active <see cref="WorldClock"/> timestamp for a logbook header.</summary>
    public static string FormatLogDate(WorldClock clock, CalendarCatalog cal) => FormatLogDate(clock.TotalMinutes, cal);

    /// <summary>Formats <paramref name="totalMinutes"/> for a logbook header.</summary>
    public static string FormatLogDate(uint totalMinutes, CalendarCatalog cal)
    {
        var year = (int)(totalMinutes / WorldClock.MinutesPerYear) + WorldClock.BaseCalendarYear;
        var remMinutes = totalMinutes % WorldClock.MinutesPerYear;
        var monthIndex = 0;

        while (monthIndex < 11 && remMinutes >= WorldClock.MinutesPerMonth)
        {
            remMinutes -= WorldClock.MinutesPerMonth;
            monthIndex++;
        }

        var day = (int)(remMinutes / WorldClock.MinutesPerDay) + 1;
        var weekday = day % 7;
        var weekdayName = cal.WeekdayNames.Count > 0 ? cal.WeekdayNames[weekday % cal.WeekdayNames.Count] : $"Day{weekday}";
        var monthName = cal.MonthNames.Count > 0
            ? cal.MonthNames[Math.Clamp(monthIndex, 0, cal.MonthNames.Count - 1)]
            : $"Month{monthIndex + 1}";
        var ordinal = ResolveOrdinalSuffix(day, cal.Ordinals);

        return $"{weekdayName}, {day}{ordinal} of {monthName} in the year 3E {year}";
    }

    /// <summary>Appends a dated journal entry and trims oldest entries when exceeding <see cref="MaxLogbookBytes"/>.</summary>
    public void AddEntry(string formattedDate, string bodyText)
    {
        var cleanDate = (formattedDate ?? string.Empty).TrimEnd('\r', '\n');
        var cleanBody = (bodyText ?? string.Empty).Trim();

        if (cleanBody.EndsWith(" *", StringComparison.Ordinal))
            cleanBody = cleanBody[..^2].TrimEnd();
        else if (cleanBody.EndsWith('*'))
            cleanBody = cleanBody[..^1].TrimEnd();

        rawText += $"&{cleanDate}\n{cleanBody} *\n";
        TrimToCapacity();
    }

    /// <summary>Formats the current clock date and appends <paramref name="bodyText"/> to the FIFO logbook.</summary>
    public void AddEntry(WorldClock clock, CalendarCatalog cal, string bodyText) =>
        AddEntry(FormatLogDate(clock, cal), bodyText);

    /// <summary>Clears all entries from this logbook.</summary>
    public void Clear() => rawText = string.Empty;

    /// <summary>Serializes the logbook buffer to exact ASCII bytes.</summary>
    public byte[] ToBytes() => rawText.Length == 0 ? [] : Encoding.ASCII.GetBytes(rawText);

    /// <summary>Creates a <see cref="LogbookDocument"/> populated from raw ASCII bytes.</summary>
    public static LogbookDocument FromBytes(ReadOnlySpan<byte> data)
    {
        var doc = new LogbookDocument();
        doc.LoadFromBytes(data);
        return doc;
    }

    /// <summary>Replaces this document's contents with raw ASCII logbook bytes.</summary>
    public void LoadFromBytes(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
        {
            rawText = string.Empty;
            return;
        }

        var nul = data.IndexOf((byte)0);
        var slice = nul >= 0 ? data[..nul] : data;
        rawText = slice.IsEmpty ? string.Empty : Encoding.ASCII.GetString(slice);
    }

    /// <summary>Parses the raw logbook buffer into structured <see cref="LogbookEntry"/> items.</summary>
    public List<LogbookEntry> ParseEntries()
    {
        var entries = new List<LogbookEntry>();

        if (string.IsNullOrEmpty(rawText))
            return entries;

        var cursor = 0;
        var len = rawText.Length;

        while (cursor < len)
        {
            while (cursor < len && rawText[cursor] is '\r' or '\n' or ' ')
                cursor++;

            if (cursor >= len)
                break;

            var starIdx = rawText.IndexOf('*', cursor);
            var endIdx = starIdx >= 0 ? starIdx : len;
            var chunk = rawText.AsSpan(cursor, endIdx - cursor).Trim();
            cursor = starIdx >= 0 ? starIdx + 1 : len;

            while (cursor < len && rawText[cursor] is '\r' or '\n')
                cursor++;

            if (!chunk.IsEmpty)
                entries.Add(ParseEntryChunk(chunk));
        }

        return entries;
    }

    /// <summary>Converts " *" entry terminators into "\n\r" line breaks for classic display.</summary>
    public string FormatDisplayText()
    {
        if (string.IsNullOrEmpty(rawText))
            return string.Empty;

        var chars = rawText.ToCharArray();

        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] != '*')
                continue;

            if (i > 0)
                chars[i - 1] = '\n';

            chars[i] = '\r';
        }

        return new string(chars);
    }

    private static LogbookEntry ParseEntryChunk(ReadOnlySpan<char> chunk)
    {
        if (chunk[0] != '&')
            return new(string.Empty, chunk.ToString());

        var afterAmp = chunk[1..];
        var breakIdx = afterAmp.IndexOfAny('\n', '\r');

        if (breakIdx < 0)
            return new(afterAmp.Trim().ToString(), string.Empty);

        var dateHeader = afterAmp[..breakIdx].Trim().ToString();
        var rest = afterAmp[breakIdx..];

        while (!rest.IsEmpty && rest[0] is '\r' or '\n')
            rest = rest[1..];

        return new(dateHeader, rest.TrimEnd().ToString());
    }

    private void TrimToCapacity()
    {
        while (Encoding.ASCII.GetByteCount(rawText) > MaxLogbookBytes)
        {
            var starIdx = rawText.IndexOf('*');

            if (starIdx < 0)
                break;

            var nextStart = starIdx + 1;

            while (nextStart < rawText.Length && rawText[nextStart] is '\r' or '\n')
                nextStart++;

            if (nextStart >= rawText.Length)
                break;

            rawText = rawText[nextStart..];
        }
    }

    private static string ResolveOrdinalSuffix(int day, IReadOnlyList<string> ordinals)
    {
        var dayByte = day & 0xFF;

        if (ordinals.Count < 10)
        {
            if (dayByte is 11 or 12 or 13)
                return "th";

            return (dayByte % 10) switch
            {
                1 => "st",
                2 => "nd",
                3 => "rd",
                _ => "th",
            };
        }

        if (dayByte is 11 or 12 or 13)
            return ordinals[0];

        return ordinals[dayByte % 10];
    }
}
