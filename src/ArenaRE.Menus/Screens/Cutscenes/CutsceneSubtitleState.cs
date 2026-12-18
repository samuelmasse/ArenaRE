namespace ArenaRE;

/// <summary>Subtitle pagination, palette index, and CD-ROM voice half-clip state for cutscenes.</summary>
public struct CutsceneSubtitleState
{
    /// <summary>Active template identifier supplying text and speech clip filenames.</summary>
    public int TemplateId;

    /// <summary>VGA palette index used for rendering subtitle or overlay lines.</summary>
    public byte TextColorIndex;

    /// <summary>0-based index of the first visible subtitle line on the current page.</summary>
    public int LineOffset;

    /// <summary>0-based next half-page speech clip index (0=00A, 1=00B, 2=01A, ...).</summary>
    public int NextVoiceHalfIndex;

    /// <summary>Whether CD-ROM voice narration is actively driving page advancement.</summary>
    public bool HasSpeech;

    /// <summary>Whether lines render across the full screen (ending epilogue) instead of the bottom subtitle band.</summary>
    public bool IsFullScreenOverlay;
}
