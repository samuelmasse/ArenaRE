namespace ArenaRE;

/// <summary>Pure offer evaluation result for a 16-bit working haggle offer.</summary>
/// <param name="Decision">Evaluated offer decision.</param>
/// <param name="NextPrice">Updated merchant working price on counter-offer or accept-current.</param>
/// <param name="DealPrice">Agreed 16-bit working deal price when a deal is accepted.</param>
public readonly record struct HaggleOfferEvalResult(
    HaggleOfferDecision Decision,
    ushort NextPrice,
    ushort DealPrice);
