namespace ArenaRE;

/// <summary>Loads, selects, expands, and wraps merchant haggle dialogue lines from archive tables.</summary>
[World]
public class WorldHaggleDialogue(AppArenaContent content, ArenaRng rng, WorldTextEngine textEngine)
{
    private readonly Dictionary<HaggleMode, byte[]> dialogueCache = [];

    /// <summary>Gets the typed-offer prompt string.</summary>
    public string OfferPromptText => content.Catalog.Tables.Domains.WorldDomain.Shops.HaggleOfferPrompt;

    /// <summary>Gets the insufficient-gold message string.</summary>
    public string NoGoldMessageText => content.Catalog.Tables.Domains.WorldDomain.Shops.NoGoldMessage;

    /// <summary>Generates, expands, cleans, and wraps a merchant dialogue line for <paramref name="kind"/>.</summary>
    public string FormatLine(
        HaggleMode mode,
        byte shopQuality,
        ushort workingPrice,
        bool priceHalved,
        HaggleDialogueTarget target,
        HaggleMessageKind kind,
        out bool updatesHaggleResult)
    {
        updatesHaggleResult = false;

        if (!HaggleRules.IsStandardDosHaggleMode(mode))
            return string.Empty;

        var rawTable = LoadDialogueTable(mode);
        var informant = HaggleRules.IsInformantMode(mode);
        var lineIndex = SelectLineIndex(informant, target.QuestStep, shopQuality, kind);

        if (rawTable.Length == 0)
        {
            if (!informant && kind is HaggleMessageKind.Opening or HaggleMessageKind.CounterOffer or HaggleMessageKind.Confirm)
                updatesHaggleResult = true;

            return string.Empty;
        }

        var rawTemplate = HaggleRules.SkipCStrings(rawTable, lineIndex);

        if (string.IsNullOrEmpty(rawTemplate))
            return string.Empty;

        string expanded;

        if (!informant)
        {
            if (rawTemplate.Contains("%mm", StringComparison.Ordinal))
                updatesHaggleResult = true;

            var ctx = BuildHaggleFormatContext(target, workingPrice, priceHalved);
            expanded = textEngine.ExpandHaggleFormat(rawTemplate, ctx);
        }
        else
        {
            var ctx = target.TextContext ?? new TextExpansionContext();
            ctx.Artifact.Informant.Price = workingPrice;
            expanded = textEngine.ExpandMacros(rawTemplate, ctx, rng);
        }

        return HaggleRules.CleanAndWrapText(expanded, HaggleRules.DefaultWrapWidth);
    }

    private int SelectLineIndex(bool informant, byte questStep, byte shopQuality, HaggleMessageKind kind)
    {
        if (informant)
        {
            var stepTerm = (ushort)(questStep * 15u);
            var kindTerm = (ushort)(((ushort)kind & 0xFFu) * 3u);
            var index = (ushort)(stepTerm + kindTerm);

            if (kind != HaggleMessageKind.Confirm)
                index = (ushort)(index + (ushort)rng.Range(0, 3));

            return index;
        }

        var tierQuot = (byte)(shopQuality / 20u);

        if (shopQuality % 20u != 0u)
            tierQuot = (byte)(tierQuot + 1u);

        var tier = (byte)(tierQuot - 1u);
        var kindBase = (byte)((byte)kind * 15u);
        var tierBase = (byte)(tier * 3u);
        var variant = (ushort)rng.Range(0, 3);
        return (ushort)(kindBase + tierBase + variant);
    }

    private static TextExpansionContext BuildHaggleFormatContext(
        HaggleDialogueTarget target,
        ushort workingPrice,
        bool priceHalved)
    {
        var ctx = target.TextContext ?? new TextExpansionContext();
        ctx.Haggle.MerchantName = target.MerchantName ?? ctx.Haggle.MerchantName;
        ctx.Haggle.ItemName = target.ItemName ?? ctx.Haggle.ItemName;
        ctx.Haggle.OfferPrice = workingPrice;
        ctx.Haggle.ItemCost = workingPrice;
        ctx.Haggle.PriceHalved = priceHalved;
        ctx.Haggle.CategoryIndex = target.HaggleCategoryIndex;
        ctx.Haggle.CategoryName = target.HaggleCategoryName ?? ctx.Haggle.CategoryName;
        return ctx;
    }

    private byte[] LoadDialogueTable(HaggleMode mode)
    {
        if (dialogueCache.TryGetValue(mode, out var cached))
            return cached;

        if (!content.IsLoaded)
            return [];

        var fileName = HaggleRules.GetDialogueFilename(mode, content.Catalog.Tables.Domains.WorldDomain.Shops);

        if (string.IsNullOrEmpty(fileName) || !content.Archive.TryReadAllBytes(fileName, out var bytes))
            return [];

        dialogueCache[mode] = bytes;
        return bytes;
    }
}
