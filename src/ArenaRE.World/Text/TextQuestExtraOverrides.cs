namespace ArenaRE;

/// <summary>Secondary explicit overrides for artifact, main-quest contact, clue, escort, opponent, and title macros.</summary>
public class TextQuestExtraOverrides
{
    private string? questArtifactName;
    private string? mainQuestTown;
    private string? mainQuestContact;
    private string? clueName;
    private string? nearestEnemy;
    private string? opponentName;
    private string? playerTitle;

    /// <summary>Gets a reference to an explicit artifact name override.</summary>
    public ref string? QuestArtifactName => ref questArtifactName;
    /// <summary>Gets a reference to an explicit main-quest contact city override.</summary>
    public ref string? MainQuestTown => ref mainQuestTown;
    /// <summary>Gets a reference to an explicit main-quest contact or dungeon override.</summary>
    public ref string? MainQuestContact => ref mainQuestContact;
    /// <summary>Gets a reference to the active main-quest clue item name.</summary>
    public ref string? ClueName => ref clueName;
    /// <summary>Gets a reference to an explicit escort or enemy name override.</summary>
    public ref string? NearestEnemy => ref nearestEnemy;
    /// <summary>Gets a reference to an explicit combat opponent name override.</summary>
    public ref string? OpponentName => ref opponentName;
    /// <summary>Gets a reference to an explicit title or target-class override.</summary>
    public ref string? PlayerTitle => ref playerTitle;
}
