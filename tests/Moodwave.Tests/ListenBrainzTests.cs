namespace Moodwave.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Moodwave.Models;
using Moodwave.Tools;
using Xunit;

/// <summary>
/// ListenBrainz parser and sync. Response shapes follow the ListenBrainz API docs (GET /1/user/{user}/listens,
/// /listen-count); the sync runs against a fake API and an in-memory store.
/// </summary>
public class ListenBrainzTests
{
    private readonly ListenBrainzParser _parser = new();

    [Fact]
    public void ParseListens_ReadsListensAndMapping()
    {
        const string json = """
        {"payload":{"count":2,"user_id":"ex0bit","latest_listen_ts":1796141534,"oldest_listen_ts":1108338730,
          "listens":[
            {"inserted_at":1796142000,"listened_at":1796141534,"recording_msid":"aaaa-msid","user_name":"ex0bit",
             "track_metadata":{"artist_name":"Hugel","track_name":"Jamaican (Bam Bam)","release_name":"Jamaican (Bam Bam)",
               "additional_info":{"submission_client":"Moodwave scrobbles.db export"},
               "mbid_mapping":{"recording_mbid":"rec-1","release_mbid":"rel-1","artist_mbids":["art-1","art-2"],"recording_name":"Jamaican (Bam Bam)"}}},
            {"inserted_at":1796142000,"listened_at":1796141383,"recording_msid":"bbbb-msid","user_name":"ex0bit",
             "track_metadata":{"artist_name":"Mike Mana","track_name":"Something Moves","additional_info":{}}}
          ]}}
        """;

        var page = _parser.ParseListens(json);

        Assert.Equal(2, page.Listens.Count);
        Assert.Equal(new Scrobble(1796141534, "Hugel", "Jamaican (Bam Bam)", "Jamaican (Bam Bam)"), page.Listens[0]);
        Assert.Null(page.Listens[1].Album);
        Assert.Equal(1108338730, page.OldestUserListenTs);
        Assert.Equal(new ListenMapping(1796141534, "Hugel", "Jamaican (Bam Bam)", "aaaa-msid", "rec-1", "rel-1", "art-1;art-2"), page.Mappings[0]);
        Assert.Equal(new ListenMapping(1796141383, "Mike Mana", "Something Moves", "bbbb-msid", null, null, null), page.Mappings[1]);
    }

