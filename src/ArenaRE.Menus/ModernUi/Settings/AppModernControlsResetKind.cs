namespace ArenaRE;

/// <summary>Identifies which defaults reset action awaits user confirmation in the Controls screen.</summary>
public enum AppModernControlsResetKind
{
    /// <summary>No confirmation prompt is open.</summary>
    None = 0,
    /// <summary>Reset active profile's KBM bindings (Modern or Classic).</summary>
    KbmBindings = 1,
    /// <summary>Reset Controller bindings.</summary>
    ControllerBindings = 2,
    /// <summary>Reset KBM basic settings.</summary>
    KbmSettings = 3,
    /// <summary>Reset KBM advanced settings.</summary>
    KbmAdvanced = 4,
    /// <summary>Reset Controller basic tuning settings.</summary>
    ControllerSettings = 5,
    /// <summary>Reset Controller advanced tuning settings.</summary>
    ControllerAdvanced = 6
}
