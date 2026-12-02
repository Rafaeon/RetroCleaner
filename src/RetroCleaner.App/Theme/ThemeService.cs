using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace RetroCleaner.App.Theme;

public static class ThemeService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string ThemeFile { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "RetroCleaner",
        "theme.json");

    public static IReadOnlyList<ThemeSettings> Presets { get; } = new[]
    {
        new ThemeSettings
        {
            Name = "TE ORANGE",
            Background = "#0D0D0F",
            Surface = "#151518",
            SurfaceAlt = "#1C1C21",
            Accent = "#FF5C00",
            Text = "#F4F4F2",
            Muted = "#8A8A85",
            Border = "#2A2A30"
        },
        new ThemeSettings
        {
            Name = "TERMINAL GREEN",
            Background = "#070C08",
            Surface = "#0E150F",
            SurfaceAlt = "#142016",
            Accent = "#4DFF88",
            Text = "#D9F5E2",
            Muted = "#6E8A76",
            Border = "#1E3324"
        },
        new ThemeSettings
        {
            Name = "AMBER CRT",
            Background = "#100C06",
            Surface = "#1A140B",
            SurfaceAlt = "#221A0F",
            Accent = "#FFB000",
            Text = "#F5E6C8",
            Muted = "#9A8460",
            Border = "#3A2E1A"
        },
        new ThemeSettings
        {
            Name = "ICE BLUE",
            Background = "#080B11",
            Surface = "#0F141D",
            SurfaceAlt = "#151C28",
            Accent = "#5AD1FF",
            Text = "#E6F3FF",
            Muted = "#74879C",
            Border = "#22303F"
        }
    };

    public static ThemeSettings Current { get; private set; } = Presets[0].Clone();

    public static void Initialize()
    {
        Current = Load();
        Apply(Current);
    }

    public static void Set(ThemeSettings settings)
    {
        Current = settings;
        Apply(settings);
        Save(settings);
    }

    public static ThemeSettings Load()
    {
        try
        {
            if (File.Exists(ThemeFile))
            {
                var json = File.ReadAllText(ThemeFile);
                var parsed = JsonSerializer.Deserialize<ThemeSettings>(json, JsonOptions);
                if (parsed is not null && !string.IsNullOrWhiteSpace(parsed.Name))
                    return parsed;
            }
        }
        catch
        {
            // tema corrompido: volta ao padrão
        }

        return Presets[0].Clone();
    }

    public static void Save(ThemeSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ThemeFile)!);
            File.WriteAllText(ThemeFile, JsonSerializer.Serialize(settings, JsonOptions));
        }
        catch
        {
            // falha de escrita do tema não deve derrubar o app
        }
    }

    public static void Apply(ThemeSettings settings)
    {
        if (Application.Current is null)
            return;

        var resources = Application.Current.Resources;
        resources["BgBrush"] = MakeBrush(settings.Background);
        resources["SurfaceBrush"] = MakeBrush(settings.Surface);
        resources["SurfaceAltBrush"] = MakeBrush(settings.SurfaceAlt);
        resources["AccentBrush"] = MakeBrush(settings.Accent);
        resources["AccentSoftBrush"] = MakeBrush(settings.Accent, 0.16);
        resources["TextBrush"] = MakeBrush(settings.Text);
        resources["MutedBrush"] = MakeBrush(settings.Muted);
        resources["BorderBrush"] = MakeBrush(settings.Border);
        resources["MonoFont"] = new FontFamily(
            string.IsNullOrWhiteSpace(settings.FontFamily) ? "Consolas" : settings.FontFamily);
    }

    private static SolidColorBrush MakeBrush(string hex, double opacity = 1.0)
    {
        Color color;
        try
        {
            color = (Color)ColorConverter.ConvertFromString(hex)!;
        }
        catch
        {
            color = Colors.Magenta;
        }

        var brush = new SolidColorBrush(color) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }
}
