namespace ArenaRE;

/// <summary>Executes in-place multi-floor dungeon stair reloads without fading or resetting frame counters.</summary>
[Level]
public class LevelPlayFloorChanger(
    AppMenuHost menuHost,
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRenderHub render,
    LevelPlayLootHub loot,
    LevelAutomapPersistence automap)
{
    /// <summary>Attempts to reload the target dungeon floor in-place; returns true when completed.</summary>
    public bool TryPerformInPlaceFloorChange(LevelTransitionKind kind)
    {
        if (!sim.Doors.CanPerformInPlaceFloorChange(kind))
            return false;

        int targetFloor;

        if (kind == LevelTransitionKind.StairsDown)
            targetFloor = session.Geography.Place.CurrentFloorLevel + 1;
        else if (kind == LevelTransitionKind.StairsUp && session.Geography.Place.CurrentFloorLevel > 0)
            targetFloor = session.Geography.Place.CurrentFloorLevel - 1;
        else return false;

        automap.PersistCurrentLevel();
        var motorCarry = session.State.Carryover.Motor;
        motorCarry.LastStepX = sim.Motor.Bob.LastStepX;
        motorCarry.LastStepY = sim.Motor.Bob.LastStepY;
        sim.Doors.ResetForInPlaceFloorChange();
        sim.Magic.ResetForInPlaceFloorChange();
        sim.Ai.ClearActorsForInPlaceFloorChange();
        loot.LootRegistry.ClearFloorPiles();
        session.State.Flags.UiFlags =
            (ushort)(session.State.Flags.UiFlags & ~LevelPlayFramePresenter.UiFlagQuestNoticeShown);

        if (!render.MifLoader.ReloadFloorInPlace(targetFloor, out var previousInf))
            return false;

        automap.LoadCurrentLevel();

        render.Textures.Load();
        render.LightEngine.InitializeForLevel(menuHost.Screen, previousInf);

        if (!sim.Grid.Meta.HasFog)
            render.LightEngine.ResetLightTableClear(menuHost.Screen);

        sim.Motor.ApplyInPlaceFloorChange((sim.Motor.Heading + 256) & 0x1FF);
        render.ModernRenderer?.ResetInterpolation();
        sim.Simulation.RefreshDungeonFloorMusic();
        return true;
    }
}
