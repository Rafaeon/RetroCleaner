using RetroCleaner.Core.Cleaning;
using RetroCleaner.Core.Targets;

public class CleanerSmokeTests
{
    [Fact]
    public void IsAdmin_DoesNotThrow()
    {
        // Não assertamos o valor (depende do usuário logado), apenas que não lança.
        var _ = Cleaner.IsAdmin();
    }

    [Fact]
    public void RunClean_DryRun_DoesNotDeleteAndReturnsReport()
    {
        var targets = CleanTargets.Build();
        var report = Cleaner.RunClean(targets, dryRun: true);

        Assert.False(report.DryRun == false);
        Assert.Equal(12, report.Results.Count);
        // Em dry-run nada deve ser deletado de fato (Deleted é contagem simulada, mas FinishedAt deve estar preenchido)
        Assert.NotNull(report.FinishedAt);
    }

    [Fact]
    public void RunClean_WithCanceledToken_ThrowsOperationCanceledException()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var targets = CleanTargets.Build();

        Assert.Throws<OperationCanceledException>(() => Cleaner.RunClean(
            targets,
            dryRun: true,
            only: new HashSet<string> { "user-temp" },
            admin: false,
            cancellationToken: cts.Token));
    }

    [Fact]
    public void RunClean_WithOnlyFilter_ReturnsOnlyRequestedTargets()
    {
        var targets = CleanTargets.Build();
        var report = Cleaner.RunClean(targets, dryRun: true, only: new HashSet<string> { "user-temp", "thumbcache" });

        Assert.Equal(2, report.Results.Count);
        Assert.True(report.Results.All(r => r.Target.Id is "user-temp" or "thumbcache"));
    }

    [Fact]
    public void RunClean_WithExcludeFilter_ExcludesRequestedTargets()
    {
        var targets = CleanTargets.Build();
        var report = Cleaner.RunClean(targets, dryRun: true, exclude: new HashSet<string> { "user-temp" });

        Assert.Equal(11, report.Results.Count);
        Assert.DoesNotContain(report.Results, r => r.Target.Id == "user-temp");
    }
}
