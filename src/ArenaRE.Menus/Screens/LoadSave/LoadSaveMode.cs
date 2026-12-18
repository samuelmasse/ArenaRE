namespace ArenaRE;

/// <summary>Operating mode for <see cref="LoadSaveState"/>.</summary>
public enum LoadSaveMode
{
    /// <summary>Load an existing game from slots 0..9.</summary>
    Load,

    /// <summary>Save the active game into slots 0..9.</summary>
    Save,
}
