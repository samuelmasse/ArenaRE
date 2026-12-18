namespace ArenaRE;

/// <summary>Mutable grammatical gender register tracked during macro expansion.</summary>
public enum SubjectGender : byte
{
    /// <summary>Masculine subject (he / him / his).</summary>
    Male = 0,
    /// <summary>Feminine subject (she / her / her).</summary>
    Female = 1,
    /// <summary>Neuter or monster subject (it / it / its).</summary>
    Neuter = 2,
}
