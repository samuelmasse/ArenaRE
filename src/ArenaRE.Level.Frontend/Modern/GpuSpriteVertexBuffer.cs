namespace ArenaRE;

/// <summary>Growable preallocated vertex accumulator for 3D billboards, sky bodies, and weather particles.</summary>
public class GpuSpriteVertexBuffer
{
    private GpuSpriteVertex[] vertices = new GpuSpriteVertex[4096];
    private int count;

    /// <summary>Gets the number of emitted vertices in the current frame.</summary>
    public int Count => count;

    /// <summary>Gets the populated vertex span for upload.</summary>
    public ReadOnlySpan<GpuSpriteVertex> Span => vertices.AsSpan(0, count);

    /// <summary>Resets the write cursor to zero without freeing backing storage.</summary>
    public void Clear() => count = 0;

    /// <summary>Emits one camera-facing vertical billboard quad centered at <paramref name="centerXZ"/>.</summary>
    public void AddBillboard(
        Vec2 centerXZ,
        float botUp,
        float topUp,
        float halfWidth,
        float lateralShift,
        float depthPull,
        Vec2 camRightXZ,
        Vec2 camFwdXZ,
        float texW,
        float texH,
        bool flipX,
        uint texId,
        uint flags) =>
        AddBillboard(
            centerXZ, botUp, topUp, halfWidth, lateralShift, depthPull, camRightXZ, camFwdXZ,
            texW, 0f, texH, flipX, texId, flags);

    /// <summary>Emits one camera-facing vertical billboard quad with explicit top and bottom texel V bounds.</summary>
    public void AddBillboard(
        Vec2 centerXZ,
        float botUp,
        float topUp,
        float halfWidth,
        float lateralShift,
        float depthPull,
        Vec2 camRightXZ,
        Vec2 camFwdXZ,
        float texW,
        float vTop,
        float vBot,
        bool flipX,
        uint texId,
        uint flags)
    {
        EnsureCapacity(6);
        var cx = centerXZ.X - camFwdXZ.X * depthPull;
        var cz = centerXZ.Y - camFwdXZ.Y * depthPull;
        var leftOff = lateralShift - halfWidth;
        var rightOff = lateralShift + halfWidth;
        var lx = cx + camRightXZ.X * leftOff;
        var lz = cz + camRightXZ.Y * leftOff;
        var rx = cx + camRightXZ.X * rightOff;
        var rz = cz + camRightXZ.Y * rightOff;
        var u0 = flipX ? texW : 0f;
        var u1 = flipX ? 0f : texW;

        var tl = new GpuSpriteVertex
        {
            WorldPos = (lx, topUp, lz), TexCoord = (u0, vTop), WorldCenterXZ = centerXZ, TexId = texId, Flags = flags,
        };
        var tr = new GpuSpriteVertex
        {
            WorldPos = (rx, topUp, rz), TexCoord = (u1, vTop), WorldCenterXZ = centerXZ, TexId = texId, Flags = flags,
        };
        var br = new GpuSpriteVertex
        {
            WorldPos = (rx, botUp, rz), TexCoord = (u1, vBot), WorldCenterXZ = centerXZ, TexId = texId, Flags = flags,
        };
        var bl = new GpuSpriteVertex
        {
            WorldPos = (lx, botUp, lz), TexCoord = (u0, vBot), WorldCenterXZ = centerXZ, TexId = texId, Flags = flags,
        };
        WriteQuad(in tl, in tr, in br, in bl);
    }

