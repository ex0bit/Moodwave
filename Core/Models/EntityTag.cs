namespace Moodwave.Models;

/// <summary>Which Last.fm entity a set of tags belongs to.</summary>
public enum TagLevel
{
    Artist,
    Album,
    Track
}

/// <summary>One tag on an entity. Tag is normalized (Norm v1); weight is Last.fm's relative weight, 0–100 (top tag = 100).</summary>
public record EntityTag(string Tag, int Weight);
