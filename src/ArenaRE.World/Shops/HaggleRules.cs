namespace ArenaRE;

/// <summary>Pure classic Arena negotiation pricing, offer counter-calculation, and text rules.</summary>
public static class HaggleRules
{
    /// <summary>Price threshold above which working haggle values are halved (65000 gold).</summary>
    public const uint HalvePriceThreshold = 0xFDE8u;

    /// <summary>Default haggle dialogue wrap column width (60 columns).</summary>
    public const int DefaultWrapWidth = 0x3C;

    /// <summary>Number of text lines per classic shop dialog box page.</summary>
    public const int DialogLinesPerPage = 3;

    /// <summary>Maximum ASCII digits allowed in a typed offer input.</summary>
    public const int OfferMaxDigits = 6;

    /// <summary>Classic Mages Guild potion and spell quality byte (0x44).</summary>
    public const byte GuildBug11Quality = 0x44;

    /// <summary>Classic Mages Guild potion and spell mood byte (0x44).</summary>
    public const byte GuildBug11Mood = 0x44;

    /// <summary>Shop location type code for Taverns.</summary>
    public const byte ShopTypeTavern = 4;

    /// <summary>Shop location type code for Temples.</summary>
    public const byte ShopTypeTemple = 5;

    /// <summary>Shop location type code for Equipment Stores.</summary>
    public const byte ShopTypeStore = 6;

    /// <summary>Shop location type code for Mages Guilds.</summary>
    public const byte ShopTypeMagesGuild = 7;

    /// <summary>Returns whether <paramref name="mode"/> is one of the two informant haggle modes.</summary>
    public static bool IsInformantMode(HaggleMode mode) =>
        mode is HaggleMode.Informant or HaggleMode.InformantSecondary;

    /// <summary>Returns whether <paramref name="mode"/> uses the standard 6-mode classic haggle flow.</summary>
    public static bool IsStandardDosHaggleMode(HaggleMode mode) =>
        (byte)mode is >= 1 and <= 6;

    /// <summary>Converts the player's 256-scale Personality byte into the 8-bit haggle personality byte.</summary>
    public static byte ComputePersonalityByte(byte personality256) =>
        (byte)(ArenaRng.Scale256ToPercentSigned(personality256) & 0xFF);

    /// <summary>Computes initial merchant patience rounds, acceptance limit, and mood term.</summary>
    public static HaggleInitialParams ComputeInitialHaggleParams(
        HaggleMode mode,
        ushort workingPrice,
        byte shopQuality,
        byte priceFactor,
        byte personalityByte)
    {
        var roundsLeft = (byte)(8u - (shopQuality / 0x34u));
        var qualityTerm = (ushort)((0x100u - shopQuality) >> 1);
        var factor = (ushort)((qualityTerm + 0x19u + ((ushort)personalityByte >> 1)) >> 1);
        var delta = (ushort)(((uint)factor * workingPrice) >> 8);

        if ((short)delta >= 0 && mode != HaggleMode.Sell)
            delta = (ushort)(0u - delta);

        var limit = (ushort)(workingPrice + delta);
        var moodTerm = (short)((priceFactor - 0x80) >> 1);
        return new(roundsLeft, limit, moodTerm);
    }

    /// <summary>Computes default Equipment Store repair cost and turnaround duration from <paramref name="itemValue"/>.</summary>
    public static (ushort CostGold, ushort Days, uint AskedPrice) ComputeDefaultRepairTerms(uint itemValue)
    {
        if (itemValue >= 10u)
            return ((ushort)(itemValue / 10u), 10, itemValue);

        var days = (ushort)Math.Max(1u, itemValue);
        return (1, days, itemValue);
    }

    /// <summary>Computes Equipment Store repair duration in days for a player gold offer.</summary>
    public static ushort ComputeRepairDaysForGold(uint askedPrice, uint goldOffer)
    {
        if (goldOffer == 0u)
            return 1;

        var rawDays = (ushort)(askedPrice / goldOffer);
        return rawDays == 0 ? (ushort)1 : rawDays;
    }

    /// <summary>Computes Equipment Store repair gold cost for a requested duration in days.</summary>
    public static ushort ComputeRepairGoldForDays(uint askedPrice, ushort desiredDays)
    {
        if (desiredDays == 0)
            return 1;

        var rawCost = (ushort)(askedPrice / desiredDays);
        return rawCost == 0 ? (ushort)1 : rawCost;
    }

    /// <summary>Computes a midpoint counter-offer (or immediate midpoint deal acceptance) from classic haggle bounds.</summary>
    public static HaggleOfferEvalResult ComputeCounterOffer(
        HaggleMode mode,
        ushort currentPrice,
        ushort limit,
        short moodTerm,
        ushort firstOfferBuy,
        ushort firstOfferSell,
        ushort offer)
    {
        var sum = (uint)currentPrice + offer;
        var midpoint = (ushort)(sum >> 1);
        var halfMid = (int)(short)(midpoint >> 1);
        var moodDelta = (ushort)((halfMid * moodTerm) >> 7);

        if (mode == HaggleMode.Sell)
        {
            var cand = (ushort)(midpoint - 1u);

            if (cand > offer)
                return new(HaggleOfferDecision.AcceptDeal, currentPrice, cand);

            if (cand != offer)
                cand = (ushort)(cand + 1u);

            return new(HaggleOfferDecision.CounterOffer, Math.Min(cand, firstOfferSell), 0);
        }

        var adjusted = midpoint > limit ? midpoint : (ushort)(moodDelta + midpoint);

        if (adjusted <= offer)
            return new(HaggleOfferDecision.AcceptDeal, currentPrice, midpoint);

        return new(HaggleOfferDecision.CounterOffer, Math.Max(midpoint, firstOfferBuy), 0);
    }

