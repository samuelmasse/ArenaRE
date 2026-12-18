namespace ArenaRE;

/// <summary>Decoded Creative Voice (.VOC) sound effect wrapped as a 16-bit mono RIFF/WAVE buffer.</summary>
public readonly record struct DecodedVocSound(int SampleRate, int FrameCount, byte[] WavBytes);
