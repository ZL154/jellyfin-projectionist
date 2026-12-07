using System;
using System.Collections.Generic;
using Jellyfin.Plugin.Projectionist.Services;
using Xunit;

namespace Jellyfin.Plugin.Projectionist.Tests;

public class StatsShareTests
{
    private static Dictionary<string, Dictionary<string, long>> Daily() => new()
    {
        ["2026-11-01"] = new() { ["old.mp4"] = 40 },
        ["2026-11-13"] = new() { ["old.mp4"] = 3, ["new.mp4"] = 3 },
        ["2026-11-20"] = new() { ["old.mp4"] = 1, ["new.mp4"] = 1 },
    };

    [Fact]
    public void Share_CountsOnlyPlaysSinceTheClipWasAdded()
    {
        // A busy month before the new clip existed must not count against it.
        var s = StatsStore.ComputeShare(Daily(), "new.mp4", new DateTime(2026, 11, 13, 1, 30, 0, DateTimeKind.Utc));
        Assert.Equal(4, s.FilePlays);
        Assert.Equal(8, s.AllPlays);
        Assert.Equal(new DateTime(2026, 11, 13), s.FromDate);
    }

    [Fact]
    public void Share_StartsAtFirstTrackedDayForOlderClips()
    {
        var s = StatsStore.ComputeShare(Daily(), "old.mp4", new DateTime(2026, 4, 26, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(44, s.FilePlays);
        Assert.Equal(48, s.AllPlays);
        Assert.Equal(new DateTime(2026, 11, 1), s.FromDate);
    }

    [Fact]
    public void Share_NoTrackedDays_ReturnsZeroAndNoDate()
    {
        var s = StatsStore.ComputeShare(new Dictionary<string, Dictionary<string, long>>(), "x.mp4", DateTime.UtcNow);
        Assert.Equal(0, s.AllPlays);
        Assert.Null(s.FromDate);
    }

    [Fact]
    public void Share_FileNameMatchIsCaseInsensitive()
    {
        var s = StatsStore.ComputeShare(Daily(), "NEW.MP4", new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(4, s.FilePlays);
    }
}
