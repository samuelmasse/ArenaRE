namespace ArenaRE;

/// <summary>Evaluates classic Arena merchant haggle offers using the world RNG.</summary>
[World]
public class WorldHaggleEvaluator(ArenaRng rng)
{
    /// <summary>Evaluates a single 16-bit working haggle offer against merchant limits and mood.</summary>
    public HaggleOfferEvalResult EvaluateOffer(
        HaggleMode mode,
        ushort currentPrice,
        ushort limit,
        short moodTerm,
        byte shopQuality,
        byte personalityByte,
        ushort firstOfferBuy,
        ushort firstOfferSell,
        ushort offer,
        bool fixSellingRoll)
    {
        var perDelta = (ushort)(personalityByte - 0x80u);
        var qualDelta = (ushort)(shopQuality - 0x80u);

        if (mode == HaggleMode.Sell)
        {
            if (TryResolveSellOffer(currentPrice, limit, perDelta, qualDelta, firstOfferSell, offer, fixSellingRoll, out var res))
                return res;
        }
        else if (TryResolveBuyOffer(currentPrice, limit, perDelta, qualDelta, offer, out var res))
            return res;

        return HaggleRules.ComputeCounterOffer(mode, currentPrice, limit, moodTerm, firstOfferBuy, firstOfferSell, offer);
    }

    private bool TryResolveSellOffer(
        ushort currentPrice, ushort limit, ushort perDelta, ushort qualDelta,
        ushort firstOfferSell, ushort offer, bool fixSellingRoll, out HaggleOfferEvalResult result)
    {
        if (offer <= currentPrice)
        {
            result = new(HaggleOfferDecision.AcceptDeal, currentPrice, offer);
            return true;
        }

        if (offer > firstOfferSell || offer > limit)
        {
            result = new(HaggleOfferDecision.Refuse, currentPrice, 0);
            return true;
        }

        if (!fixSellingRoll)
            return TryResolveClassicSellDivisor(currentPrice, limit, out result);

        return TryResolveFixedSellRoll(currentPrice, limit, perDelta, qualDelta, offer, out result);
    }

    private static bool TryResolveClassicSellDivisor(ushort currentPrice, ushort limit, out HaggleOfferEvalResult result)
    {
        var divisor = (ushort)(currentPrice - limit);

        if (divisor == 0)
        {
            result = new(HaggleOfferDecision.DivideFault, currentPrice, 0);
            return true;
        }

        result = default;
        return false;
    }

    private bool TryResolveFixedSellRoll(
        ushort currentPrice, ushort limit, ushort perDelta, ushort qualDelta, ushort offer,
        out HaggleOfferEvalResult result)
    {
        if (limit == currentPrice)
        {
            result = new(HaggleOfferDecision.DivideFault, currentPrice, 0);
            return true;
        }

        var share = (limit - offer) * 0x100 / (limit - currentPrice);
        var score = share + (short)qualDelta + (short)perDelta;

        if (score >= 0x100 || (score > 0 && rng.RollExclusive(0x100) <= score))
        {
            result = new(HaggleOfferDecision.AcceptDeal, currentPrice, offer);
            return true;
        }

        result = default;
        return false;
    }

    private bool TryResolveBuyOffer(
        ushort currentPrice,
        ushort limit,
        ushort perDelta,
        ushort qualDelta,
        ushort offer,
        out HaggleOfferEvalResult result)
    {
        if (offer >= currentPrice)
        {
            result = new(HaggleOfferDecision.AcceptCurrent, offer, offer);
            return true;
        }

        if (offer < limit)
        {
            result = new(HaggleOfferDecision.Refuse, currentPrice, 0);
            return true;
        }

        var diffSigned = (int)(short)(ushort)(offer - limit);
        var dividend = (uint)(diffSigned << 8);
        var divisor = (uint)(ushort)(currentPrice - limit);

        if (divisor == 0u || dividend / divisor > 0xFFFFu)
        {
            result = new(HaggleOfferDecision.DivideFault, currentPrice, 0);
            return true;
        }

        var quotient = (ushort)(dividend / divisor);
        var score = (ushort)(quotient - qualDelta + perDelta);

        if ((short)score > 0 && (score >= 0x100u || rng.RollExclusive(0x100) <= score))
        {
            result = new(HaggleOfferDecision.AcceptDeal, currentPrice, offer);
            return true;
        }

        result = default;
        return false;
    }
}
