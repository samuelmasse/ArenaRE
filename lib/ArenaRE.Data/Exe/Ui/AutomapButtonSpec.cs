namespace ArenaRE;

/// <summary>Interactive automap compass button bounds and handler code unpacked from the executable.</summary>
/// <param name="Rect">Screen-space button bounds.</param>
/// <param name="Handler">Canonical automap action handler code.</param>
public readonly record struct AutomapButtonSpec(
    Box2i Rect,
    ushort Handler);