    /// <summary>Parses a decimal string using classic Arena rules, including the leading minus-sign quirk.</summary>
    public static uint ParseDosDecimal(string text)
    {
        if (string.IsNullOrEmpty(text))
            return 0u;

        var idx = 0;

        while (idx < text.Length && text[idx] is ' ' or '\t')
            idx++;

        var negate = false;

        if (idx < text.Length && text[idx] == '-')
            negate = true;
        else if (idx < text.Length && text[idx] == '+')
            idx++;

        uint accum = 0u;

        while (idx < text.Length)
        {
            var ch = text[idx];

            if (ch is < '0' or > '9')
                break;

            accum = accum * 10u + (uint)(ch - '0');
            idx++;
        }

        return negate ? 0u - accum : accum;
    }

    /// <summary>Returns whether every character in <paramref name="text"/> is an ASCII decimal digit.</summary>
    public static bool IsAllAsciiDigits(string text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is < '0' or > '9')
                return false;
        }

        return true;
    }

    /// <summary>Cleans CR/LF characters to spaces and wraps text at <paramref name="wrapWidth"/> columns.</summary>
    public static string CleanAndWrapText(string text, int wrapWidth) =>
        TextFormattingRules.WrapText(TextFormattingRules.ReplaceNewlinesWithSpaces(text), wrapWidth);

    /// <summary>Splits a newline-delimited dialog string into lines and fixed-height pages.</summary>
    public static HaggleSplitLinesResult SplitDialogLines(string text, int linesPerPage)
    {
        if (string.IsNullOrEmpty(text))
            return new(0, 0, [], []);

        var pageSize = Math.Max(1, linesPerPage);
        var rawLines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        var pages = new List<string>((rawLines.Length + pageSize - 1) / pageSize);

        for (var i = 0; i < rawLines.Length; i += pageSize)
        {
            var count = Math.Min(pageSize, rawLines.Length - i);
            pages.Add(string.Join('\n', rawLines, i, count));
        }

        return new(rawLines.Length, pages.Count, rawLines, pages);
    }

    /// <summary>Skips <paramref name="count"/> NUL-terminated strings in <paramref name="buffer"/>.</summary>
    public static string SkipCStrings(ReadOnlySpan<byte> buffer, int count)
    {
        var pos = 0;
        var skipped = 0;

        while (skipped < count && pos < buffer.Length)
        {
            if (buffer[pos] == 0)
                skipped++;

            pos++;
        }

        if (pos >= buffer.Length)
            return string.Empty;

        var end = pos;

        while (end < buffer.Length && buffer[end] != 0)
            end++;

        return Encoding.ASCII.GetString(buffer.Slice(pos, end - pos));
    }

    /// <summary>Returns the haggle dialogue archive filename for <paramref name="mode"/>.</summary>
    public static string GetDialogueFilename(HaggleMode mode, ShopDomainCatalog shopCatalog) =>
        IsStandardDosHaggleMode(mode) ? shopCatalog.HaggleDialogueFiles[(int)mode - 1] : string.Empty;

    /// <summary>Computes the current display gold price for a negotiation mode.</summary>
    public static uint ComputeDisplayPrice(
        HaggleMode mode,
        ushort workingPrice,
        bool priceHalved,
        uint repairCostGold,
        uint identifyFee) => mode switch
    {
        HaggleMode.Repair => repairCostGold,
        HaggleMode.Identify => identifyFee,
        _ => priceHalved ? (uint)workingPrice + workingPrice : workingPrice,
    };

    /// <summary>Creates the standard inactive walk-away step result.</summary>
    public static HaggleStepResult CreateInactiveResult(bool questPriceNamed, ushort questPrice) => new(
        HaggleOutcome.WalkedAway,
        true,
        false,
        new(0u, 0u, 0, 0, 0, false, questPriceNamed, questPrice),
        string.Empty,
        []);

    /// <summary>Builds a paginated <see cref="HaggleStepResult"/> from the current negotiation status.</summary>
    public static HaggleStepResult CreateStepResult(
        HaggleOutcome outcome,
        bool dealClosed,
        bool dealAccepted,
        HaggleStatus status,
        ushort workingPrice,
        uint finalPrice,
        string line)
    {
        var split = SplitDialogLines(line, DialogLinesPerPage);
        var canCounter = !dealClosed && status.Mode switch
        {
            HaggleMode.Identify => false,
            HaggleMode.Repair => true,
            _ => workingPrice > 1,
        };

        var pricing = new HaggleStepPricing(
            status.DisplayPrice,
            finalPrice,
            status.RepairDays,
            status.RoundsLeft,
            status.RoundNumber,
            canCounter,
            status.QuestPriceNamed,
            status.QuestPrice);

        return new(outcome, dealClosed, dealAccepted, pricing, line, split.Pages);
    }
}
