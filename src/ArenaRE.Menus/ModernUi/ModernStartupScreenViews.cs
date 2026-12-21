namespace ArenaRE;

/// <summary>Groups the Modern UI Title Menu, Character Creation wizard, and Cutscene subtitle views.</summary>
[App]
public class ModernStartupScreenViews(
    ModernTitleView title,
    ModernCharGenView charGen,
    ModernCutsceneView cutscene,
    AppModernControls modernControls)
{
    /// <summary>Gets the retro-2D Modern Title Menu view.</summary>
    public ModernTitleView Title => title;

    /// <summary>Gets the retro-2D Modern Character Creation wizard view.</summary>
    public ModernCharGenView CharGen => charGen;

    /// <summary>Gets the crisp serif Modern Cutscene / Vision subtitle view.</summary>
    public ModernCutsceneView Cutscene => cutscene;

    /// <summary>Polls Modern confirm/cancel inputs to advance or skip classic cutscenes cleanly on KBM and gamepad.</summary>
    public void PollCutsceneInput(State current)
    {
        var confirm = modernControls.MenuConfirm.WasPressed;
        var cancel = modernControls.MenuCancel.WasPressed;

        if (!confirm && !cancel)
            return;

        switch (current)
        {
            case IntroSequenceState intro:
                if (cancel) intro.ModernCancel();
                else intro.ModernSkipStep();
                break;

            case OpeningStoryState story:
                if (cancel) story.ModernCancel();
                else story.ModernSkipStep();
                break;

            case VisionState vision:
                if (cancel) vision.ModernCancel();
                else vision.ModernAdvanceOrSkip();
                break;

            case EndingSequenceState ending:
                ending.ModernAdvanceOrFinish();
                break;
        }
    }
}
