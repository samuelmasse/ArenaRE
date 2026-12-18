namespace ArenaRE;

/// <summary>Active picker list mode inside the Spellmaker editor.</summary>
public enum SpellmakerPickerPurpose
{
    /// <summary>No picker open.</summary>
    None = 0,

    /// <summary>Selecting an effect family to add.</summary>
    Effect = 1,

    /// <summary>Selecting an effect kind parameter.</summary>
    Kind = 2,

    /// <summary>Selecting an effect subtype parameter.</summary>
    SubKind = 3,

    /// <summary>Selecting an active effect slot to modify.</summary>
    ModifySlot = 4,

    /// <summary>Selecting an active effect slot to delete.</summary>
    DeleteSlot = 5,

    /// <summary>Selecting a spell target mode.</summary>
    Target = 6,

    /// <summary>Selecting a spell elemental school.</summary>
    Element = 7,
}