    [Fact]
    public void ParseListens_EmptyAndError()
    {
        Assert.Empty(_parser.ParseListens("""{"payload":{"count":0,"listens":[]}}""").Listens);
        var ex = Assert.Throws<ListenBrainzApiException>(() => _parser.ParseListens("""{"code":404,"error":"Cannot find user: nobody"}"""));
        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public void ParseListenCount() => Assert.Equal(104298, _parser.ParseListenCount("""{"payload":{"count":104298}}"""));

    // ---- sync

    [Fact]
    public void FirstSync_FetchesAllHistory_AcrossPagesSharedSecondsAndAGap()
    {
        // 2,500 listens in 2005 (two per second, so page boundaries split seconds), a 14-month gap, then 1,200 more
        var listens = new List<Scrobble>();
        for (int i = 0; i < 2500; i++) listens.Add(new Scrobble(1_108_338_730 + i / 2, $"A{i % 7}", $"T{i}", null));
        for (int i = 0; i < 1200; i++) listens.Add(new Scrobble(1_144_000_000 + 60L * i, "B", $"U{i}", "Alb"));
        var api = new FakeApi(listens);
        var store = new MemoryStore();

        var result = Run(api, store, now: 1_144_000_000 + 60L * 1200 + 86400);

        Assert.Equal(listens.Count, store.Rows.Count);
        Assert.Equal(listens.Count, result.Inserted);
        Assert.Equal(SyncLevel.Full, result.HighestLevelRun);
        Assert.Null(result.RemainingCountMismatch);
        Assert.True(api.ListenCalls < 40, $"too many requests: {api.ListenCalls}");
    }

    [Fact]
    public void Incremental_AddsNew_DeletesRemovedInsideWindow_LeavesOlderAlone()
    {
        long t0 = 1_796_000_000;
        const long h6 = 6 * 3600;   // one listen every 6 hours: 25 days of history, the window covers the last 14
        var history = Enumerable.Range(0, 100).Select(i => new Scrobble(t0 + h6 * i, "X", $"T{i}", null)).ToList();
        var store = new MemoryStore(history);
        store.SetState("lb_lastFullSyncAt", t0 + h6 * 99);   // recent full sync: no full escalation

        // on ListenBrainz: one old listen deleted (outside the window), one recent deleted, three new
        var remote = history.Where(s => s.Track != "T5" && s.Track != "T95").ToList();
        remote.AddRange(Enumerable.Range(0, 3).Select(i => new Scrobble(t0 + h6 * (100 + i), "Y", $"N{i}", null)));
        var result = Run(new FakeApi(remote), store, now: t0 + h6 * 104);

        Assert.Equal(3, result.Inserted);
        Assert.Equal(1, result.Deleted);                                   // T95 (inside the 14-day window)
        Assert.Contains(store.Rows, s => s.Track == "T5");                  // outside the window: untouched
        Assert.DoesNotContain(store.Rows, s => s.Track == "T95");
        Assert.Equal(SyncLevel.Quick, result.HighestLevelRun);
        Assert.Equal(-1, result.RemainingCountMismatch);                   // T5: found by the next full sync
    }

    [Fact]
    public void CountMismatch_EscalatesToFullSync_WhenLastFullIsOld()
    {
        long t0 = 1_796_000_000;
        var history = Enumerable.Range(0, 50).Select(i => new Scrobble(t0 + 86400L * i, "X", $"T{i}", null)).ToList();
        var store = new MemoryStore(history);
        store.SetState("lb_lastFullSyncAt", t0);
        var remote = history.Where(s => s.Track != "T3").ToList();       // deleted long ago on ListenBrainz

        var result = Run(new FakeApi(remote), store, now: t0 + 86400L * 50);

        Assert.Equal(SyncLevel.Full, result.HighestLevelRun);
        Assert.Equal(1, result.Deleted);
        Assert.DoesNotContain(store.Rows, s => s.Track == "T3");
        Assert.Null(result.RemainingCountMismatch);
    }

    [Fact]
    public void EmptyAnswer_NeverWipesHistory()
    {
        long t0 = 1_796_000_000;
        var history = Enumerable.Range(0, 30).Select(i => new Scrobble(t0 + 3600L * i, "X", $"T{i}", null)).ToList();
        var store = new MemoryStore(history);

        var result = Run(new FakeApi(new List<Scrobble>()), store, now: t0 + 3600L * 31);

        Assert.Equal(30, store.Rows.Count);
        Assert.Equal(0, result.Deleted);
    }

    private static SyncResult Run(FakeApi api, MemoryStore store, long now) =>
        new ListenBrainzSync(api, store, new ListenBrainzParser(), () => now)
            .SyncAsync(null, CancellationToken.None).GetAwaiter().GetResult();

    /// <summary>Answers like ListenBrainz: listened_at &lt; max_ts, newest first, at most count; empty across gaps &gt; 30 days.</summary>
    private sealed class FakeApi : IListenBrainzApi
    {
        private readonly List<Scrobble> _listens;
        public int ListenCalls;

        public FakeApi(List<Scrobble> listens) => _listens = listens.OrderByDescending(s => s.Uts).ToList();

        public Task<string> GetListensAsync(long maxTs, int count, CancellationToken ct)
        {
            ListenCalls++;
            var page = _listens.Where(s => s.Uts < maxTs).Take(count).ToList();
            if (page.Count > 0 && maxTs - page[0].Uts > 30L * 86400) page.Clear();   // ListenBrainz's limited search range
            var payload = new
            {
                payload = new
                {
                    count = page.Count,
                    oldest_listen_ts = _listens.Count > 0 ? _listens[^1].Uts : (long?)null,
                    listens = page.Select(s => new
                    {
                        listened_at = s.Uts,
                        recording_msid = $"msid-{s.Uts}",
                        track_metadata = new { artist_name = s.Artist, track_name = s.Track, release_name = s.Album }
                    })
                }
            };
            return Task.FromResult(JsonSerializer.Serialize(payload));
        }

        public Task<string> GetListenCountAsync(CancellationToken ct) =>
            Task.FromResult("{\"payload\":{\"count\":" + _listens.Count + "}}");
    }

    private sealed class MemoryStore : IListenStore
    {
        public readonly List<Scrobble> Rows;
        public readonly List<ListenMapping> Mappings = new();
        private readonly Dictionary<string, long> _state = new();

        public MemoryStore(IEnumerable<Scrobble>? rows = null) => Rows = rows?.ToList() ?? new List<Scrobble>();

        public long? MaxUts() => Rows.Count == 0 ? null : Rows.Max(r => r.Uts);
        public long TotalCount() => Rows.Count;

        public (int InsertedCount, long? MinInsertedUts) UpsertBatchWithDetails(IEnumerable<Scrobble> scrobbles)
        {
            int n = 0;
            long? min = null;
            foreach (var s in scrobbles)
            {
                if (Rows.Any(r => r.Uts == s.Uts && r.Artist == s.Artist && r.Track == s.Track)) continue;
                Rows.Add(s);
                n++;
                min = min is null ? s.Uts : Math.Min(min.Value, s.Uts);
            }
            return (n, min);
        }

        public void UpsertMappings(IEnumerable<ListenMapping> mappings) => Mappings.AddRange(mappings);

        public IReadOnlyList<(long Uts, string Artist, string Track)> KeysStrictlyInRange(long from, long to) =>
            Rows.Where(r => r.Uts > from && r.Uts < to).Select(r => (r.Uts, r.Artist, r.Track)).ToList();

        public int DeleteKeys(IReadOnlyCollection<(long Uts, string Artist, string Track)> keys)
        {
            var set = keys.ToHashSet();
            return Rows.RemoveAll(r => set.Contains((r.Uts, r.Artist, r.Track)));
        }

        public long? GetState(string key) => _state.TryGetValue(key, out var v) ? v : null;
        public void SetState(string key, long value) => _state[key] = value;
    }
}
