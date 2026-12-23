namespace ArenaRE;

/// <summary>Raw template formatting and pricing helpers for Equipment Store repair flows.</summary>
public static class ShopRepairTextHelper
{
    /// <summary>Template ID prompting for desired repair turnaround days.</summary>
    public const int TextAskDays = 0x0589;
    /// <summary>Template ID prompting for desired repair gold payment.</summary>
    public const int TextAskGold = 0x058A;
    /// <summary>Template ID shown when a repair job is within six hours of completion.</summary>
    public const int TextNotReadyAnyMinute = 0x058B;
    /// <summary>Template ID shown when a repair job has one or more full days remaining.</summary>
    public const int TextNotReadyDays = 0x058C;
    /// <summary>Template ID shown when a repair job has more than six hours remaining.</summary>
    public const int TextNotReadyHours = 0x058D;
    /// <summary>Template ID for the initial blacksmith repair quote.</summary>
    public const int TextInitialQuote = 0x0590;
    /// <summary>Template ID for a counter-quote after the player requests fewer days.</summary>
    public const int TextDaysQuote = 0x0591;
    /// <summary>Template ID for a counter-quote after the player offers a lower gold fee.</summary>
    public const int TextGoldQuote = 0x0592;
    /// <summary>Template ID shown after accepting a repair quote.</summary>
    public const int TextAccepted = 0x0593;
    /// <summary>Template ID shown after declining to repair an item.</summary>
    public const int TextDeclined = 0x0594;
    /// <summary>Prompt shown with <c>NEWOLD.IMG</c> when pending repair jobs exist at the store.</summary>
    public const string WhichJobPrompt = "Which job do you wish to inspect?";
    /// <summary>Strip notice shown when all five repair slots at the store are occupied.</summary>
    public const string HandsFullMessage = "Sorry, I already have my hands full. Try another smith.";

    /// <summary>Three negotiation reasons shown after refusing a repair quote.</summary>
    public static readonly string[] RepairReasons =
    [
        "Can't you afford it?",
        "Can't you wait that long?",
        "Maybe you're not interested?",
    ];

    /// <summary>Computes the initial repair fee and turnaround duration from <paramref name="itemValue"/>.</summary>
    public static (ushort CostGold, ushort Days) ComputeDefaultTerms(uint itemValue)
    {
        if (itemValue >= 10u)
            return ((ushort)((itemValue / 10u) & 0xFFFFu), 10);

        return (1, (ushort)(itemValue & 0xFFFFu));
    }

    /// <summary>Derives the counterpart gold fee or days duration for a custom repair offer.</summary>
    public static ushort ComputeDerivedTerm(uint askedPrice, ushort offer)
    {
        if (offer == 0)
            return 1;

        var quotient = (ushort)((askedPrice / offer) & 0xFFFFu);
        return quotient != 0 ? quotient : (ushort)1;
    }

    /// <summary>Formats the full-condition repair notice for <paramref name="itemName"/>.</summary>
    public static string FormatItemWhole(string itemName) =>
        WrapStripText($"Your {itemName} does not need any repairing.");

    /// <summary>Formats the completed-repair pickup notice for <paramref name="itemName"/>.</summary>
    public static string FormatItemReady(string itemName) =>
        WrapStripText($"Your {itemName} is ready.");

    /// <summary>Substitutes repair quote placeholders (<c>%i</c>, <c>%t</c>, <c>%a</c>) without macro expansion.</summary>
    public static string FormatRepairQuote(string rawTemplate, string itemName, ushort costGold, ushort days)
    {
        var sb = new StringBuilder(rawTemplate.Length + itemName.Length + 16);

        for (var i = 0; i < rawTemplate.Length; i++)
        {
            if (rawTemplate[i] == '%' && i + 1 < rawTemplate.Length)
            {
                var spec = rawTemplate[i + 1];

                if (spec == 'i')
                {
                    sb.Append(itemName);
                    i++;
                    continue;
                }

                if (spec == 't')
                {
                    sb.Append(days.ToString(CultureInfo.InvariantCulture));
                    i++;
                    continue;
                }

                if (spec == 'a')
                {
                    sb.Append(costGold.ToString(CultureInfo.InvariantCulture));
                    i++;
                    continue;
                }
            }

            sb.Append(rawTemplate[i]);
        }

        return TextFormattingRules.CollapseTextSpaces(sb.ToString());
    }

    /// <summary>Substitutes pending-repair status placeholders (<c>%s</c>, <c>%u</c>) and wraps for the strip.</summary>
    public static string FormatNotReadyStatus(string rawTemplate, string itemName, ushort amount)
    {
        var sb = new StringBuilder(rawTemplate.Length + itemName.Length + 8);

        for (var i = 0; i < rawTemplate.Length; i++)
        {
            if (rawTemplate[i] == '%' && i + 1 < rawTemplate.Length)
            {
                var spec = rawTemplate[i + 1];

                if (spec == 's')
                {
                    sb.Append(itemName);
                    i++;
                    continue;
                }

                if (spec == 'u')
                {
                    sb.Append(amount.ToString(CultureInfo.InvariantCulture));
                    i++;
                    continue;
                }
            }

            sb.Append(rawTemplate[i]);
        }

        return WrapStripText(sb.ToString());
    }

    /// <summary>Wraps a strip message cleanly at 60 columns and collapses extra spaces.</summary>
    public static string WrapStripText(string text) =>
        TextFormattingRules.CollapseTextSpaces(HaggleRules.CleanAndWrapText(text, HaggleRules.DefaultWrapWidth));
}
