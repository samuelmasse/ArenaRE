namespace ArenaRE;

/// <summary>Single structured journal entry parsed from a player logbook buffer.</summary>
/// <param name="DateHeader">Formatted Tamriel date header line rendered in palette index 0x10.</param>
/// <param name="Body">Journal entry body text rendered in palette index 0x49.</param>
public readonly record struct LogbookEntry(string DateHeader, string Body);
