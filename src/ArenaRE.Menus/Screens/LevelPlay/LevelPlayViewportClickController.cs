namespace ArenaRE;

/// <summary>Dispatches physics-phase viewport clicks (doors, walls, pending casts, and deferred sprite clicks).</summary>
[Level]
public class LevelPlayViewportClickController(
    WorldSession session,
    LevelPlaySimulationHub sim,
    LevelPlayRuntime runtime,
    LevelPlayRenderHelper renderHelper,
    LevelPlayMessageBoxController messageBox,
    LevelPlaySpriteClickController spriteClick)
{
    /// <summary>Processes a physics-phase left click or Modern interact against walls, doors, and sprites.</summary>
    public bool HandlePhysicsPhaseViewportClick(Vec2i clickPos, bool fromModernInteract)
    {
        if (sim.Magic.HasPendingCast
            && sim.Magic.PendingTargetKind != MagicCastTargetKind.Touch
            && sim.Magic.ResolvePendingCast(renderHelper.RenderHub.Input.ResolveAimCursorX(clickPos.X)))
            return false;

        if ((session.Player.Status.StatusFlags & WorldPlayer.StatusFlagParalyzed) != 0)
            return false;

        var r3d = renderHelper.RenderHub.Renderer3D;

        if (TryHandleArmedWorldSpellClick(r3d, clickPos))
            return false;

        if (TryPickWallOrDoor(r3d, clickPos, out var wallHit))
        {
            if (wallHit.Kind == Classic3DPickKind.Door && sim.Doors.TryInteractDoorAt(wallHit.Tile.X, wallHit.Tile.Y))
                return FlushPendingDoorModal(LevelClassicHudRenderer.HudTopY);

            if (wallHit.Kind == Classic3DPickKind.Wall && sim.Doors.TryInteractWallAt(wallHit.Tile.X, wallHit.Tile.Y))
                return FlushPendingDoorModal(LevelClassicHudRenderer.HudTopY);
        }

        if (!fromModernInteract)
        {
            runtime.Core.LatchedInput.PendingActorClickPos = clickPos;
            return false;
        }

        if (spriteClick.TryOpenNearbyLootPile() || spriteClick.TryTalkToNearbyTownsfolk())
            return runtime.Core.Selection.Modal != ActivePlayModal.None || renderHelper.MenuHost.Dissolve.IsActive;

        if (sim.Doors.TryInteractAhead())
            return FlushPendingDoorModal(LevelClassicHudRenderer.HudTopY);

        if (renderHelper.MenuHost.Overlay.IsModernUiOwningScreen
            && (r3d.TryPickSpriteAt(clickPos, out _, expandPx: 0)
                || r3d.TryPickSpriteAt(clickPos, out _, expandPx: 6)))
        {
            runtime.Core.LatchedInput.PendingActorClickPos = clickPos;
        }

        return false;
    }

    /// <summary>Returns whether a deferred click position currently hits a rendered sprite, actor, or flat.</summary>
    public bool HasDeferredSpriteHit(Vec2i clickPos) => spriteClick.HasDeferredSpriteHit(clickPos);

    /// <summary>Delegates deferred sprite/actor/flat click resolution to <see cref="LevelPlaySpriteClickController"/>.</summary>
    public bool HandleDeferredActorOrObjectClick(Vec2i clickPos) =>
        spriteClick.HandleDeferredActorOrObjectClick(clickPos);

    private bool TryHandleArmedWorldSpellClick(LevelClassic3DRenderer r3d, Vec2i clickPos)
    {
        if (sim.Magic.WallSpellCount < 0)
        {
            if (TryPickWallOrDoor(r3d, clickPos, out var hit))
                return sim.Magic.TryApplyWallSpellAt(hit.Tile.X, hit.Tile.Y);

            return false;
        }

        if (sim.Magic.WallSpellCount > 0)
        {
            if (r3d.TryPickFloorTileAt(clickPos, out var floorTile))
                return sim.Magic.TryApplyWallSpellAt(floorTile.X, floorTile.Y);

            sim.Magic.ShowSpellFailed();
            return false;
        }

        if (sim.Motor.Position.Z > 0 && sim.Magic.FloorSpellCount != 0)
        {
            if (r3d.TryPickFloorTileAt(clickPos, out var floorTile))
                return sim.Magic.TryApplyFloorSpellAt(floorTile.X, floorTile.Y);

            sim.Magic.ShowSpellFailed();
            return false;
        }

        if (sim.Magic.OpenSpellPower != 0)
        {
            if (TryPickWallOrDoor(r3d, clickPos, out var hit) && hit.Kind == Classic3DPickKind.Door)
                return sim.Magic.TryApplyOpenSpellAt(hit.Tile.X, hit.Tile.Y);

            return false;
        }

        if (sim.Magic.LockSpellLevel != 0)
        {
            if (TryPickWallOrDoor(r3d, clickPos, out var hit) && hit.Kind == Classic3DPickKind.Door)
                sim.Magic.TryApplyLockSpellAt(hit.Tile.X, hit.Tile.Y);

            return false;
        }

        return false;
    }

    private bool TryPickWallOrDoor(LevelClassic3DRenderer r3d, Vec2i clickPos, out Classic3DPickHit hit) =>
        (uint)clickPos.X < LevelRenderConstants.ViewportWidth
            ? r3d.TryPickWallOrDoorAt(clickPos, out hit)
            : LevelModernPicker.TryPickWallOrDoorAt(sim.Grid, sim.Motor, clickPos, r3d.DetailRings, out hit);

    private bool FlushPendingDoorModal(int clipBottom)
    {
        var msg = sim.Doors.ConsumePendingModalMessage();

        if (!string.IsNullOrEmpty(msg))
        {
            Action? onDismiss = sim.Doors.HasPendingKeyDoorOpen ? sim.Doors.CompletePendingKeyDoorOpen : null;
            messageBox.OpenMessageBox(msg, PlayMessageBoxOptions.Standard(clipBottom, onDismiss));
            return true;
        }

        if (sim.Doors.HasPendingKeyDoorOpen)
            sim.Doors.CompletePendingKeyDoorOpen();

        return false;
    }
}
