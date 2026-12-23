namespace ArenaRE;

/// <summary>Decoded overland travel animation asset (<c>HORSE.DFA</c> or fallback <c>TRAVEL.CFA</c>).</summary>
public struct TravelAnimAsset
{
    public DfaGraphic? HorseDfa;
    public CfaGraphic? FallbackCfa;
}
