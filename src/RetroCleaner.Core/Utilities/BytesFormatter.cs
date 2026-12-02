namespace RetroCleaner.Core.Utilities;

using System.Globalization;

public static class BytesFormatter
{
    public static string Format(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double size = bytes;
        int i = 0;
        while (size >= 1024 && i < units.Length - 1)
        {
            size /= 1024;
            i++;
        }
        return i == 0
            ? $"{size:F0} {units[i]}"
            : size.ToString("F1", CultureInfo.InvariantCulture) + " " + units[i];
    }
}
