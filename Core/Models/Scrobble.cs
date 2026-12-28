namespace Moodwave.Models;

public record Scrobble(
    long Uts,
    string Artist,
    string Track,
    string? Album
)
{
    public string GetUniqueId() => $"{Uts}_{Artist}_{Track}";
}