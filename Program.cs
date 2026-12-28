using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Moodwave.Tools;
using Moodwave.Models;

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
// Scrobbles come from ListenBrainz. The token is optional:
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
// (scrobbles.db, work/, baselines/, river/). Your own library (config.json) stays untouched.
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

// The scored baseline the River and the pond names use: the one named in baselines/current.txt, else the newest. Null: not scored yet.
string? Vectors(string? name)
{
    var baselines = new DirectoryInfo(Path.Combine(outRoot, "baselines"));
    var named = Path.Combine(baselines.FullName, "current.txt");
    if (name is null && File.Exists(named)) name = File.ReadAllText(named).Trim();
    var folders = !baselines.Exists ? [] : name is not null ? [new DirectoryInfo(Path.Combine(baselines.FullName, name))]
        : baselines.GetDirectories().OrderByDescending(d => d.LastWriteTimeUtc).ToArray();
    return folders.Select(d => Path.Combine(d.FullName, "track_vectors_merged.csv")).FirstOrDefault(File.Exists);
}

// -= Loops only: `dotnet run -- --loops [--names FILE]` =-
// Loops, song ponds and pond names (docs/loops-and-ponds.md) from the stored scrobbles. Writes Output/work/loops.json and
// Output/pond_names.json, as a sync does. With --names it uses that list instead and writes loops_csharp.json, for
// scripts/loops/compare_csharp.py.
void BuildLoops(string? testNames = null)
{
    var music = new Moodwave.Loops.Music(Vectors(null), Path.Combine(outRoot, "styles.csv"));   // artist, album, genres, styles
    Console.WriteLine(Moodwave.Loops.LoopBuilder.Build(new ScrobbleStore(dbPath).GetAllChronological(), music,
        testNames ?? Path.Combine(outRoot, "pond_names.json"), Path.Combine(outRoot, "work", testNames is null ? "loops.json" : "loops_csharp.json")));
}
if (args.Contains("--loops"))
{
    int ni = Array.IndexOf(args, "--names");
    BuildLoops(ni >= 0 && ni + 1 < args.Length ? args[ni + 1] : null);
    return;
}

// -= River only: `dotnet run -- --river [--baseline NAME]` =-
// The River's readings (rendering-spec §2): both series (2 weeks every 2 days, monthly) from the stored scrobbles
// and a scored baseline, in the same JSON shape as scripts/river/build_epochs.py, plus the page built from
// scripts/river/river.html. Writes Output/river/river_csharp.json and river_csharp.html (compare with the Python
// build: python3 scripts/river/compare_csharp.py).
if (args.Contains("--river"))
{
    int bi = Array.IndexOf(args, "--baseline");
    var name = bi >= 0 && bi + 1 < args.Length ? args[bi + 1] : null;
    if (Vectors(name) is { } scored)
    {
        // a copy of the hashes for the comparison; with --new-hashes it starts from none
        var list = Path.Combine(outRoot, "currents.json"); var copy = Path.Combine(outRoot, "work", "currents_csharp.json");
        File.Delete(copy);
        if (!args.Contains("--new-hashes") && File.Exists(list)) File.Copy(list, copy);
        BuildRiver(scored, "river_csharp.json", "river_csharp.html", copy);
    }
    else Console.WriteLine($"No scored baseline {name} in {Path.GetFullPath(Path.Combine(outRoot, "baselines"))}.");
    return;
}

void BuildRiver(string vectors, string jsonName, string pageName, string currents)
{
    var baseline = Path.GetFileName(Path.GetDirectoryName(vectors))!;
    var root = Path.Combine(AppContext.BaseDirectory, "..", "..", "..");
    var watch = System.Diagnostics.Stopwatch.StartNew();
    var riverInput = Moodwave.River.RiverInput.Build(new ScrobbleStore(dbPath).GetAllChronological(), vectors, Path.Combine(outRoot, "work", "loops.json"));
    var (riverJson, fine, monthly) = Moodwave.River.RiverOutput.Build(riverInput, baseline, currents);
    var riverDir = Path.Combine(outRoot, "river");
    Directory.CreateDirectory(riverDir);
    File.WriteAllText(Path.Combine(riverDir, jsonName), riverJson);
    var template = File.ReadAllText(Path.Combine(root, "scripts", "river", "river.html"));
    File.WriteAllText(Path.Combine(riverDir, pageName), Moodwave.River.RiverOutput.Page(template, riverJson));
    int Active(List<Moodwave.River.StepOut> st) => st.Count(x => !x.Pause);
    Console.WriteLine($"River: {riverInput.Plays:N0} plays ({riverInput.Unmatched:N0} without a score, {riverInput.Events.Count:N0} scored and not 0/0/0); " +
                      $"{Active(fine.Steps)} readings every 2 days, {Active(monthly.Steps)} monthly; {watch.Elapsed.TotalSeconds:F1} s " +
                      $"-> {Path.GetFullPath(Path.Combine(riverDir, pageName))}");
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
    bool behind = store.GetState("loopsRiver_behind") != 0;      // an earlier update never finished, or there was none
    store.SetState("loopsRiver_behind", 1);
    var result = await syncEngine.SyncAsync(progress, cts.Token, forceFull: args.Contains("--full-sync"));
    Console.WriteLine($"\nSync completed. Level run: {result.HighestLevelRun}. Inserted: {result.Inserted}, Deleted: {result.Deleted}. Local listens: {store.TotalCount():N0}.");

    if (result.EarliestChangedUts.HasValue)
    {
        Console.WriteLine($"History changed starting from UTS {result.EarliestChangedUts.Value}. Updating loops, ponds and the River...");
        // moodEngine.ReplayFrom(result.EarliestChangedUts.Value);
    }
    if (store.TotalCount() > 0 && (result.EarliestChangedUts.HasValue || behind))
    {
        // the loops first: the River reads the ponds
        BuildLoops();
        if (Vectors(null) is { } scored)
            BuildRiver(scored, $"epochs_{Path.GetFileName(Path.GetDirectoryName(scored))}.json", "river.html", Path.Combine(outRoot, "currents.json"));
        else
            Console.WriteLine("No scores yet, so no River.");
    }
    store.SetState("loopsRiver_behind", 0);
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

// -= Declarations =-
/// <summary>
/// config.json: one section per service (see config.template.json). Sections and keys the app doesn't use
/// are kept when the app writes the file back.
/// </summary>
public class AppConfig
{
    public ListenBrainzConfig ListenBrainz { get; set; } = new();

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
