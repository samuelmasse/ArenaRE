namespace ArenaRE;

/// <summary>Manages character creation wizard start, cancellation, stat rolling, and finalization into the intro vision.</summary>
[World]
public class WorldCharCreationLifecycle(
    Log log,
    AppArenaContent content,
    AppAudio audio,
    AppWorldLifecycle lifecycle,
    WorldSession session,
    WorldCharacterGenerator generator,
    WorldCharCreationQuizSession quizSession,
    WorldCharCreationRuntime runtime)
{
    private const int InitialBlackHoldRetraces = 27;

    /// <summary>Resets wizard state, loads quiz data, starts the initial black-hold fade, and plays creation music.</summary>
    public void BeginWizard(bool awaitingMouseRelease, bool skipEntryHold)
    {
        runtime.Reset(awaitingMouseRelease);
        session.Clock.SetTotalMinutes(WorldClock.StartingTotalMinutes);
        quizSession.LoadAssets();

        if (skipEntryHold)
        {
            runtime.Fade.Reset();
            runtime.Transitions.HideInitialMenuDuringFade = false;
        }
        else
        {
            runtime.Fade.StartBlackHold(
                InitialBlackHoldRetraces,
                () => runtime.Fade.StartFadeIn(
                    1,
                    ClassicPaletteFade.FastFadeRetraces,
                    () => runtime.Transitions.HideInitialMenuDuringFade = false));
        }

        audio.PlayMusic("SHEET.XMI");
        log.Info("Entered Character Creation wizard.");
    }

    /// <summary>Stops creation music and returns to the title menu immediately or after a classic fade-out.</summary>
    public void CancelToTitle(bool instant)
    {
        audio.StopMusic();

        if (instant)
        {
            runtime.Fade.Reset();
            lifecycle.ReturnToTitleMenu();
        }
        else runtime.Fade.StartFadeOut(lifecycle.ReturnToTitleMenu);
    }

    /// <summary>Finalizes the created character into the world session and enters the opening intro vision.</summary>
    public void CommitCharacter(bool instant)
    {
        if (instant)
        {
            runtime.Fade.Reset();
            FinalizeAndEnterIntroVision();
        }
        else runtime.Fade.StartFadeOut(FinalizeAndEnterIntroVision);
    }

    private void FinalizeAndEnterIntroVision()
    {
        audio.StopMusic();
        generator.FinalizeCharacter(runtime.Draft, session.Player);
        session.Quests.Slots.SetPlayerFace(session.Player.Identity);
        var startMinutes = session.State.Flags.GameSetupWeatherRolled ? 0u : WorldClock.StartingTotalMinutes;
        session.Clock.SetTotalMinutes(startMinutes);
        session.Geography.EnterStartDungeon();
        var raceName = content.Catalog.Characters.Races[session.Player.Identity.RaceIndex].Name;
        var className = content.Catalog.Characters.Classes[session.Player.Identity.ClassIndex].Name;
        log.Info(
            $"Created '{session.Player.Identity.Name}' ({raceName} {className}, "
            + $"HP {session.Player.Vitals.MaxHp}, SP {session.Player.Vitals.MaxSp}).");
        runtime.Flow.Completed = true;
        lifecycle.EnterIntroVision();
    }

    /// <summary>Rolls fresh attributes, bonus points, gold, and HP into the active draft.</summary>
    public void RollStats() => generator.RollStats(runtime.Draft);

    /// <summary>Rolls stats if the active draft has not yet rolled base attributes.</summary>
    public void RollStatsIfUnrolled()
    {
        if (runtime.Draft.BasePercent[0] == 0)
            generator.RollStats(runtime.Draft);
    }
}
