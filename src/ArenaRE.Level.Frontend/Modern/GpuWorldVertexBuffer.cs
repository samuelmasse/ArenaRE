namespace ArenaRE;

/// <summary>Growable preallocated vertex accumulator for dynamic Modern Vulkan 3D world geometry.</summary>
public class GpuWorldVertexBuffer
{
    private readonly GpuPointLight[] pointLights = new GpuPointLight[LevelVulkanAssets.MaxPointLights];
    private GpuWorldVertex[] vertices = new GpuWorldVertex[32768];
    private int count;
    private int pointLightCount;
    private ClassicWallState classicWall;

    /// <summary>Gets the number of emitted vertices in the current frame.</summary>
    public int Count => count;

    /// <summary>Gets the populated vertex span for upload.</summary>
    public ReadOnlySpan<GpuWorldVertex> Span => vertices.AsSpan(0, count);

    /// <summary>Resets the write cursor to zero without freeing backing storage.</summary>
    public void Clear() => count = 0;

    /// <summary>Configures optional Classic near-plane clipping and endpoint wall shading for Modern + Classic UI frames.</summary>
    public void SetClassicWallState(
        bool enabled,
        in InterpolatedCameraPose camera,
        LevelRenderSnapshot snapshot,
        in ModernSurfaceLightSnapshot surfaceLight,
        ReadOnlySpan<GpuPointLight> uploadedLights)
    {
        if (!enabled)
        {
            classicWall = default;
            pointLightCount = 0;
            return;
        }

        pointLightCount = Math.Min(uploadedLights.Length, pointLights.Length);

        if (pointLightCount > 0)
            uploadedLights[..pointLightCount].CopyTo(pointLights);

        classicWall = new()
        {
            Snapshot = snapshot,
            CamXZ = (camera.CamX, camera.CamZ),
            SinCos = (MathF.Sin(camera.HeadingRad), MathF.Cos(camera.HeadingRad)),
            HeadingSteps = ((int)MathF.Round(camera.HeadingSteps)) & 0x01FF,
            LightRange = new(surfaceLight.LightRowLimit, surfaceLight.LightRowDark, surfaceLight.BehindWallPenalty),
            IsFullDaylight = surfaceLight.IsFullDaylight,
            Enabled = true,
        };
    }

    /// <summary>Emits a vertical textured quad from <c>(x0, z0)</c> to <c>(x1, z1)</c> spanning <c>botUp..topUp</c>.</summary>
    public void AddVerticalQuad(
        float x0, float z0, float x1, float z1, float botUp, float topUp,
        float u0, float u1, float vTop, float vBot, Vec2 normalXZ, uint texId, uint flags)
    {
        var flags0 = flags;
        var flags1 = flags;

        if (classicWall.Enabled
            && !TryApplyClassicWallClipAndShade(ref x0, ref z0, ref x1, ref z1, ref u0, ref u1, normalXZ, flags, ref flags0, ref flags1))
            return;

        EnsureCapacity(6);
        var tl = BuildVertex((x0, topUp, z0), (u0, vTop), normalXZ, texId, flags0);
        var tr = BuildVertex((x1, topUp, z1), (u1, vTop), normalXZ, texId, flags1);
        var br = BuildVertex((x1, botUp, z1), (u1, vBot), normalXZ, texId, flags1);
        var bl = BuildVertex((x0, botUp, z0), (u0, vBot), normalXZ, texId, flags0);
        WriteQuad(in tl, in tr, in br, in bl);
    }

    private static GpuWorldVertex BuildVertex(Vec3 worldPos, Vec2 texCoord, Vec2 normalXZ, uint texId, uint flags) =>
        new() { WorldPos = worldPos, TexCoord = texCoord, NormalXZ = normalXZ, TexId = texId, Flags = flags };

    private bool TryApplyClassicWallClipAndShade(
        ref float x0, ref float z0, ref float x1, ref float z1, ref float u0, ref float u1,
        Vec2 normalXZ, uint flags, ref uint flags0, ref uint flags1)
    {
        var origX0 = (int)x0;
        var origZ0 = (int)z0;
        var origX1 = (int)x1;
        var origZ1 = (int)z1;

        if (!ClassicWallProjectionHelper.TryClipVerticalQuad(
                classicWall.Snapshot, classicWall.CamXZ, classicWall.SinCos, classicWall.HeadingSteps,
                classicWall.IsFullDaylight, ref x0, ref z0, ref x1, ref z1, ref u0, ref u1, out var isNearSpan, out var flipU))
            return false;

        if (isNearSpan && (u0 < 0f || u1 < 0f || u0 >= 64f || u1 >= 64f))
        {
            flags |= GpuWorldVertex.FlagClampClassicNearUOverflow;
            flags0 |= GpuWorldVertex.FlagClampClassicNearUOverflow;
            flags1 |= GpuWorldVertex.FlagClampClassicNearUOverflow;
        }

        if (classicWall.IsFullDaylight
            || (flags & (GpuWorldVertex.FlagFullbright | GpuWorldVertex.FlagHasShadeOverride)) != 0u)
            return true;

        ClassicWallProjectionHelper.ComputeWallEndpointShade(
            pointLights.AsSpan(0, pointLightCount), classicWall.LightRange,
            origX0, origZ0, origX1, origZ1, normalXZ, out var r0, out var r1);

        if (isNearSpan && flipU)
            (r0, r1) = (r1, r0);

        var baseFlags = (flags & ~0x00001F00u)
            | GpuWorldVertex.FlagHasClassicWallShade
            | (isNearSpan ? (1u << 12) : 0u);
        flags0 = baseFlags | ((uint)(r0 & 0x0F) << 8);
        flags1 = baseFlags | ((uint)(r1 & 0x0F) << 8);
        return true;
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

    private struct ClassicWallState
    {
        public LevelRenderSnapshot Snapshot;
        public Vec2 CamXZ;
        public Vec2 SinCos;
        public int HeadingSteps;
        public Vec3i LightRange;
        public bool IsFullDaylight;
        public bool Enabled;
    }
}
