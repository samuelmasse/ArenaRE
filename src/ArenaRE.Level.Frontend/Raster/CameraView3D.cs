namespace ArenaRE;

/// <summary>Camera transform and screen projection parameters for classic 3D software rendering.</summary>
/// <param name="X">Camera world X coordinate.</param>
/// <param name="EyeHeight">Camera vertical elevation.</param>
/// <param name="Z">Camera world Z (north-south map Y) coordinate.</param>
/// <param name="Heading">0..511 compass heading.</param>
/// <param name="ViewCenterX">Horizontal screen projection center.</param>
/// <param name="ViewCenterY">Vertical horizon projection center.</param>
/// <param name="ProjScaleX">Horizontal projection focal scale.</param>
/// <param name="ProjScaleY">Vertical projection focal scale.</param>
public readonly record struct CameraView3D(
    short X,
    short EyeHeight,
    short Z,
    int Heading,
    short ViewCenterX,
    short ViewCenterY,
    short ProjScaleX,
    short ProjScaleY);
