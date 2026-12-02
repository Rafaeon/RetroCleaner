using RetroCleaner.Core.Cleaning;
using RetroCleaner.Core.Targets;

public class RecycleBinSmokeTests
{
    [Fact]
    public void SendToRecycle_MissingPaths_IsNoOp()
    {
        var missing = Path.Combine(Path.GetTempPath(), "rc-missing-" + Guid.NewGuid().ToString("N") + ".tmp");

        var result = RecycleBin.SendToRecycle(new[] { missing });

        Assert.True(result.Success);
        Assert.Empty(result.FailedPaths);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void RunClean_Apply_MovesOldTempFilesToRecycleBin()
    {
        var root = Path.Combine(Path.GetTempPath(), "rc-recycle-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var old = DateTime.UtcNow.AddDays(-10);

        try
        {
            for (int i = 0; i < 3; i++)
            {
                var path = Path.Combine(root, $"f{i}.tmp");
                File.WriteAllText(path, "x");
                File.SetLastWriteTimeUtc(path, old);
            }

            var target = new CleanTarget("rc-probe", "Probe", "teste do RecycleBin", new[] { root }, minAgeHours: 1);
            var report = Cleaner.RunClean(new[] { target }, dryRun: false, admin: false);

            var result = Assert.Single(report.Results);
            Assert.Empty(result.Errors);
            Assert.Equal(3, result.Deleted);
            Assert.Empty(Directory.GetFiles(root));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }
}
