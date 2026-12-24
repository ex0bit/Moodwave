namespace Moodwave.Models;

// SkippedNowPlaying: entries flagged @attr.nowplaying on this page (not scrobbles, never stored).
public record RecentTracksPage(int Page, int TotalPages, int Total, IReadOnlyList<Scrobble> Scrobbles, int SkippedNowPlaying = 0);

public record SyncProgress(string Phase, int Page, int TotalPages);

public record SyncResult(
    int Inserted,
    int Deleted,
    long? EarliestChangedUts,
    Moodwave.Tools.SyncLevel HighestLevelRun,
    long? RemainingCountMismatch);
