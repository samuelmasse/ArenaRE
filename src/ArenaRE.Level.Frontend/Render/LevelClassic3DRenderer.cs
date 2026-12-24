namespace ArenaRE;

/// <summary>Facade for classic 320x147 concentric-ring 3D voxel, quad, polygon, and billboard software rendering.</summary>
[Level]
public class LevelClassic3DRenderer(
    WorldSession session,
    LevelRenderState state,
    LevelRenderConfigState config,
    LevelRenderFrameSync sync,
    LevelRenderPicker picker,
    LevelRenderPipeline pipeline)
{
    /// <summary>3D viewport width in pixels.</summary>
    public const int ViewportWidth = LevelRenderConstants.ViewportWidth;
    /// <summary>3D viewport height in pixels (rows 0..146 inclusive).</summary>
    public const int ViewportHeight = LevelRenderConstants.ViewportHeight;
    /// <summary>Minimum detail slider concentric-ring radius.</summary>
    public const int MinDetailRings = LevelRenderConstants.MinDetailRings;
    /// <summary>Maximum detail slider concentric-ring radius.</summary>
    public const int MaxDetailRings = LevelRenderConstants.MaxDetailRings;
    /// <summary>Default concentric-ring visibility reach.</summary>
    public const int DefaultDetailRings = LevelRenderConstants.DefaultDetailRings;

    /// <summary>Gets the number of active temporary Passwall or Create Wall dissolve animations.</summary>
    public int ActiveTempWallCount => state.TempWalls.ActiveTempWallCount;

    /// <summary>Gets the projected destination height of the most recently drawn billboard sprite surviving viewport culling.</summary>
    public ushort LastSpriteDstHeight => sync.LastSpriteDstHeight;

    /// <summary>Gets or sets the active floor chasm backdrop animation state (0 dry pit, 1 water, 2 lava).</summary>
    public byte FloorAnimState
    {
        get => state.TexCache.FloorAnimState;
        set => state.TexCache.FloorAnimState = value;
    }

    /// <summary>Gets or sets the active concentric-ring visibility radius clamped to 6..26 (syncing pending reach).</summary>
    public int DetailRings
    {
        get => config.Options.DetailRings;
        set
        {
            var clamped = Math.Clamp(value, MinDetailRings, MaxDetailRings);
            config.Options.DetailRings = clamped;
            config.Options.PendingDetailRings = clamped;
        }
    }

    /// <summary>Gets or sets the Options slider concentric-ring reach applied on the next end-of-tick commit.</summary>
    public int PendingDetailRings
    {
        get => config.Options.PendingDetailRings;
        set => config.Options.PendingDetailRings = Math.Clamp(value, MinDetailRings, MaxDetailRings);
    }

    /// <summary>Commits <see cref="PendingDetailRings"/> into the active 3D <see cref="DetailRings"/>.</summary>
    public void CommitPendingDetailRings() => config.Options.DetailRings = config.Options.PendingDetailRings;

    /// <summary>Gets or sets whether view shake presentation is deferred to the caller after HUD overlays.</summary>
    public bool DeferViewShakeToPresent
    {
        get => config.Options.DeferViewShakeToPresent;
        set => config.Options.DeferViewShakeToPresent = value;
    }

    /// <summary>Gets or sets whether the outdoor scrolling fog pass is deferred until after post-render physics.</summary>
    public bool DeferFogOverlayToPostPhysics
    {
        get => config.Options.DeferFogOverlayToPostPhysics;
        set => config.Options.DeferFogOverlayToPostPhysics = value;
    }

    /// <summary>Gets or sets whether outdoor daylight/twilight updates are deferred until after 3D rendering.</summary>
    public bool DeferOutdoorLightToPostRender
    {
        get => config.DeferOutdoorLightToPostRender;
        set => config.DeferOutdoorLightToPostRender = value;
    }

    /// <summary>Gets or sets the active frame counter pacing animated map flats (-1 uses clock PIT ticks).</summary>
    public int DosFrameCounter
    {
        get => config.Options.DosFrameCounter;
        set => config.Options.DosFrameCounter = value;
    }

    /// <summary>Gets or sets whether one-shot effect flat animations advance immediately during rendering.</summary>
    public bool StepEffectFlatsOnDraw
    {
        get => config.Options.StepEffectFlatsOnDraw;
        set => config.Options.StepEffectFlatsOnDraw = value;
    }

    /// <summary>Gets or sets whether live non-dead creature actors are suppressed from 3D rendering while resting.</summary>
    public bool SuppressLiveCreatures
    {
        get => config.SuppressLiveCreatures;
        set => config.SuppressLiveCreatures = value;
    }

    /// <summary>Gets or sets the active 0..4 animation frame index used for animated water/lava chasm backdrops.</summary>
    public int ActiveChasmFrame
    {
        get => session.State.Carryover.Render.ChasmAnimFrame;
        set => session.State.Carryover.Render.ChasmAnimFrame =
            ((value % LevelTextureBank.ChasmAnimFrameCount) + LevelTextureBank.ChasmAnimFrameCount)
            % LevelTextureBank.ChasmAnimFrameCount;
    }

    /// <summary>Optional callback resolving a live humanoid actor's active fight class, equipment, and sex outfit info.</summary>
    public Func<
        EntMutIdx,
        (bool Found, int ClassIdx, byte WeaponType, byte ArmorQuality, byte ShieldType, bool IsFemale, bool HasDrawnWeaponLayer)>?
        ResolveHumanoidOutfit
    {
        get => config.Options.ResolveHumanoidOutfit;
        set => config.Options.ResolveHumanoidOutfit = value;
    }

    /// <summary>Optional callback activating marked creature spawn flats discovered during ring traversal.</summary>
    public Func<int, int, byte, int, bool>? OnActivateFlatCreature
    {
        get => config.Options.OnActivateFlatCreature;
        set => config.Options.OnActivateFlatCreature = value;
    }

    /// <summary>Advances outdoor weather, lightning, and temporary wall dissolve timers by <paramref name="deltaSeconds"/>.</summary>
    public void StepEffects(double deltaSeconds) => sync.StepEffects(deltaSeconds);

    /// <summary>Registers a temporary Passwall or Create Wall dissolve animation on tile <c>(tileX, tileY)</c>.</summary>
    public bool AddTempWallAnim(int tileX, int tileY, bool isCreateWall, int durationTicks) =>
        picker.AddTempWallAnim(tileX, tileY, isCreateWall, durationTicks);

    /// <summary>Clears all active temporary Passwall and Create Wall dissolve animations.</summary>
    public void ClearTempWallAnims() => picker.ClearTempWallAnims();

    /// <summary>Finalizes completed Passwall and Create Wall transitions at the end of a rendered 3D frame.</summary>
    public void UpdateTempWallsFrame() => picker.UpdateTempWallsFrame();

    /// <summary>Renders the full 320x147 3D world view into <paramref name="framebuffer"/> with zero per-frame allocations.</summary>
    public void RenderWorld(ClassicFramebuffer framebuffer) =>
        pipeline.RenderWorld(framebuffer, config.DeferOutdoorLightToPostRender);

    /// <summary>Hit-tests <paramref name="cursorPos"/> against rendered 3D sprites in front-to-back order.</summary>
    public bool TryPickSpriteAt(Vec2i cursorPos, out Classic3DPickHit hit, int expandPx) =>
        picker.TryPickSpriteAt(cursorPos, out hit, expandPx);

    /// <summary>Hit-tests <paramref name="cursorPos"/> against rendered 3D wall and door faces in front-to-back order.</summary>
    public bool TryPickWallOrDoorAt(Vec2i cursorPos, out Classic3DPickHit hit) =>
        picker.TryPickWallOrDoorAt(cursorPos, out hit);

    /// <summary>Projects <paramref name="cursorPos"/> below the horizon onto its world floor tile for floor-targeted spells.</summary>
    public bool TryPickFloorTileAt(Vec2i cursorPos, out Vec2i tile) =>
        pipeline.TryPickFloorTileAt(cursorPos, out tile);

    /// <summary>Returns the projected screen bounding rectangle of a rendered loot pile at <paramref name="tile"/>.</summary>
    public bool TryGetRenderedLootScreenRect(Vec2i tile, out Box2i screenRect) =>
        picker.TryGetRenderedLootScreenRect(tile, out screenRect);

    /// <summary>Blits the 320x147 draw page to <paramref name="target"/> with slanted diagonal strip shake distortion.</summary>
    public static void PresentViewWithShake(ClassicFramebuffer drawPage, ClassicFramebuffer target, int shake) =>
        LevelRenderMath.PresentViewWithShake(drawPage, target, shake);
}
