namespace ArenaRE;

/// <summary>Classic numeric, fixed-point, heading, and sprintf string formatting helpers.</summary>
public static class ArenaSprintfFormatter
{
    private const ushort WildHalfThreshold = 0x2000;

    /// <summary>Selects whether a ruler title/gender roll is female ((seedLow &amp; 3) == 0).</summary>
    public static bool IsRulerFemale(byte seedLow) => (seedLow & 0b0000_0011) == 0;

    /// <summary>Formats an unsigned 16-bit integer as ASCII decimal.</summary>
    public static string FormatUInt16Decimal(ushort value) => value.ToString(CultureInfo.InvariantCulture);
    /// <summary>Formats a signed 16-bit integer as ASCII decimal.</summary>
    public static string FormatInt16Decimal(short value) => value.ToString(CultureInfo.InvariantCulture);
    /// <summary>Formats an unsigned 16-bit integer as 4 uppercase hex digits.</summary>
    public static string FormatUInt16Hex(ushort value) => value.ToString("X4", CultureInfo.InvariantCulture);
    /// <summary>Formats an unsigned 32-bit integer as ASCII decimal.</summary>
    public static string FormatUInt32Decimal(uint value) => value.ToString(CultureInfo.InvariantCulture);
    /// <summary>Formats a signed 32-bit integer as ASCII decimal.</summary>
    public static string FormatInt32Decimal(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Computes Arena's 9-bit heading (0..511) from (fromX, fromY) to (toX, toY).</summary>
    public static ushort ComputeTravelHeading(ushort fromX, ushort fromY, ushort toX, ushort toY)
    {
        var negX = (short)toX < (short)fromX;
        var absX = (ushort)(toX - fromX);

        if (negX)
            absX = (ushort)(0u - absX);

        var negY = (short)toY < (short)fromY;
        var absY = (ushort)(toY - fromY);

        if (negY)
            absY = (ushort)(0u - absY);

        ushort angle;

        if (absX > absY)
        {
            var denom = absX == 0 ? 1u : absX;
            angle = (ushort)(0x007Fu - (ushort)((absY * 64u) / denom));
        }
        else
        {
            var denom = absY == 0 ? 1u : absY;
            angle = (ushort)((absX * 64u) / denom);
        }

        if (negY)
            angle = (ushort)(0x00FFu - angle);

        if (negX)
            angle = (ushort)(0x01FFu - angle);

        return angle;
    }

    /// <summary>Computes wrapping 16-bit absolute difference between <paramref name="a"/> and <paramref name="b"/>.</summary>
    public static int AbsDiffU16(ushort a, ushort b)
    {
        var diff = (ushort)(a - b);
        return (diff & 0x8000) != 0 ? (ushort)(0u - diff) : diff;
    }

    /// <summary>Computes the 32-bit wilderness place seed from chunk origin and raw 16-bit player coordinates.</summary>
    public static uint ComputeWildPlaceSeed(Vec2i chunkOrigin, ushort posX, ushort posY)
    {
        var highWord = (ushort)(chunkOrigin.Y + (posY >= WildHalfThreshold ? 1 : 0));
        var lowWord = (ushort)(chunkOrigin.X + (posX >= WildHalfThreshold ? 1 : 0));
        return ((uint)highWord << 16) | lowWord;
    }

    /// <summary>Formats an unsigned 16.16 fixed-point value with up to 3 fractional digits.</summary>
    public static string FormatFixed16_16(uint value)
    {
        var integerPart = (ushort)(value >> 16);
        var frac = value & 0xFFFFu;
        var sb = new StringBuilder(16);
        sb.Append(FormatUInt16Decimal(integerPart));

        if (frac == 0)
            return sb.ToString();

        sb.Append('.');

        for (var digitIdx = 0; digitIdx < 3 && frac != 0; digitIdx++)
        {
            var scaled = frac * 10u;
            var digit = (ushort)(scaled / 0x10000u);
            frac = scaled % 0x10000u;
            sb.Append(FormatUInt16Decimal(digit));
        }

        return sb.ToString();
    }

    /// <summary>Formats a string using Arena's sprintf specifiers without CRLF expansion.</summary>
    public static string FormatArenaSprintf(string format, ReadOnlySpan<object?> args) =>
        FormatArenaSprintf(format, args, false);

    /// <summary>Formats a string using Arena's sprintf specifiers (%%, %d, %i, %u, %x, %X, %f, %c, %s, %ld, %lu).</summary>
    public static string FormatArenaSprintf(string format, ReadOnlySpan<object?> args, bool expandCrLf)
    {
        if (string.IsNullOrEmpty(format))
            return string.Empty;

        var sb = new StringBuilder(format.Length + 32);
        var argIdx = 0;

        for (var pos = 0; pos < format.Length;)
        {
            var c = format[pos++];

            if (c != '%')
            {
                EmitChar(sb, c, expandCrLf);
                continue;
            }

            if (pos >= format.Length)
                break;

            EmitSprintfSpecifier(sb, format, ref pos, args, ref argIdx, expandCrLf);
        }

        return sb.ToString();
    }

    private static void EmitSprintfSpecifier(
        StringBuilder sb,
        string format,
        ref int pos,
        ReadOnlySpan<object?> args,
        ref int argIdx,
        bool expandCrLf)
    {
        switch (format[pos++])
        {
            case '%':
                sb.Append('%');
                break;
            case 'd':
            case 'i':
                sb.Append(FormatInt16Decimal((short)NextU16(args, ref argIdx)));
                break;
            case 'u':
                sb.Append(FormatUInt16Decimal(NextU16(args, ref argIdx)));
                break;
            case 'x':
            case 'X':
                sb.Append(FormatUInt16Hex(NextU16(args, ref argIdx)));
                break;
            case 'f':
                sb.Append(FormatFixed16_16(NextU32(args, ref argIdx)));
                break;
            case 'c':
                sb.Append((char)(NextU16(args, ref argIdx) & 0xFF));
                break;
            case 's':
                EmitStringArg(sb, args, ref argIdx, expandCrLf);
                break;
            case 'l':
                EmitLongSpecifier(sb, format, ref pos, args, ref argIdx);
                break;
        }
    }

    private static void EmitStringArg(StringBuilder sb, ReadOnlySpan<object?> args, ref int argIdx, bool expandCrLf)
    {
        var s = argIdx < args.Length ? args[argIdx++]?.ToString() ?? string.Empty : string.Empty;

        for (var j = 0; j < s.Length; j++)
            EmitChar(sb, s[j], expandCrLf);
    }

    private static void EmitLongSpecifier(
        StringBuilder sb,
        string format,
        ref int pos,
        ReadOnlySpan<object?> args,
        ref int argIdx)
    {
        if (pos < format.Length && format[pos] == 'u')
        {
            pos++;
            sb.Append(FormatUInt32Decimal(NextU32(args, ref argIdx)));
        }
        else if (pos < format.Length && format[pos] == 'd')
        {
            pos++;
            sb.Append(FormatInt32Decimal((int)NextU32(args, ref argIdx)));
        }
    }

    private static void EmitChar(StringBuilder sb, char ch, bool expandCrLf)
    {
        if (ch == '\n' && expandCrLf)
            sb.Append('\r');

        sb.Append(ch);
    }

    private static ushort NextU16(ReadOnlySpan<object?> span, ref int argIdx) =>
        argIdx >= span.Length
            ? (ushort)0
            : span[argIdx++] switch
            {
                ushort u16 => u16,
                short i16 => (ushort)i16,
                uint u32 => (ushort)u32,
                int i32 => (ushort)i32,
                byte b => b,
                sbyte sbVal => (ushort)sbVal,
                char c => c,
                _ => (ushort)0,
            };

    private static uint NextU32(ReadOnlySpan<object?> span, ref int argIdx) =>
        argIdx >= span.Length
            ? 0u
            : span[argIdx++] switch
            {
                uint u32 => u32,
                int i32 => (uint)i32,
                ushort u16 => u16,
                short i16 => (ushort)i16,
                byte b => b,
                ulong u64 => (uint)u64,
                long i64 => (uint)i64,
                _ => 0u,
            };
}
