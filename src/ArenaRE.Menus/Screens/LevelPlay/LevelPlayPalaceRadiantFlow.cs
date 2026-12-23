namespace ArenaRE;

/// <summary>Executes provincial palace radiant quest talk, turn-ins, scolds, and two-step Yes/No offers over 3D play.</summary>
public class LevelPlayPalaceRadiantFlow(
    WorldSession session,
    LevelPlayRenderHub render,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox)
{
    /// <summary>Runs the provincial palace radiant quest talk queue and presents the resulting 3D modal.</summary>
    public void BeginTalk()
    {
        runtime.Modal.PalaceQuestState.Reset();
        session.Quests.Slots.QuestQueue.Clear();

        if ((session.State.Flags.GameFlags & QuestRules.GameFlagDisableTalkQuests) != 0)
            return;

        var geo = session.Geography;
        var locId = (byte)(geo.Location.LocationId & 0xFF);
        var deadlines = new WorldQuestDeadlines(session.Content, session.Rng, session.Quests);
        var talkQueue = new WorldQuestTalkQueue(session.Quests, deadlines);
        var turnIn = new WorldQuestTurnIn(session.Content, session.Player, session.Quests, session.State);

        if (geo.Location.AreaKind == ArenaAreaKind.Interior && geo.Place.BuildingKind == WorldGeography.BuildingKindPalace)
            talkQueue.QueuePalaceQuestOffer();

        var turnIns = turnIn.AdvanceActiveQuests(
            locId, WorldGeography.BuildingKindPalace, 0, session.Clock.TotalMinutes, session.ActiveCityData);
        var freedPortrait = PlayPalaceQuestRules.HasFreedFacePortrait(turnIns);

        if (freedPortrait)
            session.Player.Hud.HudPortraitDirty = true;

        var outcome = talkQueue.ProcessQueuedQuestTalk(
            geo.Location.AreaKind, geo.Place.BuildingKind, locId, false, null, out var msgId, out var entry);

        if (!msgId.HasValue)
            return;

        switch (outcome)
        {
            case QuestTalkOutcome.ScoldedFailedQuest when entry.HasValue:
                ShowFailedQuestScold(entry.Value.SlotIndex, msgId.Value);
                break;
            case QuestTalkOutcome.QueueEmptyPalaceNotice:
                OpenExpandedQuestMessage(msgId.Value, BuildBasePalaceContext(default, default), false, null);
                break;
            case QuestTalkOutcome.ShowedMessage when entry.HasValue:
                var msgCtx = BuildPalaceQuestContext(entry.Value.SlotIndex, entry.Value.IsErrand, null, default, default);
                Action? onDismiss = freedPortrait
                    ? () => runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height
                    : null;
                OpenExpandedQuestMessage(msgId.Value, msgCtx, freedPortrait, onDismiss);
                break;
            case QuestTalkOutcome.OfferAccepted when entry.HasValue && !entry.Value.IsErrand:
                BeginPalaceQuestIntro(entry.Value.SlotIndex, msgId.Value, entry.Value.RawTextWord);
                break;
        }
    }

    /// <summary>Resolves the active provincial palace radiant quest Yes/No decision.</summary>
    public void ResolvePromptDecision(bool accepted)
    {
        var state = runtime.Modal.PalaceQuestState;

        if (state.Phase == PlayPalaceQuestPhase.IntroYesNo)
        {
            if (accepted)
                PresentPalaceQuestOffer(state.SlotIndex, state.OfferTextId);
            else DeclinePalaceQuestPrompt(state.SlotIndex, false);

            return;
        }

        if (state.Phase == PlayPalaceQuestPhase.OfferYesNo)
        {
            if (accepted)
                AcceptPalaceQuestOffer(state.SlotIndex, state.ExpandedDungeonName, state.TargetWorldPos);
            else DeclinePalaceQuestPrompt(state.SlotIndex, true);
        }
    }

    private void ShowFailedQuestScold(int slotIndex, ushort scoldTextId)
    {
        var ctx = BuildPalaceQuestContext(slotIndex, false, null, default, default);
        var savedSeed = session.Rng.Seed;
        string expanded;

        try
        {
            session.Rng.Seed = session.Quests.Slots.PalaceQuests[slotIndex].Header.QuestSeed;
            expanded = ExpandTextGuarded(scoldTextId, ctx);
        }
        finally
        {
            session.Rng.Seed = savedSeed;
        }

        var wrapped = TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);
        var color = PlayPalaceQuestRules.ResolveQuestMessageColor(scoldTextId, session.State.Flags.GameFlags);
        OpenPalaceMessageBox(wrapped, color, null, false);
    }

    private void BeginPalaceQuestIntro(int slotIndex, ushort introTextId, ushort offerTextId)
    {
        var ctx = BuildPalaceQuestContext(slotIndex, false, null, default, default);
        var expanded = ExpandTextGuarded(introTextId, ctx);
        var wrapWidth = PlayPalaceQuestRules.ResolveQuestAskWrapWidth(introTextId, session.State.Flags.GameFlags);
        var wrapped = TextFormattingRules.WrapDosText(expanded, wrapWidth);

        ref var palaceState = ref runtime.Modal.PalaceQuestState;
        palaceState.Phase = PlayPalaceQuestPhase.IntroYesNo;
        palaceState.SlotIndex = slotIndex;
        palaceState.OfferTextId = offerTextId;
        palaceState.ExpandedDungeonName = null;
        palaceState.TargetWorldPos = default;
        palaceState.PromptOpenCursorPos = render.Input.CursorPosition;

        ref var story = ref runtime.Modal.StoryState;
        story.PendingMainQuestCursorRegion = render.Input.ActiveCursorRegion;
        story.ActiveMainQuestPromptText = wrapped;
        renderHelper.OpenModal(ActivePlayModal.MainQuestPrompt);
    }

    private void PresentPalaceQuestOffer(int slotIndex, ushort offerTextId)
    {
        if ((uint)slotIndex >= QuestRules.QuestSlotCount)
        {
            FinishPalaceQuestPrompt();
            return;
        }

        var geo = session.Geography;
        ref readonly var rec = ref session.Quests.Slots.PalaceQuests[slotIndex];
        var currentCityPos = ShopContextSeedRules.GetCurrentCityWorldPosition(session);
        var targetPos = PlayPalaceQuestRules.ResolveTargetWorldPos(session.ActiveCityData, rec.Endpoints.TargetLocationId);
        string? dungeonName = null;

        if (rec.Header.GoalKind == QuestGoalKind.Person)
        {
            dungeonName = ExpandPersonDungeonNameGuarded(slotIndex, currentCityPos, targetPos);
            var prepared = CreatePalaceQuests().PreparePalaceQuestOffer(
                slotIndex,
                geo.Location.ProvinceIndex,
                currentCityPos,
                (byte)session.Player.Identity.Level,
                session.Player.Identity.ClassIndex,
                session.Clock.TotalMinutes,
                geo.Weather.WeatherByRegion,
                session.ActiveCityData,
                dungeonName);

            if (!prepared)
            {
                FinishPalaceQuestPrompt();
                return;
            }

            if (session.Quests.Runtime.PendingDungeonIndex is { } pendingIdx)
            {
                targetPos = PlayPalaceQuestRules.ResolveDungeonWorldPos(
                    session.ActiveCityData, geo.Location.ProvinceIndex, pendingIdx, targetPos);
            }
        }

        var offerCtx = BuildPalaceQuestContext(slotIndex, false, dungeonName, currentCityPos, targetPos);
        var expanded = ExpandTextGuarded(offerTextId, offerCtx);
        var wrapped = TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);

        ref var palaceState = ref runtime.Modal.PalaceQuestState;
        palaceState.Phase = PlayPalaceQuestPhase.OfferYesNo;
        palaceState.SlotIndex = slotIndex;
        palaceState.OfferTextId = offerTextId;
        palaceState.ExpandedDungeonName = dungeonName;
        palaceState.TargetWorldPos = targetPos;
        runtime.Modal.StoryState.ActiveMainQuestPromptText = wrapped;
        renderHelper.OpenModal(ActivePlayModal.MainQuestPrompt);
    }

    private void DeclinePalaceQuestPrompt(int slotIndex, bool freeSlot)
    {
        var openCursorPos = runtime.Modal.PalaceQuestState.PromptOpenCursorPos;
        var openCursorRegion = runtime.Modal.StoryState.PendingMainQuestCursorRegion;
        FinishPalaceQuestPrompt();
        var refusalTextId = PlayPalaceQuestRules.TextPalaceRefused;

        if (freeSlot)
            CreatePalaceQuests().DeclinePalaceQuest(slotIndex, true, out refusalTextId);

        var ctx = BuildPalaceQuestContext(slotIndex, false, null, default, default);
        OpenExpandedQuestMessage(
            refusalTextId,
            ctx,
            true,
            () => RestorePrePromptViewportCursor(openCursorPos, openCursorRegion));
    }

    private void AcceptPalaceQuestOffer(int slotIndex, string? dungeonName, Vec2i targetPos)
    {
        var openCursorPos = runtime.Modal.PalaceQuestState.PromptOpenCursorPos;
        var openCursorRegion = runtime.Modal.StoryState.PendingMainQuestCursorRegion;
        FinishPalaceQuestPrompt();
        var geo = session.Geography;
        var currentCityPos = ShopContextSeedRules.GetCurrentCityWorldPosition(session);
        var outcome = CreatePalaceQuests().AcceptPalaceQuest(
            slotIndex,
            geo.Location.ProvinceIndex,
            currentCityPos,
            (byte)session.Player.Identity.Level,
            session.Player.Identity.ClassIndex,
            session.Clock.TotalMinutes,
            geo.Weather.WeatherByRegion,
            session.ActiveCityData,
            dungeonName,
            out var updatedCityData,
            out var acceptTextId,
            out var logTextId);

        if (updatedCityData != null)
            session.SetActiveCityData(updatedCityData);

        if (outcome != QuestOfferOutcome.Accepted)
            return;

        if ((uint)slotIndex < QuestRules.QuestSlotCount
            && session.Quests.Slots.PalaceQuests[slotIndex].Header.Stage == QuestStage.Escort)
        {
            session.Player.Hud.HudPortraitDirty = true;
        }

        var acceptCtx = BuildPalaceQuestContext(slotIndex, false, dungeonName, currentCityPos, targetPos);
        var expanded = ExpandTextGuarded(acceptTextId, acceptCtx);
        var wrapped = TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);
        OpenPalaceMessageBox(
            wrapped,
            QuestRules.DefaultQuestTextColor,
            () =>
            {
                if (logTextId != 0)
                    AppendPalaceQuestLogEntry(logTextId, slotIndex, dungeonName, currentCityPos, targetPos);

                RestorePrePromptViewportCursor(openCursorPos, openCursorRegion);
            },
            true);
    }

    private void FinishPalaceQuestPrompt()
    {
        runtime.Modal.PalaceQuestState.Reset();
        ref var story = ref runtime.Modal.StoryState;
        story.ActiveMainQuestPromptText = null;
        var savedCursorRegion = story.PendingMainQuestCursorRegion;
        story.PendingMainQuestCursorRegion = -1;

        if (savedCursorRegion >= 0)
            render.Input.RestoreCursorRegion(savedCursorRegion);
    }

    private WorldPalaceQuests CreatePalaceQuests() =>
        new(session.Content, session.Quests, new WorldQuestRolls(session.Content, session.Rng, session.Quests, session.State));

    private TextExpansionContext BuildBasePalaceContext(Vec2i playerPos, Vec2i targetPos)
    {
        var ctx = new TextExpansionContext();
        ctx.Npc.SubjectGender = session.Player.Identity.IsFemale ? SubjectGender.Female : SubjectGender.Male;
        ctx.World.CityRulerSeed = session.Geography.Place.LocationNameSeed != 0
            ? session.Geography.Place.LocationNameSeed
            : session.Geography.Location.LocationSeed;
        ctx.World.ClockTotalMinutes = session.Clock.TotalMinutes;
        ctx.Place.PlayerTile = playerPos;
        ctx.Place.TargetPlace = targetPos;
        return ctx;
    }

    private TextExpansionContext BuildPalaceQuestContext(
        int slotIndex,
        bool isErrand,
        string? dungeonName,
        Vec2i playerPos,
        Vec2i targetPos)
    {
        var ctx = BuildBasePalaceContext(playerPos, targetPos);
        var binder = new WorldQuestTextBinder(session.Content, session.Rng, session.Quests, session.TextEngine);
        RunWithCompletedFlagCleared(() =>
        {
            if (isErrand)
                binder.PopulateTavernErrandTextContext(ctx, slotIndex, session.Clock.TotalMinutes);
            else binder.PopulatePalaceQuestTextContext(ctx, slotIndex, session.Clock.TotalMinutes, dungeonName);

            return 0;
        });
        ctx.Quest.Actors.RecordMode = 0;
        return ctx;
    }

    private string ExpandPersonDungeonNameGuarded(int slotIndex, Vec2i playerPos, Vec2i targetPos)
    {
        var ctx = BuildBasePalaceContext(playerPos, targetPos);
        var binder = new WorldQuestTextBinder(session.Content, session.Rng, session.Quests, session.TextEngine);
        return RunWithCompletedFlagCleared(() => binder.ExpandPersonDungeonName(slotIndex, ctx));
    }

    private string ExpandTextGuarded(int textId, TextExpansionContext ctx) =>
        RunWithCompletedFlagCleared(() => session.TextEngine.GetRandomExpandedText(textId, session.Rng, ctx));

    private T RunWithCompletedFlagCleared<T>(Func<T> action)
    {
        var savedCompleted = session.Quests.Runtime.HasCompletedPalaceQuest;
        session.Quests.Runtime.HasCompletedPalaceQuest = false;

        try
        {
            return action();
        }
        finally
        {
            session.Quests.Runtime.HasCompletedPalaceQuest = savedCompleted;
        }
    }

    private void AppendPalaceQuestLogEntry(
        int logTextId,
        int slotIndex,
        string? dungeonName,
        Vec2i playerPos,
        Vec2i targetPos)
    {
        var logCtx = BuildPalaceQuestContext(slotIndex, false, dungeonName, playerPos, targetPos);
        var dateHeader = session.TextEngine.FormatOrdinalDate(session.Clock.TotalMinutes, includeYear: true);
        var logBody = ExpandTextGuarded(logTextId, logCtx);
        QuestRules.AppendQuestLogEntry(session.State.Archive.Logbook, dateHeader, logBody);
    }

    private void RestorePrePromptViewportCursor(Vec2i openCursorPos, int openCursorRegion)
    {
        if (renderHelper.MenuHost.IsModernUiActive
            || runtime.Core.CursorFrame.LastTickSuppressViewportCursor
            || openCursorPos.Y >= LevelClassicHudRenderer.HudTopY)
        {
            return;
        }

        var framebuffer = renderHelper.MenuHost.Screen;
        render.HudRenderer.DrawCursorOverlay(framebuffer, openCursorPos, openCursorRegion);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
    }

    private void OpenExpandedQuestMessage(ushort textId, TextExpansionContext ctx, bool drawHudOnDismiss, Action? onDismiss)
    {
        var expanded = ExpandTextGuarded(textId, ctx);
        var wrapped = TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);
        var color = PlayPalaceQuestRules.ResolveQuestMessageColor(textId, session.State.Flags.GameFlags);
        OpenPalaceMessageBox(wrapped, color, onDismiss, drawHudOnDismiss);
    }

    private void OpenPalaceMessageBox(string wrappedText, byte color, Action? onDismiss, bool drawHudOnDismiss)
    {
        if (drawHudOnDismiss)
            runtime.Modal.DissolveFlags.ModalDrawHudOnDismiss = true;

        messageBox.OpenMessageBox(
            wrappedText,
            new(color, runtime.Core.CursorSave.ActiveClipBottom, 5, onDismiss, true, PlayMessageFont.Arena, null, false));
    }
}
