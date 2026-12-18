namespace ArenaRE;

/// <summary>Application-scoped owner of the primary 320x200 indexed screen framebuffer.</summary>
[App]
public class AppFramebuffer
{
    private readonly ClassicFramebuffer screen = new();

    /// <summary>Gets the primary 320x200 indexed screen framebuffer.</summary>
    public ClassicFramebuffer Screen => screen;
}
