namespace ArenaRE;

/// <summary>Reusable single-line classic text editor supporting cursor navigation, blinking caret, and numeric filtering.</summary>
public class ClassicLineEdit
{
    private readonly StringBuilder buffer;
    private int maxLength;
    private int cursorIndex;
    private int blinkCounter;
    private bool cursorVisible = true;
    private bool lastPollToggledBlink;
    private bool lastPollHadKey;
    private bool digitsOnly;
    private bool escExits;

    /// <summary>Gets the current character length of the buffer.</summary>
    public int Length => buffer.Length;

    /// <summary>Gets whether the XOR block cursor is visible on the current blink phase.</summary>
    public bool IsCursorVisible => cursorVisible;

    /// <summary>Gets whether the most recent blink poll toggled the XOR cursor phase.</summary>
    public bool LastPollToggledBlink => lastPollToggledBlink;

    /// <summary>Gets whether the most recent keyboard poll consumed a key and redrew the edit line.</summary>
    public bool LastPollHadKey => lastPollHadKey;

    /// <summary>Gets or sets the maximum number of characters allowed in the buffer.</summary>
    public int MaxLength
    {
        get => maxLength;
        set
        {
            maxLength = Math.Max(1, value);

            if (buffer.Length > maxLength)
                buffer.Length = maxLength;

            if (cursorIndex > buffer.Length)
                cursorIndex = buffer.Length;
        }
    }

    /// <summary>Gets or sets whether input is restricted strictly to ASCII digits 0..9.</summary>
    public bool DigitsOnly
    {
        get => digitsOnly;
        set => digitsOnly = value;
    }

    /// <summary>Gets or sets whether pressing Escape cancels the prompt instead of clearing the text buffer.</summary>
    public bool EscExits
    {
        get => escExits;
        set => escExits = value;
    }

    /// <summary>Gets or sets the current text content of the editor.</summary>
    public string Text
    {
        get => buffer.ToString();
        set
        {
            buffer.Clear();

            if (!string.IsNullOrEmpty(value))
                TryAppend(value);

            cursorIndex = buffer.Length;
            blinkCounter = 0;
            cursorVisible = true;
        }
    }

    /// <summary>Gets or sets the 0-based insertion caret index.</summary>
    public int CursorIndex
    {
        get => cursorIndex;
        set
        {
            cursorIndex = Math.Clamp(value, 0, buffer.Length);
            blinkCounter = 0;
            cursorVisible = true;
        }
    }

    /// <summary>Gets or sets the monotonic blink tick counter.</summary>
    public int BlinkCounter
    {
        get => blinkCounter;
        set
        {
            blinkCounter = Math.Max(0, value);
            cursorVisible = ((blinkCounter >> 3) & 1) == 0;
        }
    }

    /// <summary>Creates a new single-line editor with default 30-character capacity and Escape cancellation enabled.</summary>
    public ClassicLineEdit() : this(30, false, true) { }

    /// <summary>Creates a new single-line editor with maximum length <paramref name="maxLength"/>.</summary>
    public ClassicLineEdit(int maxLength, bool digitsOnly, bool escExits)
    {
        this.maxLength = Math.Max(1, maxLength);
        this.digitsOnly = digitsOnly;
        this.escExits = escExits;
        buffer = new(this.maxLength);
    }

    /// <summary>Resets buffer contents to <paramref name="initialText"/> with existing constraints.</summary>
    public void Reset(string initialText) => Reset(initialText, null, null, null);

    /// <summary>Resets buffer contents and optional editor constraints.</summary>
    public void Reset(string initialText, int? newMaxLength, bool? newDigitsOnly, bool? newEscExits)
    {
        if (newMaxLength.HasValue)
            maxLength = Math.Max(1, newMaxLength.Value);

        if (newDigitsOnly.HasValue)
            digitsOnly = newDigitsOnly.Value;

        if (newEscExits.HasValue)
            escExits = newEscExits.Value;

        buffer.Clear();

        if (!string.IsNullOrEmpty(initialText))
            TryAppend(initialText);

        cursorIndex = buffer.Length;
        blinkCounter = 0;
        cursorVisible = true;
    }

    /// <summary>Clears all text and resets the caret and blink phase to 0.</summary>
    public void Clear()
    {
        buffer.Clear();
        cursorIndex = 0;
        blinkCounter = 0;
        cursorVisible = true;
    }

    /// <summary>Clears all text and resets the caret to 0 while preserving the classic blink phase counter.</summary>
    public void ClearKeepBlink()
    {
        buffer.Clear();
        cursorIndex = 0;
        cursorVisible = false;
        lastPollHadKey = true;
    }

    /// <summary>Marks that the current poll consumed a key and redrew the edit field with the caret hidden.</summary>
    public void MarkKeyRedraw()
    {
        cursorVisible = false;
        lastPollHadKey = true;
    }

    /// <summary>Seeds the blink counter from a carried-over scratch value with the XOR caret initially hidden.</summary>
    public void SeedCarriedBlinkCounter(int initialCounter)
    {
        blinkCounter = (initialCounter - 1) & 0xFFFF;
        cursorVisible = false;
        lastPollToggledBlink = false;
        lastPollHadKey = false;
    }

