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
    public void RenderWorld(ClassicFramebuffer framebuffer)
    {
        sync.EnsureTablesLoaded();
        sync.SyncLevelChangeState();
        sync.SyncImplicitPitTicks();
        prep.PrepareFrameState(framebuffer);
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
            ringWalker.WalkConcentricRings(framebuffer, true);
        }

        FlushPendingEffectRemovals();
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
