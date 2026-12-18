namespace ArenaRE;

/// <summary>Owns mounting, keyboard close/edit handling, and teardown of <see cref="AppDisplaySettingsMenu"/>.</summary>
[App]
public class AppDisplaySettingsController(
    RootUi ui,
    RootKeyboard keyboard,
    AppDisplaySettingsActions actions,
    AppDisplaySettingsMenu menu)
{
    private EntMut panel;
    private bool isOpen;

    /// <summary>Gets whether the Display &amp; Rendering Settings modal is currently mounted and visible.</summary>
    public bool IsOpen => isOpen;

    /// <summary>Gets whether an inline numeric FPS field inside the modal is actively capturing digits.</summary>
    public bool IsEditing => isOpen && actions.IsEditing;

    /// <summary>Opens the Display &amp; Rendering Settings modal if not already open.</summary>
    public void Open()
    {
        if (isOpen)
            return;

        actions.CancelEdit();
        actions.RefreshMonitors(true);
        panel = menu.Create(ui.Default.Root, Close);
        isOpen = true;
    }

    /// <summary>Closes the Display &amp; Rendering Settings modal and removes its UI tree cleanly.</summary>
    public void Close()
    {
        actions.CancelEdit();

        if (panel.IsAlive)
            NodesRemove(ui.Default.Root, panel);

        panel = default;
        isOpen = false;
    }

    /// <summary>Toggles the Display &amp; Rendering Settings modal open or closed.</summary>
    public void Toggle()
    {
        if (isOpen)
            Close();
        else Open();
    }

    /// <summary>Processes inline exact-FPS editing and Escape dismissal while the modal is open.</summary>
    public void Update()
    {
        if (!isOpen)
            return;

        if (actions.UpdateEdit())
            return;

        if (keyboard.IsKeyPressed(Keys.Escape))
            Close();
    }
}
