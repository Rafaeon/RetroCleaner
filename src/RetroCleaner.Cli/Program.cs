using RetroCleaner.Core.Cleaning;
using RetroCleaner.Core.Disk;
using RetroCleaner.Core.Residuals;
using RetroCleaner.Core.Startup;
using RetroCleaner.Core.Targets;
using RetroCleaner.Core.Utilities;

var cliArgs = Environment.GetCommandLineArgs()[1..];

if (cliArgs.Length == 0)
{
    PrintHelp();
    return 0;
}

var command = cliArgs[0];
var rest = cliArgs[1..];

switch (command)
{
    case "clean":
        return RunClean(rest);
    case "disk":
        return RunDisk(rest);
    case "residue":
        return RunResidue(rest);
    case "startup":
        return RunStartup(rest);
    case "--help" or "-h" or "help":
        PrintHelp();
        return 0;
    default:
        Console.Error.WriteLine($"Comando desconhecido: {command}");
        PrintHelp();
        return 1;
}

static int RunClean(string[] rest)
{
    bool apply = rest.Contains("--apply");
    bool list = rest.Contains("--list");

    var targets = CleanTargets.Build();

    if (list)
    {
        Console.WriteLine("Alvos de limpeza:");
        Console.WriteLine(new string('-', 60));
        foreach (var t in targets)
        {
            var admin = t.RequiresAdmin ? "admin" : "—";
            Console.WriteLine($"  {t.Id,-22} | {t.Name,-28} | {admin,-6} | {t.Description}");
        }
        return 0;
    }

    var report = Cleaner.RunClean(targets, dryRun: !apply);

    Console.WriteLine();
    Console.WriteLine(report.DryRun ? "=== SIMULAÇÃO DE LIMPEZA ===" : "=== LIMPEZA ===");
    Console.WriteLine(new string('-', 60));
    foreach (var r in report.Results)
    {
        string status = r.SkippedReason is not null
            ? $"PULADO ({r.SkippedReason})"
            : r.Errors.Count > 0
                ? $"{r.Errors.Count} erro(s)"
                : report.DryRun ? "dry-run" : "ok";

        Console.WriteLine(
            $"  {r.Target.Name,-28} | itens={r.Items.Count,4} | bytes={BytesFormatter.Format(r.TotalBytes),10} | {status}");
    }

    Console.WriteLine();
    if (report.DryRun)
    {
        Console.WriteLine($"Potencial: {BytesFormatter.Format(report.TotalFoundBytes)}");
        Console.WriteLine("Execute com --apply para limpar de verdade.");
    }
    else
    {
        Console.WriteLine($"Removidos: {report.TotalDeleted} itens · Liberados: {BytesFormatter.Format(report.TotalFreedBytes)}");
    }

    foreach (var r in report.Results)
    {
        foreach (var err in r.Errors.Take(3))
            Console.Error.WriteLine($"  ! {err}");
    }

    return 0;
}

static int RunDisk(string[] rest)
{
    string root = @"C:\";
    int depth = 2;
    int top = 15;
    long largeMb = 200;

    for (int i = 0; i < rest.Length; i++)
    {
        switch (rest[i])
        {
            case "--root" or "-r":
                root = rest[++i]; break;
            case "--depth" or "-d":
                depth = int.Parse(rest[++i]); break;
            case "--top" or "-n":
                top = int.Parse(rest[++i]); break;
            case "--large-mb":
                largeMb = long.Parse(rest[++i]); break;
        }
    }

    var report = DiskAnalyzer.Analyze(root, depth: depth, topN: top, largeFileMb: largeMb);

    Console.WriteLine($"Disco: {report.Root}");
    Console.WriteLine($"  Total: {BytesFormatter.Format(report.TotalBytes)} · Usado: {BytesFormatter.Format(report.UsedBytes)} · Livre: {BytesFormatter.Format(report.FreeBytes)}");
    Console.WriteLine();

    if (report.TopDirs.Count > 0)
    {
        Console.WriteLine("Maiores pastas:");
        foreach (var d in report.TopDirs)
            Console.WriteLine($"  {BytesFormatter.Format(d.SizeBytes),12}  {d.Path}");
    }

    if (report.LargeFiles.Count > 0)
    {
        Console.WriteLine($"\nArquivos > {largeMb} MB:");
        foreach (var f in report.LargeFiles)
            Console.WriteLine($"  {BytesFormatter.Format(f.SizeBytes),12}  {f.Path}");
    }

    foreach (var err in report.Errors)
        Console.Error.WriteLine($"  ! {err}");

    return 0;
}

