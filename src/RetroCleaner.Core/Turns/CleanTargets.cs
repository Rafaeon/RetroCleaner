namespace RetroCleaner.Core.Targets;

/// <summary>
/// Constrói a lista de alvos de limpeza com base no ambiente atual.
/// Port dos alvos do CLICleaner v1 (clean/targets.py).
/// </summary>
public static class CleanTargets
{
    public static IReadOnlyList<CleanTarget> Build()
    {
        string local = Environment.GetEnvironmentVariable("LOCALAPPDATA")
            ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string temp = Environment.GetEnvironmentVariable("TEMP")
            ?? Path.Combine(local, "Temp");
        string profile = Environment.GetEnvironmentVariable("USERPROFILE")
            ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        return new List<CleanTarget>
        {
            new(
                id: "user-temp",
                name: "Temp do usuário",
                description: "Arquivos temporários do usuário (%TEMP%)",
                paths: new[] { temp },
                minAgeHours: 1.0),
            new(
                id: "windows-temp",
                name: "Temp do Windows",
                description: "C:\\Windows\\Temp (requer admin)",
                paths: new[] { @"C:\Windows\Temp" },
                requiresAdmin: true,
                minAgeHours: 1.0),
            new(
                id: "prefetch",
                name: "Prefetch",
                description: "Cache de prefetch do Windows (requer admin)",
                paths: new[] { @"C:\Windows\Prefetch" },
                requiresAdmin: true,
                minAgeHours: 24.0),
            new(
                id: "thumbcache",
                name: "Cache de miniaturas",
                description: "Thumbnail cache do Explorer",
                paths: new[]
                {
                    Path.Combine(local, @"Microsoft\Windows\Explorer\thumbcache_*.db"),
                    Path.Combine(local, @"Microsoft\Windows\Explorer\iconcache_*.db"),
                },
                minAgeHours: 1.0),
            new(
                id: "crash-dumps",
                name: "Despejos de erro",
                description: "Crash dumps e relatórios de erro do Windows",
                paths: new[]
                {
                    Path.Combine(local, "CrashDumps"),
                    Path.Combine(local, @"Microsoft\Windows\WER\ReportArchive"),
                    Path.Combine(local, @"Microsoft\Windows\WER\ReportQueue"),
                    Path.Combine(profile, @"AppData\Local\Microsoft\Windows\WER\Temp"),
                }),
            new(
                id: "delivery-optimization",
                name: "Delivery Optimization",
                description: "Cache de atualizações do Windows (Delivery Optimization)",
                paths: new[] { @"C:\Windows\SoftwareDistribution\DeliveryOptimization\Cache" },
                requiresAdmin: true),
            new(
                id: "wu-download",
                name: "Windows Update (Download)",
                description: "Downloads do Windows Update já aplicados (requer admin)",
                paths: new[] { @"C:\Windows\SoftwareDistribution\Download" },
                requiresAdmin: true,
                minAgeHours: 24.0),
            new(
                id: "browser-cache",
                name: "Cache de navegadores",
                description: "Chrome, Edge, Brave",
                paths: new[]
                {
                    Path.Combine(local, @"Google\Chrome\User Data\Default\Cache"),
                    Path.Combine(local, @"Google\Chrome\User Data\Default\Code Cache"),
                    Path.Combine(local, @"Microsoft\Edge\User Data\Default\Cache"),
                    Path.Combine(local, @"Microsoft\Edge\User Data\Default\Code Cache"),
                    Path.Combine(local, @"BraveSoftware\Brave-Browser\User Data\Default\Cache"),
                    Path.Combine(local, @"BraveSoftware\Brave-Browser\User Data\Default\Code Cache"),
                },
                minAgeHours: 1.0),
            new(
                id: "browser-cache-firefox",
                name: "Cache do Firefox",
                description: "Só a subpasta cache2 de cada perfil do Firefox",
                paths: new[]
                {
                    Path.Combine(local, @"Mozilla\Firefox\Profiles\*\cache2"),
                    Path.Combine(local, @"Mozilla\Firefox\Profiles\*\startupCache"),
                },
                minAgeHours: 1.0),
            new(
                id: "recent",
                name: "Itens recentes",
                description: "Atalhos de itens recentes do Explorer",
                paths: new[]
                {
                    Path.Combine(profile, @"AppData\Roaming\Microsoft\Windows\Recent"),
                }),
            new(
                id: "dev-caches",
                name: "Caches de dev",
                description: "pip, uv, npm, yarn (se existirem)",
                paths: new[]
                {
                    Path.Combine(local, @"pip\cache"),
                    Path.Combine(local, @"uv\cache"),
                    Path.Combine(local, "npm-cache"),
                    Path.Combine(profile, @".npm\_cacache"),
                    Path.Combine(profile, @".cache\yarn"),
                }),
            new(
                id: "windows-error-reporting",
                name: "Windows Error Reporting",
                description: "Arquivos .wer e minidumps antigos",
                paths: new[] { @"C:\ProgramData\Microsoft\Windows\WER" },
                requiresAdmin: true,
                minAgeHours: 24.0),
        }.AsReadOnly();
    }
}
