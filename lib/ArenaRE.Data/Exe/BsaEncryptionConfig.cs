namespace ArenaRE;

/// <summary>Archive XOR decryption parameters extracted from the executable.</summary>
public readonly record struct BsaEncryptionConfig(IReadOnlyList<string> EncryptedExtensions, byte[] XorKey);
