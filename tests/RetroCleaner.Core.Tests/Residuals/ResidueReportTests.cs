using RetroCleaner.Core.Residuals;

public class ResidueReportTests
{
    [Fact]
    public void Totals_SumAllAndDeletableBytes()
    {
        var report = new ResidueReport();
        report.Items.Add(new ResidueItem(ResidueKind.Folder, "a", @"C:\a", sizeBytes: 100));
        report.Items.Add(new ResidueItem(ResidueKind.Folder, "b", @"C:\b", sizeBytes: 250, safeToDelete: false));
        report.Items.Add(new ResidueItem(ResidueKind.Service, "c", "x", sizeBytes: 50, safeToDelete: false));

        Assert.Equal(400, report.TotalBytes);
        Assert.Equal(100, report.DeletableBytes);
    }

    [Fact]
    public void ByKind_GroupsItems()
    {
        var report = new ResidueReport();
        report.Items.Add(new ResidueItem(ResidueKind.Folder, "a", @"C:\a"));
        report.Items.Add(new ResidueItem(ResidueKind.Folder, "b", @"C:\b"));
        report.Items.Add(new ResidueItem(ResidueKind.UninstallEntry, "c", "k"));

        var folders = report.ByKind.Single(g => g.Key == ResidueKind.Folder);

        Assert.Equal(2, folders.Count());
    }

    [Fact]
    public void KindLabel_IsHumanReadable()
    {
        Assert.Equal("PASTA", new ResidueItem(ResidueKind.Folder, "a", "p").KindLabel);
        Assert.Equal("REGISTRO", new ResidueItem(ResidueKind.UninstallEntry, "a", "p").KindLabel);
        Assert.Equal("SERVIÇO", new ResidueItem(ResidueKind.Service, "a", "p").KindLabel);
        Assert.Equal("TAREFA", new ResidueItem(ResidueKind.ScheduledTask, "a", "p").KindLabel);
    }
}
