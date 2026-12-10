using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Moodwave.Tools;
using Moodwave.Models;
using Moodwave.Scoring;

var configFileName = "config.json";
var configFile = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", configFileName);

if (!File.Exists(configFile))
{
    // Fallback to template if config.json doesn't exist yet
    var templateFile = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "config.template.json");
    if (File.Exists(templateFile))
    {
        File.Copy(templateFile, configFile);
    }
}

var jsonString = File.ReadAllText(configFile);
var configData = JsonSerializer.Deserialize<AppConfig>(jsonString)!;

// -= Checking config Data =-
// Scrobbles come from ListenBrainz (Last.fm's API needs Pro since 1 Dec 2026). The token is optional:
// listens are public; with a token, requests count against your own rate limit.
if (string.IsNullOrWhiteSpace(configData.ListenBrainz.User))
{
    Console.Write("Please enter your ListenBrainz user name: ");
    var inputUser = Console.ReadLine();
    while (string.IsNullOrWhiteSpace(inputUser))
    {
        Console.WriteLine("Data invalid! The ListenBrainz user name cannot be empty.");
        Console.Write("Please enter your ListenBrainz user name: ");
        inputUser = Console.ReadLine();
    }
    configData.ListenBrainz.User = inputUser.Trim();
    Console.WriteLine("Welcome to Moodwave!");

    // Save back to config.json
    File.WriteAllText(configFile, JsonSerializer.Serialize(configData, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
}

// -= Initializing Main Infrastructure =-
// `--user NAME`: another ListenBrainz user's public listens, in a library of their own under Output/users/NAME/
// (scrobbles.db, work/, baselines/, river/). Your own library (config.json) stays untouched. Sources (Discogs,
// tag archive, AcousticBrainz) are shared from Output/sources/.
int ui = Array.IndexOf(args, "--user");
string? otherUser = ui >= 0 && ui + 1 < args.Length ? args[ui + 1].Trim() : null;
if (ui >= 0 && string.IsNullOrWhiteSpace(otherUser))
{
    Console.WriteLine("--user needs a ListenBrainz user name.");
    return;
}
var outRoot = otherUser is null
    ? Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Output")
    : Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Output", "users", otherUser);
var dbPath = Path.Combine(outRoot, "scrobbles.db");
Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);

// -= Scoring only: `dotnet run -- --score [--no-tags] [--overrides]` =-
// --no-tags: product chain (Discogs only, energy_lanes_v3) -> Output/work/track_vectors_product_csharp.csv
// --overrides: album exceptions (data/lexicon/album_overrides_v1.csv) as the last step
// Scores the stored scrobbles with the tag archive (no network) and writes Output/work/track_vectors_csharp.csv,
// in the same columns as research's track_vectors_v2.csv (compare: research/scripts/pipeline/compare_csharp.py).
if (args.Contains("--score"))
{
    var lexicon = Lexicon.Load(Path.Combine(AppContext.BaseDirectory, "data", "lexicon"));
    var scrobbleStore = new ScrobbleStore(dbPath);
    // tags: the frozen tag archive (fetched 29-30 Nov 2026), not scrobbles.db
    var archivePath = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Output", "sources", "tag_archive", "tag_archive_2026-11.db");
    var allTags = TagStore.ReadArchive(archivePath);
    // one main artist per play ("HUGEL, SOLTO (FR)" -> "Hugel"), as research/scripts/common/library.py
    var tagged = allTags.Keys.Where(k => k.Level == TagLevel.Artist).Select(k => k.Key).ToHashSet(StringComparer.Ordinal);
    var (artistPlays, artistMbids) = scrobbleStore.GetMainArtistInputs();
    var mainArtist = MainArtist.Map(artistPlays, artistMbids, tagged);
    var scrobbleRows = scrobbleStore.GetAllChronological()
        .Select(r => mainArtist.TryGetValue(r.Artist, out var main) ? r with { Artist = main } : r)
        .ToList();
    Console.WriteLine($"Main artist: {mainArtist.Count} artist spellings mapped (e.g. Spotify credits).");
    var scored = new TagScoringRun(lexicon).Run(
        scrobbleRows,
        (level, key) => allTags.TryGetValue((level, key), out var tags) ? tags : null);
    var vectorsPath = Path.Combine(outRoot, "work", "track_vectors_csharp.csv");
    TagScoringRun.WriteCsv(vectorsPath, scored);
    Console.WriteLine($"Lexicon: {lexicon.TagCount} tags, {lexicon.AliasCount} aliases, {lexicon.StopCount} stop tags, {lexicon.PatternCount} patterns.");
    Console.WriteLine($"Scored {scored.Count:N0} tracks from {scrobbleRows.Count:N0} scrobbles -> {Path.GetFullPath(vectorsPath)}");

    // Second source + energy lanes (needs research's Discogs subsets and AcousticBrainz CSV)
    var outputDir = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Output");
    var discogsDir = Path.Combine(outputDir, "sources", "discogs");
    if (!DiscogsStore.Exists(discogsDir))
    {
        Console.WriteLine($"No Discogs subsets in {Path.GetFullPath(discogsDir)}: tags only.");
        return;
    }
    var lexiconDir = Path.Combine(AppContext.BaseDirectory, "data", "lexicon");
    var catalog = DiscogsStore.Load(discogsDir);
    var discogsRun = new DiscogsScoringRun(catalog, new DiscogsScorer(DiscogsLexicon.Load(lexicon, lexiconDir)));
    var moods = AcousticMoods.Load(Path.Combine(outputDir, "sources", "acousticbrainz_top2k.csv"));
    bool product = args.Contains("--no-tags");
    var options = new MergeOptions(
        NoTags: product,
        Overrides: args.Contains("--overrides") ? AlbumOverride.Load(Path.Combine(lexiconDir, AlbumOverride.File)) : null);
    string lanesFile = product ? EnergyLanes.ProductFile : EnergyLanes.ResearchFile;
    var merged = new MergedScoringRun(discogsRun, catalog, EnergyLanes.Load(lexicon, lexiconDir, lanesFile)).Run(
        scored,
        (level, key) => allTags.TryGetValue((level, key), out var tags) ? tags : null,
        moods,
        options);
    var mergedPath = Path.Combine(outRoot, "work", product ? "track_vectors_product_csharp.csv" : "track_vectors_merged_csharp.csv");
    MergedScoringRun.WriteCsv(mergedPath, merged);
    Console.WriteLine($"{(product ? "Product chain (Discogs only)" : "Merged with Discogs")} ({catalog.AlbumMaster.Count:N0} matched albums), {lanesFile}" +
                      $"{(options.Overrides is null ? "" : $", {options.Overrides.Count} album exceptions")} -> {Path.GetFullPath(mergedPath)}");
    return;
}

// -= River only: `dotnet run -- --river [--baseline product_v0.6d_ov]` =-
// The River's readings (rendering-spec §2): both series (2 weeks every 2 days, monthly) from the stored scrobbles
// and a scored baseline, in the same JSON shape as scripts/river/build_epochs.py, plus the page built from
// scripts/river/river.html. Writes Output/river/river_csharp.json and river_csharp.html (compare with the Python
// build: python3 scripts/river/compare_csharp.py).
if (args.Contains("--river"))
{
    int bi = Array.IndexOf(args, "--baseline");
    var baseline = bi >= 0 && bi + 1 < args.Length ? args[bi + 1] : "product_v0.6d_ov";
    var root = Path.Combine(AppContext.BaseDirectory, "..", "..", "..");
    var vectors = Path.Combine(outRoot, "baselines", baseline, "track_vectors_merged.csv");
    if (!File.Exists(vectors))
    {
        Console.WriteLine($"No baseline at {Path.GetFullPath(vectors)}.");
        return;
    }
    var watch = System.Diagnostics.Stopwatch.StartNew();
    var riverInput = Moodwave.River.RiverInput.Build(new ScrobbleStore(dbPath).GetAllChronological(), vectors);
    var (riverJson, fine, monthly) = Moodwave.River.RiverOutput.Build(riverInput, baseline);
    var riverDir = Path.Combine(outRoot, "river");
    Directory.CreateDirectory(riverDir);
    File.WriteAllText(Path.Combine(riverDir, "river_csharp.json"), riverJson);
    var template = File.ReadAllText(Path.Combine(root, "scripts", "river", "river.html"));
    File.WriteAllText(Path.Combine(riverDir, "river_csharp.html"), Moodwave.River.RiverOutput.Page(template, riverJson));
    int Active(List<Moodwave.River.StepOut> st) => st.Count(x => !x.Pause);
    Console.WriteLine($"River: {riverInput.Plays:N0} plays ({riverInput.Unmatched:N0} without a score, {riverInput.Events.Count:N0} scored and not 0/0/0); " +
                      $"{Active(fine.Steps)} readings every 2 days, {Active(monthly.Steps)} monthly; {watch.Elapsed.TotalSeconds:F1} s " +
                      $"-> {Path.GetFullPath(Path.Combine(riverDir, "river_csharp.html"))}");
    return;
}

var store = new ScrobbleStore(dbPath);
var lbUser = otherUser ?? configData.ListenBrainz.User;
var syncEngine = new ListenBrainzSync(
    new ListenBrainzClient(lbUser, configData.ListenBrainz.Token), store, new ListenBrainzParser());

// Progress reporter implementation
var progress = new Progress<SyncProgress>(p =>
{
    Console.Write($"\r[Sync: {p.Phase}] request {p.Page}...");
});

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    // Ctrl+C: stop gracefully. Everything fetched so far is already saved; the next run resumes.
    e.Cancel = true;
    cts.Cancel();
};

