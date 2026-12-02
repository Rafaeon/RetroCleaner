namespace RetroCleaner.App.Theme;

/// <summary>
/// Paleta e tipografia configuráveis pelo usuário.
/// Persistida em %APPDATA%\RetroCleaner\theme.json.
/// </summary>
public sealed class ThemeSettings
{
    public string Name { get; set; } = "TE ORANGE";
    public string Background { get; set; } = "#0D0D0F";
    public string Surface { get; set; } = "#151518";
    public string SurfaceAlt { get; set; } = "#1C1C21";
    public string Accent { get; set; } = "#FF5C00";
    public string Text { get; set; } = "#F4F4F2";
    public string Muted { get; set; } = "#8A8A85";
    public string Border { get; set; } = "#2A2A30";
    public string FontFamily { get; set; } = "Departure Mono, JetBrains Mono, Cascadia Mono, Consolas";
    public bool Scanlines { get; set; }

    public ThemeSettings Clone() => (ThemeSettings)MemberwiseClone();
}
