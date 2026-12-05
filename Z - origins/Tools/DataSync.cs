namespace Moodwave.Tools;

using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

public class DataSync
{
    private readonly AppConfig _config;
    private readonly Func<string, Task> _onPageDownloaded;
    public DataSync(AppConfig config, Func<string, Task> onPageDownloaded)
    {
        _config = config;
        _onPageDownloaded = onPageDownloaded;
    }
    
    public async Task<bool> CheckSync()
    {
        // 1. Fetch page 1 just to see what the latest server state is
        string initialJson = await GetRecentTracks(page: 1, limit: 1);
        var (_, latestServerTimestamp) = JsonUnwrapper(initialJson);
        
        // 2. Compare against our local snapshot
        if (_config.LocalTimestamp == latestServerTimestamp)
        {
            Console.WriteLine("Moodwave is already fully in sync.");
            return true; 
        }
        
        Console.WriteLine("Changes detected on Last.fm. Initiating sync sequence...");
        
        // Await the sync loop properly so our UI knows when it's safe to update
        await RunSync(_config.LocalTimestamp, initialJson);
        
        return false;
    }
    
    public async Task RunSync(long currentTimestamp, string initialJson)
    {
        // Unpack our initial look to find out how many pages we are dealing with
        var (totalPages, latestServerTimestamp) = JsonUnwrapper(initialJson);
        
        Console.WriteLine($"Total pages to grab: {totalPages}");
        Console.WriteLine("Reaching out to Last.fm...");

        double currentPercentage = 0;
        bool running = true;
        char[] spinner = { '|', '/', '-', '\\' };

        // --- SPINNER TASK (Console Shell specific representation) ---
        var spinnerTask = Task.Run(async () =>
        {
            var idx = 0;
            while (running)
            {
                Console.Write($"\rDownloading: {currentPercentage:F2}% {spinner[idx]}");
                idx = (idx + 1) % spinner.Length;
                await Task.Delay(80);
            }
        });

        // --- DOWNLOAD LOOP ---
        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MoodwaveDataGrabber/1.0");

        for (var i = 1; i <= totalPages; i++)
        {
            // Re-use our private helper method
            var jsonResponse = await GetRecentTracks(page: i, limit: 200);

            currentPercentage = (i * 100.0) / totalPages;
            
            // Execute the in-memory handoff wire to pass JSON back to the shell
            await _onPageDownloaded(jsonResponse);

            await Task.Delay(250); // Be a polite API citizen
        }

        running = false;
        await spinnerTask;

        Console.WriteLine("\rDownload finished 100% ✓");
        
        // Update your config local timestamp here to match latestServerTimestamp when done!
    }

    // -= Santa's Little Helpers =-

    private async Task<string> GetRecentTracks(int page, int limit)
    {
        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MoodwaveDataGrabber/1.0");

        var url = $"{_config.BaseUrl}?method=user.getrecenttracks&user={_config.User}&api_key={_config.ApiKey}&page={page}&limit={limit}&format=json";
        if (_config.LocalTimestamp > 0)
        {
            url += $"&from={_config.LocalTimestamp}";
        }
        return await client.GetStringAsync(url);
    }

    private (int totalPages, long latestTimestamp) JsonUnwrapper(string rawJson)
    {
        using var doc = JsonDocument.Parse(rawJson);
        var root = doc.RootElement;
        
        if (!root.TryGetProperty("recenttracks", out var recentTracks))
        {
            throw new Exception("Invalid JSON structure received from Last.fm");
        }
        
        var attr = recentTracks.GetProperty("@attr");
        int totalPages = int.Parse(attr.GetProperty("totalPages").GetString()!);

        var tracksArray = recentTracks.GetProperty("track");
        
        // "now playing" edge case logic
        var targetTrack = tracksArray[0];
        if (!targetTrack.TryGetProperty("date", out _))
        {
            targetTrack = tracksArray.GetArrayLength() > 1 ? tracksArray[1] : targetTrack;
        }

        long latestTimestamp = 0;
        if (targetTrack.TryGetProperty("date", out var dateProp))
        {
            latestTimestamp = long.Parse(dateProp.GetProperty("uts").GetString()!);
        }
        
        return (totalPages, latestTimestamp);
    }
}