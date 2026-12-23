namespace ArenaRE;

/// <summary>Runs provincial palace main-quest contact dialogues, radiant quest talk, and Yes/No audience prompts over 3D play.</summary>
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
    /// <summary>Runs any pending main-quest contact dialogue for a Mages Guild or Temple keeper before opening services.</summary>
    public bool TryHandleShopMainQuestContact(ArenaShopKind shopKind)
    {
        var geo = session.Geography;
        var buildingKind = shopKind == ArenaShopKind.MagesGuild
            ? WorldGeography.BuildingKindMagesGuild
            : WorldGeography.BuildingKindTemple;
        var buildingTitle = buildingKind == WorldGeography.BuildingKindTemple ? ResolveActiveTempleName() : null;

        if (!mainQuest.IsAtMainQuestContact(geo.Location.ProvinceIndex, geo.Location.LocationName, buildingKind, buildingTitle))
            return false;

        runtime.Modal.PalaceQuestState.Reset();
        var contactRes = mainQuest.HandleMainQuestPersonMet(
            buildingKind,
            session.ActiveCityData,
            out var updatedCityData);

        if (updatedCityData != null)
            session.SetActiveCityData(updatedCityData);

        if (contactRes.Outcome is MainQuestContactOutcome.NotRelevant or MainQuestContactOutcome.Passthrough)
            return false;

        var ctx = BuildContactContext(contactRes.Stage, buildingTitle);
        runtime.Modal.StoryState.PendingPostMainQuestShopKind = shopKind;

        if (contactRes.RequiresYesNo && contactRes.TextId.HasValue)
        {
            BeginMainQuestAudiencePrompt(contactRes, ctx);
            return true;
        }

        if (contactRes.TextId.HasValue)
        {
            var expanded = session.TextEngine.GetRandomExpandedText(contactRes.TextId.Value, session.Rng, ctx);
            var wrapped = TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);
            Action onDismiss = () =>
            {
                if (contactRes.LogTextId is { } logTextId)
                    AppendLogEntry(logTextId, ctx);

                TryOpenPendingPostMainQuestShop(null);
            };
            messageBox.OpenMessageBox(
                wrapped,
                new(0x60, LevelClassicHudRenderer.HudTopY, 5, onDismiss, true, PlayMessageFont.Arena, null, false));
            return true;
        }

        if (contactRes.LogTextId.HasValue)
            AppendLogEntry(contactRes.LogTextId.Value, ctx);

        runtime.Modal.StoryState.PendingPostMainQuestShopKind = ArenaShopKind.None;
        return false;
    }

    /// <summary>Handles clicking a palace ruler, routing Imperial Palace, main-quest contact, or provincial radiant quest talk.</summary>
    public void HandlePalaceAudience()
    {
        var geo = session.Geography;

        if (geo.Location.ProvinceIndex == PlayPalaceQuestRules.ImperialProvinceIndex)
        {
            lifecycle.OpenShop(ArenaShopKind.Palace);
            return;
        }

        if (!mainQuest.IsAtMainQuestContact(geo.Location.ProvinceIndex, geo.Location.LocationName, WorldGeography.BuildingKindPalace))
        {
            CreateRadiantFlow().BeginTalk();
            return;
        }

        runtime.Modal.PalaceQuestState.Reset();
        runtime.Modal.StoryState.PendingPostMainQuestShopKind = ArenaShopKind.None;
        var contactRes = mainQuest.HandleMainQuestPersonMet(
            WorldGeography.BuildingKindPalace,
            session.ActiveCityData,
            out var updatedCityData);

        if (updatedCityData != null)
            session.SetActiveCityData(updatedCityData);

        var ctx = BuildContactContext(contactRes.Stage, null);

        if (contactRes.RequiresYesNo && contactRes.TextId.HasValue)
        {
            BeginMainQuestAudiencePrompt(contactRes, ctx);
            return;
        }

        if (contactRes.TextId.HasValue)
        {
            var expanded = session.TextEngine.GetRandomExpandedText(contactRes.TextId.Value, session.Rng, ctx);
            var wrapped = TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);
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

    /// <summary>Resolves the active Palace main-quest or radiant quest Yes/No audience prompt directly from Modern UI.</summary>
    public void ModernResolveMainQuestPrompt(bool accepted)
    {
        menuHost.Dissolve.Cancel();
        runtime.Core.Selection.Modal = ActivePlayModal.None;
        ResolvePromptDecision(accepted);
    }

    /// <summary>Polls Yes/No input on the active stacked palace audience prompt.</summary>
    public void UpdateMainQuestPromptModal()
    {
        var rects = renderHelper.ModalRenderer.Hits.MainQuestYesNoRects;
        var controls = menuHost.Controls;
        var keyboard = menuHost.Keyboard;
        var mouse = menuHost.Mouse;
        var canClick = !runtime.Core.CursorSave.AwaitingModalMouseRelease && menuHost.CanAcceptRawClick;
        var clicked = canClick && mouse.IsMainPressed();
        var cursor = render.Input.CursorPosition;
        var persistBoundedCursor = false;

        if (!menuHost.IsModernUiActive && rects.Length >= 2)
        {
            cursor = ClassicUiBoxHelper.ClampOrWarpMenuCursor(
                cursor,
                runtime.Modal.ModalCursor.ModalOpenCursorPos,
                rects[0],
                rects[^1]);
            persistBoundedCursor = true;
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
        var resolvedCursor = cursor;
        messageBox.DissolveCampMenuOut(() =>
        {
            if (persistBoundedCursor)
                render.Input.SetPendingCursorOverrideToCurrentRaw(resolvedCursor);

            ResolvePromptDecision(accepted);
        });
    }

    private LevelPlayPalaceRadiantFlow CreateRadiantFlow() => new(session, render, runtime, renderHelper, messageBox);

    private void ResolvePromptDecision(bool accepted)
    {
        if (runtime.Modal.PalaceQuestState.IsPromptActive)
            CreateRadiantFlow().ResolvePromptDecision(accepted);
        else ResolveMainQuestPromptDecision(accepted);
    }

    private void BeginMainQuestAudiencePrompt(MainQuestContactResult contactRes, TextExpansionContext ctx)
    {
        if (contactRes.LogTextId.HasValue)
            AppendLogEntry(contactRes.LogTextId.Value, ctx);

        var expanded = session.TextEngine.GetRandomExpandedText(contactRes.TextId!.Value, session.Rng, ctx);
        var wrapped = TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);
        ref var story = ref runtime.Modal.StoryState;
        story.PendingMainQuestPages = LevelPlayWorldLookup.SplitQuestPages(wrapped, linesPerPage: 10);
        story.PendingMainQuestPageIndex = 0;
        ShowMainQuestAudiencePage();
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
        var openCursorPos = runtime.Modal.ModalCursor.ModalOpenCursorPos;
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

        var templeName = story.PendingPostMainQuestShopKind == ArenaShopKind.Temple ? ResolveActiveTempleName() : null;
        var ctx = BuildContactContext(res.Stage, templeName);

        if (res.LogTextId.HasValue)
            AppendLogEntry(res.LogTextId.Value, ctx);

        if (res.TextId.HasValue)
        {
            var expanded = session.TextEngine.GetRandomExpandedText(res.TextId.Value, session.Rng, ctx);
            var wrapped = TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);
            ref var df = ref runtime.Modal.DissolveFlags;
            df.ModalHasPreSavedVram = false;
            df.ModalDrawHudOnDismiss = true;
            messageBox.OpenMessageBox(
                wrapped,
                new(
                    0x60,
                    LevelClassicHudRenderer.HudTopY,
                    5,
                    () =>
                    {
                        if (!TryOpenPendingPostMainQuestShop(openCursorPos))
                            RestorePrePromptViewportCursor(openCursorPos, savedCursorRegion);
                    },
                    true,
                    PlayMessageFont.Arena,
                    null,
                    false));
            return;
        }

        TryOpenPendingPostMainQuestShop(openCursorPos);
    }

    private bool TryOpenPendingPostMainQuestShop(Vec2i? returnCursorPos)
    {
        ref var story = ref runtime.Modal.StoryState;
        var shopKind = story.PendingPostMainQuestShopKind;

        if (shopKind == ArenaShopKind.None)
            return false;

        story.PendingPostMainQuestShopKind = ArenaShopKind.None;
        LevelPlayWorldLookup.ClearRow146(menuHost.Screen);
        LevelPlayWorldLookup.ClearRow146(runtime.Buffers.WorldHudNoCursorPixels);
        lifecycle.Handoff.PendingShopEntryHoldPixels = null;

        if (!menuHost.IsModernUiActive)
            render.Input.ArmPostShopViewCursorReset(session.Clock, returnCursorPos);

        lifecycle.OpenShop(shopKind);
        return true;
    }

    private string? ResolveActiveTempleName()
    {
        var geo = session.Geography;
        var buildingIndex = geo.Place.ActiveBuildingIndex;

        if ((uint)buildingIndex < (uint)geo.CityBuildings.Count)
        {
            var rec = geo.CityBuildings[buildingIndex];

            if (!string.IsNullOrWhiteSpace(rec.GeneratedName))
                return rec.GeneratedName;
        }

        var expanded = session.TextEngine.ExpandMacros("%tem");
        return !string.IsNullOrWhiteSpace(expanded) ? expanded.Trim() : null;
    }

    private void RestorePrePromptViewportCursor(Vec2i openCursorPos, int openCursorRegion)
    {
        if (menuHost.IsModernUiActive
            || runtime.Core.CursorFrame.LastTickSuppressViewportCursor
            || openCursorPos.Y >= LevelClassicHudRenderer.HudTopY)
        {
            return;
        }

        var framebuffer = menuHost.Screen;
        render.HudRenderer.DrawCursorOverlay(framebuffer, openCursorPos, openCursorRegion);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
    }

    private TextExpansionContext BuildContactContext(int stage, string? templeName)
    {
        var ctx = new TextExpansionContext();
        ctx.Npc.SubjectGender = session.Player.Identity.IsFemale ? SubjectGender.Female : SubjectGender.Male;
        ctx.World.CityRulerSeed = session.Geography.Place.LocationNameSeed != 0
            ? session.Geography.Place.LocationNameSeed
            : session.Geography.Location.LocationSeed;
        ctx.Artifact.MainQuestStage = Math.Clamp(stage, 0, WorldQuests.TotalStaffPieces - 1);

        if (!string.IsNullOrEmpty(templeName))
            ctx.Place.TempleName = templeName;

        return ctx;
    }

    private void AppendLogEntry(int logTextId, TextExpansionContext ctx)
    {
        var dateHeader = session.TextEngine.FormatOrdinalDate(session.Clock.TotalMinutes, includeYear: true);
        var logBody = session.TextEngine.GetRandomExpandedText(logTextId, session.Rng, ctx);
        QuestRules.AppendQuestLogEntry(session.State.Archive.Logbook, dateHeader, logBody);
    }
}
