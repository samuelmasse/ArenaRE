namespace ArenaRE;

/// <summary>Cached per-frame display snapshot for <see cref="ModernCharGenData"/>.</summary>
public struct ModernCharGenSnap
{
    public FlowState Flow;
    public NavState Nav;
    public TextState Text;
    public MediaState Media;

    public static ModernCharGenSnap CreateDefault() => new()
    {
        Nav = new() { HoveredMapProvince = -1 },
        Text = new()
        {
            HeaderTitle = string.Empty,
            BodyText = string.Empty,
            HeroSummary = string.Empty,
            NameInputText = "_",
            BonusPointsText = string.Empty,
            ClassInfoText = string.Empty,
            ProvinceBannerText = string.Empty,
        },
    };

    public static void PopulateSimpleStage(
        CharCreationState state, CharCreationCatalog cc, ClassDef cls, RaceDef race,
        string[] modeChoices, ref ModernCharGenSnap snap)
    {
        switch (snap.Flow.Stage)
        {
            case CharCreationStage.ChooseMode:
                snap.Text.HeaderTitle = "Select Class";
                snap.Text.BodyText = CleanPrompt(cc.Prompts.ClassMethodPrompt);

                if (cc.Menus.QuizMenu.Options.Length > 0)
                    modeChoices[0] = cc.Menus.QuizMenu.Options[0];

                if (cc.Menus.QuizMenu.Options.Length > 1)
                    modeChoices[1] = cc.Menus.QuizMenu.Options[1];

                break;
            case CharCreationStage.EnterName:
                snap.Text.HeaderTitle = string.Empty;
                snap.Text.BodyText = CleanPrompt(CharCreationTextRules.FormatPrintf(cc.Prompts.NamePromptFormat, cls.Name));
                break;
            case CharCreationStage.SelectGender:
                snap.Text.HeaderTitle = string.Empty;
                snap.Text.BodyText = CleanPrompt(cc.Prompts.SexPrompt);
                break;
            case CharCreationStage.SelectProvince:
                snap.Text.HeaderTitle = "Homeland";
                snap.Text.ProvinceBannerText = snap.Flow.Overlay == CharCreationOverlayKind.ProvinceConfirm
                    ? CleanPrompt(CharCreationTextRules.FormatPrintf(cc.Prompts.ProvinceConfirmFormat, race.ProvinceName, race.PluralName))
                    : $"{race.ProvinceName} ({race.PluralName})";
                break;
            case CharCreationStage.RaceBio:
                snap.Text.HeaderTitle = string.Empty;
                snap.Text.BodyText = CleanPrompt(state.ModernFormatBioText());
                break;
            case CharCreationStage.AllocateStats:
                snap.Text.HeaderTitle = "Attributes";
                snap.Text.BodyText = snap.Flow.Overlay == CharCreationOverlayKind.StatsSpendPointsNotice
                    ? CleanPrompt(cc.FlowTexts.SpendPointsNotice)
                    : string.Empty;
                break;
            case CharCreationStage.SelectPortrait:
                snap.Text.HeaderTitle = "Portrait";
                snap.Text.BodyText = CleanPrompt(cc.FlowTexts.FaceIntroText);
                break;
        }
    }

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

    public struct FlowState
    {
        public CharCreationState? State;
        public CharCreationStage Stage;
        public CharCreationStage PrevStage;
        public CharCreationOverlayKind Overlay;
        public bool IsGamepad;
    }

    public struct NavState
    {
        public int StepIndex;
        public int SelectedIndex;
        public int SelectedAttr;
        public ModernListScroll ClassListScroll;
        public int HoveredMapProvince;
    }

    public struct TextState
    {
        public string HeaderTitle;
        public string BodyText;
        public string HeroSummary;
        public string NameInputText;
        public string BonusPointsText;
        public string ClassInfoText;
        public string ProvinceBannerText;
    }

    public struct MediaState
    {
        public Texture2D? MapTexture;
        public Texture2D? PaperdollTexture;
    }
}