static int RunResidue(string[] rest)
{
    var options = new ResidueScanOptions
    {
        Only = ParseKinds(rest, "--only"),
        Exclude = ParseKinds(rest, "--exclude")
    };

    var report = ResidueScanner.Scan(options);

    Console.WriteLine();
    Console.WriteLine("=== RESÍDUOS ===");
    Console.WriteLine(new string('-', 72));

    if (report.Items.Count == 0)
        Console.WriteLine("  Nenhum resíduo encontrado.");

    foreach (var group in report.Items.GroupBy(i => i.Kind))
    {
        Console.WriteLine();
        Console.WriteLine(
            $"[{group.First().KindLabel}] {group.Count()} item(ns) · {BytesFormatter.Format(group.Sum(i => i.SizeBytes))}");

        foreach (var item in group)
        {
            Console.WriteLine($"  {BytesFormatter.Format(item.SizeBytes),10}  {item.Name}");
            Console.WriteLine($"              {item.Path}");

            if (!string.IsNullOrWhiteSpace(item.Detail))
                Console.WriteLine($"              {item.Detail}");

            var safety = item.SafeToDelete ? "seguro remover" : "confirmar antes de remover";
            Console.WriteLine($"              {safety} · {item.Note}");
        }
    }

    Console.WriteLine();
    Console.WriteLine(
        $"Total: {report.Items.Count} itens · {BytesFormatter.Format(report.TotalBytes)} (apagáveis: {BytesFormatter.Format(report.DeletableBytes)})");
    Console.WriteLine(
        $"Varrido: {report.ScannedFolders} pastas · {report.ScannedEntries} entradas · {report.ScannedServices} serviços · {report.ScannedTasks} tarefas");

    foreach (var err in report.Errors.Take(10))
        Console.Error.WriteLine($"  ! {err}");

    return 0;
}

static int RunStartup(string[] rest)
{
    var options = new StartupScanOptions
    {
        Only = ParseSources(rest, "--only"),
        Exclude = ParseSources(rest, "--exclude")
    };

    var report = StartupScanner.Scan(options);

    Console.WriteLine();
    Console.WriteLine("=== INICIALIZAÇÃO ===");
    Console.WriteLine(new string('-', 72));

    if (report.Entries.Count == 0)
        Console.WriteLine("  Nenhuma entrada de inicialização encontrada.");

    foreach (var entry in report.Entries)
    {
        Console.WriteLine($"[{entry.RiskLabel,-5}] {entry.SourceLabel,-8} {entry.Name}");
        Console.WriteLine($"        origem: {entry.Origin}");

        if (!string.Equals(entry.Command, entry.TargetPath, StringComparison.OrdinalIgnoreCase))
            Console.WriteLine($"        comando: {entry.Command}");

        string target = entry.TargetPath.Length == 0
            ? "não resolvido"
            : entry.TargetExists == false
                ? $"{entry.TargetPath}  (NÃO EXISTE)"
                : entry.Signer.Length > 0
                    ? $"{entry.TargetPath}  (assinado: {entry.Signer})"
                    : $"{entry.TargetPath}  (sem assinatura embutida)";
        Console.WriteLine($"        alvo: {target}");
        Console.WriteLine($"        {entry.Detail}");
    }

    Console.WriteLine();
    Console.WriteLine(
        $"Total: {report.Entries.Count} entradas · alto {report.HighRiskCount} · médio {report.MediumRiskCount} · baixo {report.LowRiskCount}");
    Console.WriteLine($"Varrido: {report.Scanned} entradas");

    foreach (var err in report.Errors.Take(10))
        Console.Error.WriteLine($"  ! {err}");

    return 0;
}

