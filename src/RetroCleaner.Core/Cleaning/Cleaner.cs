namespace RetroCleaner.Core.Cleaning;

using RetroCleaner.Core.Targets;

/// <summary>
/// Execução da limpeza com dry-run, limites de segurança e Lixeira.
/// Port do cleaner.py do CLICleaner v1.
/// </summary>
public static class Cleaner
{
    public static bool IsAdmin()
    {
        // .NET não tem getuid; verifica token de administrador via WindowsPrincipal
        try
        {
            var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            var principal = new System.Security.Principal.WindowsPrincipal(identity);
            return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Executa a limpeza (ou o dry-run) dos alvos filtrados.
    /// O token é observado durante a coleta e entre os lotes enviados à Lixeira,
    /// então cancelar responde mesmo dentro de um alvo grande.
    /// </summary>
    public static CleanReport RunClean(
        IEnumerable<CleanTarget> targets,
        bool dryRun = true,
        ISet<string>? only = null,
        ISet<string>? exclude = null,
        bool? admin = null,
        CancellationToken cancellationToken = default,
        IProgress<CleanProgress>? progress = null)
    {
        bool isAdmin = admin ?? IsAdmin();
        var report = new CleanReport(dryRun);
        var selected = new List<CleanTarget>();

        foreach (var target in targets)
        {
            if (only is not null && !only.Contains(target.Id))
                continue;
            if (exclude is not null && exclude.Contains(target.Id))
                continue;
            selected.Add(target);
        }

        for (int index = 0; index < selected.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var target = selected[index];
            var result = new TargetResult(target);
            report.Results.Add(result);

            if (target.RequiresAdmin && !isAdmin)
            {
                result.SkippedReason = "Requer privilégios de administrador";
                continue;
            }

            var (items, errors) = CollectItems(target, cancellationToken);
            result.Items = items;
            result.Errors.AddRange(errors);

            if (!dryRun && items.Count > 0)
            {
                DeleteInChunks(result, items, index, selected.Count, cancellationToken, progress);
            }
            else
            {
                result.Deleted = items.Count;
                result.FreedBytes = result.TotalBytes;
            }
        }

        report.FinishedAt = DateTime.UtcNow;
        return report;
    }

    /// <summary>
    /// Tamanho do lote enviado em uma única chamada ao shell. Lotes menores mantêm
    /// o cancelamento responsivo e limitam o impacto de uma falha do IFileOperation.
    /// </summary>
    internal const int DeleteChunkSize = 256;

    private static void DeleteInChunks(
        TargetResult result,
        List<CleanItem> items,
        int targetIndex,
        int targetCount,
        CancellationToken cancellationToken,
        IProgress<CleanProgress>? progress)
    {
        for (int offset = 0; offset < items.Count; offset += DeleteChunkSize)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int count = Math.Min(DeleteChunkSize, items.Count - offset);
            var chunk = items.GetRange(offset, count);
            var paths = chunk.Select(item => item.Path).ToList();
            var outcome = RecycleBin.SendToRecycle(paths);

            if (outcome.Success)
            {
                foreach (var item in chunk)
                {
                    result.Deleted++;
                    result.FreedBytes += item.SizeBytes;
                }
            }
            else
            {
                // Só contabiliza o que realmente saiu do disco; o resto fica como erro
                // (nada é apagado permanentemente).
                var failed = new HashSet<string>(outcome.FailedPaths, StringComparer.OrdinalIgnoreCase);
                foreach (var item in chunk)
                {
                    if (failed.Contains(item.Path))
                        result.Errors.Add($"{item.Path}: não foi movido para a Lixeira");
                    else
                    {
                        result.Deleted++;
                        result.FreedBytes += item.SizeBytes;
                    }
                }
            }

            foreach (var error in outcome.Errors)
            {
                if (!result.Errors.Contains(error))
                    result.Errors.Add(error);
            }

            progress?.Report(new CleanProgress(result.Target, targetIndex, targetCount,
                processed: offset + count, total: items.Count, freedBytes: result.FreedBytes));
        }
    }

    private static (List<CleanItem> items, List<string> errors) CollectItems(
        CleanTarget target,
        CancellationToken cancellationToken)
    {
        var items = new List<CleanItem>();
        var errors = new List<string>();
        var cutoff = Cutoff(target.MinAgeHours);

        foreach (var rawPath in target.Paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var expanded = Environment.ExpandEnvironmentVariables(rawPath);

            // Não toca em pastas protegidas
            if (IsProtected(expanded, target.Protect))
                continue;

            IEnumerable<string> matches;
            if (HasWildcards(expanded))
            {
                var parent = Path.GetDirectoryName(expanded) ?? "";
                if (!Directory.Exists(parent))
                    continue;
                var pattern = Path.GetFileName(expanded);
                try
                {
                    matches = Directory.GetFiles(parent, pattern)
                        .Concat(Directory.GetDirectories(parent, pattern));
                }
                catch (Exception exc)
                {
                    errors.Add($"{expanded}: {exc.Message}");
                    continue;
                }
            }
            else if (FileOrDirectoryExists(expanded))
            {
                matches = new[] { expanded };
            }
            else
            {
                continue;
            }

            foreach (var match in matches)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (IsProtected(match, target.Protect))
                    continue;

                try
                {
                    var attr = File.GetAttributes(match);
                    bool isDir = (attr & FileAttributes.Directory) == FileAttributes.Directory;

                    if (isDir)
                    {
                        if (target.MinAgeHours > 0)
                        {
                            // Nunca remove a árvore inteira quando há filtro de idade:
                            // só arquivos individuais antigos dentro dela.
                            foreach (var fp in EnumerateFilesSafe(match, cancellationToken))
                            {
                                if (IsOldEnough(fp, cutoff))
                                    items.Add(new CleanItem(fp, SafeLength(fp), false));
                            }
                            continue;
                        }

                        bool hasContent;
                        try
                        {
                            hasContent = Directory.EnumerateFileSystemEntries(match).Any();
                        }
                        catch
                        {
                            hasContent = true;
                        }

                        if (hasContent)
                        {
                            items.Add(new CleanItem(match, DirSize(match, cancellationToken), true));
                        }
                    }
                    else
                    {
                        if (!IsOldEnough(match, cutoff))
                            continue;
                        items.Add(new CleanItem(match, new FileInfo(match).Length, false));
                    }
                }
                catch (OperationCanceledException)
                {
                    // Cancelamento não é erro de coleta: precisa interromper o alvo.
                    throw;
                }
                catch (Exception exc)
                {
                    errors.Add($"{match}: {exc.Message}");
                }
            }
        }

        return (items, errors);
    }

