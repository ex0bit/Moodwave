namespace Moodwave.Tests;

using System;
using System.IO;
using System.Text.Json;
using Moodwave.Tools;
using Xunit;

public class NormalizerTests
{
    private class VectorItem
    {
        public string id { get; set; } = string.Empty;
        public string category { get; set; } = string.Empty;
        public string raw_artist { get; set; } = string.Empty;
        public string raw_track { get; set; } = string.Empty;
        public string expected_primary_artist { get; set; } = string.Empty;
        public string expected_primary_track { get; set; } = string.Empty;
        public string expected_primary_key { get; set; } = string.Empty;
        public string expected_primary_hash_hex { get; set; } = string.Empty;
        public string expected_primary_hash_uint64 { get; set; } = string.Empty;
        public string? expected_alias_key { get; set; }
        public string notes { get; set; } = string.Empty;
    }

    private class VectorFile
    {
        public int norm_version { get; set; }
        public string description { get; set; } = string.Empty;
        public VectorItem[] vectors { get; set; } = Array.Empty<VectorItem>();
    }

    [Fact]
    public void NormVersion_IsOne()
    {
        Assert.Equal(1, Normalizer.NormVersion);
    }

    [Theory]
    [InlineData("Sigur Rós", "sigur rós")]
    [InlineData("Beyoncé", "beyoncé")]
    [InlineData("Motörhead", "motörhead")]
    [InlineData("Ｂｏｒｅｄｏｍｓ", "boredoms")]
    [InlineData("“Heroes”", "\"heroes\"")]
    [InlineData("Don’t Stop Believin’", "don't stop believin'")]
    [InlineData("Time – Live", "time - live")]
    public void Normalize_HandlesUnicodeAndPunctuation(string input, string expected)
    {
        Assert.Equal(expected, Normalizer.Normalize(input));
    }

    [Theory]
    [InlineData("The Beatles", "Yesterday - Remastered 2009", "the beatles:::yesterday")]
    [InlineData("Queen", "Bohemian Rhapsody [Remastered]", "queen:::bohemian rhapsody")]
    [InlineData("Gorillaz", "Feel Good Inc. (feat. De La Soul)", "gorillaz:::feel good inc.")]
    [InlineData("Daft Punk feat. Pharrell Williams", "Get Lucky", "daft punk:::get lucky")]
    public void BuildTrackAliasKey_StripsPackagingNoise(string artist, string track, string expectedAlias)
    {
        string? aliasKey = Normalizer.BuildTrackAliasKey(artist, track);
        Assert.Equal(expectedAlias, aliasKey);
    }

    [Theory]
    [InlineData("Pink Floyd", "Comfortably Numb (Live at Pompeii)")]
    [InlineData("Radiohead", "Creep (Acoustic)")]
    [InlineData("Daft Punk", "Get Lucky (Radio Edit)")]
    [InlineData("Parov Stelar", "Booty Swing (Club Remix)")]
    [InlineData("Nirvana", "Come As You Are (Unplugged)")]
    public void BuildTrackAliasKey_PreservesStructuralVariants(string artist, string track)
    {
        // Structural variants must not produce a stripped alias
        string? aliasKey = Normalizer.BuildTrackAliasKey(artist, track);
        Assert.Null(aliasKey);
    }

    [Fact]
    public void VectorsJson_AllCasesPass()
    {
        string vectorPath = Path.Combine(AppContext.BaseDirectory, "norm_v1_vectors.json");
        // Never skip silently: a missing vector file must fail the test run.
        Assert.True(File.Exists(vectorPath), $"Test vectors not found at {vectorPath}");

        string json = File.ReadAllText(vectorPath);
        var file = JsonSerializer.Deserialize<VectorFile>(json);
        Assert.NotNull(file);
        Assert.Equal(1, file.norm_version);

        foreach (var v in file.vectors)
        {
            string primaryKey = Normalizer.BuildTrackKey(v.raw_artist, v.raw_track);
            Assert.True(v.expected_primary_key == primaryKey,
                $"[{v.id}] primary key: expected '{v.expected_primary_key}', got '{primaryKey}'");

            string hashHex = Normalizer.ComputeHashHex(primaryKey);
            Assert.Equal(v.expected_primary_hash_hex, hashHex);

            ulong hashUint = Normalizer.ComputeHash(primaryKey);
            Assert.Equal(v.expected_primary_hash_uint64, hashUint.ToString());

            string? aliasKey = Normalizer.BuildTrackAliasKey(v.raw_artist, v.raw_track);
            Assert.Equal(v.expected_alias_key, aliasKey);
        }
    }
}
