namespace ArenaRE;

/// <summary>Active modal dialog or animation overlay rendered over a <see cref="CharCreationStage"/>.</summary>
public enum CharCreationOverlayKind
{
    /// <summary>No modal overlay active; render the base stage interactively.</summary>
    None = 0,
    /// <summary>Pre-quiz instructions textbox.</summary>
    QuizIntro = 1,
    /// <summary>Post-answer archetype movie animation and pedestal glow hold.</summary>
    QuizAnswerMovie = 2,
    /// <summary>Post-quiz resolved class acceptance Yes/No prompt.</summary>
    QuizConfirmClass = 3,
    /// <summary>214-step parchment unroll animation revealing <c>TAMRIEL.MNU</c>.</summary>
    ProvinceUnroll = 4,
    /// <summary>Tamriel map intro prompt asking from where the character hails.</summary>
    ProvinceIntro = 5,
    /// <summary>Chosen province homeland Yes/No confirmation menu.</summary>
    ProvinceConfirm = 6,
    /// <summary>First-time bonus point distribution notice shown once on initial stat roll.</summary>
    StatsFirstTimeNote = 7,
    /// <summary>Keep vs Reroll rolled attributes stacked menu.</summary>
    StatsConfirmReroll = 8,
    /// <summary>Unspent bonus points guard notice.</summary>
    StatsSpendPointsNotice = 9,
    /// <summary>Face selection instructions textbox.</summary>
    PortraitIntro = 10,
    /// <summary>Final confirmation Yes/No menu before entering the Imperial Dungeons.</summary>
    PortraitConfirmFinal = 11,
}
