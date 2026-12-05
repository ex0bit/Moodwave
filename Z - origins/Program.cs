using System.Text.Json;
using Moodwave.Tools;

var configFile = "config.json";

var jsonString = File.ReadAllText(configFile);
var configData = JsonSerializer.Deserialize<AppConfig>(jsonString)!;

// -= Checking config Data =-

if (string.IsNullOrWhiteSpace(configData.User) || string.IsNullOrWhiteSpace(configData.ApiKey))
{
    Console.Write("Please enter your last.fm handle: ");
    var inputUser = Console.ReadLine();
    
    while (inputUser == null || inputUser.Length == 0)
    {
        Console.WriteLine("Data invalid! The last.fm handle cannot be empty.");
        Console.Write("Please enter your last.fm handle: ");
        inputUser = Console.ReadLine();
    }
    
    configData.User = inputUser;
    
    Console.Write("Please enter your API key: ");
    var inputApiKey = Console.ReadLine();
    
    while (inputApiKey == null || inputApiKey.Length == 0)
    {
        Console.WriteLine("Data invalid! The last.fm API key cannot be empty.");
        Console.Write("Please enter your last.fm API key: ");
        inputApiKey = Console.ReadLine();
    }
    
    configData.ApiKey = inputApiKey;

    Console.Write("Welcome to Moodwave!");
}

// -= Initializing Main Logic =-

var syncEngine = new DataSync(configData);

syncEngine.CheckSync();

// -= Declarations =-

public class AppConfig
{
    public string User { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public string BaseUrl { get; set; } = "https://ws.audioscrobbler.com/2.0/";
    public long LocalTimestamp { get; set; } = 0;
}