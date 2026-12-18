namespace ArenaRE;

/// <summary>Describes a vision, Staff of Chaos dream, Jagar Tharn warning, or palace audience scene.</summary>
public readonly record struct VisionRequest(
    int TextId,
    byte TextColorIndex,
    VisionAssets Assets,
    VisionFlags Flags)
{
    /// <summary>Creates the canonical Ria Silmane new-game intro vision request.</summary>
    public static VisionRequest CreateIntroVision() => new(
        VisionCatalog.IntroVisionTemplateId,
        VisionCatalog.RiaVisionTextColor,
        new(VisionCatalog.DefaultMovieName, VisionCatalog.DefaultSongName, null, 0, null),
        new(false, true, false, false));

    /// <summary>Creates the Level-2 first dream followed immediately by the Staff Piece vision.</summary>
    public static VisionRequest CreateFirstDream(int staffPieceStage)
    {
        var clampedStage = Math.Clamp(staffPieceStage, 0, WorldQuests.TotalStaffPieces);
        return new(
            VisionCatalog.FirstDreamTemplateId,
            VisionCatalog.FirstDreamTextColor,
            new(
                VisionCatalog.FirstDreamMovieName,
                VisionCatalog.DefaultSongName,
                null,
                VisionCatalog.FirstStaffPieceDreamTemplateId + clampedStage,
                VisionCatalog.DefaultMovieName),
            new(true, true, false, true));
    }

    /// <summary>Creates a canonical Staff of Chaos dream vision for <paramref name="staffPieceStage"/>.</summary>
    public static VisionRequest CreateStaffPieceDream(int staffPieceStage)
    {
        var clampedStage = Math.Clamp(staffPieceStage, 0, WorldQuests.TotalStaffPieces);
        return new(
            VisionCatalog.FirstStaffPieceDreamTemplateId + clampedStage,
            VisionCatalog.RiaVisionTextColor,
            new(VisionCatalog.DefaultMovieName, VisionCatalog.DefaultSongName, null, 0, null),
            new(true, true, false, true));
    }

    /// <summary>Creates a canonical Jagar Tharn warning vision for <paramref name="warningIndex"/> (0..7).</summary>
    public static VisionRequest CreateJagarWarning(int warningIndex)
    {
        var clampedIndex = Math.Clamp(warningIndex, 0, 7);
        return new(
            VisionCatalog.FirstJagarWarningTemplateId + clampedIndex,
            VisionCatalog.JagarWarningTextColor,
            new(VisionCatalog.JagarMovieName, VisionCatalog.DefaultSongName, null, 0, null),
            new(true, true, false, false));
    }

    /// <summary>Creates the Imperial Palace final audience reveal request.</summary>
    public static VisionRequest CreateEmperorAudience(bool returnToActiveLevel) => new(
        VisionCatalog.EmperorAudienceTemplateId,
        VisionCatalog.EmperorAudienceTextColor,
        new(VisionCatalog.JagarMovieName, VisionCatalog.EmperorAudienceSongName, VisionCatalog.MorphMovieName, 0, null),
        new(returnToActiveLevel, true, false, false));

    /// <summary>Creates the Imperial Palace final audience reveal with explicit overrides from palace contact data.</summary>
    public static VisionRequest CreateEmperorAudience(
        bool returnToActiveLevel,
        string? preMovieName,
        string? movieName,
        string? songName,
        int? textId,
        byte textColorIndex) => new(
            textId ?? VisionCatalog.EmperorAudienceTemplateId,
            textColorIndex != 0 ? textColorIndex : VisionCatalog.EmperorAudienceTextColor,
            new(
                movieName ?? VisionCatalog.JagarMovieName,
                songName ?? VisionCatalog.EmperorAudienceSongName,
                preMovieName ?? VisionCatalog.MorphMovieName,
                0,
                null),
            new(returnToActiveLevel, true, false, false));

    /// <summary>Builds a dream vision request from a <see cref="RestHoursResult"/> dream trigger.</summary>
    public static VisionRequest FromRestDream(RestHoursResult res)
    {
        var dream = res.Dream;
        var song = string.IsNullOrWhiteSpace(dream.SongName) ? VisionCatalog.DefaultSongName : dream.SongName;

        if (dream.FirstDreamTextId > 0)
        {
            var firstMovie = string.IsNullOrWhiteSpace(dream.MovieName) ? VisionCatalog.FirstDreamMovieName : dream.MovieName;
            var followUpId = dream.DreamTextId > 0 ? dream.DreamTextId : VisionCatalog.FirstStaffPieceDreamTemplateId;
            return new(
                dream.FirstDreamTextId,
                VisionCatalog.ResolveCanonicalTextColor(dream.FirstDreamTextId, firstMovie),
                new(firstMovie, song, null, followUpId, VisionCatalog.ResolveCanonicalMovieName(followUpId)),
                new(true, true, false, true));
        }

        var textId = dream.DreamTextId > 0 ? dream.DreamTextId : VisionCatalog.FirstStaffPieceDreamTemplateId;
        var movie = string.IsNullOrWhiteSpace(dream.MovieName) ? VisionCatalog.ResolveCanonicalMovieName(textId) : dream.MovieName;
        return new(
            textId,
            VisionCatalog.ResolveCanonicalTextColor(textId, movie),
            new(movie, song, null, 0, null),
            new(true, true, false, true));
    }
}
