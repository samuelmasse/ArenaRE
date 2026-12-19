namespace ArenaRE;

/// <summary>Shared per-frame geometry emission parameters for Modern voxel world builders.</summary>
public readonly record struct WorldBuildContext(
    float CamX,
    float CamZ,
    int PlayerCol,
    int PlayerRow,
    float EyeUp,
    int CeilH,
    int MapW,
    int MapD,
    int DrawRings,
    bool HasCeiling,
    bool IsOutdoor,
    bool IsWilderness,
    uint CeilTexId,
    uint TopTexId,
    int ChasmAnimFrame,
    int WaterShadeRow,
    float InterpAlpha);

/// <summary>Growable preallocated vertex accumulator for dynamic Modern Vulkan 3D world geometry.</summary>
public class GpuWorldVertexBuffer
{
    private GpuWorldVertex[] vertices = new GpuWorldVertex[32768];
    private int count;

    /// <summary>Gets the number of emitted vertices in the current frame.</summary>
    public int Count => count;

    /// <summary>Gets the populated vertex span for upload.</summary>
    public ReadOnlySpan<GpuWorldVertex> Span => vertices.AsSpan(0, count);

    /// <summary>Resets the write cursor to zero without freeing backing storage.</summary>
    public void Clear() => count = 0;

    /// <summary>Emits a vertical textured quad from <c>(x0, z0)</c> to <c>(x1, z1)</c> spanning <c>botUp..topUp</c>.</summary>
    public void AddVerticalQuad(
        float x0,
        float z0,
        float x1,
        float z1,
        float botUp,
        float topUp,
        float u0,
        float u1,
        float vTop,
        float vBot,
        Vec2 normalXZ,
        uint texId,
        uint flags)
    {
        EnsureCapacity(6);
        var tl = new GpuWorldVertex
        {
            WorldPos = (x0, topUp, z0), TexCoord = (u0, vTop), NormalXZ = normalXZ, TexId = texId, Flags = flags,
        };
        var tr = new GpuWorldVertex
        {
            WorldPos = (x1, topUp, z1), TexCoord = (u1, vTop), NormalXZ = normalXZ, TexId = texId, Flags = flags,
        };
        var br = new GpuWorldVertex
        {
            WorldPos = (x1, botUp, z1), TexCoord = (u1, vBot), NormalXZ = normalXZ, TexId = texId, Flags = flags,
        };
        var bl = new GpuWorldVertex
        {
            WorldPos = (x0, botUp, z0), TexCoord = (u0, vBot), NormalXZ = normalXZ, TexId = texId, Flags = flags,
        };
        WriteQuad(in tl, in tr, in br, in bl);
    }

    /// <summary>Emits a horizontal quad spanning tile <c>(col, row)</c> at elevation <paramref name="worldUp"/>.</summary>
    public void AddHorizontalTile(
        float x0,
        float x1,
        float z0,
        float z1,
        float worldUp,
        float u0,
        float u1,
        float v0,
        float v1,
        bool swapUvAxes,
        uint texId,
        uint flags)
    {
        EnsureCapacity(6);
        var uv00 = swapUvAxes ? new Vec2(v0, u0) : new Vec2(u0, v0);
        var uv10 = swapUvAxes ? new Vec2(v0, u1) : new Vec2(u1, v0);
        var uv11 = swapUvAxes ? new Vec2(v1, u1) : new Vec2(u1, v1);
        var uv01 = swapUvAxes ? new Vec2(v1, u0) : new Vec2(u0, v1);
        var v00 = new GpuWorldVertex { WorldPos = (x0, worldUp, z0), TexCoord = uv00, NormalXZ = Vec2.Zero, TexId = texId, Flags = flags };
        var v10 = new GpuWorldVertex { WorldPos = (x1, worldUp, z0), TexCoord = uv10, NormalXZ = Vec2.Zero, TexId = texId, Flags = flags };
        var v11 = new GpuWorldVertex { WorldPos = (x1, worldUp, z1), TexCoord = uv11, NormalXZ = Vec2.Zero, TexId = texId, Flags = flags };
        var v01 = new GpuWorldVertex { WorldPos = (x0, worldUp, z1), TexCoord = uv01, NormalXZ = Vec2.Zero, TexId = texId, Flags = flags };
        WriteQuad(in v00, in v10, in v11, in v01);
    }

    private void WriteQuad(in GpuWorldVertex v0, in GpuWorldVertex v1, in GpuWorldVertex v2, in GpuWorldVertex v3)
    {
        var i = count;
        vertices[i] = v0;
        vertices[i + 1] = v1;
        vertices[i + 2] = v2;
        vertices[i + 3] = v0;
        vertices[i + 4] = v2;
        vertices[i + 5] = v3;
        count = i + 6;
    }

    private void EnsureCapacity(int extra)
    {
        var required = count + extra;

        if (required <= vertices.Length)
            return;

        var next = Math.Max(vertices.Length * 2, required);
        Array.Resize(ref vertices, next);
    }
}

