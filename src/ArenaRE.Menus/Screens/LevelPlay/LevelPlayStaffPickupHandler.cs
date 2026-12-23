namespace ArenaRE;

/// <summary>Handles clicking Staff of Chaos quest clues, Staff pieces, and the final Jewel of Fire flat.</summary>
[Level]
public class LevelPlayStaffPickupHandler(
    WorldSession session,
    WorldMainQuestFlow mainQuest,
    LevelPlaySimulationHub sim,
    LevelSoundQueue sounds,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlayTransitionController transitions)
{
    private const int StaffQuestFlatItemId = 13;
    private const int RescueHostageMaleItemId = 11;
    private const int RescueHostageFemaleItemId = 12;

    /// <summary>Attempts to process a Staff of Chaos quest flat interaction at <paramref name="tx"/>,<paramref name="ty"/>.</summary>
    public bool TryInteractStaffQuestFlat(int tx, int ty, int flatIdx)
    {
        if (sim.Grid.Meta.Inf == null
            || !sim.Grid.Meta.Inf.ItemFlats.TryGetValue(StaffQuestFlatItemId, out var staffFlat)
            || flatIdx != staffFlat)
        {
            return false;
        }

        session.Player.Pack.HeldKeys.Fill(0xC5);
        sounds.Enqueue("FANFARE2.VOC", 0.90f);

        if (session.Quests.MainQuest.Stage >= WorldQuests.TotalStaffPieces)
        {
            TriggerFinalJewelVictory();
            return true;
        }

        var textId = AdvanceMainQuestPickupState();

        if (textId.HasValue)
        {
            var expanded = session.TextEngine.IsLoaded
                ? session.TextEngine.GetRandomExpandedText(textId.Value, session.Rng)
                : string.Empty;
            var wrapped = TextFormattingRules.WrapDosText(expanded, 60);

            if (!string.IsNullOrEmpty(wrapped))
            {
                messageBox.OpenMessageBox(
                    wrapped,
                    new(
                        0x60,
                        ClassicFramebuffer.Height,
                        5,
                        () => RemoveStaffFlat(tx, ty, flatIdx),
                        true,
                        PlayMessageFont.Arena,
                        null,
                        false));
                return true;
            }
        }

        RemoveStaffFlat(tx, ty, flatIdx);
        return true;
    }

    /// <summary>Attempts to rescue a placed Stage 5 Palace quest hostage flat at <paramref name="tx"/>,<paramref name="ty"/>.</summary>
    public bool TryInteractRescueHostageFlat(int tx, int ty, int flatIdx)
    {
        var inf = sim.Grid.Meta.Inf;

        if (inf == null)
            return false;

        var isMaleHostage = inf.ItemFlats.TryGetValue(RescueHostageMaleItemId, out var maleFlat) && flatIdx == maleFlat;
        var isFemaleHostage = inf.ItemFlats.TryGetValue(RescueHostageFemaleItemId, out var femaleFlat) && flatIdx == femaleFlat;

        if (!isMaleHostage && !isFemaleHostage)
            return false;

        var palaceQuests = new WorldPalaceQuests(
            renderHelper.Content, session.Quests, new WorldQuestRolls(renderHelper.Content, session.Rng, session.Quests, session.State));
        var progress = palaceQuests.TakeQuestItem(
            session.Geography.Location.ProvinceIndex,
            (byte)(session.Geography.Location.LocationId & 0xFF));

        if (!progress.Matched)
            return true;

        session.Player.Hud.HudPortraitDirty = true;
        session.Quests.Slots.SyncSideQuestsView(session.Clock.TotalMinutes, session.ActiveCityData);
        var message = ExpandRescueMessage(progress.SlotIndex, progress.PickupFormat);

        if (!string.IsNullOrEmpty(message))
        {
            messageBox.OpenMessageBox(
                message,
                new(
                    QuestRules.DefaultQuestTextColor,
                    runtime.Core.CursorSave.ActiveClipBottom,
                    5,
                    () => CompleteRescueHostageDismiss(tx, ty, flatIdx),
                    false,
                    PlayMessageFont.Arena,
                    null,
                    false));
            return true;
        }

        CompleteRescueHostageDismiss(tx, ty, flatIdx);
        return true;
    }

    private void TriggerFinalJewelVictory()
    {
        var mq = session.Quests.MainQuest;
        mq.Stage = WorldQuests.GameCompletedStageSentinel;
        mq.Active = false;
        session.Quests.MainQuest = mq;
        session.Quests.GameCompleted = true;
        session.State.Save.Meta.SavedMapFlags |= 0x0080;
        session.Geography.Location.LocationKind = 0;
        session.Geography.Outdoor.Position = default;
        session.Geography.Outdoor.Heading = sim.Motor.Heading & 0x1FF;
        runtime.Modal.StoryState.PendingVictoryEnding = false;
        transitions.StartVictoryCutsceneFade();
    }

    private ushort? AdvanceMainQuestPickupState()
    {
        if (!session.Quests.MainQuest.ClueRecovered)
            return session.Quests.PickupMainQuestClueItem();

        var textId = mainQuest.CompleteStaffPiece(true);

        if (textId.HasValue)
        {
            session.State.Flags.GameFlags |= 0x8000;
            session.State.Flags.PendingFlags |= 0x0100;
        }

        return textId;
    }

    private void RemoveStaffFlat(int tx, int ty, int flatIdx)
    {
        if (sim.Grid.InBounds(tx, ty))
        {
            if ((sim.Grid.GetFloor(tx, ty) & 0xFF) != 0)
                sim.Grid.SetFloor(tx, ty, (ushort)(sim.Grid.GetFloor(tx, ty) & 0xFF00));
            else sim.Grid.SetWall(tx, ty, 0);
        }

        sim.Simulation.RemoveStaticFlat(tx, ty, flatIdx);
    }

    private string ExpandRescueMessage(int slotIndex, string? rawFormat)
    {
        if (string.IsNullOrEmpty(rawFormat))
            return string.Empty;

        var ctx = new TextExpansionContext();
        ctx.Npc.SubjectGender = session.Player.Identity.IsFemale ? SubjectGender.Female : SubjectGender.Male;
        ctx.World.CityRulerSeed = session.Geography.Place.LocationNameSeed != 0
            ? session.Geography.Place.LocationNameSeed
            : session.Geography.Location.LocationSeed;
        ctx.World.ClockTotalMinutes = session.Clock.TotalMinutes;
        var binder = new WorldQuestTextBinder(renderHelper.Content, session.Rng, session.Quests, session.TextEngine);
        binder.PopulatePalaceQuestTextContext(ctx, slotIndex, session.Clock.TotalMinutes, null);
        return session.TextEngine.ExpandMacros(rawFormat, ctx, session.Rng);
    }

    private void CompleteRescueHostageDismiss(int tx, int ty, int flatIdx)
    {
        if (sim.Grid.InBounds(tx, ty))
            sim.Grid.SetWall(tx, ty, 0);

        sim.Simulation.RemoveStaticFlat(tx, ty, flatIdx);
        var framebuffer = renderHelper.MenuHost.Screen;
        renderHelper.RenderHub.HudRenderer.DrawPartyFaces(framebuffer);
        framebuffer.Pixels.CopyTo(runtime.Buffers.WorldHudNoCursorPixels);
    }
}
