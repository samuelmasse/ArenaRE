namespace ArenaRE;

/// <summary>Quest deadline, duration, figure description, errand item, organization, and seeded word-table macro resolvers.</summary>
[World]
public class WorldMacroQuestResolvers(AppArenaContent content, WorldTemplateCatalog templates)
{
    private const uint MinutesPerDay = 0x05A0u;

    /// <summary>Expands quest deadline date truncated before year (%da).</summary>
    public string ExpandDa(TextExpansionContext ctx)
    {
        uint deadlineMinutes;

        if (ctx.Quest.Header.DeadlineMinutes != 0)
            deadlineMinutes = ctx.Quest.Header.DeadlineMinutes;
        else if (ctx.Quest.Header.DaysLeft.HasValue)
            deadlineMinutes = templates.GetCurrentClockMinutes(ctx) + (uint)Math.Max(0, ctx.Quest.Header.DaysLeft.Value) * MinutesPerDay;
        else deadlineMinutes = templates.GetCurrentClockMinutes(ctx);

        return templates.FormatOrdinalDate(deadlineMinutes, false);
    }

    /// <summary>Expands quest allowed days ((deadline - start) / 1440 + 1) (%de).</summary>
    public string ExpandDe(TextExpansionContext ctx)
    {
        if (ctx.Quest.Header.DaysLeft.HasValue && ctx.Quest.Header.DeadlineMinutes == 0)
            return ArenaSprintfFormatter.FormatUInt32Decimal((uint)Math.Max(0, ctx.Quest.Header.DaysLeft.Value) + 1u);

        var diff = (ushort)(ctx.Quest.Header.DeadlineMinutes - ctx.Quest.Header.StartMinutes);
        var days = (byte)(diff / MinutesPerDay);
        return ArenaSprintfFormatter.FormatUInt32Decimal((byte)(days + 1));
    }

    /// <summary>Expands informant days remaining (%dit).</summary>
    public string ExpandDit(TextExpansionContext ctx)
    {
        if (ctx.Quest.Header.DaysLeft.HasValue && ctx.Artifact.Informant.WaitDays == 0)
            return ArenaSprintfFormatter.FormatUInt16Decimal((ushort)Math.Max(0, ctx.Quest.Header.DaysLeft.Value));

        var elapsedDays = (templates.GetCurrentClockMinutes(ctx) - ctx.Artifact.Informant.StartMinutes) / MinutesPerDay;
        var remaining = (ushort)(ctx.Artifact.Informant.WaitDays - (ushort)elapsedDays);
        return ArenaSprintfFormatter.FormatUInt16Decimal(remaining);
    }

    /// <summary>Expands procedural quest figure description template (%ds) and sets one-shot temple seed override.</summary>
    public string ExpandDs(TextExpansionContext ctx)
    {
        var words = content.Catalog.Tables.Domains.WorldDomain.TextMacros.Words;
        var fmt = words.DsFormatString;
        var marker = words.DsSkipMarker;

        if (string.IsNullOrEmpty(fmt) || string.IsNullOrEmpty(marker) || marker.Length < 4)
            return string.Empty;

        ctx.World.TempleSeedOverride = ctx.Quest.Payload.Seed;
        templates.TempleSeedOverride = ctx.Quest.Payload.Seed;
        var localRng = ArenaRng.FromSeed(ctx.Quest.Payload.Seed);
        var buf = fmt.ToCharArray();
        var cursor = 0;

        if (localRng.Next() % 100 >= 0x1E)
            cursor += 0x16;
        else
        {
            var bx = (localRng.Next() % 100 & 1) != 0 ? localRng.Next() % 100 : 0;
            WriteDsMarker(buf, marker, cursor);

            if ((bx & 1) == 0)
            {
                cursor += 5;
                WriteDsMarker(buf, marker, cursor);
            }
        }

        ApplyDsSkipAtChar(buf, marker, 'p', 0x28, localRng, ref cursor);
        ApplyDsSkipAtChar(buf, marker, 's', 0x14, localRng, ref cursor);
        return new string(buf);
    }

    /// <summary>Expands quest duration in whole days (%du / %ti).</summary>
    public string ExpandDu(TextExpansionContext ctx)
    {
        ctx.World.QuestFigureSeedHigh = 0;

        if (ctx.Quest.Header.DaysLeft.HasValue && ctx.Quest.Header.DeadlineMinutes == 0)
            return ArenaSprintfFormatter.FormatUInt32Decimal((uint)Math.Max(0, ctx.Quest.Header.DaysLeft.Value));

        var diff = ctx.Quest.Header.DeadlineMinutes - ctx.Quest.Header.StartMinutes;
        return ArenaSprintfFormatter.FormatUInt32Decimal(diff / MinutesPerDay);
    }

