namespace ArenaRE;

/// <summary>
/// Compact retro-2D Modern Camp Options, Camp Hours numeric stepper, and Status Detail modal view
/// layered cleanly over the persistent HUD and live 3D view without dimming or blinking.
/// </summary>
[App]
public class ModernCampStatusView(
    ArenaRetroStyle style,
    ArenaRetroScrollText scrollText,
    AppModernControls modernControls,
    ModernMenuFocus menuFocus)
{
    private readonly ModernTextScroll statusScroll = new();
    private CampStatusSnap snap = new()
    {
        StatusBody = string.Empty,
        CampSubtitle = string.Empty,
        HoursDisplay = "4 HOURS",
        HoursValue = 4,
    };

    /// <summary>Refreshes camp/status modal state and processes KBM/Controller controls.</summary>
    public void Update(LevelPlayState play) => Update(play, true);

    /// <summary>Refreshes camp/status modal state and optionally processes KBM/Controller controls.</summary>
    public void Update(LevelPlayState play, bool pollInput)
    {
        snap.Play = play;
        snap.Modal = play.CurrentModal;
        snap.IsGamepadActive = menuFocus.IsGamepadActive;

        if (snap.Modal == ActivePlayModal.StatusDetail)
            UpdateStatusDetail(play, pollInput);
        else if (snap.Modal == ActivePlayModal.CampRest)
            UpdateCampRest(play, pollInput);
        else if (snap.Modal == ActivePlayModal.CampHoursPrompt)
            UpdateCampHours(play, pollInput);
    }

    /// <summary>Clears cached references on unmount.</summary>
    public void Reset()
    {
        snap.Play = null;
        snap.SelectedCampRow = 0;
        snap.HoursValue = 4;
    }

    /// <summary>Mounts the compact Camp / Hours / Status overlay under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var layer)
            .IsFloatingV(true)
            .SizeRelativeV((1f, 1f))
            .ColorV(Vec4.Zero);
        {
            BuildCampMenuCard(layer);
            BuildCampHoursCard(layer);
            BuildStatusDetailCard(layer);
        }

        return layer;
    }

    private void BuildCampMenuCard(EntMut layer)
    {
        Node(layer, out var card)
            .IsFloatingV(true)
            .IsDisabledF(() => snap.Modal != ActivePlayModal.CampRest)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((400f, 0f))
            .SizeInnerSumRelativeV((0f, 1f))
            .PaddingV((20f, 16f, 20f, 16f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(10f);
        style.MarbleSlab(card);
        {
            AddHeading(card, "CAMP OPTIONS");

            Node(card)
                .IsDisabledF(() => snap.CampSubtitle.Length == 0)
                .SizeRelativeV((1f, 0f))
                .SizeTextRelativeV((0f, 1f))
                .TextWrapV(true)
                .FontV(style.Fonts.Body)
                .FontSizeV(18)
                .TextAlignmentV(Alignment.Center)
                .TextColorV(ArenaRetroPalette.MutedGold)
                .TextF(() => snap.CampSubtitle);

            AddChoiceBtn(card, () => "CAMP FOR A WHILE...", 0, () => ActivateCampChoice(0));
            AddChoiceBtn(card, () => "UNTIL FULLY HEALED", 1, () => ActivateCampChoice(1));
            AddChoiceBtn(card, () => snap.IsGamepadActive ? "CANCEL (B)" : "CANCEL [Esc]", 2, () => ActivateCampChoice(2));
        }
    }

    private void BuildCampHoursCard(EntMut layer)
    {
        Node(layer, out var card)
            .IsFloatingV(true)
            .IsDisabledF(() => snap.Modal != ActivePlayModal.CampHoursPrompt)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((400f, 0f))
            .SizeInnerSumRelativeV((0f, 1f))
            .PaddingV((20f, 16f, 20f, 16f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(12f);
        style.MarbleSlab(card);
        {
            AddHeading(card, "REST HOW MANY HOURS?");

            Node(card, out var stepper)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 44f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(10f);
            {
                AddStepBtn(stepper, "-", 0, () => StepHours(-1));

                Node(stepper, out var box)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .FontV(style.Fonts.Heading)
                    .FontSizeV(21)
                    .TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.ArenaGreen)
                    .TextF(() => snap.HoursDisplay);
                style.GoldFramedBox(box, () => false);

                AddStepBtn(stepper, "+", 1, () => StepHours(1));
            }

            Node(card, out var btns)
                .SizeRelativeV((1f, 0f))
                .SizeV((0f, 42f))
                .InnerLayoutV(InnerLayout.HorizontalList)
                .InnerSizingV(InnerSizing.HorizontalWeight)
                .InnerSpacingV(10f);
            {
                Node(btns, out var go)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextF(() => snap.IsGamepadActive ? "REST (A)" : "REST [Enter]")
                    .OnClickF(CommitRestHours);
                style.StoneButton(go, 0, () => true, isDanger: false);

                Node(btns, out var cancel)
                    .SizeRelativeV((0f, 1f))
                    .SizeWeightV(1f)
                    .TextF(() => snap.IsGamepadActive ? "CANCEL (B)" : "CANCEL [Esc]")
                    .OnClickF(() => snap.Play?.ModalDispatcher.Camp.ModernCancelCamp());
                style.StoneButton(cancel, 1, () => false, isDanger: false);
            }
        }
    }

    private void BuildStatusDetailCard(EntMut layer)
    {
        Node(layer, out var card)
            .IsFloatingV(true)
            .IsDisabledF(() => snap.Modal != ActivePlayModal.StatusDetail)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((640f, 0f))
            .SizeInnerSumRelativeV((0f, 1f))
            .PaddingV((24f, 18f, 24f, 18f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(12f);
        style.MarbleSlab(card);
        {
            AddHeading(card, "STATUS");

            scrollText.Add(card, statusScroll, new(
                () => snap.StatusBody,
                style.Fonts.Body,
                19,
                () => ArenaRetroPalette.ClassicYellow,
                () => Alignment.Left | Alignment.Top,
                false,
                true,
                420f));

            Node(card, out var close)
                .AlignmentV(Alignment.Horizontal)
                .SizeRelativeV(Vec2.Zero)
                .SizeV((200f, 40f))
                .TextF(() => snap.IsGamepadActive ? "CLOSE (B)" : "CLOSE [Esc]")
                .OnClickF(DismissStatus);
            style.StoneButton(close, 0, () => true, isDanger: false);
        }
    }

    private void AddHeading(EntMut parent, string text) =>
        Node(parent)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 28f))
            .FontV(style.Fonts.Heading)
            .FontSizeV(21)
            .TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.BrightGold)
            .TextShadowOffsetV((2f, 2f))
            .TextShadowColorV(ArenaRetroPalette.Black)
            .TextV(text);

    private void AddChoiceBtn(EntMut parent, Func<string> label, int idx, Action onClick)
    {
        Node(parent, out var btn)
            .SizeRelativeV((1f, 0f))
            .SizeV((0f, 42f))
            .TextF(() => label())
            .OnClickF(onClick);
        style.StoneButton(btn, idx, () => snap.SelectedCampRow == idx, isDanger: false);
        btn.Mutate().FontSizeV(18);
    }

    private void AddStepBtn(EntMut parent, string label, int stagger, Action onClick)
    {
        Node(parent, out var btn)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((52f, 44f))
            .TextV(label)
            .OnClickF(onClick);
        style.StoneButton(btn, stagger, () => false, isDanger: false);
    }

    private void UpdateStatusDetail(LevelPlayState play, bool pollInput)
    {
        snap.StatusBody = play.RenderHelper.ModalRenderer.StatusRenderer.BuildStatusSummaryText();

        if (pollInput && (modernControls.MenuConfirm.WasPressed || modernControls.MenuCancel.WasPressed))
            DismissStatus();
    }

    private void UpdateCampRest(LevelPlayState play, bool pollInput)
    {
        var roomHrs = play.Runtime.Core.Selection.ActiveCampRoomHours;
        snap.CampSubtitle = roomHrs > 0 ? $"Rented room ({roomHrs} hrs remaining)" : string.Empty;

        if (!pollInput)
            return;

        if (modernControls.MenuCancel.WasPressed)
        {
            play.ModalDispatcher.Camp.ModernCancelCamp();
            return;
        }

        var navY = modernControls.MenuNavigate.DigitalStep.Y;

        if (navY != 0)
            snap.SelectedCampRow = menuFocus.StepWrapping(snap.SelectedCampRow, navY, 3);

        if (modernControls.MenuConfirm.WasPressed && menuFocus.ShowFocusHighlight)
            ActivateCampChoice(snap.SelectedCampRow);
    }

    private void UpdateCampHours(LevelPlayState play, bool pollInput)
    {
        var raw = play.Runtime.ModalBuffers.CampHoursEdit.Text;

        if (int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
            snap.HoursValue = Math.Clamp(parsed, 1, 999);

        snap.HoursDisplay = $"{snap.HoursValue} {(snap.HoursValue == 1 ? "HOUR" : "HOURS")}";

        if (!pollInput)
            return;

        var adj = modernControls.MenuAdjust.DigitalStep;
        var navX = modernControls.MenuNavigate.DigitalStep.X;

        if (adj != 0)
            StepHours(adj);
        else if (navX != 0)
            StepHours(navX);
        else if (modernControls.MenuTabPrev.WasPressed)
            StepHours(-5);
        else if (modernControls.MenuTabNext.WasPressed)
            StepHours(5);

        if (modernControls.MenuConfirm.WasPressed)
            CommitRestHours();
        else if (modernControls.MenuCancel.WasPressed)
            play.ModalDispatcher.Camp.ModernCancelCamp();
    }

    private void ActivateCampChoice(int idx)
    {
        if (snap.Play == null)
            return;

        if (idx == 0)
            snap.Play.ModalDispatcher.Camp.ModernOpenHoursPrompt();
        else if (idx == 1)
            snap.Play.ModalDispatcher.Camp.ModernRestUntilHealed();
        else snap.Play.ModalDispatcher.Camp.ModernCancelCamp();
    }

    private void StepHours(int delta)
    {
        snap.HoursValue = Math.Clamp(snap.HoursValue + delta, 1, 240);
        snap.Play?.Runtime.ModalBuffers.CampHoursEdit.Reset(
            snap.HoursValue.ToString(CultureInfo.InvariantCulture), 3, true, true);
    }

    private void CommitRestHours() => snap.Play?.ModalDispatcher.Camp.ModernRestForHours(snap.HoursValue);

    private void DismissStatus()
    {
        if (snap.Play != null)
            snap.Play.Runtime.Core.Selection.Modal = ActivePlayModal.None;
    }

    private struct CampStatusSnap
    {
        public LevelPlayState? Play;
        public ActivePlayModal Modal;
        public string StatusBody;
        public string CampSubtitle;
        public string HoursDisplay;
        public int HoursValue;
        public int SelectedCampRow;
        public bool IsGamepadActive;
    }
}
