namespace Moodwave.Tools;

using System.Collections.Generic;
using Moodwave.Models;

/// <summary>What the ListenBrainz sync needs from the scrobble store (ScrobbleStore implements it).</summary>
public interface IListenStore
{
    long? MaxUts();
    long TotalCount();
    (int InsertedCount, long? MinInsertedUts) UpsertBatchWithDetails(IEnumerable<Scrobble> scrobbles);
    void UpsertMappings(IEnumerable<ListenMapping> mappings);
    IReadOnlyList<(long Uts, string Artist, string Track)> KeysStrictlyInRange(long from, long to);
    int DeleteKeys(IReadOnlyCollection<(long Uts, string Artist, string Track)> keys);
    long? GetState(string key);
    void SetState(string key, long value);
}
