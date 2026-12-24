namespace Moodwave.Tools;

/// <summary>How deep a scrobble sync went (Last.fm: Quick → Deep → Full; ListenBrainz: Quick → Full).</summary>
public enum SyncLevel
{
    Quick,
    Deep,
    Full
}
