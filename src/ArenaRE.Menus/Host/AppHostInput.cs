namespace ArenaRE;

/// <summary>Groups the engine window canvas, keyboard, mouse, and input controls shared by classic screen hosts.</summary>
[App]
public class AppHostInput(RootCanvas canvas, RootKeyboard keyboard, RootMouse mouse, AppControls controls)
{
    /// <summary>Gets the window canvas.</summary>
    public RootCanvas Canvas => canvas;

    /// <summary>Gets the keyboard input reader.</summary>
    public RootKeyboard Keyboard => keyboard;

    /// <summary>Gets the mouse input reader.</summary>
    public RootMouse Mouse => mouse;

    /// <summary>Gets the centralized ArenaRE action bindings and prompt formatter.</summary>
    public AppControls Controls => controls;
}
