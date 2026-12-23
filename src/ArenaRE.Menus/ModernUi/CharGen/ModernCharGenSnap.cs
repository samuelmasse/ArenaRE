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
    public ModernListScroll ClassListScroll;
    public int HoveredMapProvince;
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
        HoveredMapProvince = -1,
        HeaderTitle = string.Empty,
        BodyText = string.Empty,
        HeroSummary = string.Empty,
        NameInputText = "_",
        BonusPointsText = string.Empty,
        ClassInfoText = string.Empty,
        ProvinceBannerText = string.Empty,
    };

    public static int ComputeStepIndex(CharCreationStage stage) => stage switch
    {
        CharCreationStage.ChooseMode or CharCreationStage.Quiz or CharCreationStage.SelectClass => 0,
        CharCreationStage.EnterName or CharCreationStage.SelectGender => 1,
        CharCreationStage.SelectProvince or CharCreationStage.RaceBio => 2,
        CharCreationStage.AllocateStats => 3,
        _ => 4,
    };

    public static bool TryMapScreenToClassic(EntMut mapArea, Vec2 mousePos, out Vec2i classicPt)
    {
        classicPt = default;

        if (mapArea.SizeR.X <= 1f || mapArea.SizeR.Y <= 1f)
            return false;

        var rel = mousePos - mapArea.PositionR;
        var w = mapArea.SizeR.X;
        var h = mapArea.SizeR.Y;
        var rx = 0f;
        var ry = 0f;
        var rw = w;
        var rh = h;

        if (w / h > AppVulkanPresenter.ClassicDisplayAspect)
        {
            rw = h * AppVulkanPresenter.ClassicDisplayAspect;
            rx = (w - rw) * 0.5f;
        }
        else
        {
            rh = w / AppVulkanPresenter.ClassicDisplayAspect;
            ry = (h - rh) * 0.5f;
        }

        var u = (rel.X - rx) / rw;
        var v = (rel.Y - ry) / rh;

        if (u < 0f || u >= 1f || v < 0f || v >= 1f)
            return false;

        classicPt = new((int)(u * ClassicFramebuffer.Width), (int)(v * ClassicFramebuffer.Height));
        return true;
    }

    public static string CleanPrompt(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var norm = raw.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        var sb = new StringBuilder(norm.Length);
        var prevSpace = false;

        for (var i = 0; i < norm.Length; i++)
        {
            var ch = norm[i];

            if (ch == '\n')
            {
                if (i + 1 < norm.Length && norm[i + 1] == '\n')
                {
                    sb.Append("\n\n");

                    while (i + 1 < norm.Length && norm[i + 1] == '\n')
                        i++;

                    prevSpace = true;
                }
                else if (!prevSpace)
                {
                    sb.Append(' ');
                    prevSpace = true;
                }

                continue;
            }

            if (ch == ' ' && prevSpace)
                continue;

            sb.Append(ch);
            prevSpace = ch == ' ';
        }

        return sb.ToString().Trim();
    }
}
