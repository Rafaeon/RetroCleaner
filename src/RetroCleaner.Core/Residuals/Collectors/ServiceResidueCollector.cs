using Microsoft.Win32;
using RetroCleaner.Core.Residuals.Support;

namespace RetroCleaner.Core.Residuals.Collectors;

public sealed record ServiceEntry(
    string Name,
    string DisplayName,
    string ImagePath,
    int Start,
    int Type);

/// <summary>
/// Serviços cujo binário aponta para um arquivo inexistente.
/// Port de find_broken_services do CLICleaner v1, lendo o registro em vez de WMI.
/// </summary>
public static class ServiceResidueCollector
{
    private const int ServiceWin32OwnProcess = 0x10;
    private const int ServiceWin32ShareProcess = 0x20;
    private const int StartDisabled = 4;

    public static IReadOnlyList<ServiceEntry> Enumerate(List<string>? errors = null)
    {
        var services = new List<ServiceEntry>();

        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services");
            if (root is null)
                return services;

            foreach (var name in root.GetSubKeyNames())
            {
                try
                {
                    using var key = root.OpenSubKey(name);
                    if (key is null)
                        continue;

                    var imagePath = key.GetValue("ImagePath") as string;
                    if (string.IsNullOrWhiteSpace(imagePath))
                        continue;

                    var display = key.GetValue("DisplayName") as string;
                    var start = key.GetValue("Start") is int s ? s : -1;
                    var type = key.GetValue("Type") is int t ? t : -1;

                    services.Add(new ServiceEntry(
                        name,
                        string.IsNullOrWhiteSpace(display) ? name : display,
                        imagePath,
                        start,
                        type));
                }
                catch (Exception ex)
                {
                    errors?.Add($"{name}: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            errors?.Add($@"SYSTEM\CurrentControlSet\Services: {ex.Message}");
        }

        return services;
    }

    public static ResidueItem? Evaluate(ServiceEntry entry)
    {
        // Só serviços Win32 (ignora drivers de kernel/file system).
        if ((entry.Type & (ServiceWin32OwnProcess | ServiceWin32ShareProcess)) == 0)
            return null;

        if (entry.Start == StartDisabled)
            return null;

        var path = CommandLinePath.Extract(entry.ImagePath);
        if (!ResiduePaths.IsRooted(path))
            return null;

        if (ResiduePaths.Exists(path))
            return null;

        if (TrustedPaths.IsTrusted(path))
            return null;

        return new ResidueItem(
            ResidueKind.Service,
            string.IsNullOrWhiteSpace(entry.DisplayName) ? entry.Name : entry.DisplayName,
            path,
            $"serviço {entry.Name} aponta para binário inexistente",
            sizeBytes: 0,
            safeToDelete: false,
            note: "use `sc delete` ou services.msc se o software foi desinstalado");
    }
}
