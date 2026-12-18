namespace ArenaRE;

/// <summary>Endgame audience, cutscene, and palace asset filenames unpacked from the executable.</summary>
public readonly record struct QuestEndgameAssets(
    string EndgameHouseAsset,
    string EmperorVisionAsset,
    string CutsceneMusicAsset,
    string EmperorIntroMovieAsset,
    string ImperialPalaceMifAsset);
