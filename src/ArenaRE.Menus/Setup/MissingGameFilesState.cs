namespace ArenaRE;

/// <summary>Interactive AlvorKit UI setup state shown when Arena game files are missing, auto-launching once detected.</summary>
[App]
public class MissingGameFilesState(
    IGraphicsSession graphics,
    RootScreen screen,
    RootUi ui,
    RootBlendUi blend,
    AppControls controls,
    AppOverlayInput overlayInput,
    AppMissingGameFilesController controller,
    AppMissingGameFilesMenu menu) : State
{
    private EntMut panel;

    /// <inheritdoc />
    public override void Load()
    {
        controller.Reset();
        var props = new AppMissingGameFilesProps(
            controller.GameDataDirectory,
            controller.RequestedDirectory,
            () => controller.Status,
            controller.OpenGameDataFolder,
            controller.OpenSteam,
            () => controller.TryScanAndLaunch(true),
            screen.Close);
        panel = menu.Create(ui.Default.Root, props);
    }

    /// <inheritdoc />
    public override void Unload()
    {
        if (panel.IsAlive)
            NodesRemove(ui.Default.Root, panel);
    }

    /// <inheritdoc />
    public override void Update(double time)
    {
        if (!overlayInput.IsCapturingInput)
        {
            if (controls.MenuCancel.WasPressed)
            {
                screen.Close();
                return;
            }

            if (controls.MenuRescan.WasPressed)
            {
                controller.TryScanAndLaunch(true);
                return;
            }
        }

        controller.UpdatePoll(time);
    }

    /// <inheritdoc />
    public override void Render() => graphics.Clear(blend.S.Palette.AppBackground);
}
