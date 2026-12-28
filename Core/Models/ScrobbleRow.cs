namespace Moodwave.Models;

/// <summary>One scrobble.</summary>
public readonly record struct ScrobbleRow(long Uts, string Artist, string? Album, string Track);
