using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Moodwave.Tools;

using System.Text.Json;

public class ScrobblesParser
{
    
    public async Task FileReader(string inputScrobbles, string outputMetaData)
    {
        var fileInfo = new FileInfo(inputScrobbles);
        long totalBytes = fileInfo.Length; 
        long bytesRead = 0;

        using var reader = new StreamReader(inputScrobbles);
        using var writer = new StreamWriter(outputMetaData); // Our outgoing belt
    
        string? line;
        while ((line = await reader.ReadLineAsync()) != null)
        {
            bytesRead += line.Length + 2;

            // 1. Parse the single line into a JSON document
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;

            // 2. Drill down to the "track" array
            var recentTracks = root.GetProperty("recenttracks");
            var trackArray = recentTracks.GetProperty("track");

            // 3. Loop through the array of tracks on this page
            foreach (var track in trackArray.EnumerateArray())
            {
                var artistProperty = track.GetProperty("artist");
                var artist = artistProperty.GetProperty("#text").GetString();

                var title = track.GetProperty("name").GetString();
                
                var albumProperty = track.GetProperty("album");
                var album = albumProperty.GetProperty("#text").GetString();
                
                var dateProperty = track.GetProperty("date");
                var timestamp = dateProperty.GetProperty("uts").GetString();
                
                await writer.WriteLineAsync($"{artist};{title};{album};{timestamp}");
            }

            Console.Write($"\rReading file: {bytesRead} / {totalBytes} bytes...");
        }
    }
}    