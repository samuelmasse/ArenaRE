namespace ArenaRE;

/// <summary>Owned mutable state and pure state transitions for an active <see cref="WorldHaggle"/> session.</summary>
public class WorldHaggleSessionState
{
    private TermsState terms;
    private OfferState offers;
    private SpecialState special;
    private HaggleDialogueTarget dialogueTarget;

    private uint DisplayPrice => HaggleRules.ComputeDisplayPrice(
        terms.Mode, offers.WorkingPrice, terms.PriceHalved, special.RepairCostGold, special.IdentifyFee);

    /// <summary>Gets whether a negotiation session is currently active.</summary>
    public bool IsActive => terms.IsActive;
    /// <summary>Gets the active negotiation mode.</summary>
    public HaggleMode Mode => terms.Mode;
    /// <summary>Gets whether the active mode is one of the informant negotiation modes.</summary>
    public bool IsInformant => HaggleRules.IsInformantMode(terms.Mode);
    /// <summary>Gets the read-only status snapshot of the active negotiation.</summary>
    public HaggleStatus Status => new(
        terms.IsActive, terms.Mode, DisplayPrice, special.RepairDays,
        offers.RoundsLeft, offers.RoundNumber, special.QuestPriceNamed, special.QuestPrice);
    /// <summary>Gets the standard inactive walk-away step result.</summary>
    public HaggleStepResult Inactive => HaggleRules.CreateInactiveResult(special.QuestPriceNamed, special.QuestPrice);

    /// <summary>Initializes session terms and clears offer/special state for a new negotiation.</summary>
    public void Begin(HaggleStartRequest request)
    {
        terms = new()
        {
            IsActive = true,
            Mode = request.Mode,
            ShopQuality = request.Terms.ShopQuality,
            PriceFactor = request.Terms.PriceFactor,
            PersonalityByte = HaggleRules.ComputePersonalityByte(request.Terms.PlayerPersonality256),
            FixSellingRoll = request.FixSellingRoll,
            FixFirstPrice = request.FixFirstPrice,
        };
        offers = default;
        special = default;
        dialogueTarget = request.Dialogue;
    }

    /// <summary>Initializes a repair fixed-quote session and returns its opening step result.</summary>
    public HaggleStepResult BeginRepair(uint scaledPrice)
    {
        offers.RoundsLeft = 1;
        var (cost, days, asked) = HaggleRules.ComputeDefaultRepairTerms(scaledPrice);
        special.RepairAskedPrice = asked;
        return ApplyRepairQuote(cost, days);
    }

    /// <summary>Initializes an identify fixed-quote session and returns its opening step result.</summary>
    public HaggleStepResult BeginIdentify(uint fee)
    {
        offers.RoundsLeft = 1;
        special.IdentifyFee = fee;
        offers.WorkingPrice = (ushort)Math.Min(fee, ushort.MaxValue);
        offers.HaggleResult = fee;
        return Step(HaggleOutcome.CounterOffer, false, false, 0u, string.Empty);
    }

    /// <summary>Initializes a standard 6-mode haggle session from <paramref name="scaledPrice"/>.</summary>
    public void BeginStandard(HaggleMode mode, uint scaledPrice)
    {
        var working = scaledPrice;

        if (working > HaggleRules.HalvePriceThreshold)
        {
            terms.PriceHalved = true;
            working >>= 1;
        }

        var working16 = (ushort)(working & 0xFFFFu);
        var init = HaggleRules.ComputeInitialHaggleParams(
            mode, working16, terms.ShopQuality, terms.PriceFactor, terms.PersonalityByte);
        offers = new()
        {
            WorkingPrice = working16,
            RoundsLeft = init.RoundsLeft,
            Limit = init.Limit,
            MoodTerm = init.MoodTerm,
        };

        if (HaggleRules.IsInformantMode(mode))
            special.QuestPrice = working16;
    }

    /// <summary>Checks whether the current mode uses a fixed fee (Repair or Identify) and returns that fee.</summary>
    public bool TryGetFixedFee(out uint fee)
    {
        if (terms.Mode == HaggleMode.Repair)
        {
            fee = special.RepairCostGold;
            return true;
        }

        if (terms.Mode == HaggleMode.Identify)
        {
            fee = special.IdentifyFee;
            return true;
        }

        fee = 0u;
        return false;
    }

    /// <summary>Returns whether <paramref name="playerOffer"/> meets or exceeds the current Identify fee.</summary>
    public bool MeetsIdentifyFee(uint playerOffer) => playerOffer >= special.IdentifyFee;

    /// <summary>Updates repair quote fields for a player gold offer.</summary>
    public HaggleStepResult SubmitRepairGold(uint playerOffer) => playerOffer == 0u
        ? Step(HaggleOutcome.InvalidOffer, false, false, 0u, string.Empty)
        : ApplyRepairQuote(playerOffer, HaggleRules.ComputeRepairDaysForGold(special.RepairAskedPrice, playerOffer));

    /// <summary>Updates repair quote fields for a player turnaround-days offer.</summary>
    public HaggleStepResult SubmitRepairDays(ushort desiredDays) => desiredDays == 0
        ? Step(HaggleOutcome.InvalidOffer, false, false, 0u, string.Empty)
        : ApplyRepairQuote(HaggleRules.ComputeRepairGoldForDays(special.RepairAskedPrice, desiredDays), desiredDays);

