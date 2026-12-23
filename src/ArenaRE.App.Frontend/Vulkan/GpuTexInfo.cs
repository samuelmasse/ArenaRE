namespace ArenaRE;

/// <summary>Descriptor metadata for one packed 8-bit indexed texture or sprite frame in the GPU texel pool.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct GpuTexInfo
{
    /// <summary>Byte offset of the first texel in the packed 8-bit texel storage buffer.</summary>
    public uint Offset;
    /// <summary>Texture width in texels.</summary>
    public uint Width;
    /// <summary>Texture height in texels.</summary>
    public uint Height;
    /// <summary>Layout flags (bit 0 = column-major).</summary>
    public uint Flags;
}