static ISet<StartupSource>? ParseSources(string[] args, string flag)
{
    int index = Array.IndexOf(args, flag);
    if (index < 0 || index + 1 >= args.Length)
        return null;

    var sources = new HashSet<StartupSource>();
    foreach (var part in args[index + 1].Split(',',
                 StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        switch (part.ToLowerInvariant())
        {
            case "run" or "registryrun":
                sources.Add(StartupSource.RegistryRun);
                break;
            case "runonce" or "registryrunonce":
                sources.Add(StartupSource.RegistryRunOnce);
                break;
            case "startup" or "folder" or "folders" or "pasta" or "pastas":
                sources.Add(StartupSource.StartupFolder);
                break;
            case "task" or "tasks" or "tarefa" or "tarefas":
                sources.Add(StartupSource.ScheduledTask);
                break;
            case "winlogon":
                sources.Add(StartupSource.Winlogon);
                break;
            default:
                if (Enum.TryParse<StartupSource>(part, ignoreCase: true, out var source))
                    sources.Add(source);
                break;
        }
    }

    return sources.Count > 0 ? sources : null;
}

static ISet<ResidueKind>? ParseKinds(string[] args, string flag)
{
    int index = Array.IndexOf(args, flag);
    if (index < 0 || index + 1 >= args.Length)
        return null;

    var kinds = new HashSet<ResidueKind>();
    foreach (var part in args[index + 1].Split(',',
                 StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        if (TryParseKind(part, out var kind))
            kinds.Add(kind);
    }

    return kinds.Count > 0 ? kinds : null;
}

static bool TryParseKind(string value, out ResidueKind kind)
{
    switch (value.Trim().ToLowerInvariant())
    {
        case "folder" or "folders" or "pastas":
            kind = ResidueKind.Folder;
            return true;
        case "uninstall" or "uninstallentry" or "registro":
            kind = ResidueKind.UninstallEntry;
            return true;
        case "service" or "services" or "servicos" or "serviços":
            kind = ResidueKind.Service;
            return true;
        case "task" or "tasks" or "tarefa" or "tarefas":
            kind = ResidueKind.ScheduledTask;
            return true;
        default:
            return Enum.TryParse(value, ignoreCase: true, out kind);
    }
}

static void PrintHelp()
{
    Console.WriteLine("RetroCleaner — higiene e auditoria de sistema (CLI)");
    Console.WriteLine();
    Console.WriteLine("Uso: RetroCleaner <comando> [opções]");
    Console.WriteLine();
    Console.WriteLine("Comandos:");
    Console.WriteLine("  clean        Lista ou executa limpeza de alvos");
    Console.WriteLine("    --list     Lista os alvos disponíveis");
    Console.WriteLine("    --apply    Aplica a limpeza (padrão é dry-run)");
    Console.WriteLine("  disk         Analisa espaço em disco");
    Console.WriteLine(@"    --root     Raiz (padrão C:\)");
    Console.WriteLine("    --depth    Profundidade (padrão 2)");
    Console.WriteLine("    --top      Quantos itens mostrar (padrão 15)");
    Console.WriteLine("    --large-mb Tamanho mínimo para arquivos grandes (padrão 200)");
    Console.WriteLine("  residue      Procura resíduos de software desinstalado");
    Console.WriteLine("    --only     Tipos: folders,uninstall,services,tasks");
    Console.WriteLine("    --exclude  Tipos a ignorar (mesmos nomes)");
    Console.WriteLine("  startup      Audita programas que iniciam com o Windows");
    Console.WriteLine("    --only     Origens: run,runonce,startup,tasks,winlogon");
    Console.WriteLine("    --exclude  Origens a ignorar (mesmos nomes)");
}

