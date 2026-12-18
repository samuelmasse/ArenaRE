namespace ArenaRE;

/// <summary>Canonical vision, dream, warning, and ending template IDs, asset filenames, and subtitle formatting helpers.</summary>
public static class VisionCatalog
{
    /// <summary>Ria Silmane new-game intro vision template ID.</summary>
    public const int IntroVisionTemplateId = 0x0578;

    /// <summary>Level-2 first dream template ID.</summary>
    public const int FirstDreamTemplateId = 0x05DC;

    /// <summary>First Staff of Chaos dream template ID (Fang Lair).</summary>
    public const int FirstStaffPieceDreamTemplateId = 0x050E;

    /// <summary>Eighth Staff of Chaos dream template ID (Dagoth-Ur).</summary>
    public const int LastStaffPieceDreamTemplateId = 0x0515;

    /// <summary>Post-eighth Staff Piece Imperial Palace dream template ID.</summary>
    public const int FinalPalaceDreamTemplateId = 0x0516;

    /// <summary>First Jagar Tharn warning vision template ID.</summary>
    public const int FirstJagarWarningTemplateId = 0x0570;

    /// <summary>Last Jagar Tharn warning vision template ID.</summary>
    public const int LastJagarWarningTemplateId = 0x0577;

    /// <summary>Imperial Palace Emperor reveal template ID.</summary>
    public const int EmperorAudienceTemplateId = 0x05A7;

    /// <summary>Victory epilogue house image template ID.</summary>
    public const int VictoryHouseTemplateId = 0x0579;

    /// <summary>Defeat Ria Silmane vision template ID when 0 Staff Pieces collected.</summary>
    public const int DefeatRiaTemplateId = 0x057A;

    /// <summary>Defeat Jagar Tharn vision template ID when 1+ Staff Pieces collected.</summary>
    public const int DefeatJagarTemplateId = 0x057B;

    /// <summary>Victory Jagar Tharn death cry template ID.</summary>
    public const int VictoryJagarDeathTemplateId = 0x057C;

    /// <summary>Victory Emperor Uriel Septim VII first speech template ID.</summary>
    public const int VictoryEmperorFirstTemplateId = 0x057D;

    /// <summary>Victory Emperor Uriel Septim VII Eternal Champion speech template ID.</summary>
    public const int VictoryEmperorSecondTemplateId = 0x057F;

    /// <summary>Default Ria Silmane vision movie filename.</summary>
    public const string DefaultMovieName = "VISION.FLC";

    /// <summary>Level-2 first dream movie filename.</summary>
    public const string FirstDreamMovieName = "CHAOSVSN.FLC";

    /// <summary>Jagar Tharn warning, defeat, and audience movie filename.</summary>
    public const string JagarMovieName = "JAGAR.FLC";

    /// <summary>Emperor-to-Jagar transformation pre-movie filename.</summary>
    public const string MorphMovieName = "MORPH.FLC";

    /// <summary>Default vision and dream background music filename.</summary>
    public const string DefaultSongName = "VISION.XMI";

    /// <summary>Imperial Palace Emperor audience and victory background music filename.</summary>
    public const string EmperorAudienceSongName = "EVLINTRO.XMI";

    /// <summary>First victory finale FLIC: approaching the Jewel of Fire.</summary>
    public const string VictoryWalkMovie = "WALK.FLC";

    /// <summary>Second victory finale FLIC: unleashing the Staff of Chaos.</summary>
    public const string VictoryWalkSecondMovie = "AFLC2.FLC";

    /// <summary>Third victory finale FLIC: Jagar Tharn's demise.</summary>
    public const string VictoryJagarDeathMovie = "NUJAGDTH.FLC";

    /// <summary>Fourth victory finale FLIC: Staff of Chaos releasing the rift.</summary>
    public const string VictoryStaffMovie = "STAFF.FLC";

    /// <summary>Fifth victory finale FLIC: Emperor Uriel Septim VII returning.</summary>
    public const string VictoryKingMovie = "KING.FLC";

    /// <summary>Sixth/seventh victory finale FLIC: Emperor speaking.</summary>
    public const string VictoryEmperorSpeechMovie = "NUKING.FLC";

    /// <summary>Final victory finale image: Eternal Champion epilogue screen.</summary>
    public const string VictoryHouseImage = "HOUSE.IMG";

    /// <summary>Ria Silmane vision subtitle palette index.</summary>
    public const byte RiaVisionTextColor = 0x2F;

    /// <summary>Level-2 first dream subtitle palette index.</summary>
    public const byte FirstDreamTextColor = 0x33;

    /// <summary>Jagar Tharn warning and defeat subtitle palette index.</summary>
    public const byte JagarWarningTextColor = 0xF5;

    /// <summary>Emperor audience reveal subtitle palette index.</summary>
    public const byte EmperorAudienceTextColor = 0x39;

    /// <summary>Victory Jagar Tharn death subtitle palette index.</summary>
    public const byte VictoryJagarDeathTextColor = 0x64;

    /// <summary>Victory Emperor speech subtitle palette index.</summary>
    public const byte VictoryEmperorTextColor = 0x99;

    /// <summary>Victory house epilogue overlay palette index.</summary>
    public const byte VictoryHouseTextColor = 0x5C;

    /// <summary>Movie clip bottom Y coordinate for vision cutscenes.</summary>
    public const int MovieClipBottom = 0x00A7;

    /// <summary>Horizontal center X coordinate for vision subtitles.</summary>
    public const int SubtitleCenterX = 0x00A0;

    /// <summary>Starting Y coordinate of the first subtitle line.</summary>
    public const int SubtitleStartY = 0x00AA;

