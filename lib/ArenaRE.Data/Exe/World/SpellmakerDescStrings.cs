namespace ArenaRE;

/// <summary>Spellmaker form image templates, description text filename, and flag expansion strings.</summary>
public readonly record struct SpellmakerDescStrings(
    string FormImgFmtPlain,
    string FormImgFmtAlt,
    string TextFilename,
    string Flag80Clear,
    string Flag80Set,
    string Flag40Clear,
    string Flag40Set,
    string Flag100Set);
