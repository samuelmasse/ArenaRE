namespace ArenaRE;

/// <summary>
/// Retro-2D Modern Camp Options, Camp Hours numeric stepper, and Status Detail modal view
/// rendered over the live 100%-height 3D scene for both KBM and Controller.
/// </summary>
[App]
public class ModernCampStatusView(
    ArenaRetroStyle style,
    AppModernControls modernControls,
    RootUiCursor uiCursor)
{
    private CampStatusSnap snap = new()
    {
        StatusBody = string.Empty,
        CampSubtitle = string.Empty,
        HoursDisplay = "4 HOURS",
        HoursValue = 4,
    };

    /// <summary>Refreshes camp/status modal state and processes KBM/Controller controls.</summary>
    public void Update(LevelPlayState play)
    {
        snap.Play = play;
        snap.Modal = play.CurrentModal;
        snap.IsGamepadActive = modernControls.Actions.Devices.ActiveDevice == InputDeviceKind.Gamepad || uiCursor.IsHiddenByGamepad;

        if (snap.Modal == ActivePlayModal.StatusDetail)
        {
            snap.StatusBody = play.RenderHelper.ModalRenderer.StatusRenderer.BuildStatusSummaryText();

            if (modernControls.MenuConfirm.WasPressed || modernControls.MenuCancel.WasPressed)
                DismissStatus();

            return;
        }

        if (snap.Modal == ActivePlayModal.CampRest)
        {
            var roomHrs = play.Runtime.Core.Selection.ActiveCampRoomHours;
            snap.CampSubtitle = roomHrs > 0
                ? $"Rented Tavern Room ({roomHrs} hours remaining). How will you rest?"
                : "How would you like to rest and recover?";

            if (modernControls.MenuCancel.WasPressed)
            {
                play.ModalDispatcher.Camp.ModernCancelCamp();
                return;
            }

            var navY = modernControls.MenuNavigate.DigitalStep.Y;

            if (navY != 0)
                snap.SelectedCampRow = (snap.SelectedCampRow + navY + 3) % 3;

            if (modernControls.MenuConfirm.WasPressed)
                ActivateCampChoice(snap.SelectedCampRow);

            return;
        }

        if (snap.Modal == ActivePlayModal.CampHoursPrompt)
        {
            var raw = play.Runtime.ModalBuffers.CampHoursEdit.Text;

            if (int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
                snap.HoursValue = Math.Clamp(parsed, 1, 999);

            snap.HoursDisplay = $"{snap.HoursValue} {(snap.HoursValue == 1 ? "HOUR" : "HOURS")}";
            var adj = modernControls.MenuAdjust.DigitalStep;
            var navX = modernControls.MenuNavigate.DigitalStep.X;

            if (adj != 0)
                StepHours(adj);
            else if (navX != 0)
                StepHours(navX);

            if (modernControls.MenuConfirm.WasPressed)
                CommitRestHours();
            else if (modernControls.MenuCancel.WasPressed)
                play.ModalDispatcher.Camp.ModernCancelCamp();
        }
    }

    /// <summary>Clears cached references on unmount.</summary>
    public void Reset()
    {
        snap.Play = null;
        snap.SelectedCampRow = 0;
        snap.HoursValue = 4;
    }

    /// <summary>Mounts the Camp / Hours / Status modal container under <paramref name="parent"/>.</summary>
    public EntMut Create(EntMut parent)
    {
        Node(parent, out var dim)
            .SizeRelativeV((1f, 1f))
            .ColorV(ArenaRetroPalette.ModalDim);
        {
            BuildCampMenuCard(dim);
            BuildCampHoursCard(dim);
            BuildStatusDetailCard(dim);
        }

        return dim;
    }

    private void BuildCampMenuCard(EntMut dim)
    {
        Node(dim, out var card)
            .IsFloatingV(true)
            .IsDisabledF(() => snap.Modal != ActivePlayModal.CampRest)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((500f, 300f))
            .PaddingV((24f, 20f, 24f, 18f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(12f);
        style.MarbleSlab(card);
        {
            AddHeading(card, "CAMP / REST");
            Node(card).SizeRelativeV((1f, 0f)).SizeV((0f, 44f)).TextWrapV(true).FontV(style.Fonts.Body).FontSizeV(18)
                .TextAlignmentV(Alignment.Center).TextColorV(ArenaRetroPalette.FocusText).TextF(() => snap.CampSubtitle);
            AddChoiceBtn(card, "REST FOR A WHILE", 0, () => ActivateCampChoice(0));
            AddChoiceBtn(card, "REST UNTIL HEALED", 1, () => ActivateCampChoice(1));
            AddChoiceBtn(card, "CANCEL [Esc]", 2, () => ActivateCampChoice(2));
        }
    }

    private void BuildCampHoursCard(EntMut dim)
    {
        Node(dim, out var card)
            .IsFloatingV(true)
            .IsDisabledF(() => snap.Modal != ActivePlayModal.CampHoursPrompt)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((480f, 244f))
            .PaddingV((24f, 20f, 24f, 18f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSpacingV(14f);
        style.GranitePanel(card, addRivets: true);
        {
            AddHeading(card, "REST HOW MANY HOURS?");
            Node(card, out var stepper)
                .SizeRelativeV((1f, 0f)).SizeV((0f, 48f))
                .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(10f);
            {
                AddStepBtn(stepper, "-", 0, () => StepHours(-1));
                Node(stepper, out var box).SizeRelativeV((0f, 1f)).SizeWeightV(1f)
                    .FontV(style.Fonts.Heading).FontSizeV(22).TextAlignmentV(Alignment.Center)
                    .TextColorV(ArenaRetroPalette.ArenaGreen).TextF(() => snap.HoursDisplay);
                style.GoldFramedBox(box, () => false);
                AddStepBtn(stepper, "+", 1, () => StepHours(1));
            }

            Node(card, out var btns)
                .SizeRelativeV((1f, 0f)).SizeV((0f, 44f))
                .InnerLayoutV(InnerLayout.HorizontalList).InnerSizingV(InnerSizing.HorizontalWeight).InnerSpacingV(12f);
            {
                Node(btns, out var go).SizeRelativeV((0f, 1f)).SizeWeightV(1f).TextV("REST [Enter]").OnClickF(CommitRestHours);
                style.StoneButton(go, 0, () => true, isDanger: false);
                Node(btns, out var cancel).SizeRelativeV((0f, 1f)).SizeWeightV(1f).TextV("CANCEL [Esc]")
                    .OnClickF(() => snap.Play?.ModalDispatcher.Camp.ModernCancelCamp());
                style.StoneButton(cancel, 1, () => false, isDanger: false);
            }
        }
    }

    private void BuildStatusDetailCard(EntMut dim)
    {
        Node(dim, out var card)
            .IsFloatingV(true)
            .IsDisabledF(() => snap.Modal != ActivePlayModal.StatusDetail)
            .AlignmentV(Alignment.Center)
            .SizeRelativeV(Vec2.Zero)
            .SizeV((620f, 420f))
            .PaddingV((26f, 20f, 26f, 18f))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight)
            .InnerSpacingV(14f);
        style.MarbleSlab(card);
        {
            AddHeading(card, "ADVENTURER STATUS");
            Node(card)
                .SizeRelativeV((1f, 0f)).SizeWeightV(1f).TextWrapV(true)
                .FontV(style.Fonts.Body).FontSizeV(19)
                .TextAlignmentV(Alignment.Left | Alignment.Top)
                .TextColorV(ArenaRetroPalette.FocusText)
                .TextShadowOffsetV((2f, 2f)).TextShadowColorV(ArenaRetroPalette.Black)
                .TextF(() => snap.StatusBody);
            Node(card, out var close)
                .SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 44f))
                .TextF(() => snap.IsGamepadActive ? "CLOSE (B)" : "CLOSE [Esc]")
                .OnClickF(DismissStatus);
            style.StoneButton(close, 0, () => true, isDanger: false);
        }
    }

    private void AddHeading(EntMut parent, string text) =>
        Node(parent).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV((1f, 0f)).SizeV((0f, 30f))
            .FontV(style.Fonts.Heading).FontSizeV(21).TextAlignmentV(Alignment.Center)
            .TextColorV(ArenaRetroPalette.BrightGold).TextShadowOffsetV((2f, 2f))
            .TextShadowColorV(ArenaRetroPalette.Black).TextV(text);

    private void AddChoiceBtn(EntMut parent, string label, int idx, Action onClick)
    {
        Node(parent, out var btn).SizeRelativeV((1f, 0f)).SizeV((0f, 44f)).TextV(label).OnClickF(onClick);
        style.StoneButton(btn, idx, () => snap.SelectedCampRow == idx, isDanger: false);
    }

    private void AddStepBtn(EntMut parent, string label, int stagger, Action onClick)
    {
        Node(parent, out var btn).SizeWeightTypeV(SizeWeightType.Self).SizeRelativeV(Vec2.Zero).SizeV((56f, 48f))
            .TextV(label).OnClickF(onClick);
        style.StoneButton(btn, stagger, () => false, isDanger: false);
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