    /// <summary>Emits a pre-projected billboard quad with explicit texel U/V bounds and separate lighting center.</summary>
    public void AddClassicProjectedBillboard(
        Vec2 quadCenterXZ,
        Vec2 lightCenterXZ,
        float botUp,
        float topUp,
        float halfWidth,
        Vec2 camRightXZ,
        float u0,
        float u1,
        float vTop,
        float vBot,
        uint texId,
        uint flags)
    {
        EnsureCapacity(6);
        var lx = quadCenterXZ.X - camRightXZ.X * halfWidth;
        var lz = quadCenterXZ.Y - camRightXZ.Y * halfWidth;
        var rx = quadCenterXZ.X + camRightXZ.X * halfWidth;
        var rz = quadCenterXZ.Y + camRightXZ.Y * halfWidth;
        var tl = new GpuSpriteVertex
        {
            WorldPos = (lx, topUp, lz), TexCoord = (u0, vTop), WorldCenterXZ = lightCenterXZ, TexId = texId, Flags = flags,
        };
        var tr = new GpuSpriteVertex
        {
            WorldPos = (rx, topUp, rz), TexCoord = (u1, vTop), WorldCenterXZ = lightCenterXZ, TexId = texId, Flags = flags,
        };
        var br = new GpuSpriteVertex
        {
            WorldPos = (rx, botUp, rz), TexCoord = (u1, vBot), WorldCenterXZ = lightCenterXZ, TexId = texId, Flags = flags,
        };
        var bl = new GpuSpriteVertex
        {
            WorldPos = (lx, botUp, lz), TexCoord = (u0, vBot), WorldCenterXZ = lightCenterXZ, TexId = texId, Flags = flags,
        };
        WriteQuad(in tl, in tr, in br, in bl);
    }

    /// <summary>Emits a slanted solid-color camera-plane streak quad from <paramref name="topPos"/> to <paramref name="botPos"/>.</summary>
    public void AddSlantedStreak(
        Vec3 topPos,
        Vec3 botPos,
        Vec3 halfSideVec,
        uint texId,
        uint flags)
    {
        EnsureCapacity(6);
        var center = new Vec2((topPos.X + botPos.X) * 0.5f, (topPos.Z + botPos.Z) * 0.5f);
        var tl = new GpuSpriteVertex
        {
            WorldPos = topPos - halfSideVec, TexCoord = Vec2.Zero, WorldCenterXZ = center, TexId = texId, Flags = flags,
        };
        var tr = new GpuSpriteVertex
        {
            WorldPos = topPos + halfSideVec, TexCoord = (1f, 0f), WorldCenterXZ = center, TexId = texId, Flags = flags,
        };
        var br = new GpuSpriteVertex
        {
            WorldPos = botPos + halfSideVec, TexCoord = (1f, 1f), WorldCenterXZ = center, TexId = texId, Flags = flags,
        };
        var bl = new GpuSpriteVertex
        {
            WorldPos = botPos - halfSideVec, TexCoord = (0f, 1f), WorldCenterXZ = center, TexId = texId, Flags = flags,
        };
        WriteQuad(in tl, in tr, in br, in bl);
    }

    /// <summary>Emits a camera-plane quad centered at <paramref name="center"/> using camera right and up half-extents.</summary>
    public void AddCameraQuad(
        Vec3 center,
        Vec3 rightHalf,
        Vec3 upHalf,
        float texW,
        float vTop,
        float vBot,
        uint texId,
        uint flags)
    {
        EnsureCapacity(6);
        var centerXZ = new Vec2(center.X, center.Z);
        var tl = new GpuSpriteVertex
        {
            WorldPos = center - rightHalf + upHalf, TexCoord = (0f, vTop), WorldCenterXZ = centerXZ, TexId = texId, Flags = flags,
        };
        var tr = new GpuSpriteVertex
        {
            WorldPos = center + rightHalf + upHalf, TexCoord = (texW, vTop), WorldCenterXZ = centerXZ, TexId = texId, Flags = flags,
        };
        var br = new GpuSpriteVertex
        {
            WorldPos = center + rightHalf - upHalf, TexCoord = (texW, vBot), WorldCenterXZ = centerXZ, TexId = texId, Flags = flags,
        };
        var bl = new GpuSpriteVertex
        {
            WorldPos = center - rightHalf - upHalf, TexCoord = (0f, vBot), WorldCenterXZ = centerXZ, TexId = texId, Flags = flags,
        };
        WriteQuad(in tl, in tr, in br, in bl);
    }

    private void WriteQuad(in GpuSpriteVertex v0, in GpuSpriteVertex v1, in GpuSpriteVertex v2, in GpuSpriteVertex v3)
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
