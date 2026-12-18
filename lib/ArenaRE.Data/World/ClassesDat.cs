namespace ArenaRE;

/// <summary>Parser for CLASSES.DAT mapping 10-question (warrior, thief, mage) quiz totals to a class ID.</summary>
public class ClassesDat(byte[] quizClassIds, byte[] scoreTriples)
{
    public const int ExpectedBytes = 216;
    private const int ClassCount = 18;
    private const int TripleCount = 66;

    /// <summary>Parses a 216-byte CLASSES.DAT file.</summary>
    public static ClassesDat Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < ExpectedBytes)
            throw new InvalidDataException($"Truncated CLASSES.DAT ({data.Length} bytes, expected {ExpectedBytes}).");

        return new(data[..ClassCount].ToArray(), data.Slice(ClassCount, TripleCount * 3).ToArray());
    }

    /// <summary>Resolves the class ID (with flag bits) for quiz score counts summing to 10.</summary>
    public byte ResolveClassId(int warriorCount, int thiefCount, int mageCount)
    {
        for (var i = 0; i < TripleCount; i++)
        {
            var off = i * 3;

            if (scoreTriples[off] == warriorCount
                && scoreTriples[off + 1] == thiefCount
                && scoreTriples[off + 2] == mageCount)
            {
                var quizIndex = i < 48 ? i / 4 : (i - 48) / 3 + 12;
                return quizClassIds[quizIndex];
            }
        }

        return quizClassIds[0];
    }
}
