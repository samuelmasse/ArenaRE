namespace ArenaRE;

/// <summary>Shared per-frame billboard projection parameters for Modern 3D sprite emitters.</summary>
public readonly record struct SpriteBuildContext(
    InterpolatedCameraPose Camera,
    Vec2 CamRightXZ,
    Vec2 CamFwdXZ,
    Vec2i PlayerTile,
    Vec2 PitchSinCos,
    Vec2i CeilAndRings,
    float InterpAlpha,
    uint PackedTickAndFlags)
{
    private const uint ClassicProjBit = 0x80000000u;
    private const uint ClassicHorizCullBit = 0x40000000u;
    private const uint TickMask = 0x3FFFFFFFu;

    /// <summary>Packs animation tick and Classic-UI projection flags into <see cref="PackedTickAndFlags"/>.</summary>
    public static uint PackTickAndFlags(uint animTick, bool useClassicProjection, bool allowClassicHorizontalCull) =>
        (animTick & TickMask)
        | (useClassicProjection ? ClassicProjBit : 0u)
        | (allowClassicHorizontalCull ? ClassicHorizCullBit : 0u);

    /// <summary>Gets horizontal camera position (X, Z).</summary>
    public Vec2 CamXZ => new(Camera.CamX, Camera.CamZ);

    /// <summary>Gets camera eye elevation above the floor.</summary>
    public float EyeUp => Camera.EyeUp;

    /// <summary>Gets sine of camera pitch angle.</summary>
    public float SinPitch => PitchSinCos.X;

    /// <summary>Gets cosine of camera pitch angle.</summary>
    public float CosPitch => PitchSinCos.Y;

    /// <summary>Gets the level ceiling height in world units.</summary>
    public int CeilH => CeilAndRings.X;

    /// <summary>Gets the active concentric-ring draw radius.</summary>
    public int DrawRings => CeilAndRings.Y;

    /// <summary>Gets the active sprite animation tick counter.</summary>
    public uint AnimTick => PackedTickAndFlags & TickMask;

    /// <summary>Gets whether Classic fixed-point billboard projection should be used for this frame.</summary>
    public bool UseClassicProjection => (PackedTickAndFlags & ClassicProjBit) != 0u;

    /// <summary>Gets whether 4:3 Classic horizontal edge culls are enabled (disabled in widescreen).</summary>
    public bool AllowClassicHorizontalCull => (PackedTickAndFlags & ClassicHorizCullBit) != 0u;

    /// <summary>Returns whether world coordinate (<paramref name="wx"/>, <paramref name="wz"/>) lies within active draw rings.</summary>
    public bool IsWithinDrawRings(float wx, float wz)
    {
        var col = (int)MathF.Floor(wx / LevelVoxelGrid.TileUnits);
        var row = (int)MathF.Floor(wz / LevelVoxelGrid.TileUnits);
        return Math.Abs(col - PlayerTile.X) <= DrawRings && Math.Abs(row - PlayerTile.Y) <= DrawRings;
    }

    /// <summary>Returns whether world coordinate (<paramref name="wx"/>, <paramref name="wz"/>) is in front and in draw range.</summary>
    public bool IsWithinRange(float wx, float wz)
    {
        var dx = wx - Camera.CamX;
        var dz = wz - Camera.CamZ;
        var horizDepth = dx * CamFwdXZ.X + dz * CamFwdXZ.Y;

        if (MathF.Abs(SinPitch) <= 0.0001f)
        {
            if (horizDepth <= LevelRasterConstants.SpriteMinDepth)
                return false;
        }
        else
        {
            var vertSpan = SinPitch >= 0f ? MathF.Max(CeilH, EyeUp + 128f) - EyeUp : MathF.Min(-98f, EyeUp - 128f) - EyeUp;

            if (horizDepth * CosPitch + vertSpan * SinPitch <= LevelRasterConstants.SpriteMinDepth * CosPitch)
                return false;
        }

        return IsWithinDrawRings(wx, wz);
    }
}
