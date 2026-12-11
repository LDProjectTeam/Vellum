using System.Text.Json;
using Vellum.Core.Services;
using Xunit;

namespace Vellum.Tests;

public class RqbitRateLimitTests
{
    [Fact]
    public void BuildRateLimitsJson_MapsZeroToUnlimited()
    {
        using var document = JsonDocument.Parse(RqbitDownloader.BuildRateLimitsJson(0, 0));
        var root = document.RootElement;

        Assert.Equal(JsonValueKind.Null, root.GetProperty("download_bps").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("upload_bps").ValueKind);
    }

    [Fact]
    public void BuildRateLimitsJson_MapsByteLimits()
    {
        using var document = JsonDocument.Parse(
            RqbitDownloader.BuildRateLimitsJson(10L * 1024 * 1024, 25L * 1024 * 1024));
        var root = document.RootElement;

        Assert.Equal(10u * 1024 * 1024, root.GetProperty("download_bps").GetUInt32());
        Assert.Equal(25u * 1024 * 1024, root.GetProperty("upload_bps").GetUInt32());
    }

    [Fact]
    public void BuildRateLimitsJson_ClampsToEngineUInt32Limit()
    {
        using var document = JsonDocument.Parse(
            RqbitDownloader.BuildRateLimitsJson(long.MaxValue, -1));
        var root = document.RootElement;

        Assert.Equal(uint.MaxValue, root.GetProperty("download_bps").GetUInt32());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("upload_bps").ValueKind);
    }
}
