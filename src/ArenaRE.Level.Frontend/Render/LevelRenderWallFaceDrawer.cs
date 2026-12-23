namespace ArenaRE;

/// <summary>Transforms, clips, lights, and rasterizes individual vertical wall faces and horizontal cap polygons.</summary>
[Level]
public class LevelRenderWallFaceDrawer(
    AppArenaContent content,
    LevelTextureBank textures,
    LevelClassicLightEngine lightEngine,
    LevelClassicRasterizer rasterizer,
    LevelRenderState state,
    LevelRenderPicker picker)
{
    /// <summary>Transforms, clips, shades, and rasterizes one vertical wall or door face.</summary>
    public void DrawStandardWallFace(ClassicFramebuffer framebuffer, in WallFaceDrawParams p)
    {
        if (!TryBuildWorldWallSegment(in p, out var wx0, out var wz0, out var wx1, out var wz1))
            return;

        var relTopY = (short)(p.Geometry.TopY + state.Frame.Pose.EyeHeight);
        var relBotY = (short)(p.Geometry.BotY + state.Frame.Pose.EyeHeight);

        if (!TryProjectWallEndpoints(wx0, wz0, wx1, wz1, relTopY, relBotY, p.Effects.ChasmAdjust, out var proj))
            return;

        if (p.Placement.TextureId > 0)
            state.TexCache.LastMappedTexBank = (p.Placement.TextureId - 1) / LevelRenderConstants.TexturesPerEmsBank;

        if (!TryComputeWallShadeRows(wx0, wz0, wx1, wz1, in p, out var startRow, out var endRow, out var usedTempShade))
            return;

        var minX = Math.Min(proj.Screen.ScreenX0, proj.Screen.ScreenX1);
        var maxX = Math.Max(proj.Screen.ScreenX0, proj.Screen.ScreenX1);

        if (maxX <= 0 || minX >= LevelRenderConstants.ViewportWidth - 1)
            return;

        if (!TryResolveActiveWallTexture(in p, out var activeTex))
            return;

        var lighting = new WallSpanLighting(startRow << 8, endRow - startRow, p.Geometry.TransparentZero, p.Effects.DissolveFrame);
        DispatchWallSpan(framebuffer, activeTex, in p, in proj, in lighting, usedTempShade);
        RecordDepthAndPick(in p, in proj);
    }

    /// <summary>Draws a horizontal box-cap, underside, or roof quad polygon.</summary>
    public void DrawHorizontalCap(
        ClassicFramebuffer framebuffer,
        int col,
        int row,
        int capHeight,
        int winding,
        byte[] rowMajorTexture64)
    {
        var negY = (short)-capHeight;
        var westX = (short)(col << 7);
        var eastX = (short)(westX + 128);
        var northZ = (short)(row << 7);
        var southZ = (short)(northZ + 128);
        var firstZ = winding != 0 ? northZ : southZ;
        var secondZ = winding != 0 ? southZ : northZ;
        var quad = new WorldQuad3D(
            new(westX, negY, firstZ),
            new(eastX, negY, firstZ),
            new(eastX, negY, secondZ),
            new(westX, negY, secondZ));
        var options = PolyDrawOptions.Unshaded;
        var savedClipBottom = rasterizer.ClipBottom;
        rasterizer.ClipBottom = savedClipBottom + 1;
        rasterizer.DrawWorldQuadPolygon(framebuffer, in quad, in state.Frame.Pose.Camera, rowMajorTexture64, in options);
        rasterizer.ClipBottom = savedClipBottom;
    }

    private bool TryBuildWorldWallSegment(
        in WallFaceDrawParams p,
        out int wx0,
        out int wz0,
        out int wx1,
        out int wz1)
    {
        wx0 = 0;
        wz0 = 0;
        wx1 = 0;
        wz1 = 0;
        var wallCornerTable = content.Catalog.Tables.Domains.Media.Renderer.Voxels.WallCornerTable;
        var cornerIdx = (p.Placement.CornerBankOffset + p.Placement.TableSide) * 4;

        if ((uint)(cornerIdx + 3) >= (uint)wallCornerTable.Length)
            return false;

        var baseX = p.Placement.Col << 7;
        var baseZ = p.Placement.Row << 7;
        wx0 = baseX + wallCornerTable[cornerIdx];
        wx1 = baseX + wallCornerTable[cornerIdx + 1];
        wz0 = baseZ + wallCornerTable[cornerIdx + 2];
        wz1 = baseZ + wallCornerTable[cornerIdx + 3];

        if (p.Placement.OriginalSide == 1)
            (wz0, wz1) = (wz1, wz0);
        else if (p.Placement.OriginalSide != 0 && p.Placement.OriginalSide != 3)
            (wx0, wx1) = (wx1, wx0);

        if (p.Effects.IsDoor
            && p.Effects.DoorStyle == LevelRasterConstants.DoorStyleSwinging
            && (p.Effects.DoorProgress > 0 || p.Effects.IsActiveDoor))
        {
            var doorQuad = new WorldQuad3D(
                new((short)wx0, p.Geometry.TopY, (short)wz0),
                new((short)wx1, p.Geometry.TopY, (short)wz1),
                new((short)wx1, p.Geometry.BotY, (short)wz1),
                new((short)wx0, p.Geometry.BotY, (short)wz0));
            rasterizer.SwingDoorQuad(ref doorQuad, p.Effects.DoorProgress);
            wx0 = (ushort)doorQuad.V0.X;
            wz0 = (ushort)doorQuad.V0.Z;
            wx1 = (ushort)doorQuad.V1.X;
            wz1 = (ushort)doorQuad.V1.Z;
        }

        if (p.Placement.FaceSide >= 0
            && !p.Geometry.IsDiagonal
            && LevelRenderMath.IsFaceBackfaceCulled(
                wx0, wz0, wx1, wz1, p.Placement.FaceSide, state.Frame.Pose.CamX, state.Frame.Pose.CamZ))
            return false;

        return true;
    }

    private bool TryProjectWallEndpoints(
        int wx0,
        int wz0,
        int wx1,
        int wz1,
        short relTopY,
        short relBotY,
        bool chasmAdjust,
        out ProjectedWallFace proj)
    {
        proj = default;
        var (rotX0, rotZ0Raw) = rasterizer.RotateXZ(
            state.Frame.Pose.Heading, (short)(wx0 - state.Frame.Pose.CamX), (short)(wz0 - state.Frame.Pose.CamZ));
        var (rotX1, rotZ1Raw) = rasterizer.RotateXZ(
            state.Frame.Pose.Heading, (short)(wx1 - state.Frame.Pose.CamX), (short)(wz1 - state.Frame.Pose.CamZ));
        var camX0 = rotX0;
        var camZ0 = (short)(rotZ0Raw - LevelRenderConstants.NearPlaneBiasZ);
        var camX1 = rotX1;
        var camZ1 = (short)(rotZ1Raw - LevelRenderConstants.NearPlaneBiasZ);

        if (!LevelRenderMath.ClipWallEdgeToNearPlane(ref camX0, ref camZ0, ref camX1, ref camZ1, out var texUStart, out var texUSpan))
            return false;

        var rawZ0 = (short)(camZ0 + LevelRenderConstants.NearPlaneBiasZ);
        var rawZ1 = (short)(camZ1 + LevelRenderConstants.NearPlaneBiasZ);
        var horizonY = state.Frame.Pose.HorizonY;

        if (!LevelRenderMath.ProjectFaceVertex(camX0, relTopY, rawZ0, horizonY, out var screenX0, out var topY0)
            || !LevelRenderMath.ProjectFaceVertex(camX1, relTopY, rawZ1, horizonY, out var screenX1, out var topY1)
            || screenX0 == screenX1
            || !LevelRenderMath.TryProjectY(relBotY, rawZ0, horizonY, out var botY0)
            || !LevelRenderMath.TryProjectY(relBotY, rawZ1, horizonY, out var botY1))
            return false;

        if (chasmAdjust)
        {
            topY0 = (short)(topY0 - 2);
            topY1 = (short)(topY1 - 2);
            botY0 = (short)(botY0 - 2);
            botY1 = (short)(botY1 - 2);
        }

        if (botY0 <= 0 && botY1 <= 0)
            return false;

        proj = new(
            new(screenX0, topY0, botY0, screenX1, topY1, botY1),
            new(camX0, camZ0, camX1, camZ1, relTopY, relBotY),
            rawZ0,
            rawZ1,
            texUStart,
            texUSpan);
        return true;
    }

    private bool TryComputeWallShadeRows(
        int wx0,
        int wz0,
        int wx1,
        int wz1,
        in WallFaceDrawParams p,
        out int startRow,
        out int endRow,
        out bool usedTempShade)
    {
        startRow = 0;
        endRow = 0;
        int? effectiveTempShade = p.Effects.TempShadeOverride;

        if (state.TempWalls.HasPendingTempWallShade)
        {
            if (!effectiveTempShade.HasValue)
            {
                effectiveTempShade = state.TempWalls.PendingTempWallShade;
                var cellIdx = (p.Placement.Row << 7) | p.Placement.Col;
                var shade = (byte)Math.Clamp(state.TempWalls.PendingTempWallShade, 0, LevelLightConstants.MaxShadeRow);
                state.TempWalls.LeakedShades?.Add(new(cellIdx, p.Placement.FaceSide, shade));
            }

            state.TempWalls.HasPendingTempWallShade = false;
        }

        usedTempShade = effectiveTempShade.HasValue;

        if (state.Frame.Light.IsFullDaylight && !usedTempShade)
            return true;

        var faceLight = lightEngine.ComputeFaceLighting(
            wx0, wz0, wx1, wz1, p.Placement.FaceSide, p.Geometry.IsDiagonal, effectiveTempShade);

        if (faceLight.Aborted)
        {
            if ((!p.Effects.DrawDarkWhenAborted && p.Geometry.TransparentZero) || p.Effects.DissolveFrame >= 0)
                return false;

            startRow = LevelRasterConstants.DarkFillShadeRow;
            endRow = LevelRasterConstants.DarkFillShadeRow;
            return true;
        }

        startRow = faceLight.StartRow;
        endRow = faceLight.EndRow;
        return true;
    }

    private bool TryResolveActiveWallTexture(in WallFaceDrawParams p, out ReadOnlySpan<byte> activeTex)
    {
        var colMajorTex = GetColumnMajorTexture64(p.Placement.TextureId);

        if (colMajorTex == null)
        {
            activeTex = [];
            return false;
        }

        if (p.Effects.IsDoor && p.Effects.DoorStyle != LevelRasterConstants.DoorStyleSwinging && p.Effects.DoorProgress > 0)
        {
            if (p.Effects.DoorProgress >= 8)
            {
                activeTex = [];
                return false;
            }

            LevelDoorTextureBuilder.BuildDoorTexture(
                colMajorTex, state.TexCache.DoorTexScratch, p.Effects.DoorStyle, p.Effects.DoorProgress);
            activeTex = state.TexCache.DoorTexScratch;
            return true;
        }

        activeTex = colMajorTex;
        return true;
    }

    private void DispatchWallSpan(
        ClassicFramebuffer framebuffer,
        ReadOnlySpan<byte> activeTex,
        in WallFaceDrawParams p,
        in ProjectedWallFace proj,
        in WallSpanLighting lighting,
        bool usedTempShade)
    {
        var cam = proj.Camera;
        var screen = proj.Screen;
        var nearStartZ = screen.ScreenX0 > screen.ScreenX1 ? cam.CamZ1 : cam.CamZ0;
        var fullDay = state.Frame.Light.IsFullDaylight && !usedTempShade;
        byte[]? prevWallTex = null;

        if (p.Geometry.TexStartRow < 0
            && p.Placement.TextureId > 1
            && ((p.Placement.TextureId - 1) % LevelRenderConstants.TexturesPerEmsBank) != 0)
        {
            prevWallTex = GetColumnMajorTexture64(p.Placement.TextureId - 1);
        }

        rasterizer.SetPrevWallTexture(prevWallTex);

        if ((ushort)nearStartZ <= LevelRenderConstants.NearSpanDepthThreshold)
        {
            var flipU = screen.ScreenX0 > screen.ScreenX1;
            var nearCam = flipU
                ? new WallSpanCamera(cam.CamX1, cam.CamZ1, cam.CamX0, cam.CamZ0, cam.WorldTopY, cam.WorldBotY)
                : cam;
            var nearTex = new WallSpanTexture(
                proj.TexUStart, proj.TexUSpan, flipU, p.Geometry.TopWallRepeats, p.Geometry.TexHeight, p.Geometry.TexStartRow);
            var nearSpan = new WallSpanEndpoints(screen, nearCam, nearTex, lighting);
            rasterizer.DrawNearWallSpan(
                framebuffer, activeTex, in nearSpan, in state.Frame.Pose.Camera, state.Frame.World.LightTable, fullDay);
            return;
        }

        var farTex = new WallSpanTexture(
            proj.TexUStart, proj.TexUSpan, false, p.Geometry.TopWallRepeats, p.Geometry.TexHeight, p.Geometry.TexStartRow);
        var farSpan = new WallSpanEndpoints(screen, cam, farTex, lighting);
        rasterizer.DrawFarWallSpan(
            framebuffer, activeTex, in farSpan, state.Frame.World.LightTable, fullDay, state.Frame.World.FogFillColor);
    }

    private void RecordDepthAndPick(in WallFaceDrawParams p, in ProjectedWallFace proj)
    {
        var screen = proj.Screen;

        if (p.Effects.WriteDepth)
        {
            if (screen.ScreenX0 <= screen.ScreenX1)
                picker.StampWallDepthBuffer(screen.ScreenX0, screen.ScreenX1, proj.RawZ0, proj.RawZ1);
            else picker.StampWallDepthBuffer(screen.ScreenX1, screen.ScreenX0, proj.RawZ1, proj.RawZ0);
        }

        picker.RecordWallPickHit(
            p.Placement.Col,
            p.Placement.Row,
            screen.ScreenX0,
            screen.ScreenX1,
            screen.TopY0,
            screen.TopY1,
            screen.BotY0,
            screen.BotY1,
            proj.RawZ0,
            proj.RawZ1,
            p.Effects.IsDoor,
            p.Effects.WriteDepth || (p.Effects.IsDoor && p.Effects.DoorProgress == 0));
    }

    private byte[]? GetColumnMajorTexture64(int textureId)
    {
        var clampedId = textureId > 0 ? textureId : 1;
        var rowMajor = textures.GetTexture64(clampedId) ?? textures.GetTexture64(1);

        if (rowMajor == null || rowMajor.Length < LevelRasterConstants.TexturePixelCount)
            return null;

        var slot = (uint)clampedId < LevelRenderConstants.MaxTextureCacheSlots ? clampedId : 0;

        if (!ReferenceEquals(state.TexCache.ColMajorSourceRef[slot], rowMajor))
        {
            LevelDoorTextureBuilder.TransposeTexture64x64(rowMajor, state.TexCache.ColMajorCache[slot]);
            state.TexCache.ColMajorSourceRef[slot] = rowMajor;
        }

        return state.TexCache.ColMajorCache[slot];
    }
}