    /// <summary>Advances the round counter, scales <paramref name="playerOffer"/>, and captures evaluator inputs.</summary>
    public (ushort Offer16, ushort WorkingPrice, ushort Limit, short MoodTerm, byte ShopQuality,
        byte PersonalityByte, ushort FirstOfferBuy, ushort FirstOfferSell, bool FixSellingRoll)
        RecordOfferAndScale(uint playerOffer)
    {
        offers.RoundNumber = (byte)(offers.RoundNumber + 1u);
        var scaled = terms.PriceHalved ? (playerOffer >> 1) & 0xFFFFu : playerOffer;
        var offer16 = (ushort)(scaled & 0xFFFFu);

        if (offers.RoundNumber <= 1)
            offers.FirstOfferBuy = offers.FirstOfferSell = offer16;

        return (offer16, offers.WorkingPrice, offers.Limit, offers.MoodTerm, terms.ShopQuality,
            terms.PersonalityByte, offers.FirstOfferBuy, offers.FirstOfferSell, terms.FixSellingRoll);
    }

    /// <summary>Captures the dialogue formatting parameters for the active negotiation state.</summary>
    public (HaggleMode Mode, byte ShopQuality, ushort WorkingPrice, bool PriceHalved, HaggleDialogueTarget Target)
        GetDialogueArgs() => (terms.Mode, terms.ShopQuality, offers.WorkingPrice, terms.PriceHalved, dialogueTarget);

    /// <summary>Returns the current 16-bit working price to charge an informant on direct acceptance.</summary>
    public ushort GetCurrentWorkingPrice() => offers.WorkingPrice;

    /// <summary>Updates working price directly from an evaluator acceptance.</summary>
    public void SetWorkingPrice(ushort price) => offers.WorkingPrice = price;

    /// <summary>Updates the stored haggle result from a dialogue line that reflects the current working price.</summary>
    public void SyncHaggleResultFromWorkingPrice() => offers.HaggleResult = UnhalvePrice(offers.WorkingPrice);

    /// <summary>Commits a fixed repair/identify fee and closes the session.</summary>
    public HaggleStepResult CompleteFixedFee(uint fee)
    {
        offers.HaggleResult = fee;
        terms.IsActive = false;
        return Step(HaggleOutcome.Accepted, true, true, fee, string.Empty);
    }

    /// <summary>Records an accepted deal price prior to informant gold checks and confirmation formatting.</summary>
    public void PrepareDealPrice(ushort dealPrice)
    {
        offers.HaggleResult = dealPrice;
        offers.WorkingPrice = dealPrice;

        if (IsInformant)
            special.QuestPrice = dealPrice;
    }

    /// <summary>Decrements remaining merchant patience rounds and reports whether the merchant kicks the player out.</summary>
    public bool DecrementRoundsExhausted()
    {
        offers.RoundsLeft = (byte)(offers.RoundsLeft - 1u);
        return offers.RoundsLeft == 0;
    }

    /// <summary>Records a counter-offer price and marks the informant quest price as named.</summary>
    public void ApplyCounterOfferPrice(ushort nextPrice)
    {
        if (IsInformant)
            special.QuestPrice = nextPrice;

        special.QuestPriceNamed = true;
    }

    /// <summary>Latches the current working price as the informant's quoted price when at least one round elapsed.</summary>
    public void MarkQuestPrice()
    {
        special.QuestPriceNamed = offers.RoundNumber != 0;

        if (special.QuestPriceNamed)
            special.QuestPrice = offers.WorkingPrice;
    }

    /// <summary>Marks an informant insufficient-gold failure, latching the quoted price and closing the session.</summary>
    public HaggleStepResult FailInformantGold(uint failFinalPrice, string noGoldLine)
    {
        offers.RoundNumber = 1;
        MarkQuestPrice();
        terms.IsActive = false;
        return Step(HaggleOutcome.InsufficientGold, true, false, failFinalPrice, noGoldLine);
    }

    /// <summary>Closes the session on an accepted current price and returns the final step result.</summary>
    public HaggleStepResult CloseAcceptedCurrent(string confirmLine)
    {
        terms.IsActive = false;
        var resolvedFixedPrice = UnhalvePrice(offers.WorkingPrice);
        var shopFinalPrice = terms.FixFirstPrice ? resolvedFixedPrice : offers.HaggleResult;
        var finalPrice = IsInformant ? offers.WorkingPrice : shopFinalPrice;
        return Step(HaggleOutcome.Accepted, true, true, finalPrice, confirmLine);
    }

    /// <summary>Closes the session on an accepted deal price and returns the final step result.</summary>
    public HaggleStepResult CloseAcceptedDeal(ushort dealPrice, string confirmLine)
    {
        terms.IsActive = false;
        return Step(HaggleOutcome.Accepted, true, true, UnhalvePrice(dealPrice), confirmLine);
    }

    /// <summary>Closes the session without an accepted deal and returns the resulting step.</summary>
    public HaggleStepResult CloseRejected(HaggleOutcome outcome, bool zeroFinalPrice, string line)
    {
        terms.IsActive = false;
        return Step(outcome, true, false, zeroFinalPrice ? 0u : offers.HaggleResult, line);
    }

    /// <summary>Builds a paginated <see cref="HaggleStepResult"/> from the current negotiation status.</summary>
    public HaggleStepResult Step(HaggleOutcome outcome, bool dealClosed, bool dealAccepted, uint finalPrice, string line) =>
        HaggleRules.CreateStepResult(outcome, dealClosed, dealAccepted, Status, offers.WorkingPrice, finalPrice, line);

    private uint UnhalvePrice(ushort value) => terms.PriceHalved ? (uint)value + value : value;

    private HaggleStepResult ApplyRepairQuote(uint costGold, int days)
    {
        special.RepairCostGold = costGold;
        special.RepairDays = days;
        offers.WorkingPrice = (ushort)Math.Min(costGold, ushort.MaxValue);
        offers.HaggleResult = costGold;
        return Step(HaggleOutcome.CounterOffer, false, false, 0u, string.Empty);
    }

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
