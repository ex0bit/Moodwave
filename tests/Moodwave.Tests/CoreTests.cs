namespace Moodwave.Tests;

using Moodwave.Tools;
using Xunit;

/// <summary>Shared helpers in Core/, used by the River and the private scorer.</summary>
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
        double w = 1.0 / 3;
        var parts = new[] { 100 * w * 0.05, 100 * w * 0.15, 100 * w * 0.10 };
        Assert.Equal(9.999999999999998, PreciseSum.Of(parts));
    }
}
