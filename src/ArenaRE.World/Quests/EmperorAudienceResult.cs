namespace ArenaRE;

/// <summary>Result of triggering the Imperial Palace Emperor audience finale.</summary>
/// <param name="Outcome">Palace gate evaluation outcome.</param>
/// <param name="IntroMovieAsset">Intro cutscene animation asset.</param>
/// <param name="VisionMovieAsset">Emperor vision animation asset.</param>
/// <param name="VisionTextId">Emperor speech TEMPLATE.DAT text ID.</param>
/// <param name="VisionTextColor">Emperor speech VGA text color.</param>
/// <param name="CutsceneMusicAsset">Cutscene music asset.</param>
/// <param name="NextMifTemplate">Imperial Palace finale MIF filename.</param>
/// <param name="TargetAreaKind">Area kind to transition into.</param>
public readonly record struct EmperorAudienceResult(
    EmperorPalaceGateOutcome Outcome,
    string? IntroMovieAsset,
    string? VisionMovieAsset,
    ushort? VisionTextId,
    byte VisionTextColor,
    string? CutsceneMusicAsset,
    string? NextMifTemplate,
    ArenaAreaKind TargetAreaKind);
