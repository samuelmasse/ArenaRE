namespace ArenaRE;

/// <summary>Groups the engine window canvas, keyboard, and mouse roots shared by classic screen hosts.</summary>
[App]
public class AppHostInput(RootCanvas canvas, RootKeyboard keyboard, RootMouse mouse)
{
    /// <summary>Gets the window canvas.</summary>
    public RootCanvas Canvas => canvas;

    /// <summary>Gets the keyboard input reader.</summary>
    public RootKeyboard Keyboard => keyboard;

    /// <summary>Gets the mouse input reader.</summary>
    public RootMouse Mouse => mouse;
}