/// <summary>Pure geometry helpers for Arena cardinal wall corners, swinging/sliding/raising/splitting doors, and normals.</summary>
public static class LevelVulkanWorldGeometry
{
    private const float HeadingToRadians = (float)(2.0 * Math.PI / 512.0);

    /// <summary>Returns the outward horizontal unit normal for Arena cardinal face side (0=N, 1=E, 2=S, 3=W).</summary>
    public static Vec2 GetCardinalNormal(int sideDir) => sideDir switch
    {
        0 => new(0f, -1f),
        1 => new(1f, 0f),
        2 => new(0f, 1f),
        _ => new(-1f, 0f),
    };

    /// <summary>Resolves world endpoints for a wall, edge-barrier, or diagonal face via <paramref name="wallCornerTable"/>.</summary>
    public static bool TryResolveWallSegment(
        ReadOnlySpan<short> wallCornerTable,
        int col,
        int row,
        int cornerBankOffset,
        int tableSide,
        int originalSide,
        out float x0,
        out float z0,
        out float x1,
        out float z1)
    {
        x0 = 0f;
        z0 = 0f;
        x1 = 0f;
        z1 = 0f;
        var idx = (cornerBankOffset + tableSide) * 4;

        if ((uint)(idx + 3) >= (uint)wallCornerTable.Length)
            return false;

        var baseX = col << 7;
        var baseZ = row << 7;
        var wx0 = baseX + wallCornerTable[idx];
        var wx1 = baseX + wallCornerTable[idx + 1];
        var wz0 = baseZ + wallCornerTable[idx + 2];
        var wz1 = baseZ + wallCornerTable[idx + 3];

        if (originalSide == 1)
            (wz0, wz1) = (wz1, wz0);
        else if (originalSide != 0 && originalSide != 3)
            (wx0, wx1) = (wx1, wx0);

        x0 = wx0;
        z0 = wz0;
        x1 = wx1;
        z1 = wz1;
        return true;
    }

    /// <summary>Emits one animated Arena door (swinging, sliding, raising, or center-splitting) into <paramref name="dst"/>.</summary>
    public static void EmitAnimatedDoor(
        GpuWorldVertexBuffer dst,
        float x0,
        float z0,
        float x1,
        float z1,
        float ceilH,
        int doorStyle,
        float progress,
        Vec2 normalXZ,
        uint texId)
    {
        var p = Math.Clamp(progress, 0f, 8f);

        if (p >= 7.95f && doorStyle != LevelRasterConstants.DoorStyleSwinging)
            return;

        const uint flags = GpuWorldVertex.FlagTransparentZero;

        if (doorStyle == LevelRasterConstants.DoorStyleSwinging)
        {
            EmitSwingingDoor(dst, x0, z0, x1, z1, ceilH, p, texId, flags);
            return;
        }

        var frac = p / 8f;

        if (doorStyle == LevelRasterConstants.DoorStyleSliding)
        {
            var keep = 1f - frac;
            var sx1 = x0 + (x1 - x0) * keep;
            var sz1 = z0 + (z1 - z0) * keep;
            dst.AddVerticalQuad(x0, z0, sx1, sz1, 0f, ceilH, frac * 64f, 64f, 0f, 64f, normalXZ, texId, flags);
            return;
        }

        if (doorStyle == LevelRasterConstants.DoorStyleRaising)
        {
            var botUp = ceilH * frac;
            dst.AddVerticalQuad(x0, z0, x1, z1, botUp, ceilH, 0f, 64f, frac * 64f, 64f, normalXZ, texId, flags);
            return;
        }

        var halfShift = frac * 0.5f;
        var leftEnd = 0.5f - halfShift;
        var rightStart = 0.5f + halfShift;
        var lx1 = x0 + (x1 - x0) * leftEnd;
        var lz1 = z0 + (z1 - z0) * leftEnd;
        var rx0 = x0 + (x1 - x0) * rightStart;
        var rz0 = z0 + (z1 - z0) * rightStart;
        dst.AddVerticalQuad(x0, z0, lx1, lz1, 0f, ceilH, frac * 32f, 32f, 0f, 64f, normalXZ, texId, flags);
        dst.AddVerticalQuad(rx0, rz0, x1, z1, 0f, ceilH, 32f, 64f - frac * 32f, 0f, 64f, normalXZ, texId, flags);
    }

    private static void EmitSwingingDoor(
        GpuWorldVertexBuffer dst,
        float x0,
        float z0,
        float x1,
        float z1,
        float ceilH,
        float progress,
        uint texId,
        uint flags)
    {
        var ex = x1;
        var ez = z1;

        if (progress > 0.001f)
        {
            var angleRad = ((progress + 1f) * 16f) * HeadingToRadians;
            var s = MathF.Sin(angleRad);
            var c = MathF.Cos(angleRad);
            var relX = x1 - x0;
            var relZ = z1 - z0;
            ex = x0 + relX * c - relZ * s;
            ez = z0 + relZ * c + relX * s;
        }

        dst.AddVerticalQuad(x0, z0, ex, ez, 0f, ceilH, 0f, 64f, 0f, 64f, Vec2.Zero, texId, flags);
    }
}
