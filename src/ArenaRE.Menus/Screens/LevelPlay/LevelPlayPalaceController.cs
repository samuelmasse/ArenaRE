namespace ArenaRE;

/// <summary>Runs provincial palace main-quest contact dialogues and paginated Yes/No audience prompts over 3D play.</summary>
[Level]
public class LevelPlayPalaceController(
    AppMenuHost menuHost,
    AppWorldLifecycle lifecycle,
    WorldSession session,
    WorldMainQuestFlow mainQuest,
    LevelPlayRenderHub render,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox)
{
    /// <summary>Handles clicking a provincial palace ruler, routing either to main-quest dialogue or Palace services.</summary>
    public void HandlePalaceAudience()
    {
        var geo = session.Geography;

        if (!mainQuest.IsAtMainQuestContact(geo.Location.ProvinceIndex, geo.Location.LocationName, WorldGeography.BuildingKindPalace))
        {
            lifecycle.OpenShop(ArenaShopKind.Palace);
            return;
        }

        var contactRes = mainQuest.HandleMainQuestPersonMet(
            WorldGeography.BuildingKindPalace,
            session.ActiveCityData,
            out var updatedCityData);

        if (updatedCityData != null)
            session.SetActiveCityData(updatedCityData);

        var ctx = BuildPalaceContactContext(contactRes.Stage);

        if (contactRes.RequiresYesNo && contactRes.TextId.HasValue)
        {
            BeginMainQuestAudiencePrompt(contactRes, ctx);
            return;
        }

        if (contactRes.TextId.HasValue)
        {
            var expanded = session.TextEngine.GetRandomExpandedText(contactRes.TextId.Value, session.Rng, ctx);
            var wrapped = TextFormattingRules.WrapDosText(expanded, 60);
            Action? onDismiss = contactRes.LogTextId is { } logTextId ? () => AppendLogEntry(logTextId, ctx) : null;
            messageBox.OpenMessageBox(
                wrapped,
                new(0x60, LevelClassicHudRenderer.HudTopY, 5, onDismiss, true, PlayMessageFont.Arena, null, false));
            return;
        }

        if (contactRes.LogTextId.HasValue)
            AppendLogEntry(contactRes.LogTextId.Value, ctx);

        if (!string.IsNullOrEmpty(contactRes.AlreadyMetMessage))
        {
            messageBox.OpenMessageBox(
                contactRes.AlreadyMetMessage,
                new(0x60, LevelClassicHudRenderer.HudTopY, 5, null, true, PlayMessageFont.Teeny, null, false));
        }
    }

    private void BeginMainQuestAudiencePrompt(MainQuestContactResult contactRes, TextExpansionContext ctx)
    {
        if (contactRes.LogTextId.HasValue)
            AppendLogEntry(contactRes.LogTextId.Value, ctx);

        var expanded = session.TextEngine.GetRandomExpandedText(contactRes.TextId!.Value, session.Rng, ctx);
        var wrapped = TextFormattingRules.WrapDosText(expanded, 60);
        ref var story = ref runtime.Modal.StoryState;
        story.PendingMainQuestPages = LevelPlayWorldLookup.SplitQuestPages(wrapped, linesPerPage: 10);
        story.PendingMainQuestPageIndex = 0;
        ShowMainQuestAudiencePage();
    }

    /// <summary>Resolves the active Palace main-quest Yes/No audience prompt directly from Modern UI.</summary>
    public void ModernResolveMainQuestPrompt(bool accepted)
    {
        menuHost.Dissolve.Cancel();
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        ResolveMainQuestPromptDecision(accepted);
    }

    /// <summary>Polls Yes/No input on the final stacked main-quest audience prompt.</summary>
    public void UpdateMainQuestPromptModal()
    {
        var rects = renderHelper.ModalRenderer.Hits.MainQuestYesNoRects;
        var controls = menuHost.Controls;
        var keyboard = menuHost.Keyboard;
        var mouse = menuHost.Mouse;
        var canClick = !runtime.Core.CursorSave.AwaitingModalMouseRelease && menuHost.CanAcceptRawClick;
        var clicked = canClick && mouse.IsMainPressed();
        var cursor = render.Input.CursorPosition;

        if (!menuHost.IsModernUiActive && rects.Length >= 2)
        {
            cursor = ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                cursor,
                runtime.Modal.ModalCursor.ModalOpenCursorPos,
                rects[0],
                rects[^1]);
        }

        var chooseYes = controls.MenuYes.WasPressed
            || keyboard.IsKeyPressed(Keys.D1)
            || (clicked && rects.Length >= 1 && AppMenuHost.ContainsInclusive(rects[0], cursor));
        var chooseNo = controls.MenuNo.WasPressed
            || keyboard.IsKeyPressed(Keys.D2)
            || controls.MenuCancel.WasPressed
            || (canClick && mouse.IsSecondaryPressed())
            || (clicked && rects.Length >= 2 && AppMenuHost.ContainsInclusive(rects[1], cursor));

        if (!chooseYes && !chooseNo)
            return;

        var accepted = chooseYes;
        messageBox.DissolveCampMenuOut(() => ResolveMainQuestPromptDecision(accepted));
    }

    private void ShowMainQuestAudiencePage()
    {
        ref var story = ref runtime.Modal.StoryState;

        if (story.PendingMainQuestPages == null || story.PendingMainQuestPageIndex >= story.PendingMainQuestPages.Length)
        {
            story.PendingMainQuestPages = null;
            return;
        }

        var pageText = story.PendingMainQuestPages[story.PendingMainQuestPageIndex];
        var isLastPage = story.PendingMainQuestPageIndex + 1 >= story.PendingMainQuestPages.Length;
        story.PendingMainQuestPageIndex++;

        if (!isLastPage)
        {
            messageBox.OpenMessageBox(
                pageText,
                new(0x60, LevelClassicHudRenderer.HudTopY, 5, ShowMainQuestAudiencePage, true, PlayMessageFont.Teeny, null, false));
            return;
        }

        story.PendingMainQuestCursorRegion = render.Input.ActiveCursorRegion;
        story.ActiveMainQuestPromptText = pageText;
        renderHelper.OpenModal(ActivePlayModal.MainQuestPrompt);
    }

    private void ResolveMainQuestPromptDecision(bool accepted)
    {
        ref var story = ref runtime.Modal.StoryState;
        story.ActiveMainQuestPromptText = null;
        story.PendingMainQuestPages = null;
        var savedCursorRegion = story.PendingMainQuestCursorRegion;
        story.PendingMainQuestCursorRegion = -1;

        if (savedCursorRegion >= 0)
            render.Input.RestoreCursorRegion(savedCursorRegion);

        var res = mainQuest.ResolveMainQuestOfferDecision(accepted, session.ActiveCityData, out var updatedCityData);

        if (updatedCityData != null)
            session.SetActiveCityData(updatedCityData);

        var ctx = BuildPalaceContactContext(res.Stage);

        if (res.LogTextId.HasValue)
            AppendLogEntry(res.LogTextId.Value, ctx);

        if (res.TextId.HasValue)
        {
            var expanded = session.TextEngine.GetRandomExpandedText(res.TextId.Value, session.Rng, ctx);
            var wrapped = TextFormattingRules.WrapDosText(expanded, 60);
            ref var df = ref runtime.Modal.DissolveFlags;
            df.ModalHasPreSavedVram = false;
            df.ModalDrawHudOnDismiss = true;
            messageBox.OpenMessageBox(
                wrapped,
                new(0x60, LevelClassicHudRenderer.HudTopY, 5, null, true, PlayMessageFont.Arena, null, false));
        }
    }

    private TextExpansionContext BuildPalaceContactContext(int stage)
    {
        var ctx = new TextExpansionContext();
        ctx.Npc.SubjectGender = session.Player.Identity.IsFemale ? SubjectGender.Female : SubjectGender.Male;
        ctx.World.CityRulerSeed = session.Geography.Place.LocationNameSeed != 0
            ? session.Geography.Place.LocationNameSeed
            : session.Geography.Location.LocationSeed;
        ctx.Artifact.MainQuestStage = Math.Clamp(stage, 0, WorldQuests.TotalStaffPieces - 1);
        return ctx;
    }

    private void AppendLogEntry(int logTextId, TextExpansionContext ctx)
    {
        var dateHeader = session.TextEngine.FormatOrdinalDate(session.Clock.TotalMinutes, includeYear: true);
        var logBody = session.TextEngine.GetRandomExpandedText(logTextId, session.Rng, ctx);
        QuestRules.AppendQuestLogEntry(session.State.Archive.Logbook, dateHeader, logBody);
    }
}