    /// <summary>Vertical pixel stride between consecutive subtitle lines.</summary>
    public const int SubtitleLineStepY = 10;

    /// <summary>Maximum number of centered subtitle lines displayed per page.</summary>
    public const int LinesPerPage = 3;

    /// <summary>Starting Y coordinate for victory house epilogue lines.</summary>
    public const int EndgameHouseTextStartY = 0x0032;

    /// <summary>Vertical pixel stride between victory house epilogue lines.</summary>
    public const int EndgameHouseLineStepY = 10;

    /// <summary>Minimum FLIC frame delay divisor in milliseconds matching 18.2 Hz PIT ticks.</summary>
    public const int FlicTickDivisorMs = 0x0037;

    private const int SafeMaxSubtitlePixelWidth = 316;

    /// <summary>Returns the canonical FLIC filename for vision template ID <paramref name="textId"/>.</summary>
    public static string ResolveCanonicalMovieName(int textId) => textId switch
    {
        FirstDreamTemplateId => FirstDreamMovieName,
        >= FirstJagarWarningTemplateId and <= LastJagarWarningTemplateId => JagarMovieName,
        DefeatJagarTemplateId or EmperorAudienceTemplateId => JagarMovieName,
        VictoryJagarDeathTemplateId => VictoryJagarDeathMovie,
        VictoryEmperorFirstTemplateId or VictoryEmperorSecondTemplateId => VictoryEmperorSpeechMovie,
        _ => DefaultMovieName,
    };

    /// <summary>Returns the canonical VGA palette color index for <paramref name="textId"/> and <paramref name="movieName"/>.</summary>
    public static byte ResolveCanonicalTextColor(int textId, string? movieName) => textId switch
    {
        FirstDreamTemplateId => FirstDreamTextColor,
        >= FirstJagarWarningTemplateId and <= LastJagarWarningTemplateId => JagarWarningTextColor,
        DefeatJagarTemplateId => JagarWarningTextColor,
        EmperorAudienceTemplateId => EmperorAudienceTextColor,
        VictoryJagarDeathTemplateId => VictoryJagarDeathTextColor,
        VictoryEmperorFirstTemplateId or VictoryEmperorSecondTemplateId => VictoryEmperorTextColor,
        VictoryHouseTemplateId => VictoryHouseTextColor,
        IntroVisionTemplateId or DefeatRiaTemplateId => RiaVisionTextColor,
        >= FirstStaffPieceDreamTemplateId and <= FinalPalaceDreamTemplateId => RiaVisionTextColor,
        _ => ResolveColorFromMovieName(movieName),
    };

    /// <summary>Formats the CD-ROM speech clip path for <paramref name="textId"/> and <paramref name="voiceHalfIndex"/>.</summary>
    public static string FormatSpeechClipPath(int textId, int voiceHalfIndex)
    {
        var clampedHalf = Math.Max(0, voiceHalfIndex);
        var partNum = clampedHalf >> 1;
        var half = (clampedHalf & 1) == 0 ? 'A' : 'B';
        return string.Create(CultureInfo.InvariantCulture, $"SPEECH/{textId}_{partNum:D2}{half}.VOC");
    }

    /// <summary>Splits wrapped subtitle text on CR and LF boundaries, discarding empty lines.</summary>
    public static List<string> SplitVisionLines(string text)
    {
        var lines = new List<string>();

        if (string.IsNullOrWhiteSpace(text))
            return lines;

        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        var start = 0;

        for (var i = 0; i <= normalized.Length; i++)
        {
            if (i < normalized.Length && normalized[i] != '\n' && normalized[i] != '\r')
                continue;

            var line = normalized.AsSpan(start, i - start).Trim();

            if (!line.IsEmpty)
                lines.Add(line.ToString());

            start = i + 1;
        }

        return lines;
    }

    /// <summary>Wraps expanded vision text at 60 columns and guards any line exceeding 316px width.</summary>
    public static List<string> BuildWrappedLines(ArenaFont? font, string rawText)
    {
        var result = new List<string>();

        if (string.IsNullOrWhiteSpace(rawText))
            return result;

        var wrapped = TextFormattingRules.WrapText(rawText, TextFormattingRules.DefaultWrapWidth);
        var dosLines = SplitVisionLines(wrapped);

        for (var i = 0; i < dosLines.Count; i++)
        {
            var line = dosLines[i];

            if (font != null && font.MeasureText(line) > SafeMaxSubtitlePixelWidth)
                result.AddRange(ClassicFramebuffer.WrapText(font, line, SafeMaxSubtitlePixelWidth));
            else result.Add(line);
        }

        return result;
    }

    private static byte ResolveColorFromMovieName(string? movieName)
    {
        if (string.IsNullOrWhiteSpace(movieName))
            return RiaVisionTextColor;

        if (movieName.Equals(FirstDreamMovieName, StringComparison.OrdinalIgnoreCase))
            return FirstDreamTextColor;

        if (movieName.Equals(JagarMovieName, StringComparison.OrdinalIgnoreCase))
            return JagarWarningTextColor;

        if (movieName.Equals(VictoryJagarDeathMovie, StringComparison.OrdinalIgnoreCase))
            return VictoryJagarDeathTextColor;

        if (movieName.Equals(VictoryEmperorSpeechMovie, StringComparison.OrdinalIgnoreCase))
            return VictoryEmperorTextColor;

        if (movieName.Equals(VictoryHouseImage, StringComparison.OrdinalIgnoreCase))
            return VictoryHouseTextColor;

        return RiaVisionTextColor;
    }
}
