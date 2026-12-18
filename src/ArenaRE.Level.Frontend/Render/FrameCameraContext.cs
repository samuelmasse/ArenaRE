namespace ArenaRE;

/// <summary>Per-frame camera position, player tile, heading, horizon, and projection view parameters.</summary>
public struct FrameCameraContext
{
    /// <summary>Offset camera world X coordinate.</summary>
    public int CamX;
    /// <summary>Offset camera world Z (north-south map Y) coordinate.</summary>
    public int CamZ;
    /// <summary>Camera eye elevation above floor level.</summary>
    public int EyeHeight;
    /// <summary>0..511 compass heading.</summary>
    public int Heading;
    /// <summary>Camera map column.</summary>
    public int PlayerCol;
    /// <summary>Camera map row.</summary>
    public int PlayerRow;
    /// <summary>Active viewport horizon scanline Y.</summary>
    public int HorizonY;
    /// <summary>Packed camera projection view for software rasterization.</summary>
    public CameraView3D Camera;
}
