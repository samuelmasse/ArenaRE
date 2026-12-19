namespace ArenaRE;

/// <summary>Coordinates opening and closing top-level Modern Controls and Display &amp; Audio overlays.</summary>
[App]
public class ModernOverlayCoordinator
{
    private ModernOverlayKind active;

    /// <summary>Gets the currently open Modern overlay modal, or <see cref="ModernOverlayKind.None"/>.</summary>
    public ModernOverlayKind Active => active;

    /// <summary>Gets whether any Modern settings overlay is currently open.</summary>
    public bool IsOpen => active != ModernOverlayKind.None;

    /// <summary>Opens the Modern Controls or Display &amp; Audio overlay.</summary>
    public void Open(ModernOverlayKind kind) => active = kind;

    /// <summary>Toggles <paramref name="kind"/> open or closed.</summary>
    public void Toggle(ModernOverlayKind kind) => active = active == kind ? ModernOverlayKind.None : kind;

    /// <summary>Closes any active Modern settings overlay.</summary>
    public void Close() => active = ModernOverlayKind.None;
}
