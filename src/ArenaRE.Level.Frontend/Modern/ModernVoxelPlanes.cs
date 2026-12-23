namespace ArenaRE;

/// <summary>Read-only span view of the active voxel planes and dissolving temp walls for one Modern frame build.</summary>
public readonly ref struct ModernVoxelPlanes(
    ReadOnlySpan<ushort> wallPlane,
    ReadOnlySpan<ushort> floorPlane,
    ReadOnlySpan<ushort> ceilingPlane,
    ReadOnlySpan<TempWallEntry> tempWalls,
    int activeTempWallCount,
    ReadOnlySpan<TempWallShadeLeak> leakedWallShades,
    ReadOnlySpan<ClassicSolidCapRecord> solidWallCaps)
{
    private readonly ReadOnlySpan<ushort> wallPlane = wallPlane;
    private readonly ReadOnlySpan<ushort> floorPlane = floorPlane;
    private readonly ReadOnlySpan<ushort> ceilingPlane = ceilingPlane;
    private readonly ReadOnlySpan<TempWallEntry> tempWalls = tempWalls;
    private readonly ReadOnlySpan<TempWallShadeLeak> leakedWallShades = leakedWallShades;
    private readonly ReadOnlySpan<ClassicSolidCapRecord> solidWallCaps = solidWallCaps;

    /// <summary>Gets the active MAP1 wall plane span.</summary>
    public ReadOnlySpan<ushort> WallPlane => wallPlane;

    /// <summary>Gets the active MAP0 floor plane span.</summary>
    public ReadOnlySpan<ushort> FloorPlane => floorPlane;

    /// <summary>Gets the active MAP2 ceiling/upper-tier plane span.</summary>
    public ReadOnlySpan<ushort> CeilingPlane => ceilingPlane;

    /// <summary>Gets the active temporary Passwall/Create-Wall entries.</summary>
    public ReadOnlySpan<TempWallEntry> TempWalls => tempWalls;

    /// <summary>Gets the active count of dissolving temporary walls.</summary>
    public int ActiveTempWallCount => activeTempWallCount;

    /// <summary>Gets Classic wall faces that consumed a leaked pending temp-wall flat shade override.</summary>
    public ReadOnlySpan<TempWallShadeLeak> LeakedWallShades => leakedWallShades;

    /// <summary>Gets Classic solid MAP1 wall cells whose top caps were drawn on the active frame.</summary>
    public ReadOnlySpan<ClassicSolidCapRecord> SolidWallCaps => solidWallCaps;

    /// <summary>Looks up a leaked Classic pending temp-wall shade override for a cell face.</summary>
    public bool TryGetLeakedWallShade(int cellIdx, int side, out byte shade)
    {
        for (var i = 0; i < leakedWallShades.Length; i++)
        {
            var leak = leakedWallShades[i];

            if (leak.CellIndex == cellIdx && leak.SideDir == side)
            {
                shade = leak.ShadeStep;
                return true;
            }
        }

        shade = 0;
        return false;
    }

    /// <summary>Looks up the resolved Classic texture ID for a solid wall cell whose top cap was drawn.</summary>
    public bool TryGetSolidWallCapTexId(int cellIdx, out int texId)
    {
        for (var i = 0; i < solidWallCaps.Length; i++)
        {
            var cap = solidWallCaps[i];

            if (cap.CellIndex == cellIdx)
            {
                texId = cap.TextureId;
                return true;
            }
        }

        texId = 0;
        return false;
    }
}
