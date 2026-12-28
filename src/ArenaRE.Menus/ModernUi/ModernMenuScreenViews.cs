namespace ArenaRE;

/// <summary>Groups the Escape, Save/Load, Camp/Status, and gameplay modal Modern UI views.</summary>
[App]
public class ModernMenuScreenViews(
    ModernEscapeView escape,
    ModernSaveLoadView saveLoad,
    ModernCampStatusView campStatus,
    ModernPlayModalsView playModals,
    AppModernControlsView controls,
    ModernDisplayAudioView displayAudio,
    ModernOverlayCoordinator overlays,
    ModernVirtualKeyboardView virtualKeyboard)
{
    /// <summary>Gets the Modern Escape Menu and Quit Confirmation view.</summary>
    public ModernEscapeView Escape => escape;
    /// <summary>Gets the Modern Save / Load screen view.</summary>
    public ModernSaveLoadView SaveLoad => saveLoad;
    /// <summary>Gets the Modern Camp, Rest Hours, and Status Detail modal view.</summary>
    public ModernCampStatusView CampStatus => campStatus;
    /// <summary>Gets the Modern Spell/Item/Loot Pickers, MessageBox, Riddle, Palace, and Death view.</summary>
    public ModernPlayModalsView PlayModals => playModals;
    /// <summary>Gets the independent Modern / Classic Controls rebinding view.</summary>
    public AppModernControlsView Controls => controls;
    /// <summary>Gets the retro-2D Display &amp; Audio Settings modal view.</summary>
    public ModernDisplayAudioView DisplayAudio => displayAudio;
    /// <summary>Gets the top-level Modern settings overlay coordinator.</summary>
    public ModernOverlayCoordinator Overlays => overlays;
    /// <summary>Gets the shared controller on-screen virtual keyboard view.</summary>
    public ModernVirtualKeyboardView VirtualKeyboard => virtualKeyboard;
}
