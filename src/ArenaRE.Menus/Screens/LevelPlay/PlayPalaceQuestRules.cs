namespace ArenaRE;

/// <summary>Pure coordinate, wrap-width, color, and portrait helpers for provincial palace radiant quest dialogue.</summary>
public static class PlayPalaceQuestRules
{
    /// <summary>Province index of the Imperial Province.</summary>
    public const int ImperialProvinceIndex = 8;

    /// <summary>Template text ID shown when the player declines a provincial palace inquiry or offer.</summary>
    public const ushort TextPalaceRefused = 0x000F;

    /// <summary>Wrap column width used when the alternate wide quest-prompt flag is set.</summary>
    public const int QuestAskWideWrapWidth = 0x28;

    /// <summary>Resolves the world map coordinate of a packed settlement <paramref name="targetLocationId"/>.</summary>
    public static Vec2i ResolveTargetWorldPos(CityDataTable? cityData, byte targetLocationId) =>
        QuestMapRules.ResolveLocationWorldPos(cityData, targetLocationId >> 5, targetLocationId);

    /// <summary>Resolves the world map coordinate of a province dungeon entry, or <paramref name="fallback"/> if unavailable.</summary>
    public static Vec2i ResolveDungeonWorldPos(
        CityDataTable? cityData,
        int provinceIndex,
        int dungeonLocalIndex,
        Vec2i fallback)
    {
        if (cityData == null || (uint)provinceIndex >= (uint)cityData.Provinces.Count)
            return fallback;

        var absIndex = QuestRules.CityDataDungeonBaseIndex + dungeonLocalIndex;
        var locs = cityData.Provinces[provinceIndex].Locations;
        return (uint)absIndex < (uint)locs.Count ? locs[absIndex].Position : fallback;
    }

    /// <summary>Returns whether any completed turn-in freed a companion portrait slot.</summary>
    public static bool HasFreedFacePortrait(IReadOnlyList<QuestTurnInResult> turnIns)
    {
        for (var i = 0; i < turnIns.Count; i++)
        {
            var res = turnIns[i];

            if (!res.MidpointReachedOnly && res.Stage is QuestStage.Escort or QuestStage.Fetch or QuestStage.Rescue)
                return true;
        }

        return false;
    }

    /// <summary>Resolves the wrap width for a palace Yes/No inquiry prompt.</summary>
    public static int ResolveQuestAskWrapWidth(ushort textId, ushort gameFlags)
    {
        var spec = QuestRules.ResolveQuestPromptDisplay(textId, gameFlags);
        return spec.UseAltTiles ? QuestAskWideWrapWidth : TextFormattingRules.DefaultWrapWidth;
    }

    /// <summary>Resolves the classic palette text color for a palace quest message box.</summary>
    public static byte ResolveQuestMessageColor(ushort textId, ushort gameFlags) =>
        QuestRules.ResolveQuestTextDisplay(textId, gameFlags).TextColor;
}
