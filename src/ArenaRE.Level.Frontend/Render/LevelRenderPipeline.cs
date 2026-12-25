namespace ArenaRE;

/// <summary>Executes the ordered classic 3D software rendering stages for one frame.</summary>
[Level]
public class LevelRenderPipeline(
    LevelEntArena arena,
    LevelRenderState state,
    LevelRenderFrameSync sync,
    LevelRenderFramePrep prep,
    LevelRenderBackdrop backdrop,
    LevelRenderPlanes planes,
    LevelRenderRingWalker ringWalker)
{
    /// <summary>Renders the full 320x147 3D world view into <paramref name="framebuffer"/> with zero per-frame allocations.</summary>
    public void RenderWorld(ClassicFramebuffer framebuffer) => RenderWorld(framebuffer, false);

    /// <summary>Projects <paramref name="cursorPos"/> below the horizon onto its world floor map tile.</summary>
    public bool TryPickFloorTileAt(Vec2i cursorPos, out Vec2i tile) =>
        planes.TryPickFloorTileAt(cursorPos, out tile);

    /// <summary>Renders the 320x147 3D world view, optionally deferring outdoor daylight updates until post-render.</summary>
    public void RenderWorld(ClassicFramebuffer framebuffer, bool deferOutdoorLight)
    {
        sync.EnsureTablesLoaded();
        sync.SyncLevelChangeState();
        sync.SyncImplicitPitTicks();
        sync.ResetSpriteDstHeightUpdated();
        state.TempWalls.SteppedThisFrame = false;
        state.TempWalls.LeakedShades?.Clear();
        state.ClassicSolidCaps?.Clear();
        prep.PrepareFrameState(framebuffer, deferOutdoorLight);
        planes.BuildRowTables();
        state.TempWalls.PendingEffectRemovalCount = 0;
        state.TexCache.LastMappedTexBank = 0;
        state.Picks.WallPickCount = 0;
        state.Picks.SpritePickCount = 0;
        backdrop.RenderUpperAndLowerBackdrop(framebuffer);

        if (state.Frame.Pose.EyeHeight < 0)
        {
            ringWalker.WalkConcentricRings(framebuffer, true);
            ringWalker.WalkConcentricRings(framebuffer, false);
        }
        else
        {
            ringWalker.WalkConcentricRings(framebuffer, false);
            planes.RenderHorizontalPlanes(framebuffer);
            state.TexCache.LastMappedTexBank = 0;
            ringWalker.WalkConcentricRings(framebuffer, true);
        }

        FlushPendingEffectRemovals();
        sync.SyncCarriedEditBlink();
        backdrop.RenderPostAtmosphericAndHurtPasses(framebuffer);
    }

    private void FlushPendingEffectRemovals()
    {
        var removals = state.TempWalls.PendingEffectRemovals;

        for (var i = 0; i < state.TempWalls.PendingEffectRemovalCount; i++)
            arena.TryDispose(removals[i]);

        state.TempWalls.PendingEffectRemovalCount = 0;
    }
}
