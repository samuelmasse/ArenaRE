namespace ArenaRE;

/// <summary>Classic 320x200 hit-test rectangles and scroll metrics for character creation screens.</summary>
public static class CharCreationLayout
{
    /// <summary>Total vertical unroll steps executed by the Tamriel map parchment unroll.</summary>
    public const int ParchmentUnrollSteps = 214;
    /// <summary>Vertical pixel height per line inside the quiz scroll parchment.</summary>
    public const int QuizLineHeight = 8;
    /// <summary>Visible pixel height of the quiz scroll text window.</summary>
    public const int QuizViewportHeight = 48;
    /// <summary>Horizontal left margin for quiz scroll text lines.</summary>
    public const int QuizTextX = 0x14;
    /// <summary>Vertical top coordinate of the quiz scroll text viewport.</summary>
    public const int QuizViewportTopY = 136;
    /// <summary>Vertical top coordinate where the quiz scroll roller DFA is drawn.</summary>
    public const int QuizScrollOverlayY = 120;

    /// <summary>Visual Done button rectangle on <c>CHARSTAT.IMG</c>.</summary>
    public static readonly Box2i SheetDoneRect = new(new(12, 176), new(40, 193));
    /// <summary>Classic Done click region on the bottom-left sheet corner.</summary>
    public static readonly Box2i DosDoneRect = new(new(0, 170), new(31, 187));
    /// <summary>Inline character-name edit hitbox on <c>CHARSTAT.IMG</c>.</summary>
    public static readonly Box2i SheetNameEditRect = new(new(11, 7), new(111, 17));
    /// <summary>Portrait head click region (220, 0, 60x52).</summary>
    public static readonly Box2i PortraitHeadRect = new(new(220, 0), new(280, 52));
    /// <summary>Initial top (+) half of <c>UPDOWN.IMG</c> at attribute row 0.</summary>
    public static readonly Box2i PortraitArrowUpRect = new(new(38, 48), new(50, 56));
    /// <summary>Top wooden scroll roller click region (scrolls quiz text up).</summary>
    public static readonly Box2i QuizTopRollerRect = new(new(0, 119), new(320, 137));
    /// <summary>Bottom wooden scroll roller click region (scrolls quiz text down).</summary>
    public static readonly Box2i QuizBottomRollerRect = new(new(0, 183), new(320, 200));
    /// <summary>48px-tall visible quiz parchment text viewport (y 136..183).</summary>
    public static readonly Box2i QuizTextViewportRect = new(new(20, 136), new(300, 183));

    /// <summary>Returns the attribute selection hitbox for attribute <paramref name="index"/> (0..7).</summary>
    public static Box2i GetAttrSelectRect(int index) =>
        new(new(7, 52 + index * 8), new(37, 60 + index * 8));

    /// <summary>Returns the top (+) half of <c>UPDOWN.IMG</c> for <paramref name="selectedAttr"/>.</summary>
    public static Box2i GetUpArrowRect(int selectedAttr) =>
        new(new(38, 48 + selectedAttr * 8), new(50, 56 + selectedAttr * 8));

    /// <summary>Returns the bottom (-) half of <c>UPDOWN.IMG</c> for <paramref name="selectedAttr"/>.</summary>
    public static Box2i GetDownArrowRect(int selectedAttr) =>
        new(new(38, 57 + selectedAttr * 8), new(50, 66 + selectedAttr * 8));

    /// <summary>Returns whether <paramref name="point"/> hits the sheet Done button.</summary>
    public static bool IsDoneButtonHit(Vec2i point) =>
        AppMenuHost.ContainsInclusive(SheetDoneRect, point) || AppMenuHost.ContainsInclusive(DosDoneRect, point);

    /// <summary>Returns the 0..2 answer option index under <paramref name="cursorPos"/> inside the quiz scroll viewport, or -1.</summary>
    public static int HitTestQuizScrollOption(IReadOnlyList<QuizScrollLine> lines, int scrollPixelY, Vec2i cursorPos)
    {
        if (!AppMenuHost.ContainsInclusive(QuizTextViewportRect, cursorPos))
            return -1;

        var contentY = (cursorPos.Y - QuizViewportTopY) + scrollPixelY;
        var lineIdx = contentY / QuizLineHeight;
        return (uint)lineIdx < (uint)lines.Count ? lines[lineIdx].OptionIndex : -1;
    }
}
