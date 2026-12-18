namespace ArenaRE;

/// <summary>Static ruler title, creature name, building name, and quest-text macro tables extracted from ACD.EXE.</summary>
public readonly record struct TextTables
{
    public required string[] RulerTitlesMale { get; init; }
    public required string[] RulerTitlesFemale { get; init; }
    public required string[] CreatureNames { get; init; }
    public required string[] TavernPrefixes { get; init; }
    public required string[] TavernPlainSuffixes { get; init; }
    public required string[] TavernWalledSuffixes { get; init; }
    public required string[] TemplePrefixes { get; init; }
    public required string[][] TempleSuffixes { get; init; }
    public required string[] StorePrefixes { get; init; }
    public required string[] StoreSuffixes { get; init; }
    public required string[] PlaceKindNames { get; init; }
    public required string PlaceKind6Default { get; init; }
    public required string PlaceKind7Literal { get; init; }
    public required string PlaceKind7Label { get; init; }
    public required string[] PlaceKind6AltNames { get; init; }
    public required byte[] NpcNameSkipCounts { get; init; }
    public required string NpcNameTitleSuffix { get; init; }
    public required string NamesDatFilename { get; init; }
    public required byte[] DaytimeTemplateLetters { get; init; }
    public required byte[] NightTemplateLetters { get; init; }
    public required byte[] MonthOrderTable { get; init; }
    public required byte[] SeasonRegionTable { get; init; }
}
