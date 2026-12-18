namespace ArenaRE;

/// <summary>Extended DOS engine view and runtime metadata captured from a live level on save.</summary>
public readonly record struct WorldSaveExtendedState(
    DosSaveEngineViewData EngineView,
    DosSaveRuntimeMeta RuntimeMeta);
