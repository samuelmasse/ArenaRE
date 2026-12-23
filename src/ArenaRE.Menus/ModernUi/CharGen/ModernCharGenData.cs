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
    ModernMenuFocus menuFocus,
    ArenaRetroDynamicSprites dynamicSprites)
{
    /// <summary>Number of visible class rows shown in the scrollable 18-class picker.</summary>
    public const int VisibleClassRows = 9;
    /// <summary>Number of playable Tamriel homeland provinces/races.</summary>
    public const int RaceCount = 8;

    private static readonly string[] AttrNames =
        ["STRENGTH", "INTELLIGENCE", "WILLPOWER", "AGILITY", "SPEED", "ENDURANCE", "PERSONALITY", "LUCK"];
    private static readonly string[] SampleHeroNames =
        ["Talos", "Uriel", "Barenziah", "Ria", "Ocato", "Cyrus", "Lyris", "Abnur", "Valen", "Fargoth"];

    private readonly string[] classRowLabels = new string[VisibleClassRows];
    private readonly string[] modeChoices = ["Answer Questions", "Select Class"];
    private readonly string[] quizOptions = new string[3];
    private readonly string[] raceLabels = new string[RaceCount];
    private readonly string[] attrValues = new string[WorldPlayer.AttributeCount];
    private ModernCharGenSnap snap = ModernCharGenSnap.CreateDefault();

    /// <summary>Gets the active character creation wizard stage.</summary>
    public CharCreationStage Stage => snap.Flow.Stage;
    /// <summary>Gets the active modal overlay within the current stage.</summary>
    public CharCreationOverlayKind Overlay => snap.Flow.Overlay;
    /// <summary>Gets whether the gamepad is currently the active input device.</summary>
    public bool IsGamepad => snap.Flow.IsGamepad;
    /// <summary>Gets the top wizard step index (0=Class, 1=Identity, 2=Homeland, 3=Stats, 4=Portrait).</summary>
    public int StepIndex => snap.Nav.StepIndex;
    /// <summary>Gets the current stage headline.</summary>
    public string HeaderTitle => snap.Text.HeaderTitle;
    /// <summary>Gets the current stage prompt or body text.</summary>
    public string BodyText => snap.Text.BodyText;
    /// <summary>Gets the formatted hero summary line (name, race, class, HP, SP, gold).</summary>
    public string HeroSummary => snap.Text.HeroSummary;
    /// <summary>Gets the typed character name with blinking caret.</summary>
    public string NameInputText => snap.Text.NameInputText;
    /// <summary>Gets the remaining bonus attribute points text.</summary>
    public string BonusPointsText => snap.Text.BonusPointsText;
    /// <summary>Gets the selected class details panel text.</summary>
    public string ClassInfoText => snap.Text.ClassInfoText;
    /// <summary>Gets the selected province confirmation prompt or homeland subtitle.</summary>
    public string ProvinceBannerText => snap.Text.ProvinceBannerText;
    /// <summary>Gets the currently focused index for the active stage.</summary>
    public int SelectedIndex => snap.Nav.SelectedIndex;
    /// <summary>Gets the province currently under the mouse pointer on the Tamriel map (-1 if none).</summary>
    public int HoveredMapProvince => snap.Nav.HoveredMapProvince;
    /// <summary>Gets the selected attribute index (0..7) on the AllocateStats stage.</summary>
    public int SelectedAttr => snap.Nav.SelectedAttr;
    /// <summary>Gets the active class-list scroll state.</summary>
    public ModernListScroll ClassListScroll => snap.Nav.ClassListScroll;
    /// <summary>Gets whether the 18-class list requires scrolling.</summary>
    public bool CanScrollClassList => snap.Nav.ClassListScroll.CanScroll;
    /// <summary>Gets the visible class range label (e.g. <c>1-9 / 18</c>).</summary>
    public string ClassRangeLabel => snap.Nav.ClassListScroll.FormatRange();
    /// <summary>Gets the live full-frame Tamriel province map texture.</summary>
    public Texture2D? MapTexture => snap.Media.MapTexture;
    /// <summary>Gets the live cropped character paperdoll texture.</summary>
    public Texture2D? PaperdollTexture => snap.Media.PaperdollTexture;

    /// <summary>Gets the attribute display name for <paramref name="attrIndex"/> (0..7).</summary>
    public static string GetAttrName(int attrIndex) => AttrNames[Math.Clamp(attrIndex, 0, AttrNames.Length - 1)];
    /// <summary>Gets the attribute numeric text for <paramref name="attrIndex"/> (0..7).</summary>
    public string GetAttrValue(int attrIndex) => attrValues[Math.Clamp(attrIndex, 0, attrValues.Length - 1)];
    /// <summary>Gets the class name shown in visible slot <paramref name="slot"/> (0..8).</summary>
    public string GetClassRowLabel(int slot) => classRowLabels[slot];
    /// <summary>Gets whether visible class slot <paramref name="slot"/> is currently highlighted.</summary>
    public bool IsClassSlotSelected(int slot) => snap.Nav.ClassListScroll.ScrollOffset + slot == snap.Nav.SelectedIndex;
    /// <summary>Gets the class-selection method option label for <paramref name="index"/> (0..1).</summary>
    public string GetModeChoice(int index) => modeChoices[Math.Clamp(index, 0, modeChoices.Length - 1)];
    /// <summary>Gets the quiz answer label for option <paramref name="index"/> (0..2).</summary>
    public string GetQuizOption(int index) => quizOptions[index];
    /// <summary>Gets the province/race row label for <paramref name="raceIndex"/> (0..7).</summary>
    public string GetRaceLabel(int raceIndex) => raceLabels[raceIndex];

    /// <summary>Synchronizes all character creation view data and polls Modern controls.</summary>
    public void Update(CharCreationState state) => Update(state, true);

    /// <summary>Synchronizes all character creation view data and optionally polls Modern controls.</summary>
    public void Update(CharCreationState state, bool pollInput)
    {
        snap.Flow.State = state;
        snap.Flow.Stage = state.CurrentStage;
        snap.Flow.Overlay = state.CurrentOverlay;
        snap.Flow.IsGamepad = menuFocus.IsGamepadActive;
        snap.Nav.StepIndex = ModernCharGenSnap.ComputeStepIndex(snap.Flow.Stage);

        if (snap.Flow.Stage != snap.Flow.PrevStage)
        {
            snap.Flow.PrevStage = snap.Flow.Stage;
            snap.Nav.SelectedIndex = snap.Flow.Stage == CharCreationStage.SelectProvince ? state.Draft.Identity.RaceIndex : 0;
            snap.Nav.ClassListScroll.Reset(VisibleClassRows);
        }

        if (snap.Flow.Stage == CharCreationStage.SelectProvince)
        {
            state.ModernDrawBackdropPixels();
            snap.Media.MapTexture = dynamicSprites.UpdateClassicViewTexture(host.Screen);
        }
        else if (snap.Flow.Stage is CharCreationStage.AllocateStats or CharCreationStage.SelectPortrait)
        {
            state.ModernDrawBackdropPixels();
            snap.Media.PaperdollTexture = dynamicSprites.UpdateCroppedClassicView(host.Screen, 172, 0, 148, 200);
        }

        PopulateStageData(state);

        if (pollInput)
            ModernCharGenInputDriver.Poll(state, content, modernControls, menuFocus, ref snap, ConfirmSelectedClass);
    }

    /// <summary>Clicks or activates a visible class slot (first click selects, second confirms).</summary>
    public void ClickClassSlot(int slot)
    {
        var abs = snap.Nav.ClassListScroll.ScrollOffset + slot;

        if (abs == snap.Nav.SelectedIndex)
            ConfirmSelectedClass();
        else snap.Nav.SelectedIndex = abs;
    }

    /// <summary>Confirms the currently highlighted class in the 18-class list.</summary>
    public void ConfirmSelectedClass()
    {
        var order = content.Catalog.Characters.AlphabeticalClassIndices;

        if (snap.Flow.State != null && (uint)snap.Nav.SelectedIndex < (uint)order.Count)
            snap.Flow.State.ModernSelectClass(order[snap.Nav.SelectedIndex]);
    }

    /// <summary>Scrolls the 18-class list by <paramref name="delta"/> rows without snapping selection back.</summary>
    public void ScrollClassList(int delta) => snap.Nav.ClassListScroll.ScrollBy(delta);

    /// <summary>Applies mouse wheel scrolling to the 18-class list.</summary>
    public void ScrollClassWheel(float wheelY) => snap.Nav.ClassListScroll.ScrollByWheel(wheelY);

    /// <summary>Sets the 18-class list scroll offset from a normalized scrollbar fraction (0..1).</summary>
    public void SetClassScrollFraction(float fraction) => snap.Nav.ClassListScroll.SetFraction(fraction);

    /// <summary>Hit-tests a classic 320x200 coordinate against the Tamriel province map masks (-1 if none).</summary>
    public int HitTestProvince(Vec2i classicPt) => snap.Flow.State?.ModernHitTestProvince(classicPt) ?? -1;

    /// <summary>Updates the hovered province on the full-screen Tamriel map without opening confirmation.</summary>
    public void UpdateMapHover(int raceIndex)
    {
        snap.Nav.HoveredMapProvince = raceIndex;

        if (snap.Flow.State == null || raceIndex < 0 || snap.Flow.Overlay == CharCreationOverlayKind.ProvinceConfirm)
            return;

        snap.Nav.SelectedIndex = raceIndex;
        snap.Flow.State.ModernHoverProvince(raceIndex);
    }

    /// <summary>Selects homeland province <paramref name="raceIndex"/> (highlights map and opens confirm).</summary>
    public void ClickProvince(int raceIndex)
    {
        if (snap.Flow.State == null)
            return;

        snap.Nav.SelectedIndex = raceIndex;
        snap.Flow.State.ModernPickProvince(raceIndex);
    }

    /// <summary>Executes primary stage action (confirm/accept/continue).</summary>
    public void TriggerChooseQuiz() => snap.Flow.State?.ModernChooseQuiz();
    /// <summary>Opens the 18-class manual selection list.</summary>
    public void TriggerChooseList() => snap.Flow.State?.ModernChooseClassList();
    /// <summary>Returns to the Title Menu.</summary>
    public void TriggerCancelToTitle() => snap.Flow.State?.ModernCancelToTitle();
    /// <summary>Picks quiz option <paramref name="index"/> (0..2).</summary>
    public void TriggerQuizOption(int index) => snap.Flow.State?.ModernPickQuizOption(index);
    /// <summary>Confirms or rejects the quiz-resolved class.</summary>
    public void TriggerConfirmQuizClass(bool accept) => snap.Flow.State?.ModernConfirmQuizClass(accept);
    /// <summary>Commits the typed hero name.</summary>
    public void TriggerCommitName() => snap.Flow.State?.ModernCommitName();
    /// <summary>Cycles a lore-friendly Tamrielic hero name for quick controller or keyboard naming.</summary>
    public void TriggerRandomName()
    {
        if (snap.Flow.State == null)
            return;

        snap.Nav.SelectedIndex = (snap.Nav.SelectedIndex + 1) % SampleHeroNames.Length;
        var pick = SampleHeroNames[snap.Nav.SelectedIndex];
        snap.Flow.State.Draft.Identity.Name = pick;
        snap.Flow.State.Runtime.Edit.NameCaret = pick.Length;
    }
    /// <summary>Selects Male (<c>false</c>) or Female (<c>true</c>).</summary>
    public void TriggerSelectGender(bool isFemale) => snap.Flow.State?.ModernSelectGender(isFemale);
    /// <summary>Steps backward from identity or homeland stages.</summary>
    public void TriggerBackIdentity() => snap.Flow.State?.ModernBackFromIdentity();
    /// <summary>Confirms or cancels the selected homeland province.</summary>
    public void TriggerConfirmProvince(bool accept) => snap.Flow.State?.ModernConfirmProvince(accept);
    /// <summary>Returns from province selection back to gender.</summary>
    public void TriggerBackProvince() => snap.Flow.State?.ModernBackFromProvince();
    /// <summary>Advances (+1) or rewinds (-1) the 4-step racial bio sequence.</summary>
    public void TriggerStepBio(int delta) => snap.Flow.State?.ModernStepBio(delta);
    /// <summary>Adjusts attribute <paramref name="attr"/> by <paramref name="delta"/> (-1 or +1).</summary>
    public void TriggerAdjustStat(int attr, int delta) => snap.Flow.State?.ModernAdjustStat(attr, delta);
    /// <summary>Rerolls all attributes and bonus points.</summary>
    public void TriggerRerollStats() => snap.Flow.State?.ModernRerollStats();
    /// <summary>Returns from attribute allocation back to homeland selection.</summary>
    public void TriggerBackStats() => snap.Flow.State?.ModernBackFromStats();
    /// <summary>Keeps rolled attributes and moves to portrait selection.</summary>
    public void TriggerKeepStats() => snap.Flow.State?.ModernKeepStats();
    /// <summary>Dismisses the unspent bonus-points reminder notice.</summary>
    public void TriggerDismissOverlay() => snap.Flow.State?.ModernDismissOverlay();
    /// <summary>Cycles the hero face portrait by <paramref name="delta"/>.</summary>
    public void TriggerStepFace(int delta) => snap.Flow.State?.ModernStepFace(delta);
    /// <summary>Returns from portrait selection back to attribute allocation.</summary>
    public void TriggerBackPortrait() => snap.Flow.State?.ModernBackFromPortrait();
    /// <summary>Commits the finalized hero and begins the opening vision.</summary>
    public void TriggerCommitHero() => snap.Flow.State?.ModernCommitCharacter();

    private void PopulateStageData(CharCreationState state)
    {
        var draft = state.Draft;
        var classes = content.Catalog.Characters.Classes;
        var races = content.Catalog.Characters.Races;
        var cls = classes[Math.Clamp(draft.Identity.ClassIndex, 0, classes.Count - 1)];
        var race = races[Math.Clamp(draft.Identity.RaceIndex, 0, races.Count - 1)];
        snap.Nav.SelectedAttr = state.Runtime.Sheet.SelectedAttr;

        if (snap.Flow.Stage == CharCreationStage.SelectProvince)
            snap.Nav.SelectedIndex = draft.Identity.RaceIndex;

        snap.Text.BonusPointsText = $"BONUS POINTS: {draft.BonusPoints}";
        var heroName = string.IsNullOrWhiteSpace(draft.Identity.Name) ? "Hero" : draft.Identity.Name;
        snap.Text.HeroSummary = $"{heroName}  |  {race.Name} {cls.Name}  |  HP {draft.RolledMaxHp}  |  Gold {draft.StartingGold}";
        snap.Text.NameInputText = $"{draft.Identity.Name}{(state.Runtime.Edit.CaretVisible ? "_" : " ")}";

        for (var i = 0; i < RaceCount && i < races.Count; i++)
            raceLabels[i] = $"{races[i].ProvinceName}  ({races[i].PluralName})";

        for (var i = 0; i < WorldPlayer.AttributeCount; i++)
            attrValues[i] = draft.CurrentPercent[i].ToString(CultureInfo.InvariantCulture);

        PopulateStageDetails(state, cls, race);
    }

    private void PopulateStageDetails(CharCreationState state, ClassDef cls, RaceDef race)
    {
        var cc = content.Catalog.Tables.Domains.UiScreens.CharCreation;

        if (snap.Flow.Stage == CharCreationStage.Quiz)
            PopulateQuiz(state, cls, cc);
        else if (snap.Flow.Stage == CharCreationStage.SelectClass)
            PopulateClassList(cc);
        else ModernCharGenSnap.PopulateSimpleStage(state, cc, cls, race, modeChoices, ref snap);
    }

    private void PopulateQuiz(CharCreationState state, ClassDef cls, CharCreationCatalog cc)
    {
        if (snap.Flow.Overlay == CharCreationOverlayKind.QuizConfirmClass)
        {
            snap.Text.HeaderTitle = cls.Name;
            snap.Text.BodyText = ModernCharGenSnap.CleanPrompt(CharCreationTextRules.FormatPrintf(cc.Prompts.QuizConfirmFormat, cls.Name));
            return;
        }

        var q = state.CurrentQuizQuestion;
        snap.Text.HeaderTitle = $"Question {state.Runtime.Quiz.QuestionIndex + 1} of {Math.Max(1, state.QuizQuestionCount)}";
        snap.Text.BodyText = q.HasValue ? ModernCharGenSnap.CleanPrompt(q.Value.Prompt) : string.Empty;

        for (var i = 0; i < 3; i++)
        {
            quizOptions[i] = q.HasValue && i < q.Value.Options.Count
                ? $"{(char)('A' + i)})  {ModernCharGenSnap.CleanPrompt(q.Value.Options[i].Text)}"
                : string.Empty;
        }
    }

    private void PopulateClassList(CharCreationCatalog cc)
    {
        var listTitle = ModernCharGenSnap.CleanPrompt(cc.FlowTexts.ClassListTitle);
        snap.Text.HeaderTitle = listTitle.Length > 0 ? listTitle : "Select Class";
        var order = content.Catalog.Characters.AlphabeticalClassIndices;
        var classes = content.Catalog.Characters.Classes;
        snap.Nav.ClassListScroll.SyncTotal(order.Count, VisibleClassRows);
        snap.Nav.SelectedIndex = Math.Clamp(snap.Nav.SelectedIndex, 0, Math.Max(0, order.Count - 1));

        for (var i = 0; i < VisibleClassRows; i++)
        {
            var idx = snap.Nav.ClassListScroll.ScrollOffset + i;
            classRowLabels[i] = idx < order.Count ? classes[order[idx]].Name : string.Empty;
        }

        var sel = classes[order[snap.Nav.SelectedIndex]];
        var magic = sel.CanCastMagic ? "Spellcaster" : "Non-Caster";
        var traits = cc.GenderAndConfirm.ClassTraits;
        var trait = (uint)order[snap.Nav.SelectedIndex] < (uint)traits.Length
            ? ModernCharGenSnap.CleanPrompt(traits[order[snap.Nav.SelectedIndex]])
            : string.Empty;
        snap.Text.ClassInfoText = $"{sel.Name}\n\n{magic}  |  Hit Die: d{sel.HitDie}\n\n{trait}";
    }
}
