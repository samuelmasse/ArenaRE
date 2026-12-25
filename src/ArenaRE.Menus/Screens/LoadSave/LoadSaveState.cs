namespace ArenaRE;

/// <summary>Interactive 10-slot Load/Save screen with 47-character labels and building save restriction enforcement.</summary>
[App]
public class LoadSaveState(
    Log log,
    AppMenuHost host,
    AppLoadSaveRenderer renderer,
    AppLoadSaveActions actions) : State, ITextEntryScreen
{
    private const int SlotCount = DosSaveCodec.SlotCount;

    private readonly LoadSaveSession session = new();

    /// <inheritdoc />
    public bool IsTextEntryActive => session.Edit.EditingLabel;
    /// <summary>Gets whether the load/save screen is executing a pixel dissolve or palette hold/fade.</summary>
    public bool IsTransitioning => host.Dissolve.IsActive || session.Buffers.Fade.IsFading;
    /// <summary>Gets the live load/save session state for Modern UI inspection.</summary>
    public LoadSaveSession Session => session;
    /// <summary>Gets whether saving is permitted in the active building or title context.</summary>
    public bool CanSaveNow => !session.Ui.ReturnToTitle && session.Ui.SaveAction != null && actions.CanSaveInActiveBuilding();

    /// <summary>Switches between Save and Load tabs when in-game from Modern UI.</summary>
    public void ModernSwitchMode(LoadSaveMode mode)
    {
        if (mode == LoadSaveMode.Save && !CanSaveNow)
            return;

        session.Edit.EditingLabel = false;
        session.Ui.Mode = mode;
    }

    /// <summary>Activates slot <paramref name="index"/> (loads immediately or opens save label edit) from Modern UI.</summary>
    public void ModernActivateSlot(int index)
    {
        session.Ui.SelectedIndex = Math.Clamp(index, 0, Math.Max(0, session.Buffers.Slots.Length - 1));
        actions.ExecuteSlot(session, session.Ui.SelectedIndex);
    }

    /// <summary>Commits the active inline save label edit immediately from Modern UI.</summary>
    public void ModernCommitSaveEdit()
    {
        if (!session.Edit.EditingLabel)
            return;

        var label = LoadSaveLabelEditor.FinalizeLabel(in session.Edit);
        session.Edit.EditingLabel = false;
        actions.CompleteSaveCommit(session, label);
    }

    /// <summary>Cancels inline save label editing from Modern UI.</summary>
    public void ModernCancelEdit() => session.Edit.EditingLabel = false;

    /// <summary>Exits the Load/Save screen back to gameplay or the Title Menu.</summary>
    public void ModernExit() => actions.ExitScreen(session);

    /// <summary>Dismisses any active Save/Load notice from Modern UI.</summary>
    public void ModernDismissNotice()
    {
        session.Ui.NoticeText = null;

        if (session.Ui.SaveRefused)
            actions.ExitScreen(session);
    }

    /// <summary>Configures load vs save mode and return behavior before entering this state.</summary>
    public void Configure(LoadSaveMode mode, bool returnToTitle)
    {
        session.Ui.Mode = mode;
        session.Ui.ReturnToTitle = returnToTitle;
    }

    /// <summary>Configures the save and return callbacks provided by an active level.</summary>
    public void ConfigureSaveAction(Func<int, string, bool> saveAction, Action returnAction)
    {
        session.Ui.SaveAction = saveAction;
        session.Ui.ReturnAction = returnAction;
    }

    /// <inheritdoc />
    public override void Load()
    {
        var buffers = session.Buffers;
        ref var ui = ref session.Ui;
        ref var edit = ref session.Edit;

        buffers.Slots = actions.ListSlots();
        buffers.HasBackdrop = !ui.ReturnToTitle;

        if (buffers.HasBackdrop)
            host.Screen.Pixels.CopyTo(buffers.BackdropPixels);

        ui.SelectedIndex = 0;
        ui.CursorPos = host.CursorPosition;
        ui.NoticeText = null;
        ui.SaveRefused = false;
        edit = new() { DraftLabel = string.Empty, CursorBlinkOn = true };
        host.Dissolve.Cancel();
        buffers.PendingBannerCompleteAction = null;
        buffers.Fade.Reset();

        if (ui.ReturnToTitle && !host.IsModernUiActive)
            buffers.Fade.StartFadeIn(1, ClassicPaletteFade.FastFadeRetraces, buffers.Fade.Reset);

        if (ui.Mode == LoadSaveMode.Save && !actions.CanSaveInActiveBuilding())
        {
            ui.SaveRefused = true;
            ui.NoticeText = actions.SaveRefusedMessage;
            log.Info("Refused Save Game inside restricted building interior.");
            return;
        }

        log.Info($"Opened {ui.Mode} Game screen.");
    }

    /// <inheritdoc />
    public override void Update(double delta)
    {
        var buffers = session.Buffers;
        ref var ui = ref session.Ui;
        ref var edit = ref session.Edit;
        ui.CursorPos = host.CursorPosition;

        if (UpdateDissolveAndTimers(delta, buffers, ref edit))
            return;

        if (buffers.Fade.IsFading || host.IsOverlayCapturingInput)
            return;

        if (host.Overlay.IsModernUiOwningScreen)
        {
            if (edit.EditingLabel)
                actions.UpdateLabelEntry(session);

            return;
        }

        if (HandleNoticeDismiss(ref ui))
            return;

        if (edit.EditingLabel)
        {
            actions.UpdateLabelEntry(session);
            return;
        }

        UpdateSlotSelectionInput(buffers, ref ui);
    }

    /// <inheritdoc />
    public override void Render() => renderer.RenderFrame(session.Buffers, session.Ui, session.Edit);

    private void UpdateSlotSelectionInput(LoadSaveBuffers buffers, ref LoadSaveUiState ui)
    {
        var controls = host.Controls;
        var secondaryClick = host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed();

        if (controls.MenuCancel.WasPressed || secondaryClick)
        {
            actions.ExitScreen(session);
            return;
        }

        var stepY = controls.MenuNavigate.DigitalStep.Y;

        if (stepY < 0 && ui.SelectedIndex > 0)
            ui.SelectedIndex--;
        else if (stepY > 0 && ui.SelectedIndex + 1 < buffers.Slots.Length)
            ui.SelectedIndex++;

        if (host.CanAcceptRawClick && host.Mouse.IsMainPressed())
            HandleClick(buffers, ref ui);
        else if (controls.MenuConfirm.WasPressed)
            actions.ExecuteSlot(session, ui.SelectedIndex);
    }

    private bool UpdateDissolveAndTimers(double delta, LoadSaveBuffers buffers, ref LoadSaveEditState edit)
    {
        if (host.Dissolve.IsActive)
        {
            if (host.Dissolve.Update(delta))
            {
                buffers.DissolveToPixels.AsSpan().CopyTo(host.Screen.Pixels);
                var onDone = buffers.PendingBannerCompleteAction;
                buffers.PendingBannerCompleteAction = null;
                onDone?.Invoke();
            }

            return true;
        }

        if (host.IsModernUiActive)
            LoadSaveLabelEditor.UpdateBlink(delta, ref edit);

        buffers.Fade.Update(delta);
        return false;
    }

    private bool HandleNoticeDismiss(ref LoadSaveUiState ui)
    {
        if (string.IsNullOrEmpty(ui.NoticeText))
            return false;

        var controls = host.Controls;
        var mouseClick = host.CanAcceptRawClick && (host.Mouse.IsMainPressed() || host.Mouse.IsSecondaryPressed());

        if (controls.MenuCancel.WasPressed || controls.MenuConfirm.WasPressed || controls.MenuAdvance.WasPressed || mouseClick)
        {
            if (host.IsModernUiActive || ui.SaveRefused)
                ModernDismissNotice();
            else renderer.StartNoticeDissolveOut(session.Buffers, ui, session.Edit, ModernDismissNotice);
        }

        return true;
    }

    private void HandleClick(LoadSaveBuffers buffers, ref LoadSaveUiState ui)
    {
        for (var i = 0; i < Math.Min(SlotCount, buffers.Slots.Length); i++)
        {
            if (AppMenuHost.ContainsInclusive(AppLoadSaveRenderer.GetSlotRowRect(i), ui.CursorPos))
            {
                ui.SelectedIndex = i;
                actions.ExecuteSlot(session, i);
                return;
            }
        }
    }
}
