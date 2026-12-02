using RetroCleaner.Core.Targets;

public class CleanTargetsTests
{
    [Fact]
    public void Build_ReturnsTwelveTargets()
    {
        var targets = CleanTargets.Build();
        Assert.Equal(12, targets.Count);
    }

    [Fact]
    public void Build_ContainsExpectedIds()
    {
        var targets = CleanTargets.Build();
        var ids = targets.Select(t => t.Id).ToHashSet();

        Assert.Contains("user-temp", ids);
        Assert.Contains("windows-temp", ids);
        Assert.Contains("prefetch", ids);
        Assert.Contains("thumbcache", ids);
        Assert.Contains("crash-dumps", ids);
        Assert.Contains("delivery-optimization", ids);
        Assert.Contains("wu-download", ids);
        Assert.Contains("browser-cache", ids);
        Assert.Contains("browser-cache-firefox", ids);
        Assert.Contains("recent", ids);
        Assert.Contains("dev-caches", ids);
        Assert.Contains("windows-error-reporting", ids);
    }

    [Fact]
    public void Build_AdminTargetsAreMarked()
    {
        var targets = CleanTargets.Build();
        var adminTargets = targets.Where(t => t.RequiresAdmin).Select(t => t.Id).ToHashSet();

        Assert.Contains("windows-temp", adminTargets);
        Assert.Contains("prefetch", adminTargets);
        Assert.Contains("delivery-optimization", adminTargets);
        Assert.Contains("wu-download", adminTargets);
        Assert.Contains("windows-error-reporting", adminTargets);
    }

    [Fact]
    public void Build_MinAgeTargetsHavePositiveAge()
    {
        var targets = CleanTargets.Build();
        var withAge = targets.Where(t => t.MinAgeHours > 0).ToList();

        Assert.Contains(withAge, t => t.Id == "user-temp" && t.MinAgeHours == 1.0);
        Assert.Contains(withAge, t => t.Id == "prefetch" && t.MinAgeHours == 24.0);
        Assert.Contains(withAge, t => t.Id == "wu-download" && t.MinAgeHours == 24.0);
        Assert.Contains(withAge, t => t.Id == "windows-error-reporting" && t.MinAgeHours == 24.0);
    }
}
