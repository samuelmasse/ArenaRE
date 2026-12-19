namespace ArenaRE;

/// <summary>
/// Projects <see cref="CharCreationState"/> across all 9 classic wizard stages into cached strings,
/// textures, and keyboard/gamepad navigation commands for <see cref="ModernCharGenView"/>.
/// </summary>
[App]
public class ModernCharGenData(
    AppArenaContent content,
    AppMenuHost host,
    AppModernControls modernControls,
    RootUiCursor uiCursor,
    ArenaRetroDynamicSprites dynamicSprites)
{
    /// <summary>Number of visible class rows shown in the scrollable 18-class picker.</summary>
    public const int VisibleClassRows = 9;

    /// <summary>Number of playable Tamriel homeland provinces/races.</summary>
    public const int RaceCount = 8;

    private static readonly string[] AttrNames =
    [
        "STRENGTH", "INTELLIGENCE", "WILLPOWER", "AGILITY",
        "SPEED", "ENDURANCE", "PERSONALITY", "LUCK",
    ];

    private static readonly string[] SampleHeroNames =
    [
        "Talos", "Uriel", "Barenziah", "Ria", "Ocato", "Cyrus", "Lyris", "Abnur", "Valen", "Fargoth",
    ];

    private readonly string[] classRowLabels = new string[VisibleClassRows];
    private readonly int[] classRowIndices = new int[VisibleClassRows];
    private readonly string[] quizOptions = new string[3];
    private readonly string[] raceLabels = new string[RaceCount];
    private readonly string[] attrValues = new string[WorldPlayer.AttributeCount];
    private ModernCharGenSnap snap = ModernCharGenSnap.CreateDefault();

    /// <summary>Gets the active character creation wizard stage.</summary>
    public CharCreationStage Stage => snap.Stage;

    /// <summary>Gets the active modal overlay within the current stage.</summary>
    public CharCreationOverlayKind Overlay => snap.Overlay;

    /// <summary>Gets whether the gamepad is currently the active input device.</summary>
    public bool IsGamepad => snap.IsGamepad;

    /// <summary>Gets the top wizard step index (0=Class, 1=Identity, 2=Homeland, 3=Stats, 4=Portrait).</summary>
    public int StepIndex => snap.StepIndex;

    /// <summary>Gets the current stage headline.</summary>
    public string HeaderTitle => snap.HeaderTitle;

    /// <summary>Gets the current stage prompt or body text.</summary>
    public string BodyText => snap.BodyText;

    /// <summary>Gets the formatted hero summary line (name, race, class, HP, SP, gold).</summary>
    public string HeroSummary => snap.HeroSummary;

    /// <summary>Gets the typed character name with blinking caret.</summary>
    public string NameInputText => snap.NameInputText;

    /// <summary>Gets the remaining bonus attribute points text.</summary>
    public string BonusPointsText => snap.BonusPointsText;

    /// <summary>Gets the selected class details panel text.</summary>
    public string ClassInfoText => snap.ClassInfoText;

    /// <summary>Gets the selected province confirmation prompt or homeland subtitle.</summary>
    public string ProvinceBannerText => snap.ProvinceBannerText;

    /// <summary>Gets the currently focused index for the active stage.</summary>
    public int SelectedIndex => snap.SelectedIndex;

    /// <summary>Gets the selected attribute index (0..7) on the AllocateStats stage.</summary>
    public int SelectedAttr => snap.SelectedAttr;

    /// <summary>Gets the active class-row scroll offset.</summary>
    public int ClassScroll => snap.ClassScroll;

    /// <summary>Gets the live full-frame Tamriel province map texture.</summary>
    public Texture2D? MapTexture => snap.MapTexture;

    /// <summary>Gets the live cropped character paperdoll texture.</summary>
    public Texture2D? PaperdollTexture => snap.PaperdollTexture;

    /// <summary>Gets the attribute display name for <paramref name="attrIndex"/> (0..7).</summary>
    public static string GetAttrName(int attrIndex) => AttrNames[Math.Clamp(attrIndex, 0, AttrNames.Length - 1)];

    /// <summary>Gets the attribute numeric text for <paramref name="attrIndex"/> (0..7).</summary>
    public string GetAttrValue(int attrIndex) => attrValues[Math.Clamp(attrIndex, 0, attrValues.Length - 1)];

    /// <summary>Gets the class name shown in visible slot <paramref name="slot"/> (0..8).</summary>
    public string GetClassRowLabel(int slot) => classRowLabels[slot];

    /// <summary>Gets whether visible class slot <paramref name="slot"/> is currently highlighted.</summary>
    public bool IsClassSlotSelected(int slot) => snap.ClassScroll + slot == snap.SelectedIndex;

    /// <summary>Gets the quiz answer label for option <paramref name="index"/> (0..2).</summary>
    public string GetQuizOption(int index) => quizOptions[index];

    /// <summary>Gets the province/race row label for <paramref name="raceIndex"/> (0..7).</summary>
    public string GetRaceLabel(int raceIndex) => raceLabels[raceIndex];

    /// <summary>Synchronizes all character creation view data and polls Modern controls.</summary>
    public void Update(CharCreationState state)
    {
        snap.State = state;
        snap.Stage = state.CurrentStage;
        snap.Overlay = state.CurrentOverlay;
        snap.IsGamepad = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;
        snap.StepIndex = ComputeStepIndex(snap.Stage);

        if (snap.Stage != snap.PrevStage)
        {
            snap.PrevStage = snap.Stage;
            snap.SelectedIndex = snap.Stage == CharCreationStage.SelectProvince ? state.Draft.Identity.RaceIndex : 0;
        }

        if (snap.Stage == CharCreationStage.SelectProvince)
        {
            state.ModernDrawBackdropPixels();
            snap.MapTexture = dynamicSprites.UpdateClassicViewTexture(host.Screen);
        }
        else if (snap.Stage is CharCreationStage.AllocateStats or CharCreationStage.SelectPortrait)
        {
            state.ModernDrawBackdropPixels();
            snap.PaperdollTexture = dynamicSprites.UpdateCroppedClassicView(host.Screen, 172, 0, 148, 200);
        }

        PopulateStageData(state);
        ModernCharGenInputDriver.Poll(state, content, modernControls, ref snap, ConfirmSelectedClass);
    }

    /// <summary>Clicks or activates a visible class slot (first click selects, second confirms).</summary>
    public void ClickClassSlot(int slot)
    {
        var abs = snap.ClassScroll + slot;

        if (abs == snap.SelectedIndex)
            ConfirmSelectedClass();
        else snap.SelectedIndex = abs;
    }

    /// <summary>Confirms the currently highlighted class in the 18-class list.</summary>
    public void ConfirmSelectedClass()
    {
        var order = content.Catalog.Characters.AlphabeticalClassIndices;

        if (snap.State != null && (uint)snap.SelectedIndex < (uint)order.Count)
            snap.State.ModernSelectClass(order[snap.SelectedIndex]);
    }

    /// <summary>Scrolls the 18-class list by <paramref name="delta"/> rows.</summary>
    public void ScrollClassList(int delta)
    {
        var count = content.Catalog.Characters.AlphabeticalClassIndices.Count;
        var maxScroll = Math.Max(0, count - VisibleClassRows);
        snap.ClassScroll = Math.Clamp(snap.ClassScroll + delta, 0, maxScroll);
    }

    /// <summary>Selects homeland province <paramref name="raceIndex"/> (first highlights map, confirm picks).</summary>
    public void ClickProvince(int raceIndex)
    {
        if (snap.State == null)
            return;

        snap.SelectedIndex = raceIndex;
        snap.State.ModernPickProvince(raceIndex);
    }

    /// <summary>Executes primary stage action (confirm/accept/continue).</summary>
    public void TriggerChooseQuiz() => snap.State?.ModernChooseQuiz();
    /// <summary>Opens the 18-class manual selection list.</summary>
    public void TriggerChooseList() => snap.State?.ModernChooseClassList();
    /// <summary>Returns to the Title Menu.</summary>
    public void TriggerCancelToTitle() => snap.State?.ModernCancelToTitle();
    /// <summary>Picks quiz option <paramref name="index"/> (0..2).</summary>
    public void TriggerQuizOption(int index) => snap.State?.ModernPickQuizOption(index);
    /// <summary>Confirms or rejects the quiz-resolved class.</summary>
    public void TriggerConfirmQuizClass(bool accept) => snap.State?.ModernConfirmQuizClass(accept);
    /// <summary>Commits the typed hero name.</summary>
    public void TriggerCommitName() => snap.State?.ModernCommitName();
    /// <summary>Cycles a lore-friendly Tamrielic hero name for quick controller or keyboard naming.</summary>
    public void TriggerRandomName()
    {
        if (snap.State == null)
            return;

        snap.SelectedIndex = (snap.SelectedIndex + 1) % SampleHeroNames.Length;
        var pick = SampleHeroNames[snap.SelectedIndex];
        snap.State.Draft.Identity.Name = pick;
        snap.State.Runtime.Edit.NameCaret = pick.Length;
    }
    /// <summary>Selects Male (<c>false</c>) or Female (<c>true</c>).</summary>
    public void TriggerSelectGender(bool isFemale) => snap.State?.ModernSelectGender(isFemale);
    /// <summary>Steps backward from identity or homeland stages.</summary>
    public void TriggerBackIdentity() => snap.State?.ModernBackFromIdentity();
    /// <summary>Confirms or cancels the selected homeland province.</summary>
    public void TriggerConfirmProvince(bool accept) => snap.State?.ModernConfirmProvince(accept);
    /// <summary>Returns from province selection back to gender.</summary>
    public void TriggerBackProvince() => snap.State?.ModernBackFromProvince();
    /// <summary>Advances (+1) or rewinds (-1) the 4-step racial bio sequence.</summary>
    public void TriggerStepBio(int delta) => snap.State?.ModernStepBio(delta);
    /// <summary>Adjusts attribute <paramref name="attr"/> by <paramref name="delta"/> (-1 or +1).</summary>
    public void TriggerAdjustStat(int attr, int delta) => snap.State?.ModernAdjustStat(attr, delta);
    /// <summary>Rerolls all attributes and bonus points.</summary>
    public void TriggerRerollStats() => snap.State?.ModernRerollStats();
    /// <summary>Keeps rolled attributes and moves to portrait selection.</summary>
    public void TriggerKeepStats() => snap.State?.ModernKeepStats();
    /// <summary>Dismisses the unspent bonus-points reminder notice.</summary>
    public void TriggerDismissOverlay() => snap.State?.ModernDismissOverlay();
    /// <summary>Cycles the hero face portrait by <paramref name="delta"/>.</summary>
    public void TriggerStepFace(int delta) => snap.State?.ModernStepFace(delta);
    /// <summary>Returns from portrait selection back to attribute allocation.</summary>
    public void TriggerBackPortrait() => snap.State?.ModernBackFromPortrait();
    /// <summary>Commits the finalized hero and begins the opening vision.</summary>
    public void TriggerCommitHero() => snap.State?.ModernCommitCharacter();

    private void PopulateStageData(CharCreationState state)
    {
        var draft = state.Draft;
        var classes = content.Catalog.Characters.Classes;
        var races = content.Catalog.Characters.Races;
        var cls = classes[Math.Clamp(draft.Identity.ClassIndex, 0, classes.Count - 1)];
        var race = races[Math.Clamp(draft.Identity.RaceIndex, 0, races.Count - 1)];

        snap.SelectedAttr = state.Runtime.Sheet.SelectedAttr;
        snap.BonusPointsText = $"BONUS POINTS: {draft.BonusPoints}";
        var heroName = string.IsNullOrWhiteSpace(draft.Identity.Name) ? "Hero" : draft.Identity.Name;
        snap.HeroSummary = $"{heroName}  |  {race.PluralName} {cls.Name}  |  HP {draft.RolledMaxHp}  |  Gold {draft.StartingGold}";
        var caret = state.Runtime.Edit.CaretVisible ? "_" : " ";
        snap.NameInputText = $"{draft.Identity.Name}{caret}";

        for (var i = 0; i < RaceCount && i < races.Count; i++)
            raceLabels[i] = $"{races[i].ProvinceName}  ({races[i].PluralName})";

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
            attrValues[i] = draft.CurrentPercent[i].ToString(CultureInfo.InvariantCulture);

        PopulateStageDetails(state, cls, race);
    }

    private void PopulateStageDetails(CharCreationState state, ClassDef cls, RaceDef race)
    {
        switch (snap.Stage)
        {
            case CharCreationStage.ChooseMode:
                snap.HeaderTitle = "CHOOSE CHARACTER CREATION PATH";
                snap.BodyText = "Discover your calling through the classic 10-question moral trial, "
                    + "or select directly from all 18 Tamrielic hero classes.";
                break;
            case CharCreationStage.Quiz:
                PopulateQuiz(state, cls);
                break;
            case CharCreationStage.SelectClass:
                PopulateClassList();
                break;
            case CharCreationStage.EnterName:
                snap.HeaderTitle = $"NAME YOUR {cls.Name.ToUpperInvariant()}";
                snap.BodyText = "Type the name by which Tamriel shall know you, then press Enter or click Continue.";
                break;
            case CharCreationStage.SelectGender:
                snap.HeaderTitle = "CHOOSE YOUR GENDER";
                snap.BodyText = $"Select how {state.Draft.Identity.Name} will be portrayed across Tamriel.";
                break;
            case CharCreationStage.SelectProvince:
                snap.HeaderTitle = "CHOOSE YOUR HOMELAND";
                snap.ProvinceBannerText = snap.Overlay == CharCreationOverlayKind.ProvinceConfirm
                    ? $"Confirm homeland: {race.ProvinceName} ({race.PluralName})?"
                    : $"Highlighted: {race.ProvinceName} — {race.PluralName}";
                break;
            case CharCreationStage.RaceBio:
                snap.HeaderTitle = $"HERITAGE & DESTINY ({state.Runtime.Sheet.BioStep + 1} / 4)";
                snap.BodyText = state.ModernFormatBioText();
                break;
            case CharCreationStage.AllocateStats:
                snap.HeaderTitle = "ROLL & ALLOCATE ATTRIBUTES";
                snap.BodyText = snap.Overlay == CharCreationOverlayKind.StatsSpendPointsNotice
                    ? "Spend all remaining bonus points before continuing to portrait selection."
                    : "Distribute bonus points across your eight core attributes, or reroll for a new spread.";
                break;
            case CharCreationStage.SelectPortrait:
                snap.HeaderTitle = "CHOOSE YOUR PORTRAIT";
                snap.BodyText = $"Cycle faces for {state.Draft.Identity.Name}, then begin your escape from the Imperial Dungeons.";
                break;
        }
    }

    private void PopulateQuiz(CharCreationState state, ClassDef cls)
    {
        if (snap.Overlay == CharCreationOverlayKind.QuizConfirmClass)
        {
            snap.HeaderTitle = $"YOUR DESTINY: {cls.Name.ToUpperInvariant()}";
            snap.BodyText = $"The ancient trial reveals you as a {cls.Name}. Accept this calling, or choose another class manually?";
            return;
        }

        var q = state.CurrentQuizQuestion;
        snap.HeaderTitle = $"CLASS TRIAL — QUESTION {state.Runtime.Quiz.QuestionIndex + 1} OF {Math.Max(1, state.QuizQuestionCount)}";
        snap.BodyText = q.HasValue ? q.Value.Prompt : string.Empty;

        for (var i = 0; i < 3; i++)
            quizOptions[i] = q.HasValue && i < q.Value.Options.Count ? $"{(char)('A' + i)})  {q.Value.Options[i].Text}" : string.Empty;
    }

    private void PopulateClassList()
    {
        snap.HeaderTitle = "SELECT YOUR HERO CLASS";
        var order = content.Catalog.Characters.AlphabeticalClassIndices;
        var classes = content.Catalog.Characters.Classes;
        snap.SelectedIndex = Math.Clamp(snap.SelectedIndex, 0, Math.Max(0, order.Count - 1));

        if (snap.SelectedIndex < snap.ClassScroll)
            snap.ClassScroll = snap.SelectedIndex;
        else if (snap.SelectedIndex >= snap.ClassScroll + VisibleClassRows)
            snap.ClassScroll = snap.SelectedIndex - VisibleClassRows + 1;

        for (var i = 0; i < VisibleClassRows; i++)
        {
            var idx = snap.ClassScroll + i;
            classRowIndices[i] = idx < order.Count ? order[idx] : 0;
            classRowLabels[i] = idx < order.Count ? classes[order[idx]].Name : string.Empty;
        }

        var sel = classes[order[snap.SelectedIndex]];
        var magic = sel.CanCastMagic ? "Spellcaster" : "Non-Caster";
        var traits = content.Catalog.Tables.Domains.UiScreens.CharCreation.GenderAndConfirm.ClassTraits;
        var trait = (uint)order[snap.SelectedIndex] < (uint)traits.Length ? traits[order[snap.SelectedIndex]] : string.Empty;
        snap.ClassInfoText = $"{sel.Name.ToUpperInvariant()}\n\nType: {magic}  |  Hit Die: d{sel.HitDie}\n{trait}";
    }

    private static int ComputeStepIndex(CharCreationStage stage) => stage switch
    {
        CharCreationStage.ChooseMode or CharCreationStage.Quiz or CharCreationStage.SelectClass => 0,
        CharCreationStage.EnterName or CharCreationStage.SelectGender => 1,
        CharCreationStage.SelectProvince or CharCreationStage.RaceBio => 2,
        CharCreationStage.AllocateStats => 3,
        _ => 4,
    };
}
