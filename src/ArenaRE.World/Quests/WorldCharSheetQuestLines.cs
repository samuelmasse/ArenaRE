namespace ArenaRE;

/// <summary>Builds character sheet quest-item rows and the Staff of Chaos / side-quest progress summary.</summary>
[World]
public class WorldCharSheetQuestLines(AppArenaContent content, WorldSession session)
{
    /// <summary>Rebuilds the quest and Staff of Chaos lines appended below occupied inventory slots.</summary>
    public void RebuildQuestLines(List<CharSheetQuestLine> questLines)
    {
        questLines.Clear();
        var q = session.Quests;
        var domains = content.IsLoaded ? content.Catalog.Tables.Domains : (ExeDomainCatalogs?)null;
        var macroQuests = domains?.WorldDomain.TextMacros.Quests;
        var loot = domains?.LevelSim.Loot;
        var link = loot?.QuestPersonLinkText ?? string.Empty;

        AppendTavernErrandLines(questLines, q, macroQuests, link);
        AppendPalaceQuestLines(questLines, q, macroQuests, link);
        AppendMainQuestLines(questLines, q, loot);
    }

    /// <summary>Builds the formatted Quest and Staff of Chaos progress summary text.</summary>
    public string BuildQuestStaffProgressText()
    {
        var q = session.Quests;
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"Staff of Chaos: {q.StaffPiecesCollected} / {WorldQuests.TotalStaffPieces} pieces");

        if (q.GameCompleted)
            sb.Append("\rJagar Tharn defeated - Tamriel saved!");
        else if (q.StaffPiecesCollected >= WorldQuests.TotalStaffPieces)
            sb.Append("\rReturn to the Imperial Palace!");
        else if (q.MainQuest.ClueItemCarried)
            sb.Append("\rCarrying Staff clue artifact.");

        var activePalace = AppendActivePalaceQuests(sb, q.Slots.PalaceQuests);
        var activeErrands = AppendActiveTavernErrands(sb, q.Slots.TavernErrands);

        if (activePalace == 0 && activeErrands == 0 && q.Slots.SideQuests.Count > 0)
        {
            for (var i = 0; i < q.Slots.SideQuests.Count && i < 4; i++)
            {
                var sq = q.Slots.SideQuests[i];
                var status = sq.IsCompleted ? "Done" : $"{sq.RemainingHours}h left";
                sb.Append(CultureInfo.InvariantCulture, $"\r{sq.GiverName}: {sq.ObjectiveSummary} ({status})");
            }
        }
        else if (activePalace == 0 && activeErrands == 0)
        {
            sb.Append("\rNo active Palace Quests or Tavern Errands.");
        }

        if (q.ArtifactQuest.Flags != 0)
            sb.Append("\rActive Artifact Quest in progress.");

