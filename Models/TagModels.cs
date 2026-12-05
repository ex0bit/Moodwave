namespace Moodwave.Models;

/// <summary>Which Last.fm entity a set of tags belongs to.</summary>
public enum TagLevel
{
    Artist,
    Album,
    Track
}

/// <summary>Outcome of one tag fetch.</summary>
public enum TagFetchStatus
{
    /// <summary>Last.fm returned at least one tag.</summary>
    Ok,
    /// <summary>The entity exists but has no tags.</summary>
    Empty,
    /// <summary>Last.fm doesn't know the entity (error 6).</summary>
    NotFound,
    /// <summary>The fetch failed (network, transient API error); retried on the next run.</summary>
    Error
}

/// <summary>One tag on an entity. Tag is normalized (Norm v1); weight is Last.fm's relative weight, 0–100 (top tag = 100).</summary>
public record EntityTag(string Tag, int Weight);

public record TagFetchResult(TagFetchStatus Status, IReadOnlyList<EntityTag> Tags, int? ErrorCode = null)
{
    public static TagFetchResult Empty { get; } = new(TagFetchStatus.Empty, Array.Empty<EntityTag>());
    public static TagFetchResult NotFound { get; } = new(TagFetchStatus.NotFound, Array.Empty<EntityTag>(), 6);
    public static TagFetchResult Failed(int? errorCode) => new(TagFetchStatus.Error, Array.Empty<EntityTag>(), errorCode);
}

/// <summary>Play count of one (artist, album, track) combination, straight from the scrobbles table.</summary>
public record PlayRow(string Artist, string? Album, string Track, long Plays);

/// <summary>
/// One entity to fetch tags for. Key is the Norm v1 key (artist / artist:::album / artist:::track);
/// Artist and Name are the most-played raw spellings, used for the API query.
/// </summary>
public record TagCandidate(TagLevel Level, string Key, string Artist, string? Name, long Plays);

/// <summary>Last stored fetch for an entity.</summary>
public record TagFetchState(TagFetchStatus Status, long FetchedAt);

public record TagSyncProgress(TagLevel Level, int Done, int Total, int Ok, int Empty, int NotFound, int Errors);

public record TagSyncLevelResult(TagLevel Level, int Candidates, int Due, int Ok, int Empty, int NotFound, int Errors);
