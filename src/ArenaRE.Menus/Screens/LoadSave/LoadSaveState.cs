namespace ArenaRE;

/// <summary>Interactive 10-slot Load/Save screen with 47-character labels and building save restriction enforcement.</summary>
[App]
public class LoadSaveState(
    Log log,
    AppArenaContent content,
    AppSaveCatalog saveCatalog,
    AppMenuHost host,
    AppScreenHandoffState handoff,
    AppWorldLifecycle lifecycle,
    AppLoadSaveRenderer renderer) : State, ITextEntryScreen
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
    public bool CanSaveNow => !session.Ui.ReturnToTitle && session.Ui.SaveAction != null && CanSaveInActiveBuilding();

    /// <summary>Switches between Save and Load tabs when in-game from Modern UI.</summary>
    public void ModernSwitchMode(LoadSaveMode mode)
    {
        if (mode == LoadSaveMode.Save && !CanSaveNow) return;
        session.Edit.EditingLabel = false;
        session.Ui.Mode = mode;
    }

    /// <summary>Activates slot <paramref name="index"/> (loads immediately or opens save label edit) from Modern UI.</summary>
    public void ModernActivateSlot(int index)
    {
        session.Ui.SelectedIndex = Math.Clamp(index, 0, Math.Max(0, session.Buffers.Slots.Length - 1));
        ExecuteSlot(session.Ui.SelectedIndex, session.Buffers, ref session.Ui, ref session.Edit);
    }

    /// <summary>Commits the active inline save label edit immediately from Modern UI.</summary>
    public void ModernCommitSaveEdit()
    {
        if (!session.Edit.EditingLabel) return;
        var label = LoadSaveLabelEditor.FinalizeLabel(in session.Edit);
        session.Edit.EditingLabel = false;
        CompleteSaveCommit(session.Buffers, label);
    }
    /// <summary>Cancels inline save label editing from Modern UI.</summary>
    public void ModernCancelEdit() => session.Edit.EditingLabel = false;
    /// <summary>Exits the Load/Save screen back to gameplay or the Title Menu.</summary>
    public void ModernExit() => ExitScreen(session.Buffers, in session.Ui);
    /// <summary>Dismisses any active Save/Load notice from Modern UI.</summary>
    public void ModernDismissNotice()
    {
        session.Ui.NoticeText = null;

        if (session.Ui.SaveRefused)
            ExitScreen(session.Buffers, in session.Ui);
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

        buffers.Slots = saveCatalog.ListSlots();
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

        if (ui.ReturnToTitle && !host.IsModernUiActive)
            buffers.Fade.StartFadeIn();
        else buffers.Fade.Reset();

        if (ui.Mode == LoadSaveMode.Save && !CanSaveInActiveBuilding())
        {
            ui.SaveRefused = true;
            ui.NoticeText = content.Catalog.Tables.Domains.UiScreens.PlayUi.SaveAndLog.SaveRefused;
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

        if (buffers.Fade.IsFadingOut || buffers.Fade.IsFullHold)
            return;

        if (host.IsOverlayCapturingInput)
            return;

        if (host.Overlay.IsModernUiOwningScreen)
        {
            if (edit.EditingLabel)
                UpdateLabelEntry(buffers, ref ui, ref edit);

            return;
        }

        if (HandleNoticeDismiss(ref ui))
            return;

        if (edit.EditingLabel)
        {
            UpdateLabelEntry(buffers, ref ui, ref edit);
            return;
        }

        var controls = host.Controls;
        var secondaryClick = host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed();

        if (controls.MenuCancel.WasPressed || secondaryClick)
        {
            ExitScreen(buffers, in ui);
            return;
        }

        var stepY = controls.MenuNavigate.DigitalStep.Y;

        if (stepY < 0 && ui.SelectedIndex > 0)
            ui.SelectedIndex--;
        else if (stepY > 0 && ui.SelectedIndex + 1 < buffers.Slots.Length)
            ui.SelectedIndex++;

        if (host.CanAcceptRawClick && host.Mouse.IsMainPressed())
            HandleClick(buffers, ref ui, ref edit);
        else if (controls.MenuConfirm.WasPressed)
            ExecuteSlot(ui.SelectedIndex, buffers, ref ui, ref edit);
    }

    /// <inheritdoc />
    public override void Render() => renderer.RenderFrame(session.Buffers, session.Ui, session.Edit);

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
            ModernDismissNotice();

        return true;
    }

    private bool CanSaveInActiveBuilding()
    {
        var worldSession = lifecycle.ActiveWorld?.Get<WorldSession>();
        return worldSession == null
            || AppSaveCatalog.CanSaveInBuilding(worldSession.Geography.Location.AreaKind, worldSession.Geography.Place.BuildingKind);
    }

    private void HandleClick(LoadSaveBuffers buffers, ref LoadSaveUiState ui, ref LoadSaveEditState edit)
    {
        for (var i = 0; i < Math.Min(SlotCount, buffers.Slots.Length); i++)
        {
            if (AppMenuHost.ContainsInclusive(AppLoadSaveRenderer.GetSlotRowRect(i), ui.CursorPos))
            {
                ui.SelectedIndex = i;
                ExecuteSlot(i, buffers, ref ui, ref edit);
                return;
            }
        }
    }

    private void ExecuteSlot(int index, LoadSaveBuffers buffers, ref LoadSaveUiState ui, ref LoadSaveEditState edit)
    {
        if ((uint)index >= (uint)buffers.Slots.Length)
            return;

        var slot = buffers.Slots[index];

        if (ui.Mode == LoadSaveMode.Load)
        {
            ExecuteLoadSlot(slot, buffers, ref ui, in edit);
            return;
        }

        if (!CanSaveInActiveBuilding())
        {
            ui.SaveRefused = true;
            ui.NoticeText = content.Catalog.Tables.Domains.UiScreens.PlayUi.SaveAndLog.SaveRefused;
            return;
        }

        edit = LoadSaveLabelEditor.Begin(slot.Label);
    }

    private void ExecuteLoadSlot(SaveSlotSummary slot, LoadSaveBuffers buffers, ref LoadSaveUiState ui, in LoadSaveEditState edit)
    {
        if (!slot.HasSaveData)
        {
            ui.NoticeText = content.Catalog.Tables.Domains.UiScreens.PlayUi.SaveAndLog.MissingSave;
            return;
        }

        lifecycle.StopMusicForSaveLoad();

        if (host.IsModernUiActive)
        {
            handoff.PendingSaveLoadResumePixels = null;

            if (!lifecycle.TryLoadSaveSlot(slot))
                session.Ui.NoticeText = "Error loading saved game.";

            return;
        }

        if (ui.ReturnToTitle)
        {
            buffers.Fade.StartFadeOut(() =>
            {
                if (!lifecycle.TryLoadSaveSlot(slot))
                {
                    buffers.Fade.StartFadeIn();
                    session.Ui.NoticeText = "Error loading saved game.";
                }
            });
            return;
        }

        var bannerClipBottom = handoff.UseFullScreenLoadSaveBanner
            ? ClassicFramebuffer.Height
            : LevelClassicHudRenderer.HudTopY;
        renderer.StartDiskAccessBannerDissolve(buffers, ui, edit, false, true, bannerClipBottom, () =>
        {
            handoff.PendingSaveLoadResumePixels = [.. buffers.DissolveToPixels];

            if (!lifecycle.TryLoadSaveSlot(slot))
            {
                handoff.PendingSaveLoadResumePixels = null;
                session.Ui.NoticeText = "Error loading saved game.";
            }
        });
    }

    private void UpdateLabelEntry(LoadSaveBuffers buffers, ref LoadSaveUiState ui, ref LoadSaveEditState edit)
    {
        if (host.Keyboard.IsKeyPressed(Keys.Escape) || host.Mouse.IsSecondaryPressed())
        {
            edit.EditingLabel = false;
            return;
        }

        LoadSaveLabelEditor.ApplyKeyEdits(host.Keyboard, ref edit);

        if (!host.Keyboard.IsKeyPressed(Keys.Enter))
            return;

        var label = LoadSaveLabelEditor.FinalizeLabel(in edit);
        edit.EditingLabel = false;

        if (!CanSaveInActiveBuilding())
        {
            ui.SaveRefused = true;
            ui.NoticeText = content.Catalog.Tables.Domains.UiScreens.PlayUi.SaveAndLog.SaveRefused;
            return;
        }

        if (host.IsModernUiActive)
            CompleteSaveCommit(buffers, label);
        else
        {
            var bannerClipBottom = handoff.UseFullScreenLoadSaveBanner
                ? ClassicFramebuffer.Height
                : LevelClassicHudRenderer.HudTopY;
            renderer.StartDiskAccessBannerDissolve(buffers, ui, edit, true, false, bannerClipBottom, () =>
                buffers.Fade.StartFullHold(ClassicPaletteFade.FastFadeRetraces, () => CompleteSaveCommit(buffers, label)));
        }
    }

    private void CompleteSaveCommit(LoadSaveBuffers buffers, string label)
    {
        handoff.PendingSaveLoadResumePixels = host.IsModernUiActive ? null : [.. buffers.DissolveToPixels];
        var saveAction = session.Ui.SaveAction;

        if (saveAction != null && saveAction(session.Ui.SelectedIndex, label))
        {
            buffers.Slots = saveCatalog.ListSlots();

            if (session.Ui.ReturnAction != null)
                session.Ui.ReturnAction();
            else lifecycle.EnterActiveLevel();
        }
        else
        {
            handoff.PendingSaveLoadResumePixels = null;
            session.Ui.NoticeText = "Unable to save game.";
        }
    }

    private void ExitScreen(LoadSaveBuffers buffers, in LoadSaveUiState ui)
    {
        if (!ui.ReturnToTitle)
        {
            if (ui.ReturnAction != null)
                ui.ReturnAction();
            else lifecycle.ResumeCurrentLevel();

            return;
        }

        if (host.IsModernUiActive)
        {
            CompleteTitleExit();
            return;
        }

        buffers.Fade.StartFadeOut(CompleteTitleExit);
    }

    private void CompleteTitleExit()
    {
        if (session.Ui.ReturnAction != null)
            session.Ui.ReturnAction();
        else if (session.Ui.ReturnToTitle)
            lifecycle.ReturnToTitleMenu();
        else lifecycle.EnterActiveLevel();
    }
}
