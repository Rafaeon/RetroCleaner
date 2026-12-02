namespace RetroCleaner.Core.Cleaning;

using System.Runtime.InteropServices;

/// <summary>
/// Envia arquivos e pastas para a Lixeira do Windows.
/// Usa SHFileOperation com FOF_ALLOWUNDO (envia para a lixeira).
/// Fallback para exclusão permanente se a lixeira não estiver disponível.
/// </summary>
public static class RecycleBin
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        public IntPtr pFrom;
        public IntPtr pTo;
        public ushort fFlags;
        public int fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public IntPtr lpszProgressTitle;
    }

    private const uint FO_DELETE = 0x0002;
    private const ushort FOF_ALLOWUNDO = 0x0040;
    private const ushort FOF_NOCONFIRMATION = 0x0010;
    private const ushort FOF_SILENT = 0x0004;
    private const ushort FOF_NOERRORUI = 0x0400;

    [DllImport("shell32.dll", CharSet = CharSet.Auto)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);

    public static void SendToRecycle(string path)
    {
        if (!Exists(path))
            return;

        // SHFileOperation exige strings terminadas por NULL duplo
        string from = path + "\0\0";

        var op = new SHFILEOPSTRUCT
        {
            hwnd = IntPtr.Zero,
            wFunc = FO_DELETE,
            pFrom = Marshal.StringToHGlobalAuto(from),
            pTo = IntPtr.Zero,
            fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI,
            fAnyOperationsAborted = 0,
            hNameMappings = IntPtr.Zero,
            lpszProgressTitle = IntPtr.Zero
        };

        try
        {
            int result = SHFileOperation(ref op);
            if (result == 0)
                return; // enviado para a lixeira com sucesso
        }
        catch { /* ignorado, tenta fallback abaixo */ }
        finally
        {
            if (op.pFrom != IntPtr.Zero)
                Marshal.FreeHGlobal(op.pFrom);
        }

        // Fallback: exclusão permanente
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, true);
            else if (File.Exists(path))
                File.Delete(path);
        }
        catch { /* ignora falha de fallback */ }
    }

    private static bool Exists(string path) =>
        Directory.Exists(path) || File.Exists(path);
}
