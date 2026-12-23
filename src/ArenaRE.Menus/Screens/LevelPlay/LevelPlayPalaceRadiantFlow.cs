namespace ArenaRE;

/// <summary>Executes provincial palace radiant quest talk, turn-ins, scolds, and two-step Yes/No offers over 3D play.</summary>
[Level]
public class LevelPlayPalaceRadiantFlow(
    WorldSession session,
    LevelPlayRenderHub render,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayPalaceQuestText questText)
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

        if (msgId.HasValue)
            DispatchTalkOutcome(outcome, msgId.Value, entry, freedPortrait);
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

    private void DispatchTalkOutcome(
        QuestTalkOutcome outcome,
        ushort msgId,
        QueuedQuestEntry? entry,
        bool freedPortrait)
    {
        switch (outcome)
        {
            case QuestTalkOutcome.ScoldedFailedQuest when entry.HasValue:
                ShowFailedQuestScold(entry.Value.SlotIndex, msgId);
                break;
            case QuestTalkOutcome.QueueEmptyPalaceNotice:
                OpenExpandedQuestMessage(msgId, questText.BuildBasePalaceContext(default, default), false, null);
                break;
            case QuestTalkOutcome.ShowedMessage when entry.HasValue:
                var msgCtx = questText.BuildPalaceQuestContext(entry.Value.SlotIndex, entry.Value.IsErrand, null, default, default);
                Action? onDismiss = freedPortrait
                    ? () => runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height
                    : null;
                OpenExpandedQuestMessage(msgId, msgCtx, freedPortrait, onDismiss);
                break;
            case QuestTalkOutcome.OfferAccepted when entry.HasValue && !entry.Value.IsErrand:
                BeginPalaceQuestIntro(entry.Value.SlotIndex, msgId, entry.Value.RawTextWord);
                break;
        }
    }

    private void ShowFailedQuestScold(int slotIndex, ushort scoldTextId)
    {
        var ctx = questText.BuildPalaceQuestContext(slotIndex, false, null, default, default);
        var questSeed = session.Quests.Slots.PalaceQuests[slotIndex].Header.QuestSeed;
        var expanded = questText.ExpandTextGuardedWithSeed(questSeed, scoldTextId, ctx);
        var wrapped = TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);
        var color = PlayPalaceQuestRules.ResolveQuestMessageColor(scoldTextId, session.State.Flags.GameFlags);
        OpenPalaceMessageBox(wrapped, color, null, false);
    }

    private void BeginPalaceQuestIntro(int slotIndex, ushort introTextId, ushort offerTextId)
    {
        var ctx = questText.BuildPalaceQuestContext(slotIndex, false, null, default, default);
        var expanded = questText.ExpandTextGuarded(introTextId, ctx);
        var wrapWidth = PlayPalaceQuestRules.ResolveQuestAskWrapWidth(introTextId, session.State.Flags.GameFlags);
        var wrapped = TextFormattingRules.WrapDosText(expanded, wrapWidth);

        ref var palaceState = ref runtime.Modal.PalaceQuestState;
        palaceState.Phase = PlayPalaceQuestPhase.IntroYesNo;
        palaceState.SlotIndex = slotIndex;
        palaceState.OfferTextId = offerTextId;
        palaceState.ExpandedDungeonName = null;
        palaceState.TargetWorldPos = default;
        palaceState.PromptOpenCursorPos = render.Input.CursorPosition;

        ref var prompt = ref runtime.Modal.StoryState.MainQuestPrompt;
        prompt.SavedCursorRegion = render.Input.ActiveCursorRegion;
        prompt.ActivePromptText = wrapped;
        renderHelper.OpenModal(ActivePlayModal.MainQuestPrompt);
    }

    private void PresentPalaceQuestOffer(int slotIndex, ushort offerTextId)
    {
        if ((uint)slotIndex >= QuestRules.QuestSlotCount)
        {
            FinishPalaceQuestPrompt();
            return;
        }

        ref readonly var rec = ref session.Quests.Slots.PalaceQuests[slotIndex];
        var currentCityPos = ShopContextSeedRules.GetCurrentCityWorldPosition(session);
        var targetPos = PlayPalaceQuestRules.ResolveTargetWorldPos(session.ActiveCityData, rec.Endpoints.TargetLocationId);
        string? dungeonName = null;

        if (rec.Header.GoalKind == QuestGoalKind.Person
            && !TryPreparePersonOfferDungeon(slotIndex, currentCityPos, ref targetPos, out dungeonName))
        {
            FinishPalaceQuestPrompt();
            return;
        }

        var offerCtx = questText.BuildPalaceQuestContext(slotIndex, false, dungeonName, currentCityPos, targetPos);
        var expanded = questText.ExpandTextGuarded(offerTextId, offerCtx);
        var wrapped = TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);

        ref var palaceState = ref runtime.Modal.PalaceQuestState;
        palaceState.Phase = PlayPalaceQuestPhase.OfferYesNo;
        palaceState.SlotIndex = slotIndex;
        palaceState.OfferTextId = offerTextId;
        palaceState.ExpandedDungeonName = dungeonName;
        palaceState.TargetWorldPos = targetPos;
        runtime.Modal.StoryState.MainQuestPrompt.ActivePromptText = wrapped;
        renderHelper.OpenModal(ActivePlayModal.MainQuestPrompt);
    }

    private bool TryPreparePersonOfferDungeon(
        int slotIndex,
        Vec2i currentCityPos,
        ref Vec2i targetPos,
        out string? dungeonName)
    {
        var geo = session.Geography;
        dungeonName = questText.ExpandPersonDungeonNameGuarded(slotIndex, currentCityPos, targetPos);
        var prepared = questText.CreatePalaceQuests().PreparePalaceQuestOffer(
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
            return false;

        if (session.Quests.Runtime.PendingDungeonIndex is { } pendingIdx)
        {
            targetPos = PlayPalaceQuestRules.ResolveDungeonWorldPos(
                session.ActiveCityData, geo.Location.ProvinceIndex, pendingIdx, targetPos);
        }

        return true;
    }

    private void DeclinePalaceQuestPrompt(int slotIndex, bool freeSlot)
    {
        var openCursorPos = runtime.Modal.PalaceQuestState.PromptOpenCursorPos;
        var openCursorRegion = runtime.Modal.StoryState.MainQuestPrompt.SavedCursorRegion;
        FinishPalaceQuestPrompt();
        var refusalTextId = PlayPalaceQuestRules.TextPalaceRefused;

        if (freeSlot)
            questText.CreatePalaceQuests().DeclinePalaceQuest(slotIndex, true, out refusalTextId);

        var ctx = questText.BuildPalaceQuestContext(slotIndex, false, null, default, default);
        OpenExpandedQuestMessage(
            refusalTextId, ctx, true, () => RestorePrePromptViewportCursor(openCursorPos, openCursorRegion));
    }

    private void AcceptPalaceQuestOffer(int slotIndex, string? dungeonName, Vec2i targetPos)
    {
        var openCursorPos = runtime.Modal.PalaceQuestState.PromptOpenCursorPos;
        var openCursorRegion = runtime.Modal.StoryState.MainQuestPrompt.SavedCursorRegion;
        FinishPalaceQuestPrompt();
        var geo = session.Geography;
        var currentCityPos = ShopContextSeedRules.GetCurrentCityWorldPosition(session);
        var outcome = questText.CreatePalaceQuests().AcceptPalaceQuest(
            slotIndex, geo.Location.ProvinceIndex, currentCityPos, (byte)session.Player.Identity.Level,
            session.Player.Identity.ClassIndex, session.Clock.TotalMinutes, geo.Weather.WeatherByRegion,
            session.ActiveCityData, dungeonName, out var updatedCityData, out var acceptTextId, out var logTextId);

        if (updatedCityData != null)
            session.SetActiveCityData(updatedCityData);

        if (outcome != QuestOfferOutcome.Accepted)
            return;

        if ((uint)slotIndex < QuestRules.QuestSlotCount
            && session.Quests.Slots.PalaceQuests[slotIndex].Header.Stage == QuestStage.Escort)
        {
            session.Player.Hud.HudPortraitDirty = true;
        }

        var acceptCtx = questText.BuildPalaceQuestContext(slotIndex, false, dungeonName, currentCityPos, targetPos);
        var expanded = questText.ExpandTextGuarded(acceptTextId, acceptCtx);
        var wrapped = TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);
        OpenPalaceMessageBox(
            wrapped,
            QuestRules.DefaultQuestTextColor,
            () =>
            {
                if (logTextId != 0)
                    questText.AppendPalaceQuestLogEntry(logTextId, slotIndex, dungeonName, currentCityPos, targetPos);

                RestorePrePromptViewportCursor(openCursorPos, openCursorRegion);
            },
            true);
    }

    private void FinishPalaceQuestPrompt()
    {
        runtime.Modal.PalaceQuestState.Reset();
        ref var prompt = ref runtime.Modal.StoryState.MainQuestPrompt;
        prompt.ActivePromptText = null;
        var savedCursorRegion = prompt.SavedCursorRegion;
        prompt.SavedCursorRegion = -1;

        if (savedCursorRegion >= 0)
            render.Input.RestoreCursorRegion(savedCursorRegion);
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
        var expanded = questText.ExpandTextGuarded(textId, ctx);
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