try
{
    Console.WriteLine($"Syncing listens of ListenBrainz user {lbUser} -> {Path.GetFullPath(dbPath)}...");
    var result = await syncEngine.SyncAsync(progress, cts.Token, forceFull: args.Contains("--full-sync"));
    Console.WriteLine($"\nSync completed. Level run: {result.HighestLevelRun}. Inserted: {result.Inserted}, Deleted: {result.Deleted}. Local listens: {store.TotalCount():N0}.");

    if (result.EarliestChangedUts.HasValue)
    {
        Console.WriteLine($"History changed starting from UTS {result.EarliestChangedUts.Value}. Triggering mood engine replay...");
        // moodEngine.ReplayFrom(result.EarliestChangedUts.Value);
    }
    if (result.RemainingCountMismatch.HasValue)
    {
        Console.WriteLine($"Note: ListenBrainz listen count differs from local by {result.RemainingCountMismatch.Value} (ListenBrainz updates its count with a delay; a full sync runs at most weekly, or force one with --full-sync).");
    }
    if (store.GetState("lb_skippedDeletes") is > 0 and var held)
    {
        Console.WriteLine($"Note: {held} local listens are missing on ListenBrainz; deletion held back (too many at once). Check before running --full-sync.");
    }
    Console.WriteLine("Sync workflow finished successfully.");
}
catch (OperationCanceledException)
{
    Console.WriteLine("\nSync operation was cancelled.");
}
catch (Exception ex)
{
    Console.WriteLine($"\nSync failed with error: {ex.Message}");
}

