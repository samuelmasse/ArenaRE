namespace ArenaRE;

/// <summary>Emits chasm floors, submerged caps, chasm bank walls, and resolves active water/lava backdrop textures.</summary>
public static class LevelVulkanChasmEmitter
{
    private const float ChasmDryFloorUp = -98f;
    private const float ChasmBankTopUp = 2f;
    private const float ChasmBankBotUp = -98f;

    /// <summary>Resolves the active animated water or lava chasm backdrop texture ID and shade row for the current frame.</summary>
    public static void ResolveActiveBackdrop(
        LevelVulkanAssets assets,
        in WorldBuildContext ctx,
        in ModernLightSnapshot light,
        bool sawWater,
        bool sawLava,
        out uint texId,
        out uint shadeRow)
    {
        texId = 0u;
        shadeRow = 0u;

        if (!ctx.Area.IsOutdoor)
        {
            var kind = light.SkyWater.BackdropChasmKind;

            if (kind == 2)
            {
                texId = assets.ResolveChasmAnimTexId(isLava: true, ctx.Surface.ChasmAnimFrame);
                shadeRow = 255u;
            }
            else if (kind == 1)
            {
                texId = assets.ResolveChasmAnimTexId(isLava: false, ctx.Surface.ChasmAnimFrame);
                shadeRow = (uint)ctx.Surface.WaterShadeRow;
            }

            return;
        }

        if (sawLava)
        {
            texId = assets.ResolveChasmAnimTexId(isLava: true, ctx.Surface.ChasmAnimFrame);
            shadeRow = 255u;
            return;
        }

        if (sawWater)
        {
            texId = assets.ResolveChasmAnimTexId(isLava: false, ctx.Surface.ChasmAnimFrame);
            shadeRow = (uint)ctx.Surface.WaterShadeRow;
        }
    }

    /// <summary>Emits dry chasm floor tiles or flags visible water/lava chasms for backdrop rendering.</summary>
    public static void EmitChasmFloor(
        GpuWorldVertexBuffer opaqueVerts,
        LevelVoxelGrid grid,
        LevelVulkanAssets assets,
        in WorldBuildContext ctx,
        float x0,
        float x1,
        float z0,
        float z1,
        int floorHi,
        ref bool sawWater,
        ref bool sawLava)
    {
        if (floorHi == 0x0C)
        {
            if (ctx.Camera.EyeUp > ChasmDryFloorUp)
            {
                var dryTex = assets.ResolveWorldTexId(ResolveChasmTextureId(grid, 1));
                var dryFlags = GpuWorldVertex.FlagHasShadeOverride | (14u << 8);
                opaqueVerts.AddHorizontalTile(
                    x0, x1, z0, z1, ChasmDryFloorUp, 0f, 64f, 0f, 64f, swapUvAxes: false, dryTex, dryFlags);
            }

            return;
        }

        if (!ctx.Area.IsOutdoor && floorHi >= 0x0E)
            sawLava = true;
        else sawWater = true;
    }

    /// <summary>Resolves the top cap texture ID for submerged solid walls bordering a chasm.</summary>
    public static uint ResolveSubmergedCapTexId(
        LevelVoxelGrid grid, LevelTextureBank textures, LevelVulkanAssets assets, in WorldBuildContext ctx, int floorHi)
    {
        if (textures.GetTopTexture64() != null)
            return ctx.Surface.TopTexId;

        var chasmTex = ResolveChasmTextureId(grid, Math.Clamp(floorHi - 0x0C + 1, 1, 3));
        var bank = chasmTex > 0 ? (chasmTex - 1) / LevelRenderConstants.TexturesPerEmsBank : 0;
        return assets.ResolveWorldTexId(bank * LevelRenderConstants.TexturesPerEmsBank + 1);
    }

    /// <summary>Emits chasm bank side walls on solid floor edges adjacent to dry, wet, or lava chasms.</summary>
    public static void EmitChasmBanks(
        GpuWorldVertexBuffer opaqueVerts,
        GpuWorldVertexBuffer maskedVerts,
        AppArenaContent content,
        LevelVoxelGrid grid,
        LevelVulkanAssets assets,
        in WorldBuildContext ctx,
        in ModernVoxelPlanes planes,
        int col,
        int row,
        ushort floorWord)
    {
        if ((floorWord >> 8) >= 0x0C)
            return;

        var corners = content.Catalog.Tables.Domains.Media.Renderer.Voxels.WallCornerTable;
        var transparent = !ctx.Area.IsOutdoor || ctx.Area.IsWilderness;
        var flags = GpuWorldVertex.FlagClampV | (transparent ? GpuWorldVertex.FlagTransparentZero : 0u);
        var dst = transparent ? maskedVerts : opaqueVerts;

        for (var side = 0; side < 4; side++)
        {
            var nbCol = side switch { 1 => col + 1, 3 => col - 1, _ => col };
            var nbRow = side switch { 0 => row - 1, 2 => row + 1, _ => row };

            if (!grid.InBounds(nbCol, nbRow))
                continue;

            var nbHi = planes.FloorPlane[(nbRow << 7) | nbCol] >> 8;

            if (nbHi < 0x0C)
                continue;

            if (!LevelVulkanWorldGeometry.TryResolveWallSegment(
                    corners, col, row, 0, side, side, out var x0, out var z0, out var x1, out var z1))
                continue;

            var normal = LevelVulkanWorldGeometry.GetCardinalNormal(side);

            if (LevelVulkanWorldGeometry.IsCardinalFaceCulled(in ctx, x0, z0, x1, z1, side, normal))
                continue;

            var texId = assets.ResolveWorldTexId(ResolveChasmTextureId(grid, nbHi - 0x0C + 1));
            dst.AddVerticalQuad(x0, z0, x1, z1, ChasmBankBotUp, ChasmBankTopUp, 0f, 64f, 0f, 64f, normal, texId, flags);
        }
    }

    private static int ResolveChasmTextureId(LevelVoxelGrid grid, int chasmKind)
    {
        if (grid.Meta.Inf == null)
            return 1;

        var meta = grid.Meta.Inf.Metadata;
        var id = chasmKind switch
        {
            1 => meta.DryChasmTextureId,
            2 => meta.WetChasmTextureId,
            3 => meta.LavaChasmTextureId,
            _ => 1,
        };
        return id > 0 ? id : 1;
    }
}