    private static DateTime? Cutoff(double minAgeHours)
    {
        if (minAgeHours <= 0)
            return null;
        return DateTime.UtcNow - TimeSpan.FromHours(minAgeHours);
    }

    private static bool IsOldEnough(string path, DateTime? cutoff)
    {
        if (cutoff is null)
            return true;
        try
        {
            var mtime = File.GetLastWriteTimeUtc(path);
            return mtime <= cutoff.Value;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsProtected(string resolved, IEnumerable<string> protect)
    {
        try
        {
            resolved = Path.GetFullPath(resolved);
        }
        catch
        {
            // mantém como está
        }

        foreach (var prot in protect)
        {
            try
            {
                var protPath = Path.GetFullPath(Environment.ExpandEnvironmentVariables(prot));
                if (string.Equals(resolved, protPath, StringComparison.OrdinalIgnoreCase)
                    || resolved.StartsWith(protPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch
            {
                // ignora proteção inválida
            }
        }

        return false;
    }

    private static bool HasWildcards(string path) =>
        path.Any(c => "*?[]".Contains(c));

    private static bool FileOrDirectoryExists(string path) =>
        File.Exists(path) || Directory.Exists(path);

    private static long DirSize(string path, CancellationToken cancellationToken)
    {
        long total = 0;
        foreach (var file in EnumerateFilesSafe(path, cancellationToken))
            total += SafeLength(file);
        return total;
    }

    /// <summary>
    /// Percorre arquivos recursivamente ignorando subpastas inacessíveis.
    /// Directory.EnumerateFiles(..., AllDirectories) aborta a iteração no primeiro
    /// UnauthorizedAccessException, escondendo tudo o que vem depois da pasta negada
    /// (ex.: %TEMP%\WinSAT escondia o resto do TEMP).
    /// </summary>
    private static IEnumerable<string> EnumerateFilesSafe(string root, CancellationToken cancellationToken)
    {
        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var dir = pending.Pop();

            string[] files;
            try
            {
                files = Directory.GetFiles(dir);
            }
            catch
            {
                // pasta ilegível: segue para as próximas
                continue;
            }

            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return file;
            }

            string[] subdirs;
            try
            {
                subdirs = Directory.GetDirectories(dir);
            }
            catch
            {
                continue;
            }

            foreach (var subdir in subdirs)
                pending.Push(subdir);
        }
    }

    private static long SafeLength(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch
        {
            return 0;
        }
    }
}
