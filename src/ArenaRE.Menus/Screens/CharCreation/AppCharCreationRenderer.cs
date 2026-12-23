namespace ArenaRE;

/// <summary>Coordinates 320x200 indexed rendering across all character creation wizard stages.</summary>
[App]
public class AppCharCreationRenderer(
    AppArenaContent content,
    AppMenuHost host,
    AppCharCreationAssets ccAssets,
    AppCharCreationTextRenderer textRenderer,
    AppCharCreationQuizRenderer quizRenderer,
    AppCharCreationProvinceRenderer provinceRenderer,
    AppCharCreationSheetRenderer sheetRenderer)
{
    private CharCreationRenderOutput lastOutput = new() { MenuRects = [] };

    /// <summary>Gets the shared character creation asset cache and hit-mask provider.</summary>
    public AppCharCreationAssets Assets => ccAssets;

    /// <summary>Gets the stacked menu button rectangles computed during the last rendered frame.</summary>
    public Box2i[] LastMenuRects => lastOutput.MenuRects;

    /// <summary>Gets the <c>POPUP2.IMG</c> class list layout computed during the last rendered frame.</summary>
    public ArenaListWindowLayout LastClassListLayout => lastOutput.ClassListLayout;

    /// <summary>Formats the localized racial bio text for step <paramref name="bioStep"/> (0..3).</summary>
    public string FormatBioStepText(
        CharacterCreationDraft draft,
        WorldTextEngine textEngine,
        int bioStep,
        string? provinceFactText) =>
        provinceRenderer.FormatBioStepText(draft, textEngine, bioStep, provinceFactText);

    /// <summary>Renders the active character creation stage, overlay, and cursor from <paramref name="frame"/>.</summary>
    public void Render(in CharCreationRenderFrame frame)
    {
        if (!RenderStage(in frame))
            return;

        DrawStageCursor(in frame, frame.Edit.CursorPos);
    }

    /// <summary>Renders the active character creation stage without drawing the classic mouse cursor.</summary>
    public bool RenderStage(in CharCreationRenderFrame frame)
    {
        host.Screen.Clear(0);

        if (frame.Edit.BackdropOnly)
        {
            RenderBackdropOnly(in frame);
            return false;
        }

        RenderActiveStage(in frame);
        return true;
    }

    /// <summary>Draws the classic mouse cursor at <paramref name="cursorPos"/> if visible for <paramref name="frame"/>.</summary>
    public void DrawStageCursor(in CharCreationRenderFrame frame, Vec2i cursorPos)
    {
        var hideCursor = frame.Stage is CharCreationStage.EnterName or CharCreationStage.RaceBio
            || frame.Overlay is CharCreationOverlayKind.QuizIntro
                or CharCreationOverlayKind.QuizAnswerMovie
                or CharCreationOverlayKind.ProvinceIntro
                or CharCreationOverlayKind.StatsFirstTimeNote
                or CharCreationOverlayKind.StatsSpendPointsNotice
                or CharCreationOverlayKind.PortraitIntro;

        if (frame.Edit.DrawCursor && !hideCursor)
            host.Ui.DrawCursor(host.Screen, cursorPos);
    }

    private void RenderBackdropOnly(in CharCreationRenderFrame frame)
    {
        switch (frame.Stage)
        {
            case CharCreationStage.SelectProvince:
            case CharCreationStage.RaceBio:
                ccAssets.DrawProvinceMapBase(-1);
                break;

            case CharCreationStage.AllocateStats:
            case CharCreationStage.SelectPortrait:
                sheetRenderer.RenderSheetBackdrop(in frame);
                break;

            case CharCreationStage.Quiz when frame.Overlay == CharCreationOverlayKind.QuizConfirmClass && !host.IsModernUiActive:
                quizRenderer.RenderQuizConfirmBackdrop(in frame);
                break;

            default:
                ccAssets.DrawStartBackdrop();
                break;
        }
    }

    private void RenderActiveStage(in CharCreationRenderFrame frame)
    {
        switch (frame.Stage)
        {
            case CharCreationStage.ChooseMode:
                RenderChooseMode(in frame);
                break;

            case CharCreationStage.Quiz:
                lastOutput.MenuRects = quizRenderer.RenderQuizStage(in frame);
                break;

            case CharCreationStage.SelectClass:
                ccAssets.DrawStartBackdrop();
                DrawSelectClass(frame.Ui.ClassScroll, frame.Ui.SelectedClassRow, frame.Edit.CursorPos);
                break;

            case CharCreationStage.EnterName:
                ccAssets.DrawStartBackdrop();
                DrawEnterName(in frame);
                break;

            case CharCreationStage.SelectGender:
                RenderSelectGender(in frame);
                break;

            case CharCreationStage.SelectProvince:
                lastOutput.MenuRects = provinceRenderer.RenderSelectProvince(in frame);
                break;

            case CharCreationStage.RaceBio:
                ccAssets.DrawProvinceMapBase(-1);
                provinceRenderer.DrawRaceBio(in frame);
                break;

            case CharCreationStage.AllocateStats:
                lastOutput.MenuRects = sheetRenderer.RenderStatAllocation(in frame);
                break;

            case CharCreationStage.SelectPortrait:
                lastOutput.MenuRects = sheetRenderer.RenderPortraitSelect(in frame);
                break;
        }
    }

    private void RenderChooseMode(in CharCreationRenderFrame frame)
    {
        ccAssets.DrawStartBackdrop();

        if (frame.Ui.IsPlayingGenericScroll && ccAssets.TryDrawGenericScrollFrame(frame.Ui.GenericScrollFrame))
            return;

        var cc = content.Catalog.Tables.Domains.UiScreens.CharCreation;
        lastOutput.MenuRects = textRenderer.DrawFormattedStackedMenu(
            host.Ui.ParchTiles, host.Ui.FontA, cc.Prompts.ClassMethodPrompt, cc.Menus.QuizMenu.Options, 0xEE, 5, 200);
    }

    private void DrawSelectClass(int scroll, int selectedRow, Vec2i cursorPos)
    {
        var cc = content.Catalog.Tables.Domains.UiScreens.CharCreation;
        var chars = content.Catalog.Characters;
        var order = chars.AlphabeticalClassIndices;
        var names = new string[order.Count];

        for (var i = 0; i < order.Count; i++)
            names[i] = chars.Classes[order[i]].Name;

        lastOutput.ClassListLayout = host.Ui.DrawListWindow(
            host.Screen, ArenaListKind.CharClass, cc.FlowTexts.ClassListTitle, names, scroll, selectedRow, cursorPos);
    }

    private void DrawEnterName(in CharCreationRenderFrame frame)
    {
        var font = host.Ui.FontA;

        if (font == null)
            return;

        var cc = content.Catalog.Tables.Domains.UiScreens.CharCreation;
        var clsName = content.Catalog.Characters.Classes[frame.Draft.Identity.ClassIndex].Name;
        var prompt = CharCreationTextRules.FormatPrintf(cc.Prompts.NamePromptFormat, clsName);
        var pad = Math.Max(0, (10 - clsName.Length) * 2 - 4);
        var paddedPrompt = pad > 0 ? prompt + new string(' ', pad) : prompt;
        const int margin = 10;
        var lineW = font.MeasureText(paddedPrompt);
        var rawW = lineW + margin * 2;
        var rawH = 3 * (font.Height + 1) + margin * 2;
        var tiles = host.Ui.ParchTiles;
        var tw = tiles != null && tiles.Frames.Count >= 9 ? tiles.Frames[0].Size.X : 20;
        var th = tiles != null && tiles.Frames.Count >= 9 ? tiles.Frames[0].Size.Y : 20;
        var boxW = Math.Max(tw * 2, ((rawW + tw - 1) / tw) * tw);
        var boxH = Math.Max(th * 2, ((rawH + th - 1) / th) * th);
        var rect = host.Ui.DrawNineSliceBox(host.Screen, tiles, 159 - (boxW >> 1), 99 - (boxH >> 1), boxW, boxH);
        var promptY = rect.Min.Y + margin + ((boxH - rawH + 1) >> 1);
        host.Screen.DrawText(font, prompt, new(159 - (lineW >> 1), promptY), 0xEE);

        var name = frame.Draft.Identity.Name;
        var inputPos = new Vec2i(60, 100);
        host.Screen.DrawText(font, name, inputPos, 0xEE);

        if (frame.Edit.CaretVisible)
            textRenderer.DrawXorBlockCaret(font, name, inputPos, frame.Edit.NameCaretIndex, 0xEE);
    }

    private void RenderSelectGender(in CharCreationRenderFrame frame)
    {
        ccAssets.DrawStartBackdrop();

        if (frame.Ui.IsPlayingGenericScroll && ccAssets.TryDrawGenericScrollFrame(frame.Ui.GenericScrollFrame))
            return;

        var cc = content.Catalog.Tables.Domains.UiScreens.CharCreation;
        lastOutput.MenuRects = textRenderer.DrawFormattedStackedMenu(
            host.Ui.ParchTiles, host.Ui.FontA, cc.Prompts.SexPrompt, cc.Menus.Sex.Options, 0xEE, 5, 200);
    }
}
