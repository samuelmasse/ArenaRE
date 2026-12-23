namespace ArenaRE;

/// <summary>Prepares camera pose, projectile dynamic lights, lighting state, depth buffer, and spatial Ent buckets per frame.</summary>
[Level]
public class LevelRenderFramePrep(
    LevelVoxelGrid grid,
    LevelPlayerMotor motor,
    LevelProjectileBag projectiles,
    LevelClassicLightEngine lightEngine,
    LevelClassicSkyRenderer skyRenderer,
    LevelClassicRasterizer rasterizer,
    LevelRenderState state,
    LevelRenderCellBucketer bucketer)
{
    /// <summary>Captures the frame camera, refreshes lighting and projectile lights, resets buffers, and buckets Ents.</summary>
    public void PrepareFrameState(ClassicFramebuffer framebuffer, bool deferOutdoorLight)
    {
        var heading = motor.Heading & 0x01FF;
        var (camX, camZ) = ComputeOffsetEyePosition(motor.Position.X, motor.Position.Y, heading);
        lightEngine.SetCameraLightPosition(camX, camZ);
        SyncProjectileDynamicLights();

        if (deferOutdoorLight)
            lightEngine.UpdatePreRenderFrame(framebuffer);
        else lightEngine.UpdateFrame(framebuffer);

        if (lightEngine.NeedsSkyObjectRebuild)
        {
            skyRenderer.RebuildSkyObjects();
            lightEngine.AcknowledgeSkyObjectRebuild();
        }

        if (lightEngine.NeedsWaterRelight)
            lightEngine.AcknowledgeWaterRelight();

        var isOutdoor = !grid.Meta.HasCeiling
            || grid.Meta.IsOutdoorSky
            || grid.Meta.AreaKind is ArenaAreaKind.City or ArenaAreaKind.Wilderness;
        var horizonY = LevelRenderConstants.DefaultHorizonY;
        var eyeHeight = motor.Position.Z;
        rasterizer.SetViewport(0, 0, LevelRenderConstants.ViewportWidth - 1, LevelRenderConstants.ViewportHeight - 1);
        rasterizer.HorizonY = horizonY;
        state.Picks.ZBuffer.AsSpan().Fill(int.MaxValue);
        var playerCol = camX >> 7;
        var playerRow = camZ >> 7;
        motor.Pose.RenderedPlayerTile = new(playerCol, playerRow);
        StoreFrameContext(
            motor.Position.X,
            motor.Position.Y,
            camX,
            camZ,
            eyeHeight,
            heading,
            playerCol,
            playerRow,
            horizonY,
            isOutdoor);
        bucketer.BucketCellEnts();
    }

    private void StoreFrameContext(
        int playerX,
        int playerZ,
        int camX,
        int camZ,
        int eyeHeight,
        int heading,
        int playerCol,
        int playerRow,
        int horizonY,
        bool isOutdoor)
    {
        state.Frame = new()
        {
            PlayerWorldPos = new(playerX, playerZ),
            Pose = new()
            {
                CamX = camX,
                CamZ = camZ,
                EyeHeight = eyeHeight,
                Heading = heading,
                PlayerCol = playerCol,
                PlayerRow = playerRow,
                HorizonY = horizonY,
                Camera = new(
                    (short)camX,
                    (short)eyeHeight,
                    (short)camZ,
                    heading,
                    LevelRenderConstants.ViewCenterX,
                    (short)horizonY,
                    LevelRenderConstants.ProjScaleX,
                    LevelRenderConstants.ProjScaleY),
            },
            World = new()
            {
                CeilingHeight = Math.Max(64, grid.Meta.CeilingHeight),
                IsOutdoor = isOutdoor,
                IsWilderness = grid.Meta.AreaKind == ArenaAreaKind.Wilderness,
                MapWidth = Math.Clamp(grid.Meta.MapSize.X, 1, LevelVoxelGrid.GridDim),
                MapDepth = Math.Clamp(grid.Meta.MapSize.Y, 1, LevelVoxelGrid.GridDim),
                FogFillColor = lightEngine.FogFillColor,
                LightTable = lightEngine.ActiveLightTable,
            },
            Light = new()
            {
                IsFullDaylight = lightEngine.IsFullDaylight,
                LightRowLimit = lightEngine.LightRowLimit,
                LightRowDark = lightEngine.LightRowDark,
                SkyLightLevel = lightEngine.SkyLightLevel,
            },
        };
    }

    private (int CamX, int CamZ) ComputeOffsetEyePosition(int rawX, int rawZ, int heading)
    {
        if (!motor.Physics.HasFlag(PlayerPhysicsFlags.HasSteppedPhysics))
            return (rawX, rawZ);

        var oppositeHeading = (heading + 0x0100) & 0x01FF;
        var (dx, dz) = rasterizer.ComputeEyeBehindOffset(oppositeHeading);
        return ((ushort)(rawX + dx), (ushort)(rawZ + dz));
    }

    private void SyncProjectileDynamicLights()
    {
        var slots = state.Sync.ProjectileLightSlots;
        var changed = false;

        for (var i = 0; i < slots.Length; i++)
        {
            if (slots[i] >= 0)
            {
                lightEngine.RemoveDynamicLight(slots[i]);
                slots[i] = -1;
                changed = true;
            }
        }

        var list = projectiles.Ents;
        var slotIdx = 0;

        for (var i = 0; i < list.Length && slotIdx < slots.Length; i++)
        {
            var proj = list[i];

            if (!proj.IsAlive)
                continue;

            var radius = proj.LightRadius > 0 ? proj.LightRadius : ((proj.Flags & LevelEntFlags.EmitsLight) != 0 ? 500 : 0);

            if (radius <= 0)
                continue;

            var useDetonationPrevLight = proj.HasProjectileFlight
                && (proj.ProjectileFlight.Flags & ProjectileFlightFlags.IsDetonating) != 0
                && (proj.Flags & LevelEntFlags.Invisible) != 0
                && (proj.Velocity.X != 0 || proj.Velocity.Y != 0);
            var lightX = useDetonationPrevLight ? proj.Velocity.X : proj.Position.X;
            var lightY = useDetonationPrevLight ? proj.Velocity.Y : proj.Position.Y;
            var handle = lightEngine.AddDynamicLight(lightX, lightY, radius);

            if (handle >= 0)
            {
                slots[slotIdx++] = handle;
                changed = true;
            }
        }

        if (changed)
            lightEngine.PackMovingLights();
    }
}
