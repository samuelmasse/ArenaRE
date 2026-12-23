namespace ArenaRE;

/// <summary>Handles deferred sprite click presentation, riddle opening, town welcome notices, and shaken cursor blits.</summary>
[Level]
public class LevelPlayFramePresenter(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayAudioController audioController,
    LevelPlayTickActionCoordinator tickActions)
{
    internal const ushort PendingFlagQuestScene = 0x0200;
    internal const ushort UiFlagQuestNoticeShown = 0x0400;

    private const ushort HolidayTextBase = 0x002F;
    private const ushort QuestNoticeTextId = 0x05A6;
    private const int FirstCreatureItemId = 32;
    private const int CreatureItemIdEndExclusive = 82;
    private const int QuestNoticeMonsterSuppressLimit = 0x18;
    private const byte SurrenderClassicTextColor = 0x3E;

    /// <summary>Drains sounds, optionally advances PIT ticks, updates music, and optionally checks post-tick events.</summary>
    public void FinishTickTail(bool advancePit, bool updateMusic, bool checkPostTick)
    {
        if (advancePit)
            session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);

        audioController.DrainLevelSounds();

        if (updateMusic)
            audioController.UpdateDynamicMusic();

        if (checkPostTick)
            tickActions.CheckPostTickEvents();
    }

    /// <summary>Resolves a deferred sprite click from the previous tick; returns true if the tick ended early.</summary>
    public bool TryPresentDeferredActorClick(
        Vec2i deferredActorClick,
        Vec2i prePhysicsTile,
        int tickStartHudDirtySerial,
        bool suppressViewportCursor)
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;
        var render = renderHelper.RenderHub;
        framebuffer.Pixels.CopyTo(bufs.ModalDissolveFromPixels);

        ref var df = ref runtime.Modal.DissolveFlags;
        df.ModalHasPreSavedVram = true;
        df.ModalDrawHudOnDismiss = false;
        df.ModalPresentShakenOnDismiss = true;

        ref var mc = ref runtime.Modal.ModalCursor;
        mc.ModalOpenCursorPos = deferredActorClick;
        mc.ModalOpenCursorRegion = render.Input.ActiveCursorRegion;

        render.HudRenderer.RenderHud(
            bufs.DrawPage,
            deferredActorClick,
            true,
            render.Input.ActiveCursorRegion,
            HudRenderOptions.OverlaysAtTileNoPartyFacesOrEffectMessage(prePhysicsTile));
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, 0);
        render.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;

        sim.Motor.Messages.StepPreClickTimers(prePhysicsTile);

        if (tickActions.HandleDeferredActorOrObjectClick(deferredActorClick))
        {
            sim.Motor.Messages.StepEffectMessageTimer();
            CompleteHandledDeferredActorClick(framebuffer, bufs);
            return true;
        }

        render.HudRenderer.DrawEffectMessage(bufs.DrawPage, prePhysicsTile);
        sim.Motor.Messages.StepEffectMessageTimer();

        var lowHpInterfaceRedraw = sim.Combat.LowHpRedrawSerial != runtime.Core.Timing.LastLowHpRedrawSerial;
        runtime.Core.Timing.LastLowHpRedrawSerial = sim.Combat.LowHpRedrawSerial;
        var hudInterfaceRedraw = lowHpInterfaceRedraw || session.Player.Hud.HudPortraitDirtySerial != tickStartHudDirtySerial;

        df.ModalHasPreSavedVram = false;
        df.ModalPresentShakenOnDismiss = false;
        mc.ModalOpenCursorRegion = -1;
        var deferredShake = renderHelper.ResolvePresentViewShake();

        if (hudInterfaceRedraw)
            RedrawHudInterface(framebuffer, bufs.DrawPage, lowHpInterfaceRedraw, deferredShake);

        render.HudRenderer.DrawPartyFaces(bufs.DrawPage);
        LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);

        if (deferredShake != 0 && runtime.Core.LoadFlags.HasPreviewOnlyFrame)
            framebuffer.Pixels[..(LevelClassic3DRenderer.ViewportHeight * ClassicFramebuffer.Width)].Clear();

        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, deferredShake);
        render.ModernRenderer?.CommitPresentedSnapshot();
        runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        DrawNormalFrameCursor(
            framebuffer, bufs, deferredShake, suppressViewportCursor, suppressViewportCursor, lowHpInterfaceRedraw, hudInterfaceRedraw);
        return false;
    }

    /// <summary>Presents a normal gameplay frame, handling riddles, HUD redraws, town welcome boxes, and software cursors.</summary>
    public bool TryPresentNormalFrame(
        Vec2i prePhysicsTile,
        int tickStartHudDirtySerial,
        bool suppressViewportCursor,
        bool suppressBarCursor,
        bool preMenuOverlaysDrawn)
    {
        var render = renderHelper.RenderHub;
        var framebuffer = renderHelper.MenuHost.Screen;
        var bufs = runtime.Buffers;

        if (TryOpenPendingRiddle(framebuffer, bufs, prePhysicsTile))
            return true;

        var willOpenLevelUp = sim.ClockAndRest.HasPendingLevelUp;
        var willOpenSurrender = sim.Combat.HasPendingSurrenderMessage;
        var hasQuestSceneFlag = (session.State.Flags.PendingFlags & PendingFlagQuestScene) != 0;
        session.State.Flags.PendingFlags = (ushort)(session.State.Flags.PendingFlags & ~PendingFlagQuestScene);

        var willOpenQuestSense = hasQuestSceneFlag
            && (session.State.Flags.UiFlags & UiFlagQuestNoticeShown) == 0
            && !IsQuestCreatureFlatSuppressed()
            && session.TextEngine.IsLoaded;
        var willOpenHoliday = TryResolvePendingHoliday(out var holidayIndex);

        var drawCompass = !sim.ClockAndRest.IsResting;

        if (preMenuOverlaysDrawn)
        {
            render.HudRenderer.DrawPostMenuOverlays(
                bufs.DrawPage, prePhysicsTile, !willOpenLevelUp && !willOpenSurrender, drawCompass);
        }
        else
        {
            var hudOptions = willOpenSurrender || willOpenQuestSense || willOpenHoliday
                ? HudRenderOptions.OverlaysAtTileNoPartyFacesOrEffectMessage(prePhysicsTile)
                : willOpenLevelUp
                    ? HudRenderOptions.OverlaysAtTileNoEffectMessage(prePhysicsTile)
                    : HudRenderOptions.OverlaysAtTile(prePhysicsTile);

            if (!drawCompass)
                hudOptions = hudOptions with { DrawCompass = false };

            render.HudRenderer.RenderHud(
                bufs.DrawPage,
                render.Input.CursorPosition,
                true,
                render.Input.ActiveCursorRegion,
                hudOptions);
        }

        var willOpenTownWelcome = IsTownWelcomePending();
        var lowHpInterfaceRedraw = sim.Combat.LowHpRedrawSerial != runtime.Core.Timing.LastLowHpRedrawSerial;
        runtime.Core.Timing.LastLowHpRedrawSerial = sim.Combat.LowHpRedrawSerial;
        var hudInterfaceRedraw = lowHpInterfaceRedraw || session.Player.Hud.HudPortraitDirtySerial != tickStartHudDirtySerial;

        var rowStart = (LevelClassicHudRenderer.HudTopY - 1) * ClassicFramebuffer.Width;
        bufs.DrawPage.Pixels.Slice(rowStart, ClassicFramebuffer.Width).CopyTo(runtime.ModalBuffers.DrawPageRow146Scratch);
        sim.Motor.Messages.StepTimers(prePhysicsTile);
        var viewShake = renderHelper.ResolvePresentViewShake();

        if (hudInterfaceRedraw && !willOpenLevelUp)
            RedrawHudInterface(framebuffer, bufs.DrawPage, lowHpInterfaceRedraw, viewShake);

        if (!willOpenTownWelcome && !willOpenQuestSense && !willOpenHoliday)
            LevelPlayWorldLookup.ClearRow146(bufs.DrawPage);

        var hadRenderedWorldFrame = runtime.Core.CursorFrame.HasRenderedWorldFrame
            && !runtime.Core.LoadFlags.HasPreviewOnlyFrame;
        var isFirstTickQuestDissolve = willOpenQuestSense && (!hadRenderedWorldFrame || sim.Ai.FrameCounter <= 1);

        if (isFirstTickQuestDissolve)
        {
            var hudStart = LevelClassicHudRenderer.HudTopY * ClassicFramebuffer.Width;
            bufs.ModalDissolveFromPixels.AsSpan(0, hudStart).Clear();
            runtime.ModalBuffers.PreTickVramPixels.AsSpan(hudStart).CopyTo(bufs.ModalDissolveFromPixels.AsSpan(hudStart));
        }
        else if (willOpenQuestSense || willOpenHoliday)
        {
            runtime.ModalBuffers.PreTickVramPixels.AsSpan().CopyTo(bufs.ModalDissolveFromPixels);
        }

        if (viewShake != 0 && runtime.Core.LoadFlags.HasPreviewOnlyFrame)
            framebuffer.Pixels[..(LevelClassic3DRenderer.ViewportHeight * ClassicFramebuffer.Width)].Clear();

        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
        render.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.LoadFlags.HasPreviewOnlyFrame = false;
        runtime.Core.ModernHold.LastPrePhysicsTile = prePhysicsTile;

        if (TryOpenPendingSurrenderBox())
            return true;

        if (TryOpenHolidayBox(willOpenHoliday, holidayIndex))
            return true;

        if (TryOpenTownWelcomeBox())
            return true;

        if (TryOpenQuestSenseNoticeBox(willOpenQuestSense, willOpenQuestSense))
            return true;

        if (TryOpenPendingAmbushBox())
            return true;

        runtime.Modal.ModalCursor.ModalOpenCursorRegion = -1;
        DrawNormalFrameCursor(
            framebuffer, bufs, viewShake, suppressViewportCursor, suppressBarCursor, lowHpInterfaceRedraw, hudInterfaceRedraw && !willOpenLevelUp);
        return false;
    }

    private bool IsTownWelcomePending() =>
        sim.Grid.Meta.AreaKind != ArenaAreaKind.Wilderness
        && (session.State.Flags.GameFlags & 0x0800) != 0
        && sim.Ai.FrameCounter > 4
        && !string.IsNullOrEmpty(session.State.Flags.PendingTownWelcomeText);

    private void RedrawHudInterface(ClassicFramebuffer framebuffer, ClassicFramebuffer drawPage, bool lowHpRedraw, int viewShake)
    {
        if (lowHpRedraw)
            session.Player.Hud.HudPortraitDirty = true;

        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
        renderHelper.RenderHub.HudRenderer.DrawHudPanelAndBars(framebuffer);
        renderHelper.RenderHub.SkyRenderer.ResetWeatherDrops();

        if (viewShake != 0 && runtime.Core.CursorFrame.HasRenderedWorldFrame && !runtime.Core.LoadFlags.HasPreviewOnlyFrame)
            LevelClassic3DRenderer.PresentViewWithShake(drawPage, framebuffer, 0);
    }

    private void CompleteHandledDeferredActorClick(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs)
    {
        var deferredTrans = tickActions.ConsumePendingTransition();

        if (deferredTrans.HasValue)
            tickActions.HandleLevelTransition(deferredTrans.Value);

        if (runtime.Core.Timing.IsUnloaded && !deferredTrans.HasValue)
            LevelPlayWorldLookup.ClearRow146(bufs.WorldHudNoCursorPixels);

        if ((!deferredTrans.HasValue || deferredTrans.Value.Kind != LevelTransitionKind.OpenShopService)
            && !runtime.Core.Timing.IsUnloaded
            && runtime.Core.Selection.Modal == ActivePlayModal.None
            && !renderHelper.MenuHost.Dissolve.IsActive)
        {
            renderHelper.RenderHub.HudRenderer.DrawPartyFaces(framebuffer);
            framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        }

        if (runtime.Core.Timing.IsUnloaded || bufs.Fade.IsFadingOut)
            runtime.Modal.RestState.PendingSubstatePitTick = true;
        else session.Clock.AdvancePitTicks(LevelSimulation.PitTicksPerGameFrame);

        FinishTickTail(advancePit: false, updateMusic: true, checkPostTick: true);
    }

    private bool TryOpenPendingRiddle(ClassicFramebuffer framebuffer, LevelPlayBuffers bufs, Vec2i prePhysicsTile)
    {
        var pendingRiddle = sim.Doors.ConsumePendingRiddle();

        if (!pendingRiddle.HasValue)
            return false;

        var render = renderHelper.RenderHub;
        var viewShake = renderHelper.ResolvePresentViewShake();
        render.HudRenderer.RenderHud(
            bufs.DrawPage,
            render.Input.CursorPosition,
            true,
            render.Input.ActiveCursorRegion,
            HudRenderOptions.OverlaysForRiddle);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
        framebuffer.Pixels.CopyTo(bufs.ModalBackdropPixels);
        renderHelper.ModalRenderer.DrawRiddleQuestionOnly(bufs.DrawPage, pendingRiddle.Value);
        LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
        render.ModernRenderer?.CommitPresentedSnapshot();
        framebuffer.Pixels.CopyTo(bufs.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.ModernHold.LastPrePhysicsTile = prePhysicsTile;

        ref var mc = ref runtime.Modal.ModalCursor;
        mc.PendingRiddlePrePhysicsTile = prePhysicsTile;
        mc.ActiveRiddle = pendingRiddle.Value;
        runtime.ModalBuffers.RiddleEdit.Reset(
            string.Empty,
            newMaxLength: LevelPlayModalBuffers.MaxRiddleInputLength,
            newDigitsOnly: false,
            newEscExits: true);
        runtime.ModalBuffers.RiddleEdit.SeedCarriedBlinkCounter(render.Renderer3D.LastSpriteDstHeight);
        renderHelper.OpenModal(ActivePlayModal.RiddlePrompt);
        audioController.DrainLevelSounds();
        return true;
    }

    private bool TryResolvePendingHoliday(out int holidayIndex)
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
            new(
                QuestRules.DefaultQuestTextColor,
                LevelClassicHudRenderer.HudTopY,
                5,
                CompleteHolidayDismiss,
                true,
                PlayMessageFont.Arena,
                null,
                false));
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
        FinishTickTail(advancePit: true, updateMusic: true, checkPostTick: true);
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

        messageBox.OpenMessageBox(
            welcomeText,
            new(
                0x60,
                LevelClassicHudRenderer.HudTopY,
                5,
                CompleteTownWelcomeDismiss,
                false,
                PlayMessageFont.Arena,
                null,
                true));
        audioController.DrainLevelSounds();
        return true;
    }

    private void CompleteTownWelcomeDismiss()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        var render = renderHelper.RenderHub;
        runtime.Core.CursorSave.ActiveClipBottom = ClassicFramebuffer.Height;
        render.HudRenderer.DrawHudPanelAndBars(framebuffer);
        render.SkyRenderer.ResetWeatherDrops();
        renderHelper.RenderHudOverlaysPreservingWeapon(
            framebuffer,
            render.Input.CursorPosition,
            true,
            render.Input.ActiveCursorRegion,
            HudRenderOptions.OverlaysOnly);
        LevelPlayWorldLookup.ClearRow146(framebuffer);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick =
            render.Input.CursorPosition.Y >= LevelClassicHudRenderer.HudTopY;
        session.Quests.Runtime.AmbushCountdown = 5;
        FinishTickTail(advancePit: true, updateMusic: true, checkPostTick: true);
    }

    private bool TryOpenPendingAmbushBox()
    {
        var ambushMessage = sim.ClockAndRest.ConsumePendingAmbushMessage();

        if (string.IsNullOrEmpty(ambushMessage))
            return false;

        messageBox.OpenMessageBox(
            ambushMessage,
            new(
                QuestRules.DefaultQuestTextColor,
                LevelClassicHudRenderer.HudTopY,
                5,
                CompleteQuestModalDismiss,
                true,
                PlayMessageFont.Arena,
                null,
                false));
        audioController.DrainLevelSounds();
        return true;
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
            new(
                textColor,
                LevelClassicHudRenderer.HudTopY,
                5,
                onDismiss,
                false,
                PlayMessageFont.Arena,
                null,
                false));
        audioController.DrainLevelSounds();
        return true;
    }

    private bool TryOpenPendingSurrenderBox() => TryOpenPendingSurrenderBox(CompleteQuestModalDismiss);

    private bool TryOpenQuestSenseNoticeBox(bool hasQuestSceneFlag, bool usePreSavedVram)
    {
        if (!hasQuestSceneFlag
            || (session.State.Flags.UiFlags & UiFlagQuestNoticeShown) != 0
            || IsQuestCreatureFlatSuppressed())
        {
            return false;
        }

        session.State.Flags.UiFlags |= UiFlagQuestNoticeShown;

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
        audioController.UpdateDynamicMusic();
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
        var binder = new WorldQuestTextBinder(renderHelper.Content, session.Rng, session.Quests, session.TextEngine);
        var savedCompleted = session.Quests.Runtime.HasCompletedPalaceQuest;
        session.Quests.Runtime.HasCompletedPalaceQuest = false;

        try
        {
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
        finally
        {
            session.Quests.Runtime.HasCompletedPalaceQuest = savedCompleted;
        }
    }

    private void CompleteQuestModalDismiss()
    {
        var framebuffer = renderHelper.MenuHost.Screen;
        renderHelper.RenderHub.HudRenderer.DrawPartyFaces(framebuffer);
        LevelPlayWorldLookup.ClearRow146(framebuffer);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
        runtime.Core.CursorFrame.HasRenderedWorldFrame = true;
        runtime.Core.CursorFrame.SuppressCursorUntilNextTick = true;
        FinishTickTail(advancePit: true, updateMusic: true, checkPostTick: true);
    }

    private void DrawNormalFrameCursor(
        ClassicFramebuffer framebuffer,
        LevelPlayBuffers bufs,
        int viewShake,
        bool suppressViewportCursor,
        bool suppressBarCursor,
        bool lowHpInterfaceRedraw,
        bool hudInterfaceRedraw)
    {
        var render = renderHelper.RenderHub;
        var cursorPos = render.Input.CursorPosition;
        runtime.Core.CursorSave.LastTickHudErasedBarCursor = hudInterfaceRedraw;
        runtime.Core.CursorSave.LastTickStatusBarsOverBarCursor = false;
        ref var cf = ref runtime.Core.CursorFrame;

        if (hudInterfaceRedraw)
        {
            cf.BarCursorShown = false;
        }
        else if (!suppressBarCursor)
        {
            if (cursorPos.Y >= LevelClassicHudRenderer.HudTopY)
            {
                cf.BarCursorShown = true;
                cf.BarCursorPos = cursorPos;
            }
            else cf.BarCursorShown = false;
        }

        if (!suppressViewportCursor && cursorPos.Y < LevelClassicHudRenderer.HudTopY && viewShake != 0)
        {
            render.HudRenderer.DrawCursorOverlay(bufs.DrawPage, cursorPos, render.Input.ActiveCursorRegion);
            LevelClassic3DRenderer.PresentViewWithShake(bufs.DrawPage, framebuffer, viewShake);
            framebuffer.Pixels.CopyTo(bufs.WorldHudShakenCursorPixels);
            cf.HasShakenViewportCursorFrame = true;
            cf.LastShakenCursorPos = cursorPos;
            cf.LastShakenCursorRegion = render.Input.ActiveCursorRegion;
            return;
        }

        var cursorInBar = cursorPos.Y >= LevelClassicHudRenderer.HudTopY;
        var suppressCurrentCursor = cursorInBar ? suppressBarCursor : suppressViewportCursor;

        if (!suppressCurrentCursor
            && !lowHpInterfaceRedraw
            && !(hudInterfaceRedraw && cursorInBar))
        {
            render.HudRenderer.DrawCursorOverlay(framebuffer, cursorPos, render.Input.ActiveCursorRegion);
        }
        else if (cf.BarCursorShown)
        {
            render.HudRenderer.DrawCursorOverlay(framebuffer, cf.BarCursorPos, -1);

            if (suppressBarCursor)
            {
                render.HudRenderer.CopyStatusBarsFrom(framebuffer, bufs.WorldHudNoCursorPixels);
                runtime.Core.CursorSave.LastTickStatusBarsOverBarCursor = true;
            }
        }
    }
}