    /// <summary>Expands quest organization or place kind (%o) and updates the carried figure name seed.</summary>
    public string ExpandO(TextExpansionContext ctx)
    {
        if (!string.IsNullOrEmpty(ctx.Place.ObjectName))
            return ctx.Place.ObjectName;

        ctx.World.QuestFigureSeedHigh = ResolveOrganizationSeedHigh(ctx.Quest.Payload.PlaceKind);
        return ResolveQuestPlaceKind(ctx.Quest.Payload.PlaceKind);
    }

    /// <summary>Expands quest errand item name (%omq).</summary>
    public string ExpandOmq(TextExpansionContext ctx)
    {
        if (!string.IsNullOrEmpty(ctx.Quest.Text.QuestItemName))
            return ctx.Quest.Text.QuestItemName;

        var goalKind = (byte)((ctx.Quest.Header.Flags & 0xF000) >> 12);
        var idx = goalKind * 10 + (byte)(ctx.Quest.Header.SubValue & 0xFF);
        return TextFormattingRules.GetIndexed(content.Catalog.Tables.Domains.WorldDomain.TextMacros.Quests.QuestErrandItems, idx);
    }

    /// <summary>Expands target area/dungeon name (%tan) or total gold award fallback (%ta).</summary>
    public string ExpandTan(TextExpansionContext ctx, bool isTotalAwardFallback)
    {
        if (!string.IsNullOrEmpty(ctx.Quest.Text.TargetAreaName))
            return ctx.Quest.Text.TargetAreaName;

        if (isTotalAwardFallback && (ctx.Quest.Header.RewardGold > 0 || ctx.Quest.Header.BonusGold > 0))
            return ArenaSprintfFormatter.FormatUInt32Decimal(ctx.Quest.Header.RewardGold + ctx.Quest.Header.BonusGold);

        return ctx.Quest.Text.QuestDungeonName ?? string.Empty;
    }

    /// <summary>Expands quest target organization kind and clears quest seed modifier (%tg).</summary>
    public string ExpandTg(TextExpansionContext ctx)
    {
        ctx.Quest.Payload.SeedModifier = 0;
        return ResolveQuestPlaceKind(ctx.Quest.Actors.TargetKind);
    }

    /// <summary>Selects a seeded word from a split quest word table and updates subject gender.</summary>
    public string PickQuestWord(QuestWordTable wordTable, TextExpansionContext ctx)
    {
        if (wordTable.Words.Length == 0)
            return string.Empty;

        var questSeed = ctx.Quest.Payload.Seed;
        var localRng = ArenaRng.FromSeed(questSeed);
        ctx.Npc.SubjectGender = (SubjectGender)(questSeed & 1u);

        var totalCount = (byte)(wordTable.FirstCount + wordTable.SecondCount);

        if (totalCount == 0)
            return string.Empty;

        var wordIndex = (byte)(localRng.Range(0, totalCount) & 0xFF);

        if ((sbyte)wordIndex >= (sbyte)wordTable.FirstCount)
        {
            var sexBit = (byte)(localRng.Seed & 1u);
            ctx.Npc.SubjectGender = (SubjectGender)sexBit;

            if (sexBit != 0)
                wordIndex = (byte)(wordIndex + wordTable.SecondCount);
        }

        return wordTable.Words[Math.Clamp(wordIndex, 0, wordTable.Words.Length - 1)];
    }

    private string ResolveQuestPlaceKind(int kindIndex)
    {
        if (!content.IsLoaded)
            return string.Empty;

        var textTables = content.Catalog.Tables.Text;
        return kindIndex == 7
            ? textTables.PlaceKind7Literal
            : TextFormattingRules.GetIndexed(textTables.PlaceKindNames, kindIndex);
    }

    private static ushort ResolveOrganizationSeedHigh(ushort placeKind) => placeKind switch
    {
        0 => 0xF33B,
        1 => 0xF71A,
        2 => 0x051B,
        3 => 0xE7DA,
        4 => 0xF54E,
        5 => 0xF901,
        6 => 0xFE50,
        7 => 0x3C07,
        _ => 0,
    };

    private static void WriteDsMarker(char[] buf, string marker, int at)
    {
        for (var k = 0; k < 4 && at + k < buf.Length; k++)
            buf[at + k] = marker[k];
    }

    private static void ApplyDsSkipAtChar(
        char[] buf,
        string marker,
        char target,
        int threshold,
        ArenaRng localRng,
        ref int cursor)
    {
        var start = Math.Min(cursor, buf.Length);
        var rel = buf.AsSpan(start).IndexOf(target);

        if (rel < 0)
            return;

        var idx = start + rel;

        if (idx > 0)
        {
            cursor = idx - 1;

            if (localRng.Next() % 100 >= threshold)
                WriteDsMarker(buf, marker, cursor);
        }
    }
}
