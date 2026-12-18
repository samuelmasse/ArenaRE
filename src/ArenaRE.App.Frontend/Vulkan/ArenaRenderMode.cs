namespace ArenaRE;

/// <summary>Selects between authentic classic 320x200 software rendering and native-resolution Vulkan 3D rendering.</summary>
public enum ArenaRenderMode
{
    /// <summary>Classic 320x200 software 3D voxel raycaster presented at 4:3.</summary>
    Classic = 0,

    /// <summary>Native-resolution widescreen Vulkan 1.3 hardware 3D renderer with sub-tick interpolation.</summary>
    Modern = 1,
}
