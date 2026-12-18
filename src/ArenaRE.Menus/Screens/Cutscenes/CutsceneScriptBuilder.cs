namespace ArenaRE;

/// <summary>Builds queued segments for <see cref="VisionState"/> and <see cref="EndingSequenceState"/>.</summary>
public static class CutsceneScriptBuilder
{
    /// <summary>Appends the pre-movie, primary vision, and optional follow-up dream segments for <paramref name="request"/>.</summary>
    public static void BuildVisionSegments(VisionRequest request, List<VisionSegment> segments)
    {
        segments.Clear();

        if (!string.IsNullOrWhiteSpace(request.Assets.PreMovieName))
            segments.Add(new(request.Assets.PreMovieName, 0, 0, false, false, false));

        var primaryMovie = string.IsNullOrWhiteSpace(request.Assets.MovieName)
            ? VisionCatalog.ResolveCanonicalMovieName(request.TextId)
            : request.Assets.MovieName;
        var primaryColor = request.TextColorIndex != 0
            ? request.TextColorIndex
            : VisionCatalog.ResolveCanonicalTextColor(request.TextId, primaryMovie);
        var hasFollowUp = request.Assets.FollowUpTextId > 0;

        segments.Add(new(
            primaryMovie,
            request.TextId,
            primaryColor,
            request.Flags.LoopMovie,
            hasFollowUp,
            request.Flags.RecordLogbookEntry && WorldLogbookJournal.IsMainQuestDreamTemplate(request.TextId)));

        if (!hasFollowUp)
            return;

        var followUpMovie = string.IsNullOrWhiteSpace(request.Assets.FollowUpMovieName)
            ? VisionCatalog.ResolveCanonicalMovieName(request.Assets.FollowUpTextId)
            : request.Assets.FollowUpMovieName;
        var followUpColor = VisionCatalog.ResolveCanonicalTextColor(request.Assets.FollowUpTextId, followUpMovie);
        segments.Add(new(
            followUpMovie,
            request.Assets.FollowUpTextId,
            followUpColor,
            true,
            false,
            request.Flags.RecordLogbookEntry && WorldLogbookJournal.IsMainQuestDreamTemplate(request.Assets.FollowUpTextId)));
    }

    /// <summary>Appends the ordered Victory Finale or Defeat slides for <see cref="EndingSequenceState"/>.</summary>
    public static void BuildEndingSlides(bool isVictory, int staffPiecesCollected, List<EndingSlide> slides)
    {
        slides.Clear();

        if (isVictory)
        {
            AddVictorySlides(slides);
            return;
        }

        var hasPieces = staffPiecesCollected > 0;
        slides.Add(new(
            hasPieces ? VisionCatalog.JagarMovieName : VisionCatalog.DefaultMovieName,
            hasPieces ? VisionCatalog.DefeatJagarTemplateId : VisionCatalog.DefeatRiaTemplateId,
            true,
            true,
            true,
            hasPieces ? VisionCatalog.JagarWarningTextColor : VisionCatalog.RiaVisionTextColor,
            true,
            false));
    }

    private static void AddVictorySlides(List<EndingSlide> slides)
    {
        slides.Add(new(VisionCatalog.VictoryWalkMovie, 0, true, false, false, 0, false, false));
        slides.Add(new(VisionCatalog.VictoryWalkSecondMovie, 0, true, false, false, 0, true, false));
        slides.Add(new(
            VisionCatalog.VictoryJagarDeathMovie, VisionCatalog.VictoryJagarDeathTemplateId,
            true, true, false, VisionCatalog.VictoryJagarDeathTextColor, true, false));
        slides.Add(new(VisionCatalog.VictoryStaffMovie, 0, true, false, false, 0, false, false));
        slides.Add(new(VisionCatalog.VictoryKingMovie, 0, true, false, false, 0, true, false));
        slides.Add(new(
            VisionCatalog.VictoryEmperorSpeechMovie, VisionCatalog.VictoryEmperorFirstTemplateId,
            true, true, true, VisionCatalog.VictoryEmperorTextColor, true, false));
        slides.Add(new(
            VisionCatalog.VictoryEmperorSpeechMovie, VisionCatalog.VictoryEmperorSecondTemplateId,
            true, true, true, VisionCatalog.VictoryEmperorTextColor, true, false));
        slides.Add(new(
            VisionCatalog.VictoryHouseImage, VisionCatalog.VictoryHouseTemplateId,
            false, false, false, VisionCatalog.VictoryHouseTextColor, false, true));
    }
}
