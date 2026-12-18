namespace ArenaRE;

/// <summary>Formats and deduplicates dated journal entries persisted to the logbook and player pack.</summary>
public static class WorldLogbookJournal
{
    private const int FirstStaffPieceDreamTemplateId = 0x050E;
    private const int FinalPalaceDreamTemplateId = 0x0516;

    /// <summary>Returns whether <paramref name="textId"/> identifies a Main Quest Staff Piece dream template.</summary>
    public static bool IsMainQuestDreamTemplate(int textId) =>
        textId is >= FirstStaffPieceDreamTemplateId and <= FinalPalaceDreamTemplateId;

    /// <summary>Builds a concise dated Main Quest dream summary for <paramref name="textId"/>.</summary>
    public static bool TryBuildMainQuestDreamSummary(WorldSession session, int textId, out string summary)
    {
        if (!IsMainQuestDreamTemplate(textId))
        {
            summary = string.Empty;
            return false;
        }

        var stageIndex = textId - FirstStaffPieceDreamTemplateId;

        if ((uint)stageIndex < (uint)MainQuestCatalog.StaffStages.Count)
        {
            var stage = MainQuestCatalog.StaffStages[stageIndex];
            var provinceName = session.Geography.GetProvinceName(stage.ProvinceIndex);
            summary = $"Ria Silmane appeared in a vision concerning {stage.StaffDungeonName} in {provinceName}. " +
                $"Seek counsel at the {stage.ContactBuilding} of {stage.TownName}.";
            return true;
        }

        summary = "Ria Silmane revealed that Jagar Tharn guards the Jewel of Fire within the Imperial Palace. " +
            "Return to the Imperial City to confront him.";
        return true;
    }

    /// <summary>Builds the victory epilogue logbook summary for the hero in <paramref name="session"/>.</summary>
    public static string BuildVictorySummary(WorldSession session)
    {
        var heroName = string.IsNullOrWhiteSpace(session.Player.Identity.Name)
            ? "The hero"
            : session.Player.Identity.Name;
        return $"With the Staff of Chaos restored and the Jewel of Fire shattered, {heroName} defeated Jagar Tharn, " +
            "freed Emperor Uriel Septim VII, and was named Eternal Champion.";
    }

    /// <summary>Appends a dated journal entry to both the save logbook and player pack if not already recorded.</summary>
    public static void AppendEntryIfMissing(WorldSession session, string summary)
    {
        if (string.IsNullOrWhiteSpace(summary))
            return;

        var dateHeader = session.TextEngine.FormatOrdinalDate(session.Clock.TotalMinutes, true);

        if (!session.State.Archive.Logbook.RawText.Contains(summary, StringComparison.Ordinal))
            session.State.Archive.Logbook.AddEntry(dateHeader, summary);

        var uiEntries = session.Player.Pack.LogbookEntries;

        for (var i = 0; i < uiEntries.Count; i++)
        {
            if (uiEntries[i].Contains(summary, StringComparison.Ordinal))
                return;
        }

        uiEntries.Add($"{dateHeader}\n{summary}");
    }
}