        return sb.ToString();
    }

    private int AppendActivePalaceQuests(StringBuilder sb, PalaceQuestRecord[] records)
    {
        var activeCount = 0;

        for (var i = 0; i < records.Length; i++)
        {
            var rec = records[i];

            if (rec.Header.Kind != QuestKind.Active)
                continue;

            activeCount++;
            AppendQuestSummaryLine(sb, "Palace", rec.Header, rec.Endpoints.RewardGold);
        }

        return activeCount;
    }

    private int AppendActiveTavernErrands(StringBuilder sb, TavernErrandRecord[] records)
    {
        var activeCount = 0;

        for (var i = 0; i < records.Length; i++)
        {
            var rec = records[i];

            if (rec.Header.Kind != QuestKind.Active)
                continue;

            activeCount++;
            AppendQuestSummaryLine(sb, "Errand", rec.Header, rec.Endpoints.RewardGold);
        }

        return activeCount;
    }

    private void AppendQuestSummaryLine(StringBuilder sb, string prefix, QuestRecordHeader header, uint rewardGold)
    {
        var remHours = header.DeadlineMinutes > session.Clock.TotalMinutes
            ? (header.DeadlineMinutes - session.Clock.TotalMinutes) / 60u
            : 0u;
        var status = header.GoalReached ? "Ready to turn in" : $"{remHours}h left";
        sb.Append(CultureInfo.InvariantCulture, $"\r{prefix} [{header.Stage}]: {rewardGold}g ({status})");
    }

    private static void AppendTavernErrandLines(
        List<CharSheetQuestLine> questLines,
        WorldQuests q,
        MacroQuestTables? macroQuests,
        string link)
    {
        for (var i = 0; i < q.Slots.TavernErrands.Length; i++)
        {
            var rec = q.Slots.TavernErrands[i];

            if (rec.Header.Kind != QuestKind.Active)
                continue;

            if (rec.Header.Stage == QuestStage.Escort)
            {
                var placeName = GetStringAt(macroQuests?.QuestRelationNames, rec.RelationIndex);
                var label = placeName.Length > 0
                    ? $"Escort{(link.Length > 0 ? link : " to ")}{placeName}"
                    : "Escort Companion";
                questLines.Add(new(label, false));
            }
            else if (rec.Header.Stage == QuestStage.FindOneWay || rec.Header.GoalReached)
            {
                var strIndex = ((int)rec.Header.GoalKind * 10) + (rec.Header.SubValue & 0xFF);
                var itemName = CapitalizeFirst(GetStringAt(macroQuests?.QuestErrandItems, strIndex));
                questLines.Add(new(itemName.Length > 0 ? itemName : "Errand Package", false));
            }
        }
    }

    private void AppendPalaceQuestLines(
        List<CharSheetQuestLine> questLines,
        WorldQuests q,
        MacroQuestTables? macroQuests,
        string link)
    {
        for (var i = 0; i < q.Slots.PalaceQuests.Length; i++)
        {
            var rec = q.Slots.PalaceQuests[i];

            if (rec.Header.Kind != QuestKind.Active || rec.Header.Stage == QuestStage.Guard)
                continue;

            if (rec.Header.Stage == QuestStage.Escort || (rec.Header.Stage == QuestStage.Rescue && rec.Header.GoalReached))
            {
                var placeName = GetStringAt(macroQuests?.QuestRelationNames, rec.RelationIndex);
                var label = placeName.Length > 0
                    ? $"Ward{(link.Length > 0 ? link : " of ")}{placeName}"
                    : "Quest Escort";
                questLines.Add(new(label, false));
            }
            else if (rec.Header.Stage == QuestStage.Fetch && rec.Header.GoalReached)
            {
                var className = GetClassNameAt((byte)(rec.Detail.TargetClass - 0x18));
                var label = className.Length > 0
                    ? $"Captive{(link.Length > 0 ? link : " ")}{className}"
                    : "Captured Target";
                questLines.Add(new(label, false));
            }
            else if (rec.Header.Stage == QuestStage.FindOneWay || rec.Header.GoalReached)
            {
                var itemName = CapitalizeFirst(GetStringAt(macroQuests?.QuestMessageItems, rec.Header.SubValue));
                questLines.Add(new(itemName.Length > 0 ? itemName : "Palace Quest Item", false));
            }
        }
    }

    private static void AppendMainQuestLines(List<CharSheetQuestLine> questLines, WorldQuests q, LootSimCatalog? loot)
    {
        var pieces = q.StaffPiecesCollected;

        if (q.MainQuest.ClueItemCarried)
        {
            var clueName = GetStringAt(loot?.StaffPieceLabels, pieces);
            questLines.Add(new(clueName.Length > 0 ? clueName : "Staff Clue Artifact", false));
        }

        if (pieces > 0)
        {
            var fmt = loot?.Messages.StaffPieceLabelFormat ?? string.Empty;
            var label = fmt.Length > 0
                ? ReplaceFirst(fmt, "%d", pieces.ToString(CultureInfo.InvariantCulture))
                : $"Staff of Chaos ({pieces})";
            questLines.Add(new(label, true));
        }
    }

    private string GetClassNameAt(int index)
    {
        if (!content.IsLoaded)
            return string.Empty;

        var classes = content.Catalog.Characters.Classes;
        return (uint)index < (uint)classes.Count ? classes[index].Name : string.Empty;
    }

    private static string GetStringAt(string[]? list, int index) =>
        list != null && (uint)index < (uint)list.Length ? list[index] : string.Empty;

    private static string CapitalizeFirst(string text)
    {
        if (text.Length == 0 || text[0] is not (>= 'a' and <= 'z'))
            return text;

        return string.Concat(((char)(text[0] - 0x20)).ToString(), text.AsSpan(1));
    }

    private static string ReplaceFirst(string text, string token, string value)
    {
        var idx = text.IndexOf(token, StringComparison.Ordinal);
        return idx < 0 ? text : string.Concat(text.AsSpan(0, idx), value, text.AsSpan(idx + token.Length));
    }
}
