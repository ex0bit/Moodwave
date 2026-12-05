namespace Moodwave.Tests;

using System.Linq;
using Moodwave.Models;
using Moodwave.Tools;
using Xunit;

/// <summary>Response shapes taken from real Last.fm responses (research caches, 29 Nov 2026).</summary>
public class TagParserTests
{
    private readonly TagParser _parser = new();

    [Fact]
    public void Parse_ArtistTags_RealResponse()
    {
        const string json = """
        {"toptags":{"tag":[{"count":100,"name":"nu-jazz","url":"https://www.last.fm/tag/nu-jazz"},{"count":82,"name":"electronic","url":"https://www.last.fm/tag/electronic"},{"count":52,"name":"downtempo","url":"https://www.last.fm/tag/downtempo"},{"count":41,"name":"lounge","url":"https://www.last.fm/tag/lounge"},{"count":20,"name":"jazz","url":"https://www.last.fm/tag/jazz"},{"count":6,"name":"nu jazz","url":"https://www.last.fm/tag/nu+jazz"},{"count":4,"name":"acid jazz","url":"https://www.last.fm/tag/acid+jazz"},{"count":1,"name":"trip-hop","url":"https://www.last.fm/tag/trip-hop"},{"count":1,"name":"chillout","url":"https://www.last.fm/tag/chillout"},{"count":1,"name":"electro-swing","url":"https://www.last.fm/tag/electro-swing"}],"@attr":{"artist":"Parov Stelar"}}}
        """;

        var result = _parser.Parse(json);

        Assert.Equal(TagFetchStatus.Ok, result.Status);
        Assert.Equal(10, result.Tags.Count);
        Assert.Equal(new EntityTag("nu-jazz", 100), result.Tags[0]);
        Assert.Equal(new EntityTag("electronic", 82), result.Tags[1]);
        Assert.Contains(new EntityTag("nu jazz", 6), result.Tags); // spelling variants stay separate; aliases are the lexicon's job
    }

    [Fact]
    public void Parse_NormalizesTagNames()
    {
        const string json = """
        {"toptags":{"tag":[{"count":100,"name":"rap"},{"count":76,"name":"Deutschrap"},{"count":13,"name":"Hip-Hop"},{"count":1,"name":"German  hip hop"}],"@attr":{"artist":"Alligatoah"}}}
        """;

        var tags = _parser.Parse(json).Tags.Select(t => t.Tag).ToList();

        Assert.Equal(new[] { "rap", "deutschrap", "hip-hop", "german hip hop" }, tags);
    }

    [Fact]
    public void Parse_MergesTagsThatNormalizeToTheSameName_KeepsHigherWeight()
    {
        const string json = """{"toptags":{"tag":[{"count":40,"name":"Rock"},{"count":90,"name":"rock "},{"count":10,"name":"punk"}]}}""";

        var result = _parser.Parse(json);

        Assert.Equal(2, result.Tags.Count);
        Assert.Equal(new EntityTag("rock", 90), result.Tags[0]);
    }

    [Fact]
    public void Parse_EmptyTagList_IsEmpty()
    {
        const string json = """{"toptags":{"tag":[],"@attr":{"artist":"Burak Yeter","track":"Tuesday (feat. Danelle Sandoval)"}}}""";

        var result = _parser.Parse(json);

        Assert.Equal(TagFetchStatus.Empty, result.Status);
        Assert.Empty(result.Tags);
    }

    [Theory]
    [InlineData("""{"toptags":{"@attr":{"artist":"X"}}}""")]
    [InlineData("""{"toptags":{"tag":"","@attr":{"artist":"X"}}}""")]
    [InlineData("""{"toptags":""}""")]
    [InlineData("""{}""")]
    public void Parse_MissingOrOddTagElement_IsEmpty(string json)
    {
        Assert.Equal(TagFetchStatus.Empty, _parser.Parse(json).Status);
    }

    [Fact]
    public void Parse_SingleTagAsObject()
    {
        const string json = """{"toptags":{"tag":{"count":100,"name":"Stoner Rock"},"@attr":{"artist":"Kyuss"}}}""";

        var result = _parser.Parse(json);

        Assert.Equal(TagFetchStatus.Ok, result.Status);
        Assert.Equal(new EntityTag("stoner rock", 100), Assert.Single(result.Tags));
    }

    [Fact]
    public void Parse_CountAsString_AndMissingCount()
    {
        // count as string; second and third entries without count -> rank-based fallback (100 - 10 * rank)
        const string json = """{"toptags":{"tag":[{"count":"57","name":"indie"},{"name":"indie folk"},{"name":"pop"}]}}""";

        var tags = _parser.Parse(json).Tags;

        Assert.Equal(new EntityTag("indie folk", 90), tags[0]);
        Assert.Equal(new EntityTag("pop", 80), tags[1]);
        Assert.Equal(new EntityTag("indie", 57), tags[2]);
    }

    [Fact]
    public void Parse_Error6_IsNotFound()
    {
        const string json = """{"error":6,"message":"Track not found","links":[]}""";

        var result = _parser.Parse(json);

        Assert.Equal(TagFetchStatus.NotFound, result.Status);
        Assert.Equal(6, result.ErrorCode);
    }

    [Fact]
    public void Parse_OtherError_IsErrorWithCode()
    {
        const string json = """{"error":29,"message":"Rate limit exceeded"}""";

        var result = _parser.Parse(json);

        Assert.Equal(TagFetchStatus.Error, result.Status);
        Assert.Equal(29, result.ErrorCode);
    }
}
