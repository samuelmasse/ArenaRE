namespace ArenaRE;

/// <summary>Townsfolk sprite templates and palette tint bands unpacked from the Arena executable.</summary>
public readonly record struct TownsfolkTextures(
    string[] MenTemplates,
    string WomenDefaultTemplate,
    string WomenDesertTemplate,
    string WomenSnowTemplate,
    byte[] PersonBandTable,
    byte[] ClimateTintDestTable);
