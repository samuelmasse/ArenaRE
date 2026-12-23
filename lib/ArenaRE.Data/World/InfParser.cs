namespace ArenaRE;

/// <summary>Stateful line parser converting decrypted .INF ASCII text into an <see cref="InfDescriptor"/>.</summary>
internal class InfParser(Func<string, int>? resolveFileByteLength)
{
    private readonly List<InfTextureSlot> slots = [];
    private readonly List<InfFlatEntry> flats = [];
    private readonly List<InfSoundEntry> sounds = [];
    private readonly StringBuilder activeText = new();
    private ParseTables tables = new()
    {
        Floors = [],
        Walls = [],
        ItemFlats = [],
        UsedItemFlats = [],
        Texts = [],
        BoxSideTex = new int[16],
        BoxCapTex = new int[16],
        MenuTex = CreateMinusOne(16),
    };
    private ParseCursor cursor = new()
    {
        Section = SectionKind.Floors,
        NextTexId = 1,
        ActiveTextId = -1,
        CeilingHeight = 100,
        CeilingTexId = -1,
    };
    private SpecialTextures special = new()
    {
        DryChasmTexId = -1,
        WetChasmTexId = -1,
        LavaChasmTexId = -1,
        LevelUpTexId = -1,
        LevelDownTexId = -1,
        TopTexId = -1,
    };

    internal InfDescriptor Parse(ReadOnlySpan<byte> raw)
    {
        var text = Encoding.ASCII.GetString(raw);

        foreach (var rawSegment in text.Split('\n'))
        {
            var rawLine = rawSegment.EndsWith('\r') ? rawSegment[..^1] : rawSegment;

            if (cursor.Section == SectionKind.Text)
            {
                HandleTextSectionLine(rawLine);
                continue;
            }

            var line = rawLine.Trim();

            if (line.Length == 0 || line[0] == '#' || line[0] == ';')
                continue;

            if (line[0] == '@')
            {
                FlushText(false);
                cursor.Section = ParseSectionHeader(line);
                continue;
            }

            ProcessLine(line);
        }

        FlushText(false);
        return Build();
    }

    private void HandleTextSectionLine(string rawLine)
    {
        if (rawLine.Length == 0)
            return;

        if (rawLine[0] == '@')
        {
            FlushText(false);
            cursor.Section = ParseSectionHeader(rawLine.Trim());
            return;
        }

        ParseTextLine(rawLine);
    }

    private void ProcessLine(string line)
    {
        if (cursor.Section == SectionKind.Text)
            ParseTextLine(line);
        else if (cursor.Section == SectionKind.Flats)
            InfFlatSoundParser.ParseFlatLine(line, flats, tables.ItemFlats, tables.UsedItemFlats);
        else if (cursor.Section == SectionKind.Sound)
            InfFlatSoundParser.ParseSoundLine(line, sounds);
        else if (cursor.Section is SectionKind.Floors or SectionKind.Walls)
            ParseTextureOrDirective(line, cursor.Section == SectionKind.Floors);
    }

    private void FlushText(bool stripTrailingCr)
    {
        if (cursor.ActiveTextId >= 0)
        {
            var len = activeText.Length;

            if (stripTrailingCr && len > 0 && activeText[len - 1] == '\r')
                len--;

            tables.Texts[cursor.ActiveTextId] = activeText.ToString(0, len);
        }

        cursor.ActiveTextId = -1;
        activeText.Clear();
    }

    private InfDescriptor Build()
    {
        var infMeta = new InfMetadata(
            cursor.CeilingHeight,
            cursor.CeilingWallScale,
            cursor.HasFog,
            cursor.CeilingTexId,
            special.DryChasmTexId,
            special.WetChasmTexId,
            special.LavaChasmTexId,
            special.LevelUpTexId,
            special.LevelDownTexId,
            special.TopTexId,
            tables.BoxSideTex,
            tables.BoxCapTex,
            tables.MenuTex);
        return new(
            tables.Floors,
            tables.Walls,
            slots,
            flats,
            tables.ItemFlats,
            sounds,
            tables.Texts,
            infMeta,
            tables.UsedItemFlats,
            tables.Texts);
    }

    private void ParseTextureOrDirective(string line, bool isFloor)
    {
        if (line[0] == '*')
        {
            ParseKeyword(line[1..]);
            return;
        }

        if (isFloor)
            tables.Floors.Add(line);
        else tables.Walls.Add(line);

        var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length == 0)
            return;

        var token = parts[0];
        var hashIdx = token.IndexOf('#');
        var assetName = (hashIdx > 0 ? token[..hashIdx] : token).Trim();
        var frameCount = ResolveFrameCount(token, hashIdx, parts, assetName);

