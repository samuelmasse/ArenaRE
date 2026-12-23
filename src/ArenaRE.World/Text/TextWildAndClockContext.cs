namespace ArenaRE;

/// <summary>Wilderness/dungeon coordinates, default packed place words, temple/ruler seeds, and clock override.</summary>
public class TextWildAndClockContext
{
    private Vec2i wildPos;
    private Vec2i dungeonPos;
    private bool useDungeonWildSeed;
    private ushort defaultPlaceWords;
    private uint templeSeedOverride = TextExpansionContext.NoTempleSeedOverride;
    private ushort questFigureSeedHigh;
    private uint? cityRulerSeed;
    private uint? clockTotalMinutes;

    /// <summary>Gets a reference to the raw 16-bit player position for wilderness seed calculation.</summary>
    public ref Vec2i WildPos => ref wildPos;
    /// <summary>Gets a reference to the saved dungeon/interior wilderness coordinates.</summary>
    public ref Vec2i DungeonPos => ref dungeonPos;
    /// <summary>Gets a reference to whether interior wild-place seeding is active.</summary>
    public ref bool UseDungeonWildSeed => ref useDungeonWildSeed;
    /// <summary>Gets a reference to the default packed tavern prefix/suffix word pair.</summary>
    public ref ushort DefaultPlaceWords => ref defaultPlaceWords;
    /// <summary>Gets a reference to the one-shot temple seed override written by %ds and consumed by %tem.</summary>
    public ref uint TempleSeedOverride => ref templeSeedOverride;
    /// <summary>Gets a reference to the carried high-word seed used by %qf figure name generation.</summary>
    public ref ushort QuestFigureSeedHigh => ref questFigureSeedHigh;
    /// <summary>Gets a reference to an optional city ruler seed override.</summary>
    public ref uint? CityRulerSeed => ref cityRulerSeed;
    /// <summary>Gets a reference to an optional total game clock minute override.</summary>
    public ref uint? ClockTotalMinutes => ref clockTotalMinutes;

    /// <summary>Resets transient temple and figure seed overrides for a new conversation.</summary>
    public void ResetForDialogue()
    {
        templeSeedOverride = TextExpansionContext.NoTempleSeedOverride;
        questFigureSeedHigh = 0;
    }
}
