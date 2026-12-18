namespace ArenaRE;

/// <summary>Per-frame stage selection, bio step, and scroll animation parameters for character creation.</summary>
public struct CharCreationUiView
{
    /// <summary>Class list top scroll index.</summary>
    public int ClassScroll;
    /// <summary>Class list selected row index (0..17).</summary>
    public int SelectedClassRow;
    /// <summary>Selected attribute row index (0..7) on the character sheet.</summary>
    public int SelectedAttr;
    /// <summary>0..3 step index within the 4-box province acceptance bio sequence.</summary>
    public int BioStep;
    /// <summary>Optional pre-expanded racial lore body rolled on entering BioStep 1.</summary>
    public string? ProvinceFactText;
    /// <summary>0..213 step index within the <c>TOP.DFA</c> unrolling parchment animation.</summary>
    public int UnrollStep;
    /// <summary>Frame index when playing an optional <c>SCROLL.DFA</c> unroll preamble.</summary>
    public int GenericScrollFrame;
    /// <summary>Whether an optional <c>SCROLL.DFA</c> unroll preamble is actively playing.</summary>
    public bool IsPlayingGenericScroll;
}
