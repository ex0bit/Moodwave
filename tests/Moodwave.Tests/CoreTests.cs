namespace Moodwave.Tests;

using Moodwave.Tools;
using Xunit;

/// <summary>Shared helpers in Core/.</summary>
public class CoreTests
{
    [Fact]
    public void CsvTable_HandlesQuotesCommasCrlfAndBom()
    {
        var rows = CsvTable.Parse("﻿a,b,c\r\n1,\"x, \"\"y\"\"\",3\r\n\r\n4,,\"multi\nline\"\n");
        Assert.Equal(2, rows.Count);
        Assert.Equal("x, \"y\"", rows[0]["b"]);
        Assert.Equal("", rows[1]["b"]);
        Assert.Equal("multi\nline", rows[1]["c"]);
    }

    [Fact]
    public void PreciseSum_MatchesPythonSum()
    {
        var parts = new[] { 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.1 };
        Assert.Equal(1.0, PreciseSum.Of(parts));
    }
}
