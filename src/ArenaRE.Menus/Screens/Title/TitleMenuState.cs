namespace ArenaRE;

/// <summary>Interactive CD-ROM v1.07 Title Menu supporting mouse hotspots, keyboard navigation, and hotkeys.</summary>
[App]
public class TitleMenuState(
    AppArenaContent content,
    AppLaunchOptions options,
    AppMenuHost host,
    AppTitleDiskCheck diskCheck,
    AppTitleMenuRenderer renderer,
    AppTitleMenuActions actions) : State
{
    private readonly TitleMenuRuntime runtime = new();

    /// <summary>Gets whether the title menu's fade-in or fade-out transition is currently active.</summary>
    public bool IsFading => runtime.Buffers.Fade.IsFading;

    /// <summary>Gets the completed action after the exit fade finishes, or <see langword="null"/> while active.</summary>
    public MainMenuAction? CompletedAction => runtime.CompletedAction;

    /// <summary>Gets whether the classic low-disk warning dialog is currently active.</summary>
    public bool IsLowDiskWarningShown => runtime.Ui.ShowLowDiskWarning;

    /// <summary>Gets the localized low-disk warning text when active.</summary>
    public string LowDiskMessage => runtime.Ui.LowDiskMessage;

    /// <summary>Executes a title menu action directly when driven by the Modern UI overlay.</summary>
    public void ModernExecuteAction(MainMenuAction action)
    {
        if (!runtime.Buffers.Fade.IsFadingOut)
            HandleAction(action);
    }

    /// <summary>Dismisses the low-disk warning modal immediately when driven by the Modern UI overlay.</summary>
    public void ModernDismissLowDiskWarning() => runtime.Ui.ShowLowDiskWarning = false;

    /// <inheritdoc />
    public override void Load()
    {
        var title = content.Catalog.TitleSequence;
        var menuImg = host.Assets.TryGetImage(title.MainMenuImageName) ?? host.Assets.TryGetImage("STARTGAM.MNU");
        var lowSpace = !diskCheck.HasSufficientDiskSpace();
        var lowSpaceText = lowSpace
            ? content.Catalog.Tables.Domains.UiScreens.PlayUi.Hud.LowDiskSpaceMessage
            : string.Empty;

        runtime.CompletedAction = null;
        runtime.Ui = new()
        {
            MenuImage = menuImg,
            CursorPosition = new(ClassicFramebuffer.Width / 2, ClassicFramebuffer.Height / 2),
            KeyboardIndex = -1,
            ShowLowDiskWarning = lowSpace,
            LowDiskMessage = lowSpaceText,
            AwaitingMouseRelease = host.Mouse.IsMainDown(),
            FrameDelayInterval = !host.IsModernUiActive && options.InitialFrameDelay > 0
                ? options.InitialFrameDelay * WorldClock.SecondsPerPitTick
                : 0.0,
        };

        renderer.ApplyPalette(menuImg);
        host.Dissolve.Cancel();
        renderer.RenderMenuPixels(runtime.Ui, runtime.Ui.ShowLowDiskWarning, false);

        var skipEntry = actions.ConsumeSkipEntryFadeAndMusic();

        if (host.IsModernUiActive)
            runtime.Buffers.Fade.Reset();
        else if (skipEntry && host.Assets.WorldPalette != null)
            runtime.Buffers.Fade.StartDirectUpload(host.Assets.WorldPalette.Rgb6, host.Screen.PaletteRgb6);
        else runtime.Buffers.Fade.StartFadeIn(1, ClassicPaletteFade.FastFadeRetraces);

        if (!skipEntry)
            actions.OnEntered(title.IntroSongName, options.InitialFrameDelay);
    }

    /// <inheritdoc />
    public override void Update(double delta)
    {
        var fade = runtime.Buffers.Fade;
        fade.Update(delta);

        if (fade.IsFadingOut)
            return;

        if (host.IsOverlayCapturingInput || host.Overlay.IsModernUiOwningScreen)
            return;

        ref var ui = ref runtime.Ui;
        var prevCursor = ui.CursorPosition;
        ui.CursorPosition = host.CursorPosition;

        if (ui.AwaitingMouseRelease && !host.Mouse.IsMainDown() && !host.Mouse.IsSecondaryDown())
            ui.AwaitingMouseRelease = false;

        if (UpdateDissolveOrWarning(delta, ref ui))
            return;

        UpdateHoverAndKeyboardFocus(ref ui, prevCursor != ui.CursorPosition);
        var triggered = PollMenuAction(in ui);

        if (triggered.HasValue)
            HandleAction(triggered.Value);
    }

    /// <inheritdoc />
    public override void Render() => renderer.RenderFrame(runtime.Ui, runtime.Buffers.Fade);

    private bool UpdateDissolveOrWarning(double delta, ref TitleMenuUiState ui)
    {
        var controls = host.Controls;

        if (host.Dissolve.IsActive)
        {
            var skipDissolve = (host.CanAcceptRawClick && !ui.AwaitingMouseRelease && host.Mouse.IsMainPressed())
                || controls.MenuAdvance.WasPressed
                || controls.MenuConfirm.WasPressed;

            if (skipDissolve)
                host.Dissolve.Finish(host.Screen);
            else UpdateDissolvePaced(delta, ref ui);

            return true;
        }

        if (!ui.ShowLowDiskWarning)
            return false;

        var dismissed = (host.CanAcceptRawClick && !ui.AwaitingMouseRelease && host.Mouse.IsMainPressed())
            || controls.MenuConfirm.WasPressed
            || controls.MenuAdvance.WasPressed
            || controls.MenuCancel.WasPressed;

        if (dismissed)
        {
            ui.AwaitingMouseRelease = host.Mouse.IsMainDown();
            renderer.StartLowDiskDismissDissolve(ref ui, runtime.Buffers);
        }

        return true;
    }

    private void UpdateHoverAndKeyboardFocus(ref TitleMenuUiState ui, bool mouseMoved)
    {
        var regions = content.Catalog.TitleSequence.MainMenuRegions;
        var hitIndex = -1;

        for (var i = 0; i < regions.Count; i++)
        {
            if (AppMenuHost.ContainsInclusive(regions[i].Bounds, ui.CursorPosition))
            {
                hitIndex = i;
                break;
            }
        }

        if (mouseMoved && hitIndex >= 0)
            ui.KeyboardIndex = hitIndex;

        if (regions.Count == 0)
            return;

        var stepY = host.Controls.MenuNavigate.DigitalStep.Y;

        if (stepY < 0)
            ui.KeyboardIndex = ui.KeyboardIndex <= 0 ? regions.Count - 1 : ui.KeyboardIndex - 1;
        else if (stepY > 0)
            ui.KeyboardIndex = ui.KeyboardIndex < 0 ? 0 : (ui.KeyboardIndex + 1) % regions.Count;
    }

    private MainMenuAction? PollMenuAction(in TitleMenuUiState ui)
    {
        var regions = content.Catalog.TitleSequence.MainMenuRegions;
        var clicked = host.CanAcceptRawClick && !ui.AwaitingMouseRelease && host.Mouse.IsMainPressed();

        for (var i = 0; i < regions.Count; i++)
        {
            var region = regions[i];

            if (IsHotkeyPressed(region.Hotkey))
                return region.Action;

            if (clicked && AppMenuHost.ContainsInclusive(region.Bounds, ui.CursorPosition))
                return region.Action;
        }

        if (host.Controls.MenuConfirm.WasPressed && (uint)ui.KeyboardIndex < (uint)regions.Count)
            return regions[ui.KeyboardIndex].Action;

        if (host.Controls.MenuCancel.WasPressed)
            return MainMenuAction.ExitGame;

        return null;
    }

    private void HandleAction(MainMenuAction action)
    {
        actions.LogSelection(action);

        if (host.IsModernUiActive)
        {
            runtime.Buffers.Fade.Reset();
            runtime.CompletedAction = action;
            actions.ExecuteAction(action);
            return;
        }

        runtime.Buffers.Fade.StartFadeOut(() =>
        {
            runtime.CompletedAction = action;
            actions.ExecuteAction(action);
        });
    }

    private void UpdateDissolvePaced(double delta, ref TitleMenuUiState ui)
    {
        if (ui.FrameDelayInterval <= 0.0)
        {
            host.Dissolve.Update(delta);
            return;
        }

        ui.DelayAccumulator += Math.Max(0.0, delta);

        if (ui.DelayAccumulator < ui.FrameDelayInterval)
            return;

        var stepDelta = ui.DelayAccumulator;
        ui.DelayAccumulator = 0.0;
        host.Dissolve.Update(stepDelta);
    }

    private bool IsHotkeyPressed(char hotkey) => char.ToUpperInvariant(hotkey) switch
    {
        'L' => host.Keyboard.IsKeyPressed(Keys.L),
        'S' => host.Keyboard.IsKeyPressed(Keys.S),
        'E' => host.Keyboard.IsKeyPressed(Keys.E),
        _ => false,
    };
}
