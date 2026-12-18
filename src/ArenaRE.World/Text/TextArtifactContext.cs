namespace ArenaRE;

/// <summary>Main quest stage, artifact indices, dungeon provinces, and informant negotiation context.</summary>
public class TextArtifactContext
{
    private readonly TextInformantContext informant = new();
    private int mainQuestStage;
    private int questArtifactIndex;
    private int wornArtifactIndex;
    private int mapDungeonProvinceIndex;
    private int artifactProvinceIndex;

    /// <summary>Gets the informant seed, timer, wait days, and negotiated price context.</summary>
    public TextInformantContext Informant => informant;

    /// <summary>Gets a reference to the 0..7 Staff of Chaos main-quest stage.</summary>
    public ref int MainQuestStage => ref mainQuestStage;
    /// <summary>Gets a reference to the 0..15 artifact quest step index.</summary>
    public ref int QuestArtifactIndex => ref questArtifactIndex;
    /// <summary>Gets a reference to the 0..15 worn artifact index.</summary>
    public ref int WornArtifactIndex => ref wornArtifactIndex;
    /// <summary>Gets a reference to the primary/map quest dungeon province index.</summary>
    public ref int MapDungeonProvinceIndex => ref mapDungeonProvinceIndex;
    /// <summary>Gets a reference to the secondary/artifact dungeon province index.</summary>
    public ref int ArtifactProvinceIndex => ref artifactProvinceIndex;
}
