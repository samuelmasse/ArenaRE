namespace ArenaRE;

/// <summary>Stateful classic shop, repair, identify, and informant negotiation service.</summary>
[World]
public class WorldHaggle(
    WorldPlayer player,
    WorldShopPricing pricing,
    WorldHaggleEvaluator evaluator,
    WorldHaggleDialogue dialogue)
{
    private TermsState terms;
    private OfferState offers;
    private SpecialState special;
    private HaggleDialogueTarget dialogueTarget;

    /// <summary>Gets the read-only status snapshot of the active negotiation.</summary>
    public HaggleStatus Status => new(
        terms.IsActive, terms.Mode, DisplayPrice, special.RepairDays,
        offers.RoundsLeft, offers.RoundNumber, special.QuestPriceNamed, special.QuestPrice);

    /// <summary>Gets the typed-offer prompt text.</summary>
    public string OfferPromptText => dialogue.OfferPromptText;

    /// <summary>Gets the insufficient-gold message text.</summary>
    public string NoGoldMessageText => dialogue.NoGoldMessageText;

    private uint DisplayPrice => HaggleRules.ComputeDisplayPrice(
        terms.Mode, offers.WorkingPrice, terms.PriceHalved, special.RepairCostGold, special.IdentifyFee);

    private HaggleStepResult Inactive => HaggleRules.CreateInactiveResult(special.QuestPriceNamed, special.QuestPrice);

    /// <summary>Starts a new negotiation session for standard haggle, repair, or identify modes.</summary>
    public HaggleStepResult BeginSession(HaggleStartRequest request)
    {
        var scaledPrice = pricing.ApplyHolidayPrice(
            request.BaseAskingPrice, request.Terms.ShopLocationType, request.Terms.HolidayServiceOffset);

        terms = new()
        {
            IsActive = true, Mode = request.Mode, ShopQuality = request.Terms.ShopQuality,
            PriceFactor = request.Terms.PriceFactor,
            PersonalityByte = HaggleRules.ComputePersonalityByte(request.Terms.PlayerPersonality256),
            FixSellingRoll = request.FixSellingRoll, FixFirstPrice = request.FixFirstPrice,
        };
        offers = default;
        special = default;
        dialogueTarget = request.Dialogue;

        if (request.Mode is HaggleMode.Repair or HaggleMode.Identify)
            return BeginFixedQuoteSession(request, scaledPrice);

        return BeginStandardSession(request.Mode, scaledPrice);
    }

    /// <summary>Validates and submits a typed decimal offer string; empty text walks away.</summary>
    public HaggleStepResult SubmitOfferText(string rawOfferText)
    {
        if (!terms.IsActive)
            return Inactive;
        if (string.IsNullOrEmpty(rawOfferText))
            return WalkAway();
        if (!HaggleRules.IsAllAsciiDigits(rawOfferText))
            return Step(HaggleOutcome.InvalidOffer, false, false, 0u, dialogue.OfferPromptText);

        return SubmitOffer(HaggleRules.ParseDosDecimal(rawOfferText));
    }

    /// <summary>Evaluates a numeric player gold offer for the active negotiation mode.</summary>
    public HaggleStepResult SubmitOffer(uint playerOffer)
    {
        if (!terms.IsActive)
            return Inactive;
        if (terms.Mode == HaggleMode.Repair)
            return SubmitRepairGoldOffer(playerOffer);
        if (terms.Mode == HaggleMode.Identify)
            return playerOffer >= special.IdentifyFee
                ? AcceptCurrentPrice()
                : Step(HaggleOutcome.Refused, false, false, 0u, string.Empty);

        offers.RoundNumber = (byte)(offers.RoundNumber + 1u);
        var scaled = terms.PriceHalved ? (playerOffer >> 1) & 0xFFFFu : playerOffer;
        var offer16 = (ushort)(scaled & 0xFFFFu);

        if (offers.RoundNumber <= 1)
            offers.FirstOfferBuy = offers.FirstOfferSell = offer16;

        var eval = evaluator.EvaluateOffer(
            terms.Mode, offers.WorkingPrice, offers.Limit, offers.MoodTerm,
            terms.ShopQuality, terms.PersonalityByte, offers.FirstOfferBuy, offers.FirstOfferSell,
            offer16, terms.FixSellingRoll);
        return ApplyOfferEvaluation(eval);
    }

    /// <summary>Renegotiates repair cost from a desired turnaround duration in days.</summary>
    public HaggleStepResult SubmitRepairDaysOffer(ushort desiredDays)
    {
        if (!terms.IsActive || terms.Mode != HaggleMode.Repair)
            return Inactive;
        if (desiredDays == 0)
            return Step(HaggleOutcome.InvalidOffer, false, false, 0u, string.Empty);

        return ApplyRepairQuote(HaggleRules.ComputeRepairGoldForDays(special.RepairAskedPrice, desiredDays), desiredDays);
    }

    /// <summary>Accepts the merchant's current asking or counter-offer price, or confirms repair/identify terms.</summary>
    public HaggleStepResult AcceptCurrentPrice()
    {
        if (!terms.IsActive)
            return Inactive;
        if (terms.Mode == HaggleMode.Repair)
            return ConfirmFixedFee(special.RepairCostGold);
        if (terms.Mode == HaggleMode.Identify)
            return ConfirmFixedFee(special.IdentifyFee);

        var isInformant = HaggleRules.IsInformantMode(terms.Mode);

        if (isInformant)
        {
            if (player.Status.Gold < offers.WorkingPrice)
            {
                offers.RoundNumber = 1;
                MarkQuestPrice();
                terms.IsActive = false;
                return Step(HaggleOutcome.InsufficientGold, true, false, offers.WorkingPrice, dialogue.NoGoldMessageText);
            }

            player.Status.Gold -= offers.WorkingPrice;
        }

        var confirmLine = FormatHaggleLine(HaggleMessageKind.Confirm);
        terms.IsActive = false;
        var resolvedFixedPrice = terms.PriceHalved ? (uint)offers.WorkingPrice + offers.WorkingPrice : offers.WorkingPrice;
        var shopFinalPrice = terms.FixFirstPrice ? resolvedFixedPrice : offers.HaggleResult;
        var finalPrice = isInformant ? offers.WorkingPrice : shopFinalPrice;
        return Step(HaggleOutcome.Accepted, true, true, finalPrice, confirmLine);
    }

    /// <summary>Walks away from the negotiation, generating the informant last word when applicable.</summary>
    public HaggleStepResult WalkAway()
    {
        if (!terms.IsActive)
            return Inactive;

        var line = string.Empty;

        if (HaggleRules.IsInformantMode(terms.Mode))
        {
            MarkQuestPrice();
            line = FormatHaggleLine(HaggleMessageKind.LastWord);
        }

        terms.IsActive = false;
        return Step(HaggleOutcome.WalkedAway, true, false, offers.HaggleResult, line);
    }

    private HaggleStepResult BeginFixedQuoteSession(HaggleStartRequest request, uint scaledPrice)
    {
        offers.RoundsLeft = 1;

        if (request.Mode == HaggleMode.Repair)
        {
            var (cost, days, asked) = HaggleRules.ComputeDefaultRepairTerms(scaledPrice);
            special.RepairAskedPrice = asked;
            return ApplyRepairQuote(cost, days);
        }

        var fee = request.Terms.HolidayServiceOffset > 0 ? scaledPrice : pricing.ComputeIdentifyFee(request.BaseAskingPrice);
        special.IdentifyFee = fee;
        offers.WorkingPrice = (ushort)Math.Min(fee, ushort.MaxValue);
        offers.HaggleResult = fee;
        return Step(HaggleOutcome.CounterOffer, false, false, 0u, string.Empty);
    }

    private HaggleStepResult BeginStandardSession(HaggleMode mode, uint scaledPrice)
    {
        var working = scaledPrice;

        if (working > HaggleRules.HalvePriceThreshold)
        {
            terms.PriceHalved = true;
            working >>= 1;
        }

        var working16 = (ushort)(working & 0xFFFFu);
        var init = HaggleRules.ComputeInitialHaggleParams(mode, working16, terms.ShopQuality, terms.PriceFactor, terms.PersonalityByte);
        offers = new() { WorkingPrice = working16, RoundsLeft = init.RoundsLeft, Limit = init.Limit, MoodTerm = init.MoodTerm };

        if (HaggleRules.IsInformantMode(mode))
            special.QuestPrice = working16;

        return Step(HaggleOutcome.CounterOffer, false, false, 0u, FormatHaggleLine(HaggleMessageKind.Opening));
    }

    private HaggleStepResult SubmitRepairGoldOffer(uint playerOffer) => playerOffer == 0u
        ? Step(HaggleOutcome.InvalidOffer, false, false, 0u, string.Empty)
        : ApplyRepairQuote(playerOffer, HaggleRules.ComputeRepairDaysForGold(special.RepairAskedPrice, playerOffer));

    private HaggleStepResult ApplyRepairQuote(uint costGold, int days)
    {
        special.RepairCostGold = costGold;
        special.RepairDays = days;
        offers.WorkingPrice = (ushort)Math.Min(costGold, ushort.MaxValue);
        offers.HaggleResult = costGold;
        return Step(HaggleOutcome.CounterOffer, false, false, 0u, string.Empty);
    }

    private HaggleStepResult ApplyOfferEvaluation(HaggleOfferEvalResult eval)
    {
        switch (eval.Decision)
        {
            case HaggleOfferDecision.DivideFault:
                terms.IsActive = false;
                return Step(HaggleOutcome.WalkedAway, true, false, 0u, string.Empty);

            case HaggleOfferDecision.AcceptCurrent:
                offers.WorkingPrice = eval.NextPrice;
                return AcceptCurrentPrice();

            case HaggleOfferDecision.AcceptDeal:
                return FinalizeDeal(eval.DealPrice);

            case HaggleOfferDecision.Refuse:
                offers.RoundsLeft = (byte)(offers.RoundsLeft - 1u);
                return offers.RoundsLeft == 0
                    ? KickOut()
                    : Step(HaggleOutcome.Refused, false, false, 0u, FormatHaggleLine(HaggleMessageKind.Refusal));

            case HaggleOfferDecision.CounterOffer:
                return HandleCounterOffer(eval.NextPrice);

            default:
                return Inactive;
        }
    }

    private HaggleStepResult HandleCounterOffer(ushort nextPrice)
    {
        offers.WorkingPrice = nextPrice;
        offers.RoundsLeft = (byte)(offers.RoundsLeft - 1u);

        if (offers.RoundsLeft == 0)
            return KickOut();

        if (HaggleRules.IsInformantMode(terms.Mode))
            special.QuestPrice = nextPrice;

        special.QuestPriceNamed = true;
        return Step(HaggleOutcome.CounterOffer, false, false, 0u, FormatHaggleLine(HaggleMessageKind.CounterOffer));
    }

    private HaggleStepResult ConfirmFixedFee(uint fee)
    {
        if (player.Status.Gold < fee)
            return Step(HaggleOutcome.InsufficientGold, false, false, 0u, dialogue.NoGoldMessageText);

        offers.HaggleResult = fee;
        terms.IsActive = false;
        return Step(HaggleOutcome.Accepted, true, true, fee, string.Empty);
    }

    private HaggleStepResult FinalizeDeal(ushort dealPrice)
    {
        uint dealU32 = dealPrice;
        offers.HaggleResult = dealU32;
        offers.WorkingPrice = dealPrice;

        if (HaggleRules.IsInformantMode(terms.Mode))
        {
            special.QuestPrice = dealPrice;

            if (player.Status.Gold < dealPrice)
            {
                offers.RoundNumber = 1;
                MarkQuestPrice();
                terms.IsActive = false;
                return Step(HaggleOutcome.InsufficientGold, true, false, 0u, dialogue.NoGoldMessageText);
            }

            player.Status.Gold -= dealPrice;
        }

        var confirmLine = FormatHaggleLine(HaggleMessageKind.Confirm);
        terms.IsActive = false;
        var finalPrice = terms.PriceHalved ? dealU32 + dealU32 : dealU32;
        return Step(HaggleOutcome.Accepted, true, true, finalPrice, confirmLine);
    }

    private HaggleStepResult KickOut()
    {
        var lastWord = FormatHaggleLine(HaggleMessageKind.LastWord);

        if (HaggleRules.IsInformantMode(terms.Mode))
            MarkQuestPrice();

        terms.IsActive = false;
        return Step(HaggleOutcome.KickedOut, true, false, offers.HaggleResult, lastWord);
    }

    private void MarkQuestPrice()
    {
        special.QuestPriceNamed = offers.RoundNumber != 0;

        if (special.QuestPriceNamed)
            special.QuestPrice = offers.WorkingPrice;
    }

    private string FormatHaggleLine(HaggleMessageKind kind)
    {
        var line = dialogue.FormatLine(
            terms.Mode, terms.ShopQuality, offers.WorkingPrice, terms.PriceHalved,
            dialogueTarget, kind, out var updatesResult);

        if (updatesResult)
            offers.HaggleResult = terms.PriceHalved ? (uint)offers.WorkingPrice + offers.WorkingPrice : offers.WorkingPrice;

        return line;
    }

    private HaggleStepResult Step(HaggleOutcome outcome, bool dealClosed, bool dealAccepted, uint finalPrice, string line) =>
        HaggleRules.CreateStepResult(outcome, dealClosed, dealAccepted, Status, offers.WorkingPrice, finalPrice, line);

    private struct TermsState
    {
        public bool IsActive;
        public HaggleMode Mode;
        public byte ShopQuality;
        public byte PriceFactor;
        public byte PersonalityByte;
        public bool PriceHalved;
        public bool FixSellingRoll;
        public bool FixFirstPrice;
    }

    private struct OfferState
    {
        public ushort WorkingPrice;
        public ushort Limit;
        public short MoodTerm;
        public byte RoundsLeft;
        public byte RoundNumber;
        public ushort FirstOfferBuy;
        public ushort FirstOfferSell;
        public uint HaggleResult;
    }

    private struct SpecialState
    {
        public uint RepairAskedPrice;
        public uint RepairCostGold;
        public int RepairDays;
        public uint IdentifyFee;
        public bool QuestPriceNamed;
        public ushort QuestPrice;
    }
}
