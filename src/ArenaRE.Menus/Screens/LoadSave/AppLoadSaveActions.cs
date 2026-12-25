namespace ArenaRE;

/// <summary>Executes save-slot loading, saving, building restriction checks, disk-access dissolves, and screen exits.</summary>
[App]
public class AppLoadSaveActions(
    AppArenaContent content,
    AppSaveCatalog saveCatalog,
    AppMenuHost host,
    AppScreenHandoffState handoff,
    AppWorldLifecycle lifecycle,
    AppLoadSaveRenderer renderer)
{
    /// <summary>Gets the localized message shown when saving is prohibited in the active building interior.</summary>
    public string SaveRefusedMessage => content.Catalog.Tables.Domains.UiScreens.PlayUi.SaveAndLog.SaveRefused;

    /// <summary>Lists the current 10 save slot summaries from disk.</summary>
    public SaveSlotSummary[] ListSlots() => saveCatalog.ListSlots();

    /// <summary>Returns whether saving is permitted in the active building or title context.</summary>
    public bool CanSaveInActiveBuilding()
    {
        var worldSession = lifecycle.ActiveWorld?.Get<WorldSession>();
        return worldSession == null
            || AppSaveCatalog.CanSaveInBuilding(worldSession.Geography.Location.AreaKind, worldSession.Geography.Place.BuildingKind);
    }

    /// <summary>Executes slot <paramref name="index"/> in either Load or Save mode.</summary>
    public void ExecuteSlot(LoadSaveSession session, int index)
    {
        var buffers = session.Buffers;

        if ((uint)index >= (uint)buffers.Slots.Length)
            return;

        var slot = buffers.Slots[index];

        if (session.Ui.Mode == LoadSaveMode.Load)
        {
            ExecuteLoadSlot(session, slot);
            return;
        }

        if (!CanSaveInActiveBuilding())
        {
            session.Ui.SaveRefused = true;
            session.Ui.NoticeText = SaveRefusedMessage;
            handoff.CarriedEditBlink = 0x4087;
            return;
        }

        session.Edit = LoadSaveLabelEditor.Begin(slot.Label, handoff.CarriedEditBlink, host.Mouse.IsMainDown());
    }

    /// <summary>Processes inline save-label keyboard edits and triggers disk-access commit on Enter.</summary>
    public void UpdateLabelEntry(LoadSaveSession session)
    {
        var buffers = session.Buffers;
        ref var ui = ref session.Ui;
        ref var edit = ref session.Edit;

        if (edit.AwaitingMouseRelease)
        {
            if (!host.Mouse.IsMainDown())
                edit.AwaitingMouseRelease = false;

            return;
        }

        if (host.Keyboard.IsKeyPressed(Keys.Escape) || host.Mouse.IsSecondaryPressed())
        {
            if ((edit.BlinkCounter & 7) == 0)
                edit.CursorBlinkOn = !edit.CursorBlinkOn;

            edit.BlinkCounter = (edit.BlinkCounter + 1) & 0xFFFF;
            handoff.CarriedEditBlink = (ushort)edit.BlinkCounter;
            edit.EditingLabel = false;
            return;
        }

        LoadSaveLabelEditor.ApplyKeyEdits(host.Keyboard, ref edit);
        handoff.CarriedEditBlink = (ushort)edit.BlinkCounter;

        if (!host.Keyboard.IsKeyPressed(Keys.Enter))
            return;

        var label = LoadSaveLabelEditor.FinalizeLabel(in edit);
        edit.EditingLabel = false;

        if (!CanSaveInActiveBuilding())
        {
            ui.SaveRefused = true;
            ui.NoticeText = SaveRefusedMessage;
            handoff.CarriedEditBlink = 0x4087;
            return;
        }

        if (host.IsModernUiActive)
            CompleteSaveCommit(session, label);
        else
        {
            handoff.CarriedEditBlink = 0x4087;
            var bannerClipBottom = handoff.UseFullScreenLoadSaveBanner
                ? ClassicFramebuffer.Height
                : LevelClassicHudRenderer.HudTopY;
            renderer.StartDiskAccessBannerDissolve(buffers, ui, edit, true, false, bannerClipBottom, () =>
                buffers.Fade.StartFullHold(ClassicPaletteFade.FastFadeRetraces, () => CompleteSaveCommit(session, label)));
        }
    }

    /// <summary>Commits the active save slot with <paramref name="label"/> and returns to the game on success.</summary>
    public void CompleteSaveCommit(LoadSaveSession session, string label)
    {
        var buffers = session.Buffers;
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

    /// <summary>Exits the Load/Save screen back to gameplay or the Title Menu.</summary>
    public void ExitScreen(LoadSaveSession session)
    {
        if (!session.Ui.ReturnToTitle)
        {
            handoff.PendingSaveLoadResumePixels = host.IsModernUiActive
                ? null
                : renderer.CaptureExitResumePixels(session.Buffers, session.Ui, session.Edit);

            if (session.Ui.ReturnAction != null)
                session.Ui.ReturnAction();
            else lifecycle.ResumeCurrentLevel();

            return;
        }

        if (host.IsModernUiActive)
        {
            CompleteTitleExit(session);
            return;
        }

        lifecycle.SuppressNextTitleEntryFadeAndMusic();
        CompleteTitleExit(session);
    }

    private void ExecuteLoadSlot(LoadSaveSession session, SaveSlotSummary slot)
    {
        if (!slot.HasSaveData)
        {
            var missing = content.Catalog.Tables.Domains.UiScreens.PlayUi.SaveAndLog.MissingSave;
            session.Ui.NoticeText = missing;

            if (!host.IsModernUiActive)
                renderer.StartNoticeDissolveIn(session.Buffers, session.Ui, session.Edit, missing, false);

            return;
        }

        lifecycle.StopMusicForSaveLoad();

        if (host.IsModernUiActive)
        {
            handoff.PendingSaveLoadResumePixels = null;
            handoff.PreserveClassicInGameLoadQuirks = false;

            if (!lifecycle.TryLoadSaveSlot(slot))
                session.Ui.NoticeText = "Error loading saved game.";

            return;
        }

        handoff.PreserveClassicInGameLoadQuirks = !session.Ui.ReturnToTitle;
        StartClassicLoadTransition(session, slot);
    }

    private void StartClassicLoadTransition(LoadSaveSession session, SaveSlotSummary slot)
    {
        var buffers = session.Buffers;

        if (session.Ui.ReturnToTitle)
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
        renderer.StartDiskAccessBannerDissolve(buffers, session.Ui, session.Edit, false, true, bannerClipBottom, () =>
        {
            handoff.PendingSaveLoadResumePixels = [.. buffers.DissolveToPixels];

            if (!lifecycle.TryLoadSaveSlot(slot))
            {
                handoff.PendingSaveLoadResumePixels = null;
                session.Ui.NoticeText = "Error loading saved game.";
            }
        });
    }

    private void CompleteTitleExit(LoadSaveSession session)
    {
        if (session.Ui.ReturnAction != null)
            session.Ui.ReturnAction();
        else if (session.Ui.ReturnToTitle)
            lifecycle.ReturnToTitleMenu();
        else lifecycle.EnterActiveLevel();
    }
}
