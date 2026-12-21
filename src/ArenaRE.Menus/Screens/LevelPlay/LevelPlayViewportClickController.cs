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
    /// <summary>Processes a physics-phase left click or Spacebar interact against walls, doors, and sprites.</summary>
    public bool HandlePhysicsPhaseViewportClick(Vec2i clickPos, bool fromKeyboardSpace)
    {
        if ((session.Player.Status.StatusFlags & WorldPlayer.StatusFlagParalyzed) != 0)
            return false;

        if (sim.Magic.HasPendingCast && sim.Magic.ResolvePendingCast(clickPos.X))
            return false;

        var r3d = renderHelper.RenderHub.Renderer3D;
        var hotClickPos = new Vec2i(clickPos.X + 4, clickPos.Y + 4);
        Classic3DPickHit spriteHit = default;
        var hitSprite = !fromKeyboardSpace
            && (r3d.TryPickSpriteAt(hotClickPos, out spriteHit, expandPx: 0)
                || r3d.TryPickSpriteAt(clickPos, out spriteHit, expandPx: 0)
                || r3d.TryPickSpriteAt(hotClickPos, out spriteHit, expandPx: 3));

        if (r3d.TryPickWallOrDoorAt(clickPos, out var wallHit)
            && (!hitSprite || wallHit.Depth <= spriteHit.Depth))
        {
            if (wallHit.Kind == Classic3DPickKind.Door && sim.Doors.TryInteractDoorAt(wallHit.Tile.X, wallHit.Tile.Y))
                return FlushPendingDoorModal(LevelClassicHudRenderer.HudTopY);

            if (wallHit.Kind == Classic3DPickKind.Wall && sim.Doors.TryInteractWallAt(wallHit.Tile.X, wallHit.Tile.Y))
                return FlushPendingDoorModal(LevelClassicHudRenderer.HudTopY);
        }

        if (!fromKeyboardSpace)
        {
            runtime.Core.LatchedInput.PendingActorClickPos = clickPos;
            return false;
        }

        if (fromKeyboardSpace)
        {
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

        return false;
    }

    /// <summary>Returns whether a deferred click position currently hits a rendered sprite, actor, or flat.</summary>
    public bool HasDeferredSpriteHit(Vec2i clickPos) => spriteClick.HasDeferredSpriteHit(clickPos);

    /// <summary>Delegates deferred sprite/actor/flat click resolution to <see cref="LevelPlaySpriteClickController"/>.</summary>
    public bool HandleDeferredActorOrObjectClick(Vec2i clickPos) =>
        spriteClick.HandleDeferredActorOrObjectClick(clickPos);

    /// <summary>Delegates Talk hotkey handling to <see cref="LevelPlaySpriteClickController"/>.</summary>
    public bool TryTalkToNearbyTownsfolk() => spriteClick.TryTalkToNearbyTownsfolk();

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
