namespace ArenaRE;

/// <summary>Renders the 10-question character creation class quiz, animated scroll roller, pedestal glow, and archetype movies.</summary>
[App]
public class AppCharCreationQuizRenderer(
    AppArenaContent content,
    AppMenuHost host,
    AppCharCreationAssets ccAssets,
    AppCharCreationTextRenderer textRenderer)
{
    /// <summary>Renders the post-quiz backdrop behind the final class confirmation box (constellation + Q10 scroll).</summary>
    public void RenderQuizConfirmBackdrop(in CharCreationRenderFrame frame)
    {
        ccAssets.DrawStartBackdrop();
        ApplyQuizPedestalGlow(frame.Quiz.ArchetypeCounts);
        DrawActiveQuizMovieFrame(in frame);

        if (ccAssets.HasQuizRollerDfas)
            DrawQuizRollerAndText(in frame, false);
    }

    /// <summary>Renders the active quiz stage and outputs any stacked/fallback menu button rects.</summary>
    public Box2i[] RenderQuizStage(in CharCreationRenderFrame frame)
    {
        ccAssets.DrawStartBackdrop();
        ApplyQuizPedestalGlow(frame.Quiz.ArchetypeCounts);
        var cc = content.Catalog.Tables.Domains.UiScreens.CharCreation;

        if (frame.Overlay == CharCreationOverlayKind.QuizIntro)
        {
            host.Ui.DrawMessageBox(
                host.Screen, host.Ui.ParchTiles, host.Ui.FontA, cc.Prompts.QuizIntroText, 0xEE, 5, true, true, 0, 0, 0, 200);
            return [];
        }

        if (frame.Overlay == CharCreationOverlayKind.QuizConfirmClass)
        {
            if (!host.IsModernUiActive)
            {
                DrawActiveQuizMovieFrame(in frame);

                if (ccAssets.HasQuizRollerDfas)
                    DrawQuizRollerAndText(in frame, false);
            }

            var clsName = content.Catalog.Characters.Classes[frame.Draft.Identity.ClassIndex].Name;
            var prompt = CharCreationTextRules.FormatPrintf(cc.Prompts.QuizConfirmFormat, clsName);
            return textRenderer.DrawFormattedStackedMenu(
                host.Ui.ParchTiles, host.Ui.FontA, prompt, cc.Menus.Confirm.Options, 0xEE, 5, 200);
        }

        if (frame.Overlay == CharCreationOverlayKind.QuizAnswerMovie)
            return RenderQuizAnswerMovie(in frame);

        if (!host.IsModernUiActive)
            DrawActiveQuizMovieFrame(in frame);

        if (ccAssets.HasQuizRollerDfas)
        {
            DrawQuizRollerAndText(in frame, true);
            return [];
        }

        return DrawQuizFallbackBoxes(frame.Quiz.Questions, frame.Quiz.QuestionIndex, frame.Edit.CursorPos);
    }

    private Box2i[] RenderQuizAnswerMovie(in CharCreationRenderFrame frame)
    {
        DrawActiveQuizMovieFrame(in frame);

        if (ccAssets.HasQuizRollerDfas)
        {
            DrawQuizRollerAndText(in frame, false);
            return [];
        }

        return DrawQuizFallbackBoxes(frame.Quiz.Questions, frame.Quiz.QuestionIndex, new(-1, -1));
    }

    private void DrawActiveQuizMovieFrame(in CharCreationRenderFrame frame)
    {
        if (frame.Quiz.ActiveMovie != null && frame.Quiz.ActiveMovieDecoder != null)
        {
            host.Screen.DrawBufferAt(
                frame.Quiz.ActiveMovieDecoder.FrameBuffer,
                frame.Quiz.ActiveMovie.Size,
                frame.Quiz.ActiveMovie.Origin,
                false);
        }
    }

    private void DrawQuizRollerAndText(in CharCreationRenderFrame frame, bool highlightHoveredOption)
    {
        DrawRollerFrame(frame.Quiz.RollerFrame);
        var font = host.Ui.TeenyFont ?? host.Ui.ArenaFont;

        if (font == null)
            return;

        var lines = frame.Quiz.ScrollLines;

        if (lines == null || lines.Count == 0)
            lines = BuildFallbackScrollLines(font, frame.Quiz.Questions, frame.Quiz.QuestionIndex);

        if (lines.Count == 0)
            return;

        var hoveredOpt = highlightHoveredOption
            ? CharCreationLayout.HitTestQuizScrollOption(lines, frame.Quiz.ScrollPixelY, frame.Edit.CursorPos)
            : -1;
        var clipMinY = CharCreationLayout.QuizViewportTopY;
        var clipMaxY = clipMinY + CharCreationLayout.QuizViewportHeight;

        for (var i = 0; i < lines.Count; i++)
        {
            var lineTopY = clipMinY + i * CharCreationLayout.QuizLineHeight - frame.Quiz.ScrollPixelY;

            if (lineTopY + font.Height <= clipMinY || lineTopY >= clipMaxY)
                continue;

            var line = lines[i];

            if (string.IsNullOrEmpty(line.Text))
                continue;

            var color = hoveredOpt >= 0 && line.OptionIndex == hoveredOpt ? (byte)0x01 : (byte)0xEE;
            textRenderer.DrawTextClippedVertical(font, line.Text, CharCreationLayout.QuizTextX, lineTopY, color, clipMinY, clipMaxY);
        }
    }

    private void DrawRollerFrame(int rollerFrame)
    {
        var rollerIdx = rollerFrame & 15;
        var roller0 = ccAssets.QuizRoller0Dfa;
        var roller1 = ccAssets.QuizRoller1Dfa;
        DfaGraphic? activeRoller;
        int localFrame;

        if (rollerIdx < 8 || roller1 == null || roller1.Frames.Count == 0)
        {
            activeRoller = roller0;
            localFrame = rollerIdx % Math.Max(1, roller0 != null ? roller0.Frames.Count : 1);
        }
        else
        {
            activeRoller = roller1;
            localFrame = (rollerIdx - 8) % roller1.Frames.Count;
        }

        if (activeRoller != null && (uint)localFrame < (uint)activeRoller.Frames.Count)
        {
            host.Screen.DrawBufferAt(
                activeRoller.Frames[localFrame],
                activeRoller.Size,
                new(0, CharCreationLayout.QuizScrollOverlayY),
                true);
        }
    }

    private void ApplyQuizPedestalGlow(Vec3i counts)
    {
        var gc = content.Catalog.Tables.Domains.UiScreens.CharCreation.GenderAndConfirm;
        ApplySinglePedestalGlow(gc.QuizPaletteBaseIndices, gc.QuizPaletteShades, 0, counts.X);
        ApplySinglePedestalGlow(gc.QuizPaletteBaseIndices, gc.QuizPaletteShades, 1, counts.Y);
        ApplySinglePedestalGlow(gc.QuizPaletteBaseIndices, gc.QuizPaletteShades, 2, counts.Z);
    }

    private void ApplySinglePedestalGlow(byte[] baseIndices, byte[] shades, int archetypeIndex, int answerCount)
    {
        if (answerCount <= 0 || (uint)archetypeIndex >= (uint)baseIndices.Length || shades.Length == 0)
            return;

        var shadeIdx = Math.Clamp(answerCount - 1, 0, shades.Length - 1);
        host.Screen.SetPaletteEntryRgb6(baseIndices[archetypeIndex], 0, 0, shades[shadeIdx]);
    }

    private Box2i[] DrawQuizFallbackBoxes(IReadOnlyList<QuizQuestion> quiz, int quizIndex, Vec2i cursorPos)
    {
        var font = host.Ui.TeenyFont;

        if (font == null || (uint)quizIndex >= (uint)quiz.Count)
            return [];

        var q = quiz[quizIndex];
        var wrappedQ = string.Join('\n', ClassicFramebuffer.WrapText(font, q.Prompt, 260));
        host.Ui.DrawMessageBox(host.Screen, host.Ui.ParchTiles, font, wrappedQ, 0xEE, 6, true, false, 0, 8, 280, 200);
        var rects = new Box2i[3];
        var y = 86;

        for (var i = 0; i < 3 && i < q.Options.Count; i++)
        {
            var letter = i == 0 ? "A) " : i == 1 ? "B) " : "C) ";
            var optText = string.Join('\n', ClassicFramebuffer.WrapText(font, letter + q.Options[i].Text, 260));
            var rect = host.Ui.DrawMessageBox(host.Screen, host.Ui.ParchTiles, font, optText, 0xEE, 5, true, false, 0, y, 280, 200);
            rects[i] = rect;

            if (AppMenuHost.ContainsInclusive(rect, cursorPos))
                host.Ui.DrawMessageBox(host.Screen, host.Ui.ParchTiles, font, optText, 0x01, 5, true, false, 0, y, 280, 200);

            y = rect.Max.Y + 2;
        }

        return rects;
    }

    private static List<QuizScrollLine> BuildFallbackScrollLines(ArenaFont font, IReadOnlyList<QuizQuestion> quiz, int quizIndex)
    {
        var result = new List<QuizScrollLine> { new(string.Empty, -1) };

        if ((uint)quizIndex >= (uint)quiz.Count)
            return result;

        var q = quiz[quizIndex];

        foreach (var line in ClassicFramebuffer.WrapText(font, q.Prompt, 276))
            result.Add(new(line, -1));

        for (var i = 0; i < q.Options.Count && i < 3; i++)
        {
            var prefix = i == 0 ? "a) " : i == 1 ? "b) " : "c) ";

            foreach (var line in ClassicFramebuffer.WrapText(font, prefix + q.Options[i].Text, 276))
                result.Add(new(line, i));
        }

        result.Add(new(string.Empty, -1));
        result.Add(new(string.Empty, -1));
        return result;
    }
}
