namespace ArenaRE;

/// <summary>Handles input and transitions for the Tamriel province selection map and 4-step racial bio stages.</summary>
[World]
public class WorldCharCreationProvinceController(
    AppArenaContent content,
    AppMenuHost host,
    AppCharCreationRenderer renderer,
    WorldSession session,
    WorldCharacterGenerator generator,
    WorldCharCreationRuntime runtime,
    WorldCharCreationTransitions transitions)
{
    private const double UnrollStepsPerSecond = 90.0;
    private const int SheetBlackHoldRetraces = 27;

    /// <summary>Formats the active racial bio text for step <paramref name="bioStep"/> (0..3).</summary>
    public string ModernFormatBioText(int bioStep) =>
        renderer.FormatBioStepText(runtime.Draft, session.TextEngine, bioStep, runtime.Sheet.ProvinceFactText);

    /// <summary>Hit-tests a classic 320x200 coordinate against the Tamriel province masks (-1 if none).</summary>
    public int ModernHitTestProvince(Vec2i classicPt) => renderer.Assets.HitTestProvince(classicPt);

    /// <summary>Highlights a homeland province/race on the Tamriel map without opening confirmation.</summary>
    public void ModernHoverProvince(int raceIndex)
    {
        if ((uint)raceIndex < (uint)content.Catalog.Characters.Races.Count)
            runtime.Draft.Identity.RaceIndex = raceIndex;
    }

    /// <summary>Selects a homeland province/race immediately and opens confirmation for Modern UI.</summary>
    public void ModernPickProvince(int raceIndex)
    {
        if ((uint)raceIndex >= (uint)content.Catalog.Characters.Races.Count)
            return;

        runtime.Draft.Identity.RaceIndex = raceIndex;
        generator.RollHomeLocation(runtime.Draft);
        runtime.Sheet.ProvinceFactText = null;
        runtime.Flow.Overlay = CharCreationOverlayKind.ProvinceConfirm;
    }

    /// <summary>Confirms or clears the selected homeland province immediately for Modern UI.</summary>
    public void ModernConfirmProvince(bool accept)
    {
        if (!accept)
        {
            runtime.Flow.Overlay = CharCreationOverlayKind.None;
            return;
        }

        runtime.Flow.Stage = CharCreationStage.RaceBio;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
        runtime.Sheet.BioStep = 0;
    }

    /// <summary>Advances or rewinds the 4-step racial bio sequence immediately for Modern UI.</summary>
    public void ModernStepBio(int delta)
    {
        if (delta < 0)
        {
            if (runtime.Sheet.BioStep > 0)
                runtime.Sheet.BioStep--;
            else
            {
                runtime.Flow.Stage = CharCreationStage.SelectProvince;
                runtime.Flow.Overlay = CharCreationOverlayKind.None;
            }

            return;
        }

        if (runtime.Sheet.BioStep < 3)
        {
            runtime.Sheet.BioStep++;

            if (runtime.Sheet.BioStep == 1)
            {
                runtime.Sheet.ProvinceFactText = session.TextEngine.GetRandomExpandedText(
                    0x0581 + runtime.Draft.Identity.RaceIndex, session.Rng);
            }

            return;
        }

        generator.RollStats(runtime.Draft);
        runtime.Sheet.SelectedAttr = 0;
        runtime.Edit.EditingSheetName = false;
        runtime.Sheet.AttrNoted = true;
        runtime.Flow.Stage = CharCreationStage.AllocateStats;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
    }

    /// <summary>Updates the province map unroll, intro prompt, confirmation menu, and province picking.</summary>
    public void UpdateSelectProvince(double delta, bool clicked)
    {
        if (runtime.Flow.Overlay == CharCreationOverlayKind.ProvinceUnroll)
        {
            UpdateProvinceUnroll(delta, clicked);
            return;
        }

        if (runtime.Flow.Overlay == CharCreationOverlayKind.ProvinceIntro)
        {
            UpdateProvinceIntro(clicked);
            return;
        }

        if (runtime.Flow.Overlay == CharCreationOverlayKind.ProvinceConfirm)
        {
            UpdateProvinceConfirm(clicked);
            return;
        }

        if (host.Controls.MenuCancel.WasPressed)
        {
            transitions.TransitionStage(() =>
            {
                runtime.Flow.Stage = CharCreationStage.SelectGender;
                runtime.Flow.Overlay = CharCreationOverlayKind.None;
            }, CharCreationStage.SelectGender, false);
            return;
        }

        var pickedRace = ReadPickedProvince(clicked);

        if (pickedRace < 0)
            return;

        if (clicked)
            runtime.Flow.AwaitingMouseRelease = true;

        runtime.Draft.Identity.RaceIndex = pickedRace;
        generator.RollHomeLocation(runtime.Draft);
        runtime.Sheet.ProvinceFactText = null;
        runtime.Flow.Overlay = CharCreationOverlayKind.ProvinceConfirm;
    }

    /// <summary>Updates the 4-step province acceptance bio, lore, class trait, and blessing sequence.</summary>
    public void UpdateRaceBio(bool clicked)
    {
        var controls = host.Controls;

        if (controls.MenuCancel.WasPressed || (host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed()))
        {
            StepRaceBioBackward();
            return;
        }

        if (!clicked
            && !controls.MenuConfirm.WasPressed
            && !controls.MenuAdvance.WasPressed
            && !controls.MenuYes.WasPressed)
            return;

        if (clicked)
            runtime.Flow.AwaitingMouseRelease = true;

        if (runtime.Sheet.BioStep < 3)
        {
            transitions.DissolveOutToBackdrop(() => transitions.DissolveInFromBackdrop(() =>
            {
                runtime.Sheet.BioStep++;

                if (runtime.Sheet.BioStep == 1)
                {
                    runtime.Sheet.ProvinceFactText =
                        session.TextEngine.GetRandomExpandedText(0x0581 + runtime.Draft.Identity.RaceIndex, session.Rng);
                }
            }), false);
            return;
        }

        TransitionFromBioToAllocateStats();
    }

    private void UpdateProvinceUnroll(double delta, bool clicked)
    {
        var controls = host.Controls;

        if (clicked
            || controls.MenuConfirm.WasPressed
            || controls.MenuAdvance.WasPressed
            || controls.MenuCancel.WasPressed)
        {
            if (clicked)
                runtime.Flow.AwaitingMouseRelease = true;

            FinishProvinceUnroll();
            return;
        }

        runtime.ScrollAnim.UnrollTimer += Math.Max(0.0, delta) * UnrollStepsPerSecond;
        var stepAdvance = (int)runtime.ScrollAnim.UnrollTimer;

        if (stepAdvance > 0)
        {
            runtime.ScrollAnim.UnrollTimer -= stepAdvance;
            runtime.ScrollAnim.UnrollStep += stepAdvance;

            if (runtime.ScrollAnim.UnrollStep >= CharCreationLayout.ParchmentUnrollSteps)
                FinishProvinceUnroll();
        }
    }

    private void FinishProvinceUnroll()
    {
        runtime.ScrollAnim.UnrollStep = CharCreationLayout.ParchmentUnrollSteps - 1;
        transitions.DissolveInFromBackdrop(() => runtime.Flow.Overlay = CharCreationOverlayKind.ProvinceIntro);
    }

    private void UpdateProvinceIntro(bool clicked)
    {
        var controls = host.Controls;

        if (!clicked && !controls.MenuConfirm.WasPressed && !controls.MenuAdvance.WasPressed)
            return;

        if (clicked)
            runtime.Flow.AwaitingMouseRelease = true;

        transitions.DissolveOutToBackdrop(() =>
        {
            runtime.Flow.Overlay = CharCreationOverlayKind.None;
            runtime.Transitions.SecondPaletteWaitTimer =
                ClassicPaletteFade.FastFadeRetraces / ClassicPaletteFade.VgaRetraceHz;
            runtime.Transitions.PendingAfterSecondPaletteWait = null;
        }, false);
    }

    private int ReadPickedProvince(bool clicked)
    {
        var races = content.Catalog.Characters.Races;

        for (var i = 0; i < races.Count; i++)
        {
            if (host.Keyboard.IsKeyPressed(Keys.D1 + i))
                return i;
        }

        return clicked ? renderer.Assets.HitTestProvince(runtime.Flow.CursorPos) : -1;
    }

    private void UpdateProvinceConfirm(bool clicked)
    {
        var controls = host.Controls;
        var keys = content.Catalog.Tables.Domains.UiScreens.CharCreation.Menus.Confirm.Keys;
        var rects = renderer.LastMenuRects;
        var yesClicked = clicked && rects.Length > 0 && AppMenuHost.ContainsInclusive(rects[0], runtime.Flow.CursorPos);
        var noClicked = clicked && rects.Length > 1 && AppMenuHost.ContainsInclusive(rects[1], runtime.Flow.CursorPos);

        if (CharCreationInputHelper.IsCharHotkeyPressed(host.Keyboard, keys[1])
            || controls.MenuCancel.WasPressed
            || (host.CanAcceptRawClick && host.Mouse.IsSecondaryPressed())
            || noClicked)
        {
            if (clicked)
                runtime.Flow.AwaitingMouseRelease = true;

            if (host.IsModernUiActive)
                transitions.TransitionWithDissolve(() => runtime.Flow.Overlay = CharCreationOverlayKind.None);
            else
            {
                transitions.DissolveOutToBackdrop(
                    () => transitions.DissolveInFromBackdrop(() => runtime.Flow.Overlay = CharCreationOverlayKind.ProvinceIntro),
                    true);
            }
            return;
        }

        if (CharCreationInputHelper.IsCharHotkeyPressed(host.Keyboard, keys[0])
            || controls.MenuConfirm.WasPressed
            || controls.MenuAdvance.WasPressed
            || yesClicked)
        {
            if (clicked)
                runtime.Flow.AwaitingMouseRelease = true;

            transitions.DissolveOutToBackdrop(() => transitions.DissolveInFromBackdrop(() =>
            {
                runtime.Flow.Stage = CharCreationStage.RaceBio;
                runtime.Flow.Overlay = CharCreationOverlayKind.None;
                runtime.Sheet.BioStep = 0;
            }), true);
        }
    }

    private void StepRaceBioBackward()
    {
        if (runtime.Sheet.BioStep > 0)
        {
            transitions.TransitionWithDissolve(() => runtime.Sheet.BioStep--);
            return;
        }

        transitions.TransitionStage(() =>
        {
            runtime.Flow.Stage = CharCreationStage.SelectProvince;
            runtime.Flow.Overlay = CharCreationOverlayKind.None;
        }, CharCreationStage.SelectProvince, false);
    }

    private void TransitionFromBioToAllocateStats()
    {
        transitions.DissolveOutToBackdrop(() =>
        {
            runtime.Transitions.FadeBackdropOnly = true;
            runtime.Fade.StartFadeOut(() =>
            {
                runtime.Transitions.ShowSheetBgDuringBlackHold = true;
                runtime.Fade.StartBlackHold(SheetBlackHoldRetraces, CompleteTransitionToAllocateStats);
            });
        }, false);
    }

    private void CompleteTransitionToAllocateStats()
    {
        runtime.Transitions.ShowSheetBgDuringBlackHold = false;
        runtime.Transitions.FadeBackdropOnly = false;
        generator.RollStats(runtime.Draft);
        runtime.Sheet.SelectedAttr = 0;
        runtime.Edit.EditingSheetName = false;
        runtime.Sheet.AttrNoted = false;
        runtime.Flow.Stage = CharCreationStage.AllocateStats;
        runtime.Flow.Overlay = CharCreationOverlayKind.None;
        runtime.Transitions.HideInitialMenuDuringFade = true;
        runtime.Fade.StartFadeIn(
            1,
            ClassicPaletteFade.FastFadeRetraces,
            () =>
            {
                runtime.Transitions.HideInitialMenuDuringFade = false;
                transitions.DissolveInFromBackdrop(() => runtime.Flow.Overlay = CharCreationOverlayKind.StatsFirstTimeNote);
            });
    }
}