    /// <summary>Advances the cursor blink phase counter by one tick.</summary>
    public void StepBlink()
    {
        blinkCounter = (blinkCounter + 1) & 0xFFFF;
        lastPollToggledBlink = (blinkCounter & 7) == 0;
        lastPollHadKey = false;

        if (lastPollToggledBlink)
            cursorVisible = !cursorVisible;
    }

    /// <summary>Attempts to insert printable ASCII character <paramref name="ch"/> at <see cref="CursorIndex"/>.</summary>
    public bool TryInsertChar(char ch)
    {
        if (ch < 0x20 || ch > 0x7E)
            return false;

        if (digitsOnly && (ch < '0' || ch > '9'))
            return false;

        if (buffer.Length >= maxLength)
        {
            cursorVisible = false;
            lastPollHadKey = true;
            return false;
        }

        buffer.Insert(cursorIndex, ch);
        cursorIndex++;
        cursorVisible = false;
        lastPollHadKey = true;
        return true;
    }

    /// <summary>Attempts to append all accepted characters from <paramref name="text"/> at <see cref="CursorIndex"/>.</summary>
    public bool TryAppend(ReadOnlySpan<char> text)
    {
        var inserted = false;

        for (var i = 0; i < text.Length; i++)
            inserted |= TryInsertChar(text[i]);

        return inserted;
    }

    /// <summary>Deletes the character immediately before <see cref="CursorIndex"/>.</summary>
    public bool Backspace()
    {
        cursorVisible = false;
        lastPollHadKey = true;

        if (cursorIndex <= 0)
            return false;

        cursorIndex--;
        buffer.Remove(cursorIndex, 1);
        return true;
    }

    /// <summary>Deletes the character at <see cref="CursorIndex"/>.</summary>
    public bool Delete()
    {
        cursorVisible = false;
        lastPollHadKey = true;

        if (cursorIndex >= buffer.Length)
            return false;

        buffer.Remove(cursorIndex, 1);
        return true;
    }

    /// <summary>Moves <see cref="CursorIndex"/> one character left.</summary>
    public bool MoveLeft()
    {
        if (cursorIndex <= 0)
            return false;

        cursorIndex--;
        blinkCounter = 0;
        cursorVisible = true;
        return true;
    }

    /// <summary>Moves <see cref="CursorIndex"/> one character right.</summary>
    public bool MoveRight()
    {
        if (cursorIndex >= buffer.Length)
            return false;

        cursorIndex++;
        blinkCounter = 0;
        cursorVisible = true;
        return true;
    }

    /// <summary>Moves <see cref="CursorIndex"/> to index 0.</summary>
    public bool MoveHome()
    {
        if (cursorIndex == 0)
            return false;

        cursorIndex = 0;
        blinkCounter = 0;
        cursorVisible = true;
        return true;
    }

    /// <summary>Moves <see cref="CursorIndex"/> to the end of the buffer.</summary>
    public bool MoveEnd()
    {
        if (cursorIndex == buffer.Length)
            return false;

        cursorIndex = buffer.Length;
        blinkCounter = 0;
        cursorVisible = true;
        return true;
    }

    /// <summary>Measures total pixel width of the first <paramref name="charCount"/> characters in <paramref name="font"/>.</summary>
    public int MeasurePrefixWidth(ArenaFont font, int charCount)
    {
        var count = Math.Clamp(charCount, 0, buffer.Length);
        var width = 0;

        for (var i = 0; i < count; i++)
            width += font.GetGlyphWidth(buffer[i]);

        return width;
    }

    /// <summary>Positions <see cref="CursorIndex"/> at the glyph under horizontal pixel offset <paramref name="relativeX"/>.</summary>
    public int SetCursorFromClickPx(ArenaFont font, int relativeX)
    {
        var acc = 0;
        var idx = 0;

        while (idx < buffer.Length)
        {
            acc += font.GetGlyphWidth(buffer[idx]);

            if (acc > relativeX)
                break;

            idx++;
        }

        cursorIndex = idx;
        blinkCounter = 0;
        cursorVisible = true;
        return cursorIndex;
    }

    /// <summary>Repositions the caret when <paramref name="cursorPos"/> clicks inside <paramref name="textRect"/>.</summary>
    public bool HandleMouseClick(ArenaFont font, Box2i textRect, Vec2i cursorPos)
    {
        if (cursorPos.X < textRect.Min.X
            || cursorPos.X > textRect.Max.X
            || cursorPos.Y < textRect.Min.Y
            || cursorPos.Y > textRect.Max.Y)
        {
            return false;
        }

        SetCursorFromClickPx(font, cursorPos.X - textRect.Min.X);
        return true;
    }

    /// <summary>Polls <paramref name="keyboard"/> for arrows, Home/End, Backspace/Delete, Escape, Enter, and text input.</summary>
    public ClassicLineEditResult PollKeyboard(RootKeyboard keyboard) => ClassicLineEditKeys.PollKeyboard(this, keyboard);
}
