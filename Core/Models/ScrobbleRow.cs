namespace Moodwave.Models;

/// <summary>One scrobble as the scorer and the River need it.</summary>
public readonly record struct ScrobbleRow(long Uts, string Artist, string? Album, string Track);
