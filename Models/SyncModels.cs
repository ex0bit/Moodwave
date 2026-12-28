namespace Moodwave.Models;

public record SyncProgress(string Phase, int Page, int TotalPages);

public record SyncResult(
    int Inserted,
    int Deleted,
    long? EarliestChangedUts,
    Moodwave.Tools.SyncLevel HighestLevelRun,
    long? RemainingCountMismatch);
