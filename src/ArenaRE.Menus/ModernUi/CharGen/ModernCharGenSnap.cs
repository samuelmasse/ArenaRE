namespace ArenaRE;

/// <summary>Cached per-frame display snapshot for <see cref="ModernCharGenData"/>.</summary>
internal struct ModernCharGenSnap
{
    public CharCreationState? State;
    public CharCreationStage Stage;
    public CharCreationStage PrevStage;
    public CharCreationOverlayKind Overlay;
    public bool IsGamepad;
    public int StepIndex;
    public int SelectedIndex;
    public int SelectedAttr;
    public int ClassScroll;
    public string HeaderTitle;
    public string BodyText;
    public string HeroSummary;
    public string NameInputText;
    public string BonusPointsText;
    public string ClassInfoText;
    public string ProvinceBannerText;
    public Texture2D? MapTexture;
    public Texture2D? PaperdollTexture;

    public static ModernCharGenSnap CreateDefault() => new()
    {
        HeaderTitle = string.Empty,
        BodyText = string.Empty,
        HeroSummary = string.Empty,
        NameInputText = "_",
        BonusPointsText = string.Empty,
        ClassInfoText = string.Empty,
        ProvinceBannerText = string.Empty,
    };
}
