namespace ArenaRE;

/// <summary>Single sound effect event emitted by headless level simulation systems.</summary>
/// <param name="VocName">Archive asset name of the .VOC sample.</param>
/// <param name="WorldPosition">3D world source position in 128-unit tile coordinates.</param>
/// <param name="IsSpatial">Whether distance attenuation and stereo panning apply relative to the camera.</param>
/// <param name="VolumeScale">Per-event playback volume scale in [0..1.5].</param>
/// <param name="Priority">Sound arbitration priority (0..255).</param>
/// <param name="DosSoundId">Indexed Arena sound ID (0..34), or -1 if non-indexed.</param>
/// <param name="DosTilePos">Packed tile coordinate word ((row &lt;&lt; 8) | (col &lt;&lt; 1)).</param>
public readonly record struct LevelSoundEvent(
    string VocName,
    Vec3i WorldPosition,
    bool IsSpatial,
    float VolumeScale,
    int Priority,
    int DosSoundId,
    int DosTilePos);
