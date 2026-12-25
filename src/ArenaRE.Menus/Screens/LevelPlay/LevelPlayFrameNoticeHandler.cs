namespace ArenaRE;

/// <summary>Evaluates and opens in-frame holiday, town welcome, quest-sense, ambush, and surrender message boxes.</summary>
[Level]
public class LevelPlayFrameNoticeHandler(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayAudioController audioController,
    LevelPlayTickActionCoordinator tickActions)
{
    private const ushort HolidayTextBase = 0x002F;
    private const ushort QuestNoticeTextId = 0x05A6;
    private const int FirstCreatureItemId = 32;
    private const int CreatureItemIdEndExclusive = 82;
    private const int QuestNoticeMonsterSuppressLimit = 0x18;
    private const byte SurrenderClassicTextColor = 0x3E;

    /// <summary>Returns whether a pending city/town arrival welcome notice will open on the current frame.</summary>
    public bool IsTownWelcomePending() =>
        sim.Grid.Meta.AreaKind != ArenaAreaKind.Wilderness
        && (session.State.Flags.GameFlags & 0x0800) != 0
        && sim.Ai.FrameCounter > 4
        && !string.IsNullOrEmpty(session.State.Flags.PendingTownWelcomeText);

    /// <summary>Returns whether a quest-sense notice box is eligible to open on the current frame.</summary>
    public bool IsQuestSensePending(bool hasQuestSceneFlag) =>
        hasQuestSceneFlag
        && (session.State.Flags.UiFlags & LevelPlayFramePresenter.UiFlagQuestNoticeShown) == 0
        && !IsQuestCreatureFlatSuppressed()
        && session.TextEngine.IsLoaded;

    /// <summary>Checks whether a city calendar holiday notice is due on the current frame.</summary>
    public bool TryResolvePendingHoliday(out int holidayIndex)
    {
        holidayIndex = -1;

        if (sim.Grid.Meta.AreaKind != ArenaAreaKind.City
            || (session.State.Flags.UiFlags & LevelClockRules.UiFlagHolidayShown) != 0
            || sim.Ai.FrameCounter <= 4
            || !session.TextEngine.IsLoaded
            || !renderHelper.Content.IsLoaded)
        {
            return false;
        }

        return session.Clock.SearchHoliday(renderHelper.Content.Catalog.Calendar, out holidayIndex);
    }

    /// <summary>Opens any pending combat surrender message box using the provided dismiss continuation.</summary>
    public bool TryOpenPendingSurrenderBox(Action onDismiss)
    {
        var surrenderMessage = sim.Combat.ConsumePendingSurrenderMessage();

        if (string.IsNullOrEmpty(surrenderMessage))
            return false;

        var textColor = renderHelper.MenuHost.IsModernUiActive
            ? QuestRules.DefaultQuestTextColor
            : SurrenderClassicTextColor;
        messageBox.OpenMessageBox(
            surrenderMessage,
            new(textColor, LevelClassicHudRenderer.HudTopY, 5, onDismiss, false, PlayMessageFont.Arena, null, false));
        audioController.DrainLevelSounds();
        return true;
    }

    /// <summary>Opens the highest-priority post-present normal-frame notice modal, if any.</summary>
    public bool TryOpenPostPresentNotice(bool willOpenHoliday, int holidayIndex, bool willOpenQuestSense) =>
        TryOpenPendingSurrenderBox(CompleteQuestModalDismiss)
        || TryOpenHolidayBox(willOpenHoliday, holidayIndex)
        || TryOpenTownWelcomeBox()
        || TryOpenQuestSenseNoticeBox(willOpenQuestSense, willOpenQuestSense)
        || TryOpenPendingAmbushBox();

    private bool TryOpenHolidayBox(bool willOpenHoliday, int holidayIndex)
    {
        if (!willOpenHoliday)
            return false;

        session.State.Flags.UiFlags |= LevelClockRules.UiFlagHolidayShown;
        var expanded = session.TextEngine.GetRandomExpandedText(HolidayTextBase + holidayIndex, session.Rng);
        var wrapped = TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);

        if (string.IsNullOrEmpty(wrapped))
            return false;

        runtime.Modal.DissolveFlags.ModalHasPreSavedVram = true;
        messageBox.OpenMessageBox(
            wrapped,
            new(QuestRules.DefaultQuestTextColor, LevelClassicHudRenderer.HudTopY, 5,
                CompleteHolidayDismiss, true, PlayMessageFont.Arena, null, false));
        audioController.DrainLevelSounds();
        return true;
    }

    private void CompleteHolidayDismiss()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        renderHelper.RenderHub.HudRenderer.DrawPartyFaces(framebuffer);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

        if (TryOpenTownWelcomeBox())
            return;

        LevelPlayWorldLookup.ClearRow146(framebuffer);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        FinishNoticeDismissTick();
    }

    private bool TryOpenTownWelcomeBox()
    {
        if (sim.Grid.Meta.AreaKind == ArenaAreaKind.Wilderness
            || (session.State.Flags.GameFlags & 0x0800) == 0
            || sim.Ai.FrameCounter <= 4)
        {
            return false;
        }

        session.State.Flags.GameFlags = (ushort)(session.State.Flags.GameFlags & ~0x0800);
        var welcomeText = session.State.Flags.PendingTownWelcomeText;
        session.State.Flags.PendingTownWelcomeText = null;

        if (string.IsNullOrEmpty(welcomeText))
            return false;

        if (!renderHelper.MenuHost.IsModernUiActive
            && (renderHelper.MenuHost.Mouse.IsMainDown() || renderHelper.MenuHost.Mouse.IsSecondaryDown()))
        {
            DismissHeldMouseTownWelcome(welcomeText);
            return true;
        }

        messageBox.OpenMessageBox(
            welcomeText,
            new(0x60, LevelClassicHudRenderer.HudTopY, 5, CompleteTownWelcomeDismiss, false, PlayMessageFont.Arena, null, true));
        audioController.DrainLevelSounds();
        return true;
    }

    private void DismissHeldMouseTownWelcome(string welcomeText)
    {
        var ui = renderHelper.MenuHost.Ui;
        var framebuffer = renderHelper.MenuHost.Screen;
        framebuffer.Pixels.CopyTo(runtime.Buffers.ModalBackdropPixels);
        ui.DrawMessageBox(
            framebuffer, ui.MarbleTiles, ui.ArenaFont, welcomeText, 0x60, 5,
            true, true, 0, 0, 0, LevelClassicHudRenderer.HudTopY, false);
        CompleteTownWelcomeDismiss();
        runtime.Core.ModernHold.HoldModalOverlayUntilNextTick = true;
    }

    private void CompleteTownWelcomeDismiss()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var render = renderHelper.RenderHub;
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
        render.HudRenderer.DrawHudPanelAndBars(framebuffer);
        render.SkyRenderer.ResetWeatherDrops();
        renderHelper.RenderHudOverlaysWithoutWeapon(
            framebuffer, render.Input.CursorPosition, true, render.Input.ActiveCursorRegion, HudRenderOptions.OverlaysOnly);
        LevelPlayWorldLookup.ClearRow146(framebuffer);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick =
            render.Input.CursorPosition.Y >= LevelClassicHudRenderer.HudTopY;
        session.Quests.Runtime.AmbushCountdown = 5;
        FinishNoticeDismissTick();
    }

    private bool TryOpenPendingAmbushBox()
    {
        var ambushMessage = sim.ClockAndRest.ConsumePendingAmbushMessage();

        if (string.IsNullOrEmpty(ambushMessage))
            return false;

        messageBox.OpenMessageBox(
            ambushMessage,
            new(QuestRules.DefaultQuestTextColor, LevelClassicHudRenderer.HudTopY, 5,
                CompleteQuestModalDismiss, true, PlayMessageFont.Arena, null, false));
        audioController.DrainLevelSounds();
        return true;
    }

    private bool TryOpenQuestSenseNoticeBox(bool hasQuestSceneFlag, bool usePreSavedVram)
    {
        if (!hasQuestSceneFlag
            || (session.State.Flags.UiFlags & LevelPlayFramePresenter.UiFlagQuestNoticeShown) != 0
            || IsQuestCreatureFlatSuppressed())
        {
            return false;
        }

        session.State.Flags.UiFlags |= LevelPlayFramePresenter.UiFlagQuestNoticeShown;

        if (!session.TextEngine.IsLoaded)
            return false;

        var noticeText = BuildQuestSenseNoticeText();

        if (string.IsNullOrEmpty(noticeText))
            return false;

        if (usePreSavedVram)
            runtime.Modal.DissolveFlags.ModalHasPreSavedVram = true;

        messageBox.OpenMessageBox(
            noticeText,
            new(
                QuestRules.DefaultQuestTextColor,
                runtime.Core.CursorSave.ActiveClipBottom,
                5,
                CompleteQuestModalDismiss,
                false,
                PlayMessageFont.Arena,
                null,
                false));
        audioController.DrainLevelSounds();
        return true;
    }

    private bool IsQuestCreatureFlatSuppressed()
    {
        var activeSlot = FindFirstActivePalaceQuestSlot();

        if (activeSlot < 0)
            return false;

        ref readonly var rec = ref session.Quests.Slots.PalaceQuests[activeSlot];

        if (rec.Header.Stage != QuestStage.Fetch)
            return false;

        var creatureKind = ResolveSensedCreatureKind();
        return creatureKind > 0 && creatureKind < QuestNoticeMonsterSuppressLimit;
    }

    private int FindFirstActivePalaceQuestSlot()
    {
        var quests = session.Quests.Slots.PalaceQuests;

        for (var i = 0; i < QuestRules.QuestSlotCount; i++)
        {
            if (quests[i].Header.Kind == QuestKind.Active)
                return i;
        }

        return -1;
    }

    private int ResolveSensedCreatureKind()
    {
        var inf = sim.Grid.Meta.Inf;

        if (inf == null)
            return 0;

        var flatNum = session.State.Carryover.FlatCreatureNumber;

        for (var itemId = FirstCreatureItemId; itemId < CreatureItemIdEndExclusive; itemId++)
        {
            if (inf.ItemFlats.TryGetValue(itemId, out var mappedFlat) && mappedFlat == flatNum)
                return itemId - (FirstCreatureItemId - 1);
        }

        return 0;
    }

    private string BuildQuestSenseNoticeText()
    {
        var ctx = new TextExpansionContext();
        ctx.Npc.SubjectGender = session.Player.Identity.IsFemale ? SubjectGender.Female : SubjectGender.Male;
        ctx.World.CityRulerSeed = session.Geography.Place.LocationNameSeed != 0
            ? session.Geography.Place.LocationNameSeed
            : session.Geography.Location.LocationSeed;
        ctx.World.ClockTotalMinutes = session.Clock.TotalMinutes;
        var activeSlot = FindFirstActivePalaceQuestSlot();
        var sensedKind = ResolveSensedCreatureKind();
        var savedCompleted = session.Quests.Runtime.HasCompletedPalaceQuest;
        session.Quests.Runtime.HasCompletedPalaceQuest = false;
        var noticeText = ExpandQuestSenseNoticeText(ctx, activeSlot, sensedKind);
        session.Quests.Runtime.HasCompletedPalaceQuest = savedCompleted;
        return noticeText;
    }

    private string ExpandQuestSenseNoticeText(TextExpansionContext ctx, int activeSlot, int sensedKind)
    {
        var binder = new WorldQuestTextBinder(renderHelper.Content, session.Rng, session.Quests, session.TextEngine);

        if (activeSlot >= 0)
        {
            binder.PopulatePalaceQuestTextContext(ctx, activeSlot, session.Clock.TotalMinutes, null);
            ctx.Quest.Actors.RecordMode = 0;

            if (sensedKind <= 0)
            {
                ref readonly var rec = ref session.Quests.Slots.PalaceQuests[activeSlot];
                sensedKind = rec.Header.Stage == QuestStage.Fetch ? rec.Detail.TargetClass : rec.Detail.MonsterType;
            }
        }

        if (sensedKind > 0)
        {
            var names = renderHelper.Content.Catalog.Tables.Text.CreatureNames;

            if ((uint)sensedKind < (uint)names.Length && !string.IsNullOrEmpty(names[sensedKind]))
                ctx.Quest.Text.QuestMonsterName = names[sensedKind];
        }

        var expanded = session.TextEngine.GetRandomExpandedText(QuestNoticeTextId, session.Rng, ctx);
        return TextFormattingRules.WrapDosText(expanded, TextFormattingRules.DefaultWrapWidth);
    }

    private void CompleteQuestModalDismiss()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        renderHelper.RenderHub.HudRenderer.DrawPartyFaces(framebuffer);
        LevelPlayWorldLookup.ClearRow146(framebuffer);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        FinishNoticeDismissTick();
    }

    private void FinishNoticeDismissTick()
    {
        session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);
        audioController.DrainLevelSounds();
        audioController.UpdateDynamicMusic();
        tickActions.CheckPostTickEvents();
    }
}
