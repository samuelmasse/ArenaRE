namespace ArenaRE;

/// <summary>Renders the Tamriel province selection map, parchment unroll animation, and 4-step racial bio dialogs.</summary>
[App]
public class AppCharCreationProvinceRenderer(
    AppArenaContent content,
    AppMenuHost host,
    AppCharCreationAssets ccAssets,
    AppCharCreationTextRenderer textRenderer)
{
    private const int UnrollInitialStepY = -15;
    private const int ProvinceFactWrapWidth = 0x28;

    private readonly byte[] unrollBackdropBuffer = new byte[ClassicFramebuffer.PixelCount];

    /// <summary>Renders the Tamriel province selection stage and returns any stacked confirmation menu rects.</summary>
    public Box2i[] RenderSelectProvince(in CharCreationRenderFrame frame)
    {
        if (frame.Overlay == CharCreationOverlayKind.ProvinceUnroll)
        {
            DrawProvinceUnrollFrame(frame.Ui.UnrollStep);
            return [];
        }

        ccAssets.DrawProvinceMapBase(-1);

        if (frame.Ui.IsPlayingGenericScroll && ccAssets.TryDrawGenericScrollFrame(frame.Ui.GenericScrollFrame))
            return [];

        var cc = content.Catalog.Tables.Domains.UiScreens.CharCreation;

        if (frame.Overlay == CharCreationOverlayKind.ProvinceIntro)
        {
            var clsName = content.Catalog.Characters.Classes[frame.Draft.Identity.ClassIndex].Name;
            var msg = CharCreationTextRules.FormatPrintf(cc.Prompts.ProvinceMapPromptFormat, frame.Draft.Identity.Name, clsName);
            host.Ui.DrawMessageBox(host.Screen, host.Ui.ParchTiles, host.Ui.FontA, msg, 0xEE, 5, true, true, 0, 0, 0, 200);
            return [];
        }

        if (frame.Overlay == CharCreationOverlayKind.ProvinceConfirm)
        {
            var race = content.Catalog.Characters.Races[frame.Draft.Identity.RaceIndex];
            var prompt = CharCreationTextRules.FormatPrintf(cc.Prompts.ProvinceConfirmFormat, race.ProvinceName, race.PluralName);
            return textRenderer.DrawFormattedStackedMenu(
                host.Ui.ParchTiles, host.Ui.FontA, prompt, cc.Menus.Confirm.Options, 0xEE, 5, 200);
        }

        return [];
    }

    /// <summary>Formats the localized text for racial bio step <paramref name="bioStep"/> (0..3).</summary>
    public string FormatBioStepText(
        CharacterCreationDraft draft,
        WorldTextEngine textEngine,
        int bioStep,
        string? provinceFactText)
    {
        var cc = content.Catalog.Tables.Domains.UiScreens.CharCreation;
        var cls = content.Catalog.Characters.Classes[draft.Identity.ClassIndex];
        var race = content.Catalog.Characters.Races[draft.Identity.RaceIndex];
        var frame = new CharCreationRenderFrame
        {
            Draft = draft,
            TextEngine = textEngine,
            Ui = new() { BioStep = bioStep, ProvinceFactText = provinceFactText },
        };
        return BuildBioStepText(in frame, cc, cls, race).Replace('\r', '\n');
    }

    /// <summary>Renders the active step (0..3) of the post-province racial bio and blessing sequence.</summary>
    public void DrawRaceBio(in CharCreationRenderFrame frame)
    {
        if (frame.Ui.IsPlayingGenericScroll && ccAssets.TryDrawGenericScrollFrame(frame.Ui.GenericScrollFrame))
            return;

        var font = host.Ui.ArenaFont ?? host.Ui.FontA;

        if (font == null)
            return;

        var cc = content.Catalog.Tables.Domains.UiScreens.CharCreation;
        var cls = content.Catalog.Characters.Classes[frame.Draft.Identity.ClassIndex];
        var race = content.Catalog.Characters.Races[frame.Draft.Identity.RaceIndex];
        var text = BuildBioStepText(in frame, cc, cls, race);
        host.Ui.DrawMessageBox(host.Screen, host.Ui.ParchTiles, font, text, 0xEE, 5, true, true, 0, 0, 0, 200);
    }

    private void DrawProvinceUnrollFrame(int unrollStep)
    {
        ccAssets.DrawProvinceMapBase(-1);
        host.Screen.Pixels.CopyTo(unrollBackdropBuffer);
        host.Screen.Clear(0);

        var clampedStep = Math.Clamp(unrollStep, 0, CharCreationLayout.ParchmentUnrollSteps - 1);
        var stepY = UnrollInitialStepY + clampedStep;
        var revealRows = Math.Clamp(stepY, 0, ClassicFramebuffer.Height);

        if (revealRows > 0)
            unrollBackdropBuffer.AsSpan(0, revealRows * ClassicFramebuffer.Width).CopyTo(host.Screen.Pixels);

        var topDfa = ccAssets.TopUnrollDfa;

        if (topDfa != null && topDfa.Frames.Count > 0)
        {
            var dfaFrame = clampedStep % topDfa.Frames.Count;
            host.Screen.DrawBufferAt(topDfa.Frames[dfaFrame], topDfa.Size, new(0, stepY), true);
        }
    }

    private static string BuildBioStepText(
        in CharCreationRenderFrame frame,
        CharCreationCatalog cc,
        ClassDef cls,
        RaceDef race)
    {
        switch (frame.Ui.BioStep)
        {
            case 0:
            {
                var bio = CharCreationTextRules.FormatPrintf(
                    cc.Prompts.ProvinceBioFormat,
                    cls.Name,
                    frame.Draft.Identity.Name,
                    race.ProvinceName,
                    race.PluralName);

                if (frame.Draft.Identity.IsFemale)
                {
                    bio = CharCreationTextRules.ApplyFemalePronoun(
                        bio, cc.GenderAndConfirm.MatchMalePhrase, cc.GenderAndConfirm.ReplaceFemalePrefix);
                }

                return bio;
            }

            case 1:
            {
                var factBody = frame.Ui.ProvinceFactText
                    ?? frame.TextEngine.GetExpandedText(0x0581 + frame.Draft.Identity.RaceIndex);
                var wrappedBody = CharCreationTextRules.WrapDosCstrLines(factBody.Replace('\n', ' '), ProvinceFactWrapWidth);
                return $"{cc.FlowTexts.FactPrepend}{wrappedBody}\r";
            }

            case 2:
            {
                var traits = cc.GenderAndConfirm.ClassTraits;
                var trait = (uint)frame.Draft.Identity.ClassIndex < (uint)traits.Length
                    ? traits[frame.Draft.Identity.ClassIndex]
                    : string.Empty;
                return CharCreationTextRules.FormatPrintf(cc.FlowTexts.ProvinceAcceptFormat, trait, cls.Name);
            }

            default:
                return cc.FlowTexts.ProvinceContinueText;
        }
    }
}
