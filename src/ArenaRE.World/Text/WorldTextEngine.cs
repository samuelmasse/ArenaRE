namespace ArenaRE;

/// <summary>Orchestrates TEMPLATE.DAT lookup, recursive macro expansion, shop haggle formatting, and name generation.</summary>
[World]
public class WorldTextEngine(
    AppArenaContent content,
    WorldPlayer player,
    WorldGeography geography,
    WorldNameGenerator names,
    WorldTemplateCatalog templates,
    WorldMacroDispatcher macros)
{
    /// <summary>Maximum nested macro expansion recursion depth to prevent self-referential cycles.</summary>
    public const int MaxRecursionDepth = 8;
    /// <summary>Maximum total substitutions per expansion pass.</summary>
    public const int MaxTotalSubstitutions = 0x400;

    /// <summary>Gets whether TEMPLATE.DAT has been loaded.</summary>
    public bool IsLoaded => templates.IsLoaded;
    /// <summary>Gets whether NAMECHNK.DAT syllable chunk records have been loaded.</summary>
    public bool AreNameChunksLoaded => names.AreNameChunksLoaded;

    /// <summary>Loads TEMPLATE.DAT and NAMECHNK.DAT from the active archive.</summary>
    public void Load()
    {
        templates.Load();
        names.EnsureLoaded();
    }

    /// <summary>Returns deterministically expanded text (first variant) for <paramref name="textId"/>.</summary>
    public string GetExpandedText(int textId) => GetExpandedText(textId, null, null, null);

    /// <summary>Returns deterministically expanded text for <paramref name="templateId"/> with context.</summary>
    public string GetExpandedText(int templateId, TextExpansionContext? ctx) =>
        GetExpandedText(templateId, ctx, null, null);

    /// <summary>Returns expanded text for <paramref name="templateId"/> using context and PRNG.</summary>
    public string GetExpandedText(int templateId, TextExpansionContext? ctx, ArenaRng? rng) =>
        GetExpandedText(templateId, ctx, rng, null);

    /// <summary>Resolves, filters, expands macros recursively, and collapses spaces for a template entry.</summary>
    public string GetExpandedText(
        int templateId,
        TextExpansionContext? ctx,
        ArenaRng? rng,
        char? explicitSuffix)
    {
        if (!templates.IsLoaded)
            return string.Empty;

        var effectiveCtx = ctx ?? CreateDefaultContext();
        var rawVariant = templates.ResolveTemplateVariantRaw(templateId, effectiveCtx, rng, explicitSuffix);

        if (rawVariant.Length == 0)
            return string.Empty;

        var filtered = TextFormattingRules.FilterTemplateText(rawVariant);
        var expanded = ExpandMacros(filtered, effectiveCtx, rng);
        return TextFormattingRules.CollapseTextSpaces(expanded);
    }

    /// <summary>Returns expanded text for a random variant of <paramref name="textId"/> chosen with <paramref name="rng"/>.</summary>
    public string GetRandomExpandedText(int textId, ArenaRng rng) => GetExpandedText(textId, null, rng, null);

    /// <summary>Returns expanded text for a random variant of <paramref name="textId"/> using context and RNG.</summary>
    public string GetRandomExpandedText(int textId, ArenaRng rng, TextExpansionContext? ctx) =>
        GetExpandedText(textId, ctx, rng, null);

    /// <summary>Selects the template suffix letter from the active clock, weather, and building state.</summary>
    public char SelectTemplateLetter() => templates.SelectTemplateLetter();

    /// <summary>Selects the daytime/nighttime/weather/season template suffix letter.</summary>
    public char SelectTemplateLetter(int monthIndex, uint totalMinutes, byte weatherCode, int buildingKind) =>
        templates.SelectTemplateLetter(monthIndex, totalMinutes, weatherCode, buildingKind);

    /// <summary>Expands all macros inside <paramref name="rawText"/> using default world context.</summary>
    public string ExpandMacros(string rawText) => ExpandMacros(rawText, null, null);

    /// <summary>Expands all macros inside <paramref name="rawText"/> using <paramref name="ctx"/>.</summary>
    public string ExpandMacros(string rawText, TextExpansionContext? ctx) => ExpandMacros(rawText, ctx, null);

    /// <summary>Recursively expands all macros inside <paramref name="rawText"/>, preserving caller RNG seed.</summary>
    public string ExpandMacros(string rawText, TextExpansionContext? ctx, ArenaRng? rng)
    {
        if (string.IsNullOrEmpty(rawText) || !rawText.Contains('%'))
            return rawText;

        names.EnsureLoaded();
        var effectiveCtx = ctx ?? CreateDefaultContext();
        var effectiveRng = rng ?? CreateDefaultRng(effectiveCtx);
        var savedSeed = effectiveRng.Seed;
        var totalSubs = 0;

        effectiveCtx.World.QuestFigureSeedHigh = 0;
        var expanded = macros.ExpandRecursive(rawText, effectiveCtx, effectiveRng, 0, ref totalSubs);
        effectiveRng.Seed = savedSeed;
        return expanded;
    }

    /// <summary>Expands shop haggle dialogue format tokens (%n, %c, %mm, %i, %p).</summary>
    public string ExpandHaggleFormat(string templateText, TextExpansionContext ctx)
    {
        if (string.IsNullOrEmpty(templateText) || !templateText.Contains('%'))
            return templateText;

        var rewritten = new StringBuilder(templateText.Length + 8);
        var args = new List<object?>();

        for (var i = 0; i < templateText.Length; i++)
        {
            if (templateText[i] != '%' || i + 1 >= templateText.Length)
            {
                rewritten.Append(templateText[i]);
                continue;
            }

            AppendHaggleToken(templateText, ref i, ctx, rewritten, args);
        }

        return ArenaSprintfFormatter.FormatArenaSprintf(rewritten.ToString(), args.ToArray(), false);
    }

    /// <summary>Procedurally generates an NPC, monster, or serpent name from NAMECHNK.DAT.</summary>
    public string GenerateNpcName(ArenaRng rng, int raceIndex, bool isFemale) =>
        names.GenerateNpcName(rng, raceIndex, isFemale);

    /// <summary>Generates an NPC or monster name deterministically from <paramref name="seed"/>.</summary>
    public string GenerateNpcName(int nameKind, bool isFemale, uint seed) =>
        names.GenerateNpcName(nameKind, isFemale, seed);

    /// <summary>Generates a tavern name from <paramref name="seed"/>.</summary>
    public string GenerateTavernName(int seed, bool isWalled) => names.GenerateTavernName(seed, isWalled);

    /// <summary>Formats a tavern name from explicit prefix and suffix indices.</summary>
    public string FormatTavernName(int prefixIndex, int suffixIndex, bool isWalled) =>
        names.FormatTavernName(prefixIndex, suffixIndex, isWalled);

    /// <summary>Generates a temple name from <paramref name="seed"/>.</summary>
    public string GenerateTempleName(int seed) => names.GenerateTempleName(seed);

    /// <summary>Formats a temple name from explicit prefix and suffix indices.</summary>
    public string FormatTempleName(int prefixIndex, int suffixIndex) => names.FormatTempleName(prefixIndex, suffixIndex);

    /// <summary>Generates an equipment store name from <paramref name="seed"/> and expands embedded macros.</summary>
    public string GenerateStoreName(int seed)
    {
        if (!content.IsLoaded)
            return string.Empty;

        var textTables = content.Catalog.Tables.Text;
        var rng = ArenaRng.FromSeed((uint)seed);
        var prefixIdx = rng.Range(0, textTables.StorePrefixes.Length);
        var suffixIdx = rng.Range(0, textTables.StoreSuffixes.Length);
        var storeCtx = CreateDefaultContext();
        storeCtx.Place.TargetPlace = new(seed & 0xFFFF, (seed >> 16) & 0xFFFF);
        storeCtx.Npc.NpcSeed = (ushort)(seed & 0x7FFF);
        return FormatStoreName(prefixIdx, suffixIdx, storeCtx, rng);
    }

    /// <summary>Formats an equipment store name from explicit indices and expands embedded macros.</summary>
    public string FormatStoreName(int prefixIndex, int suffixIndex) =>
        FormatStoreName(prefixIndex, suffixIndex, null, null);

    /// <summary>Formats an equipment store name from explicit indices using context and RNG.</summary>
    public string FormatStoreName(int prefixIndex, int suffixIndex, TextExpansionContext? ctx, ArenaRng? rng)
    {
        var raw = names.FormatRawStoreName(prefixIndex, suffixIndex);
        return raw.Contains('%') ? ExpandMacros(raw, ctx, rng) : raw;
    }

    /// <summary>Formats an unexpanded equipment store name template from prefix and suffix indices.</summary>
    public string FormatRawStoreName(int prefixIndex, int suffixIndex) =>
        names.FormatRawStoreName(prefixIndex, suffixIndex);

    /// <summary>Computes the 8-way compass direction name for vector (<paramref name="dx"/>, <paramref name="dy"/>).</summary>
    public string FormatCompassDirection(int dx, int dy) => templates.FormatCompassDirection(dx, dy);

    /// <summary>Looks up the current or next Tamriel holiday for <paramref name="totalMinutes"/>.</summary>
    public (int HolidayIndex, bool IsToday, ushort HolidayDay) LookupHolidayByMinutes(uint totalMinutes) =>
        templates.LookupHolidayByMinutes(totalMinutes);

    /// <summary>Formats a Tamriel timestamp in total minutes with year included.</summary>
    public string FormatOrdinalDate(uint totalMinutes) => templates.FormatOrdinalDate(totalMinutes, true);

    /// <summary>Formats a Tamriel timestamp in total minutes with optional year.</summary>
    public string FormatOrdinalDate(uint totalMinutes, bool includeYear) =>
        templates.FormatOrdinalDate(totalMinutes, includeYear);

    private void AppendHaggleToken(
        string templateText,
        ref int i,
        TextExpansionContext ctx,
        StringBuilder rewritten,
        List<object?> args)
    {
        var next = templateText[i + 1];

        if (next == 'm' && i + 2 < templateText.Length && templateText[i + 2] == 'm')
        {
            var basePrice = ctx.Haggle.OfferPrice > 0 ? ctx.Haggle.OfferPrice : ctx.Haggle.ItemCost;
            var displayPrice = ctx.Haggle.PriceHalved ? basePrice + basePrice : basePrice;
            rewritten.Append("%lu");
            args.Add(displayPrice);
            i += 2;
        }
        else if (next == 'n')
        {
            rewritten.Append("%s");
            args.Add(ctx.Haggle.MerchantName ?? string.Empty);
            i++;
        }
        else if (next == 'i')
        {
            rewritten.Append("%s");
            args.Add(ctx.Haggle.ItemName ?? string.Empty);
            i++;
        }
        else if (next == 'c')
        {
            rewritten.Append("%s");
            args.Add(ResolveHaggleCategory(ctx));
            i++;
        }
        else if (next == 'p')
        {
            rewritten.Append("%lu");
            args.Add(ctx.Haggle.OfferPrice > 0 ? ctx.Haggle.OfferPrice : ctx.Haggle.ItemCost);
            i++;
        }
        else if (next == '%')
        {
            rewritten.Append("%%");
            i++;
        }
        else
            rewritten.Append('%');
    }

    private string ResolveHaggleCategory(TextExpansionContext ctx)
    {
        if (!string.IsNullOrEmpty(ctx.Haggle.CategoryName))
            return ctx.Haggle.CategoryName;

        if (ctx.Haggle.CategoryIndex > 0)
            return names.GetClassName(ctx.Haggle.CategoryIndex - 1);

        if (ctx.Haggle.ItemCost > 0)
            return ArenaSprintfFormatter.FormatUInt32Decimal(ctx.Haggle.ItemCost);

        return names.GetClassName(player.Identity.ClassIndex);
    }

    private TextExpansionContext CreateDefaultContext()
    {
        var ctx = new TextExpansionContext();
        ctx.Npc.SubjectGender = player.Identity.IsFemale ? SubjectGender.Female : SubjectGender.Male;
        ctx.World.CityRulerSeed = geography.Place.LocationNameSeed != 0
            ? geography.Place.LocationNameSeed
            : geography.Location.LocationSeed;
        return ctx;
    }

    private ArenaRng CreateDefaultRng(TextExpansionContext ctx)
    {
        var seed = ctx.Quest.Payload.Seed != 0
            ? ctx.Quest.Payload.Seed
            : geography.Location.LocationSeed != 0
                ? geography.Location.LocationSeed
                : 1u;
        return ArenaRng.FromSeed(seed);
    }
}