        for (var f = 0; f < frameCount; f++)
        {
            slots.Add(new(cursor.NextTexId, assetName, f, isFloor));
            cursor.NextTexId++;
        }
    }

    private int ResolveFrameCount(string token, int hashIdx, string[] parts, string assetName)
    {
        if (hashIdx > 0 && InfFlatSoundParser.TryParseInt(token.AsSpan(hashIdx + 1), out var inlineCount))
            return Math.Clamp(inlineCount, 1, 16);

        if (parts.Length >= 2 && parts[1].StartsWith('#') && InfFlatSoundParser.TryParseInt(parts[1].AsSpan(1), out var nextCount))
            return Math.Clamp(nextCount, 1, 16);

        if (!assetName.EndsWith(".SET", StringComparison.OrdinalIgnoreCase))
            return 1;

        if (resolveFileByteLength == null)
            return 4;

        var byteLen = resolveFileByteLength(assetName);
        return byteLen > 0 ? Math.Max(1, byteLen / 4096) : 4;
    }

    private void ParseKeyword(string body)
    {
        var commentIdx = body.IndexOf('#');

        if (commentIdx >= 0)
            body = body[..commentIdx];

        var parts = body.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length == 0)
            return;

        var kw = parts[0].ToUpperInvariant();

        if (kw == "CEILING")
            ParseCeilingKeyword(parts);
        else if (kw == "DRYCHASM")
            special.DryChasmTexId = cursor.NextTexId;
        else if (kw == "WETCHASM")
            special.WetChasmTexId = cursor.NextTexId;
        else if (kw == "LAVACHASM")
            special.LavaChasmTexId = cursor.NextTexId;
        else if (kw == "LEVELUP")
            special.LevelUpTexId = cursor.NextTexId;
        else if (kw == "LEVELDOWN")
            special.LevelDownTexId = cursor.NextTexId;
        else if (kw == "TOP")
            special.TopTexId = parts.Length >= 2 && InfFlatSoundParser.TryParseInt(parts[1], out var topIdx)
                ? topIdx & 0x0F
                : cursor.NextTexId;
        else if (kw == "BOXSIDE")
            AssignSlot(tables.BoxSideTex, parts);
        else if (kw == "BOXCAP")
            AssignSlot(tables.BoxCapTex, parts);
        else if (kw == "MENU")
            AssignSlot(tables.MenuTex, parts);
    }

    private void ParseCeilingKeyword(string[] parts)
    {
        cursor.CeilingTexId = cursor.NextTexId;
        cursor.CeilingHeight = parts.Length >= 2 && InfFlatSoundParser.TryParseInt(parts[1], out var h) && h > 32 ? h : 100;

        if (parts.Length >= 3 && InfFlatSoundParser.TryParseInt(parts[2], out var scale) && scale >= 32)
            cursor.CeilingWallScale = scale;

        cursor.HasFog = parts.Length >= 4 && InfFlatSoundParser.TryParseInt(parts[3], out var fog) && fog != 0;
    }

    private void AssignSlot(int[] table, string[] parts)
    {
        var idx = parts.Length >= 2 && InfFlatSoundParser.TryParseInt(parts[1], out var n) ? n & 0x0F : 0;
        table[idx] = cursor.NextTexId;
    }

    private void ParseTextLine(string rawLine)
    {
        if (rawLine[0] == '*')
        {
            var spec = rawLine[1..];
            var commentIdx = spec.IndexOf('#');

            if (commentIdx >= 0)
                spec = spec[..commentIdx];

            spec = spec.Trim();

            if (spec.StartsWith("TEXT", StringComparison.OrdinalIgnoreCase))
                spec = spec[4..].Trim();

            var tokens = spec.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);

            if (tokens.Length > 0 && InfFlatSoundParser.TryParseInt(tokens[0], out var id))
            {
                FlushText(true);
                cursor.ActiveTextId = id;
                return;
            }
        }

        if (cursor.ActiveTextId < 0 || (activeText.Length == 0 && rawLine[0] == '#'))
            return;

        activeText.Append(rawLine);
        activeText.Append('\r');
    }

    private static SectionKind ParseSectionHeader(string line) => line switch
    {
        _ when line.StartsWith("@FLOORS", StringComparison.OrdinalIgnoreCase) => SectionKind.Floors,
        _ when line.StartsWith("@WALLS", StringComparison.OrdinalIgnoreCase) => SectionKind.Walls,
        _ when line.StartsWith("@FLATS", StringComparison.OrdinalIgnoreCase) => SectionKind.Flats,
        _ when line.StartsWith("@SOUND", StringComparison.OrdinalIgnoreCase) => SectionKind.Sound,
        _ when line.StartsWith("@TEXT", StringComparison.OrdinalIgnoreCase) => SectionKind.Text,
        _ => SectionKind.None,
    };

    private static int[] CreateMinusOne(int len)
    {
        var arr = new int[len];
        arr.AsSpan().Fill(-1);
        return arr;
    }

    private enum SectionKind { None, Floors, Walls, Flats, Sound, Text }

    private struct ParseTables
    {
        public List<string> Floors;
        public List<string> Walls;
        public Dictionary<int, int> ItemFlats;
        public HashSet<int> UsedItemFlats;
        public Dictionary<int, string> Texts;
        public int[] BoxSideTex;
        public int[] BoxCapTex;
        public int[] MenuTex;
    }

    private struct ParseCursor
    {
        public SectionKind Section;
        public int NextTexId;
        public int ActiveTextId;
        public int CeilingHeight;
        public int CeilingWallScale;
        public bool HasFog;
        public int CeilingTexId;
    }

    private struct SpecialTextures
    {
        public int DryChasmTexId;
        public int WetChasmTexId;
        public int LavaChasmTexId;
        public int LevelUpTexId;
        public int LevelDownTexId;
        public int TopTexId;
    }
}
