namespace ArenaRE;

/// <summary>Tracks live AlvorKit UI overlay capture and hover state so classic screens ignore blocked input cleanly.</summary>
[App]
public class AppOverlayInput
{
    private bool isCapturingInput;
    private bool isUiMouseHovered;
    private bool isModernUiOwningScreen;
    private bool isModernUiModalOpen;

    /// <summary>Gets whether the performance overlay is currently capturing input.</summary>
    public bool IsCapturingInput => isCapturingInput;

    /// <summary>Gets whether the pointer currently hovers an interactive AlvorKit UI control.</summary>
    public bool IsUiMouseHovered => isUiMouseHovered;

    /// <summary>Gets whether the Modern retro-textured AlvorKit UI currently owns presentation of the active screen.</summary>
    public bool IsModernUiOwningScreen => isModernUiOwningScreen;

    /// <summary>Gets whether a Modern UI modal overlay (Controls, Escape, Pickers, etc.) is currently capturing gameplay input.</summary>
    public bool IsModernUiModalOpen => isModernUiModalOpen;

    /// <summary>Gets whether raw mouse clicks should be accepted by the underlying classic screen.</summary>
    public bool CanAcceptRawClick => !isCapturingInput && !isUiMouseHovered && !isModernUiModalOpen;

    /// <summary>Refreshes overlay input flags for the current frame.</summary>
    public void Update(bool capturingInput, bool uiMouseHovered)
    {
        isCapturingInput = capturingInput;
        isUiMouseHovered = uiMouseHovered;
    }

    /// <summary>Updates Modern UI screen ownership flags for the current frame.</summary>
    public void SetModernUiState(bool owningScreen, bool modalOpen)
    {
        isModernUiOwningScreen = owningScreen;
        isModernUiModalOpen = modalOpen;
    }

    /// <summary>Clears all overlay input flags during shutdown.</summary>
    public void Reset()
    {
        isCapturingInput = false;
        isUiMouseHovered = false;
        isModernUiOwningScreen = false;
        isModernUiModalOpen = false;
    }
}
