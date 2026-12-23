namespace ArenaRE;

/// <summary>Stateful classic shop, repair, identify, and informant negotiation service.</summary>
[World]
public class WorldHaggle(
    WorldPlayer player,
    WorldShopPricing pricing,
    WorldHaggleEvaluator evaluator,
    WorldHaggleDialogue dialogue)
{
    private readonly WorldHaggleSessionState state = new();

    /// <summary>Gets the read-only status snapshot of the active negotiation.</summary>
    public HaggleStatus Status => state.Status;
    /// <summary>Gets the typed-offer prompt text.</summary>
    public string OfferPromptText => dialogue.OfferPromptText;
    /// <summary>Gets the insufficient-gold message text.</summary>
    public string NoGoldMessageText => dialogue.NoGoldMessageText;

    /// <summary>Starts a new negotiation session for standard haggle, repair, or identify modes.</summary>
    public HaggleStepResult BeginSession(HaggleStartRequest request)
    {
        var scaledPrice = pricing.ApplyHolidayPrice(
            request.BaseAskingPrice, request.Terms.ShopLocationType, request.Terms.HolidayServiceOffset);
        state.Begin(request);

        if (request.Mode == HaggleMode.Repair)
            return state.BeginRepair(scaledPrice);

        if (request.Mode == HaggleMode.Identify)
        {
            var fee = request.Terms.HolidayServiceOffset > 0
                ? scaledPrice
                : pricing.ComputeIdentifyFee(request.BaseAskingPrice);
            return state.BeginIdentify(fee);
        }

        state.BeginStandard(request.Mode, scaledPrice);
        return state.Step(HaggleOutcome.CounterOffer, false, false, 0u, FormatHaggleLine(HaggleMessageKind.Opening));
    }

    /// <summary>Validates and submits a typed decimal offer string; empty text walks away.</summary>
    public HaggleStepResult SubmitOfferText(string rawOfferText)
    {
        if (!state.IsActive)
            return state.Inactive;

        if (string.IsNullOrEmpty(rawOfferText))
            return WalkAway();

        if (!HaggleRules.IsAllAsciiDigits(rawOfferText))
            return state.Step(HaggleOutcome.InvalidOffer, false, false, 0u, dialogue.OfferPromptText);

        return SubmitOffer(HaggleRules.ParseDosDecimal(rawOfferText));
    }

    /// <summary>Evaluates a numeric player gold offer for the active negotiation mode.</summary>
    public HaggleStepResult SubmitOffer(uint playerOffer)
    {
        if (!state.IsActive)
            return state.Inactive;

        if (state.Mode == HaggleMode.Repair)
            return state.SubmitRepairGold(playerOffer);

        if (state.Mode == HaggleMode.Identify)
        {
            return state.MeetsIdentifyFee(playerOffer)
                ? AcceptCurrentPrice()
                : state.Step(HaggleOutcome.Refused, false, false, 0u, string.Empty);
        }

        var r = state.RecordOfferAndScale(playerOffer);
        var eval = evaluator.EvaluateOffer(
            state.Mode, r.WorkingPrice, r.Limit, r.MoodTerm, r.ShopQuality,
            r.PersonalityByte, r.FirstOfferBuy, r.FirstOfferSell, r.Offer16, r.FixSellingRoll);
        return ApplyOfferEvaluation(eval);
    }

    /// <summary>Renegotiates repair cost from a desired turnaround duration in days.</summary>
    public HaggleStepResult SubmitRepairDaysOffer(ushort desiredDays)
    {
        if (!state.IsActive || state.Mode != HaggleMode.Repair)
            return state.Inactive;

        return state.SubmitRepairDays(desiredDays);
    }

    /// <summary>Accepts the merchant's current asking or counter-offer price, or confirms repair/identify terms.</summary>
    public HaggleStepResult AcceptCurrentPrice()
    {
        if (!state.IsActive)
            return state.Inactive;

        if (state.TryGetFixedFee(out var fee))
            return ConfirmFixedFee(fee);

        var currentPrice = state.GetCurrentWorkingPrice();

        if (state.IsInformant && !TryChargeInformant(currentPrice, currentPrice, out var failure))
            return failure;

        return state.CloseAcceptedCurrent(FormatHaggleLine(HaggleMessageKind.Confirm));
    }

    /// <summary>Walks away from the negotiation, generating the informant last word when applicable.</summary>
    public HaggleStepResult WalkAway()
    {
        if (!state.IsActive)
            return state.Inactive;

        var line = string.Empty;

        if (state.IsInformant)
        {
            state.MarkQuestPrice();
            line = FormatHaggleLine(HaggleMessageKind.LastWord);
        }

        return state.CloseRejected(HaggleOutcome.WalkedAway, false, line);
    }

    private HaggleStepResult ApplyOfferEvaluation(HaggleOfferEvalResult eval) => eval.Decision switch
    {
        HaggleOfferDecision.DivideFault => state.CloseRejected(HaggleOutcome.WalkedAway, true, string.Empty),
        HaggleOfferDecision.AcceptCurrent => AcceptEvaluatedPrice(eval.NextPrice),
        HaggleOfferDecision.AcceptDeal => FinalizeDeal(eval.DealPrice),
        HaggleOfferDecision.Refuse => HandleRefusal(),
        HaggleOfferDecision.CounterOffer => HandleCounterOffer(eval.NextPrice),
        _ => state.Inactive,
    };

    private HaggleStepResult AcceptEvaluatedPrice(ushort nextPrice)
    {
        state.SetWorkingPrice(nextPrice);
        return AcceptCurrentPrice();
    }

    private HaggleStepResult HandleRefusal() => state.DecrementRoundsExhausted()
        ? KickOut()
        : state.Step(HaggleOutcome.Refused, false, false, 0u, FormatHaggleLine(HaggleMessageKind.Refusal));

    private HaggleStepResult HandleCounterOffer(ushort nextPrice)
    {
        state.SetWorkingPrice(nextPrice);

        if (state.DecrementRoundsExhausted())
            return KickOut();

        state.ApplyCounterOfferPrice(nextPrice);
        return state.Step(HaggleOutcome.CounterOffer, false, false, 0u, FormatHaggleLine(HaggleMessageKind.CounterOffer));
    }

    private HaggleStepResult ConfirmFixedFee(uint fee)
    {
        if (player.Status.Gold < fee)
            return state.Step(HaggleOutcome.InsufficientGold, false, false, 0u, dialogue.NoGoldMessageText);

        return state.CompleteFixedFee(fee);
    }

    private HaggleStepResult FinalizeDeal(ushort dealPrice)
    {
        state.PrepareDealPrice(dealPrice);

        if (state.IsInformant && !TryChargeInformant(dealPrice, 0u, out var failure))
            return failure;

        return state.CloseAcceptedDeal(dealPrice, FormatHaggleLine(HaggleMessageKind.Confirm));
    }

    private bool TryChargeInformant(ushort amount, uint failFinalPrice, out HaggleStepResult failure)
    {
        if (player.Status.Gold < amount)
        {
            failure = state.FailInformantGold(failFinalPrice, dialogue.NoGoldMessageText);
            return false;
        }

        player.Status.Gold -= amount;
        failure = default;
        return true;
    }

    private HaggleStepResult KickOut()
    {
        var lastWord = FormatHaggleLine(HaggleMessageKind.LastWord);

        if (state.IsInformant)
            state.MarkQuestPrice();

        return state.CloseRejected(HaggleOutcome.KickedOut, false, lastWord);
    }

    private string FormatHaggleLine(HaggleMessageKind kind)
    {
        var args = state.GetDialogueArgs();
        var line = dialogue.FormatLine(
            args.Mode, args.ShopQuality, args.WorkingPrice, args.PriceHalved, args.Target, kind, out var updatesResult);

        if (updatesResult)
            state.SyncHaggleResultFromWorkingPrice();

        return line;
    }
}
