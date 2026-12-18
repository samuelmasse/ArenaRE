namespace ArenaRE;

/// <summary>Decoded overland travel animation asset (<c>HORSE.DFA</c> or fallback <c>TRAVEL.CFA</c>).</summary>
internal struct TravelAnimAsset
{
    public DfaGraphic? HorseDfa;
    public CfaGraphic? FallbackCfa;
}
