namespace ArenaRE;

/// <summary>Classic 320x200 indexed pixel buffers holding the frozen 3D backdrop and pixel dissolve endpoints.</summary>
internal struct NpcTalkScreenBuffers
{
    public byte[] Backdrop;
    public byte[] DissolveFrom;
    public byte[] DissolveTo;
    public bool HasBackdrop;
}