// -= Last.fm tags (only with --lastfm-tags: Last.fm's API needs a Pro account since 1 Dec 2026) =-
// The tags already in scrobbles.db stay the frozen Last.fm cache; new music is scored from Discogs.
// -= Tag sync: artists -> albums -> frequently played tracks (skip with --no-tags) =-
if (otherUser is null && args.Contains("--lastfm-tags") && !string.IsNullOrWhiteSpace(configData.LastFm.ApiKey) && !cts.IsCancellationRequested)
{
    var client = new LastFmClient(configData.LastFm.BaseUrl, configData.LastFm.User, configData.LastFm.ApiKey);
    var tagSync = new TagSync(client, new TagStore(dbPath), new TagParser());
    TagLevel? lastLevel = null;
    var tagProgress = new Progress<TagSyncProgress>(p =>
    {
        if (lastLevel != p.Level)
        {
            if (lastLevel is not null) Console.WriteLine();
            lastLevel = p.Level;
        }
        Console.Write($"\r[Tags: {p.Level}] {p.Done}/{p.Total}  ok {p.Ok}  empty {p.Empty}  not found {p.NotFound}  errors {p.Errors}   ");
    });

    try
    {
        Console.WriteLine("Fetching Last.fm tags (artists, then albums, then frequently played tracks). Ctrl+C stops; the next run resumes.");
        var tagResults = await tagSync.RunAsync(TagSync.DefaultOrder, tagProgress, cts.Token);
        Console.WriteLine();
        foreach (var r in tagResults)
        {
            Console.WriteLine($"Tags {r.Level}: fetched {r.Due} of {r.Candidates} (rest up to date); ok {r.Ok}, empty {r.Empty}, not found {r.NotFound}, errors {r.Errors}.");
        }
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine("\nTag sync cancelled. Progress is saved and resumes on the next run.");
    }
    catch (LastFmApiException ex) when (ex.ErrorCode is 10 or 26 or 33)
    {
        Console.WriteLine($"\nTag sync stopped, API key problem (33 = Last.fm Pro required): {ex.Message}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"\nTag sync failed with error: {ex.Message}");
    }
}

// -= Declarations =-
/// <summary>
/// config.json: one section per service (see config.template.json). Sections and keys the app doesn't use
/// (Spotify, Last.fm's ApiSecret/SessionKey for the research scripts) are kept when the app writes the file back.
/// </summary>
public class AppConfig
{
    public ListenBrainzConfig ListenBrainz { get; set; } = new();

    [JsonPropertyName("Last.fm")]
    public LastFmConfig LastFm { get; set; } = new();

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Other { get; set; }
}

public class ListenBrainzConfig
{
    public string User { get; set; } = "";
    public string Token { get; set; } = "";   // optional: listens are public

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Other { get; set; }
}

/// <summary>Last.fm: only for --lastfm-tags (reading needs Last.fm Pro since 1 Dec 2026).</summary>
public class LastFmConfig
{
    public string User { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public string BaseUrl { get; set; } = "https://ws.audioscrobbler.com/2.0/";

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Other { get; set; }
}
