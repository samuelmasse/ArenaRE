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
                LevelPlayWorldLookup.ClearRow146(renderHelper.MenuHost.Screen);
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
}
