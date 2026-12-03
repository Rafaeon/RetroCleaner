using System.ComponentModel;
using System.Diagnostics;
using RetroCleaner.Core.Elevation;
using RetroCleaner.Core.Targets;

public class ElevationTests
{
    [Fact]
    public async Task Client_ReadsJournalFromFakeWorker()
    {
        var dir = CreateTempDir();
        var journal = Path.Combine(dir, "journal.ndjson");

        try
        {
            var received = new List<CleanJournalLine>();

            var run = await ElevatedCleanClient.RunAsync(
                "fake.exe",
                new[] { "a" },
                dryRun: true,
                onLine: received.Add,
                cancellationToken: CancellationToken.None,
                workDir: dir,
                launcher: _ => LaunchPowerShell(WriteJournalScript(journal, new[]
                {
                    "{\"type\":\"progress\",\"targetId\":\"a\",\"targetName\":\"A\",\"processed\":1,\"total\":2,\"freedBytes\":10}",
                    "{\"type\":\"result\",\"targetId\":\"a\",\"targetName\":\"A\",\"deleted\":2,\"freedBytes\":20,\"items\":2,\"totalBytes\":20}",
                    "{\"type\":\"done\",\"cancelled\":false}"
                })));

            Assert.True(run.Started);
            Assert.True(run.Finished);
            Assert.False(run.Cancelled);
            Assert.Null(run.Error);

            var result = Assert.Single(run.Results);
            Assert.Equal("a", result.TargetId);
            Assert.Equal(2, result.Deleted);
            Assert.Equal(3, received.Count);
            Assert.Contains(received, l => l.Type == "progress" && l.Processed == 1);
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Client_UacCancelled_ReturnsWithoutStarting()
    {
        var dir = CreateTempDir();

        try
        {
            var run = await ElevatedCleanClient.RunAsync(
                "fake.exe",
                new[] { "a" },
                dryRun: true,
                onLine: null,
                cancellationToken: CancellationToken.None,
                workDir: dir,
                launcher: _ => throw new Win32Exception(1223));

            Assert.True(run.ElevationCancelled);
            Assert.False(run.Started);
            Assert.Null(run.Error);
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Client_WorkerExitsWithoutDone_ReportsError()
    {
        var dir = CreateTempDir();
        var journal = Path.Combine(dir, "journal.ndjson");

        try
        {
            var run = await ElevatedCleanClient.RunAsync(
                "fake.exe",
                new[] { "a" },
                dryRun: true,
                onLine: null,
                cancellationToken: CancellationToken.None,
                workDir: dir,
                launcher: _ => LaunchPowerShell(WriteJournalScript(journal, new[]
                {
                    "{\"type\":\"progress\",\"targetId\":\"a\",\"processed\":1,\"total\":2}"
                })));

            Assert.True(run.Started);
            Assert.False(run.Finished);
            Assert.NotNull(run.Error);
            Assert.Contains("sem concluir", run.Error);
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void IsWorkerInvocation_RecognizesOnlyTheWorkerSwitch()
    {
        Assert.True(ElevationProtocol.IsWorkerInvocation(new[] { "--elevated-worker", "a", "b", "c" }));
        Assert.False(ElevationProtocol.IsWorkerInvocation(Array.Empty<string>()));
        Assert.False(ElevationProtocol.IsWorkerInvocation(new[] { "--help" }));
    }

    [Fact]
    public void JournalReader_DeliversOnlyCompleteLinesAndNoDuplicates()
    {
        var dir = CreateTempDir();
        var path = Path.Combine(dir, "journal.ndjson");

        try
        {
            var first = "{\"type\":\"progress\",\"targetId\":\"a\",\"processed\":1,\"total\":2}";
            var second = "{\"type\":\"done\",\"cancelled\":false}";

            File.WriteAllText(path, first + "\n" + second);
            var reader = new JournalReader(path);

            var lines = reader.Drain();
            Assert.Single(lines);
            Assert.Equal("progress", lines[0].Type);
            Assert.Equal(1, lines[0].Processed);

            // A linha 2 só existe no journal depois que o '\n' é gravado.
            File.AppendAllText(path, "\n");
            lines = reader.Drain();
            Assert.Single(lines);
            Assert.Equal("done", lines[0].Type);

            Assert.Empty(reader.Drain());
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Worker_DryRun_WritesResultAndDone()
    {
        var dir = CreateTempDir();
        var root = Path.Combine(dir, "target");
        Directory.CreateDirectory(root);
        var file = Path.Combine(root, "old.bin");
        File.WriteAllBytes(file, new byte[123]);

        var journalPath = Path.Combine(dir, "journal.ndjson");
        var cancelPath = Path.Combine(dir, "cancel.flag");

        try
        {
            var target = new CleanTarget(
                "test-target", "Teste", "alvo de teste", new[] { root }, minAgeHours: 0);
            var request = new CleanWorkerRequest(new[] { "test-target" }, DryRun: true);

            int code;
            using (var journal = new JournalWriter(journalPath))
                code = ElevationWorker.RunCore(
                    request, journal, cancelPath, new[] { target }, isAdmin: false);

            Assert.Equal(0, code);

            var lines = new JournalReader(journalPath).Drain();
            var result = Assert.Single(lines, l => l.Type == "result");
            Assert.Equal("test-target", result.TargetId);
            Assert.Equal(1, result.Items);
            Assert.Equal(123, result.TotalBytes);
            Assert.Null(result.SkippedReason);

            var done = Assert.Single(lines, l => l.Type == "done");
            Assert.False(done.Cancelled);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Worker_Apply_WritesProgressAndResult()
    {
        var dir = CreateTempDir();
        var root = Path.Combine(dir, "target");
        Directory.CreateDirectory(root);
        var old = DateTime.UtcNow.AddDays(-10);

        for (int i = 0; i < 2; i++)
        {
            var path = Path.Combine(root, $"f{i}.tmp");
            File.WriteAllText(path, "retrocleaner");
            File.SetLastWriteTimeUtc(path, old);
        }

        var journalPath = Path.Combine(dir, "journal.ndjson");

        try
        {
            var target = new CleanTarget(
                "apply-target", "Apply", "alvo de teste", new[] { root }, minAgeHours: 1);
            var request = new CleanWorkerRequest(new[] { "apply-target" }, DryRun: false);

            int code;
            using (var journal = new JournalWriter(journalPath))
                code = ElevationWorker.RunCore(
                    request, journal, Path.Combine(dir, "cancel.flag"),
                    new[] { target }, isAdmin: false);

            Assert.Equal(0, code);

            var lines = new JournalReader(journalPath).Drain();
            var progress = Assert.Single(lines, l => l.Type == "progress");
            Assert.Equal(2, progress.Processed);
            Assert.Equal(2, progress.Total);
            Assert.True(progress.FreedBytes > 0);

            var result = Assert.Single(lines, l => l.Type == "result");
            Assert.Equal(2, result.Deleted);
            Assert.Equal(progress.FreedBytes, result.FreedBytes);
            Assert.Empty(Directory.GetFiles(root));
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Worker_AdminTarget_IsSkippedWhenNotElevated()
    {
        var dir = CreateTempDir();
        var journalPath = Path.Combine(dir, "journal.ndjson");

        try
        {
            var target = new CleanTarget(
                "admin-target", "Admin", "precisa de admin", new[] { @"C:\Windows\Temp" },
                requiresAdmin: true, minAgeHours: 0);
            var request = new CleanWorkerRequest(new[] { "admin-target" }, DryRun: true);

            int code;
            using (var journal = new JournalWriter(journalPath))
                code = ElevationWorker.RunCore(
                    request, journal, Path.Combine(dir, "cancel.flag"), new[] { target }, isAdmin: false);

            Assert.Equal(0, code);

            var lines = new JournalReader(journalPath).Drain();
            var result = Assert.Single(lines, l => l.Type == "result");
            Assert.NotNull(result.SkippedReason);
            Assert.Contains("administrador", result.SkippedReason);
            Assert.Equal(0, result.Items);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Worker_UnknownTarget_WritesErrorAndDone()
    {
        var dir = CreateTempDir();
        var journalPath = Path.Combine(dir, "journal.ndjson");

        try
        {
            var request = new CleanWorkerRequest(new[] { "nao-existe" }, DryRun: true);

            int code;
            using (var journal = new JournalWriter(journalPath))
                code = ElevationWorker.RunCore(
                    request, journal, Path.Combine(dir, "cancel.flag"),
                    Array.Empty<CleanTarget>(), isAdmin: false);

            Assert.Equal(1, code);

            var lines = new JournalReader(journalPath).Drain();
            var error = Assert.Single(lines, l => l.Type == "error");
            Assert.False(string.IsNullOrWhiteSpace(error.Error));
            Assert.Single(lines, l => l.Type == "done");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Worker_WithMissingArguments_WritesErrorToJournal()
    {
        var dir = CreateTempDir();
        var journalPath = Path.Combine(dir, "journal.ndjson");

        try
        {
            int code = ElevationWorker.Run(
                new[] { ElevationProtocol.WorkerSwitch, "request.json", journalPath });

            Assert.Equal(1, code);
            var text = File.ReadAllText(journalPath);
            Assert.Contains("\"type\":\"error\"", text);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private static Process? LaunchPowerShell(string script)
    {
        var info = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };

        info.ArgumentList.Add("-NoProfile");
        info.ArgumentList.Add("-NonInteractive");
        info.ArgumentList.Add("-Command");
        info.ArgumentList.Add(script);
        return Process.Start(info);
    }

    private static string WriteJournalScript(string journalPath, string[] lines)
    {
        var values = string.Join(
            ",", lines.Select(line => "'" + line.Replace("'", "''") + "'"));

        return "Set-Content -LiteralPath '"
            + journalPath.Replace("'", "''")
            + "' -Encoding utf8 -Value @("
            + values
            + ")";
    }

    private static string CreateTempDir()
    {
        var dir = Path.Combine(
            Path.GetTempPath(), "RetroCleaner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }
}
