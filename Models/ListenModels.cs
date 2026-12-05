namespace Moodwave.Models;

/// <summary>
/// MusicBrainz IDs ListenBrainz attached to a listen (its "mbid_mapping"), kept beside the scrobble.
/// MBIDs are CC0 and link to Discogs through MusicBrainz URL relationships (the tag route after Last.fm).
/// </summary>
public record ListenMapping(
    long Uts,
    string Artist,
    string Track,
    string? RecordingMsid,
    string? RecordingMbid,
    string? ReleaseMbid,
    string? ArtistMbids);

/// <summary>
/// One page of GET /1/user/{user}/listens, newest first. OldestUserListenTs is the user's oldest listen
/// overall (payload.oldest_listen_ts), used to tell "end of history" from "a gap in the history".
/// </summary>
public record ListensPage(
    IReadOnlyList<Scrobble> Listens,
    IReadOnlyList<ListenMapping> Mappings,
    long? OldestUserListenTs);
