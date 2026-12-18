namespace ArenaRE;

/// <summary>Renders inline dungeon riddle questions, submitted answers, and XOR block cursors over the 3D view.</summary>
[Level]
public class LevelPlayRiddleModalRenderer(AppMenuHost menuHost)
{
    private const int LineStep = 10;
    private const int EditX = 50;
    private const int EditWidth = 120;
    private const int EditHeight = 10;
    private const byte TextColor = 0xF0;

    /// <summary>Draws only the riddle question lines onto <paramref name="target"/> before inline input starts.</summary>
    public void DrawRiddleQuestionOnly(ClassicFramebuffer target, RiddlePromptState riddle)
    {
        var font = ResolveFont();

        if (font == null)
            return;

        DrawQuestionLines(target, font, riddle, out _);
    }

    /// <summary>Draws the submitted riddle answer onto <paramref name="target"/> without the blinking block caret.</summary>
    public void DrawRiddleAnswerText(ClassicFramebuffer target, RiddlePromptState riddle, string answer)
    {
        if (string.IsNullOrEmpty(answer))
            return;

        var font = ResolveFont();

        if (font == null)
            return;

        var lastLineY = ComputeLastQuestionLineY(font, riddle);
        target.DrawText(font, answer, new(EditX, lastLineY + LineStep), TextColor);
    }

    /// <summary>Draws the live riddle question, typed answer text, and XOR caret, returning the clickable text box.</summary>
    public void DrawRiddlePrompt(RiddlePromptState riddle, ClassicLineEdit edit, out Box2i textRect)
    {
        textRect = default;
        var font = ResolveFont();

        if (font == null)
            return;

        var framebuffer = menuHost.Screen;
        DrawQuestionLines(framebuffer, font, riddle, out var lastLineY);

        var promptY = lastLineY + LineStep;
        var text = edit.Text;

        if (text.Length > 0)
            framebuffer.DrawText(font, text, new(EditX, promptY), TextColor);

        if (edit.IsCursorVisible)
            DrawXorBlockCaret(framebuffer, font, edit, text, promptY);

        textRect = new(new(EditX, promptY), new(EditX + EditWidth, promptY + EditHeight));
    }

    private ArenaFont? ResolveFont() => menuHost.Ui.ArenaFont ?? menuHost.Ui.TeenyFont ?? menuHost.Ui.FontA;

    private static string[] SplitQuestionLines(RiddlePromptState riddle) =>
        riddle.QuestionText
            .Replace("\r\n", "\r", StringComparison.Ordinal)
            .Replace('\n', '\r')
            .Split('\r');

    private static int ComputeStartY(RiddlePromptState riddle, int lineCount)
    {
        var shownHeight = riddle.ShownTextHeightPx > 0
            ? riddle.ShownTextHeightPx
            : (lineCount + 1) * LineStep;
        return Math.Max(0, (LevelClassicHudRenderer.HudTopY - 1) - shownHeight);
    }

    private static int ComputeLastQuestionLineY(ArenaFont font, RiddlePromptState riddle)
    {
        var rawLines = SplitQuestionLines(riddle);
        var startY = ComputeStartY(riddle, rawLines.Length);
        var lastLineY = startY;

        for (var i = 0; i < rawLines.Length; i++)
        {
            var y = startY + i * LineStep;

            if (y + font.Height > LevelClassicHudRenderer.HudTopY)
                break;

            lastLineY = y;
        }

        return lastLineY;
    }

    private static void DrawQuestionLines(ClassicFramebuffer target, ArenaFont font, RiddlePromptState riddle, out int lastLineY)
    {
        var rawLines = SplitQuestionLines(riddle);
        var startY = ComputeStartY(riddle, rawLines.Length);
        lastLineY = startY;

        for (var i = 0; i < rawLines.Length; i++)
        {
            var y = startY + i * LineStep;

            if (y + font.Height > LevelClassicHudRenderer.HudTopY)
                break;

            lastLineY = y;

            if (rawLines[i].Length == 0)
                continue;

            target.DrawTextCentered(font, rawLines[i], 160, y, 0x70);
            target.DrawTextCentered(font, rawLines[i], 161, y, TextColor);
        }
    }

    private static void DrawXorBlockCaret(
        ClassicFramebuffer framebuffer,
        ArenaFont font,
        ClassicLineEdit edit,
        string text,
        int promptY)
    {
        var caretIdx = Math.Clamp(edit.CursorIndex, 0, text.Length);
        var caretX = EditX + edit.MeasurePrefixWidth(font, caretIdx);
        var chUnder = caretIdx < text.Length ? text[caretIdx] : '\0';
        var caretW = chUnder > ' ' ? font.GetGlyphWidth(chUnder) : font.SpaceWidth;
        var caretH = Math.Max(1, font.Height - 1);
        var pixels = framebuffer.Pixels;

        for (var row = 0; row < caretH; row++)
        {
            var py = promptY + row;

            if ((uint)py >= ClassicFramebuffer.Height)
                continue;

            var rowBase = py * ClassicFramebuffer.Width;

            for (var col = 0; col < caretW; col++)
            {
                var px = caretX + col;

                if ((uint)px < ClassicFramebuffer.Width)
                    pixels[rowBase + px] ^= TextColor;
            }
        }
    }
}
