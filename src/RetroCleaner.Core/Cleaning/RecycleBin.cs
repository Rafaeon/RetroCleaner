namespace RetroCleaner.Core.Cleaning;

using System.Runtime.InteropServices;

/// <summary>
/// Envia arquivos e pastas para a Lixeira do Windows usando IFileOperation,
/// a mesma API do Explorer.
///
/// Antes era usado SHFileOperation, mas com FOF_SILENT ele falha nesta máquina
/// (DE_SAMEFILE, 0x71) e o app caía num fallback que apagava permanentemente.
/// O fallback foi removido: agora, se um caminho não for para a Lixeira, ele é
/// reportado como erro e o arquivo permanece no disco.
/// </summary>
public static class RecycleBin
{
    private const uint FofAllowUndo = 0x0040;
    private const uint FofNoConfirmation = 0x0010;
    private const uint FofSilent = 0x0004;
    private const uint FofNoErrorUi = 0x0400;

    /// <summary>
    /// Envia vários caminhos para a Lixeira em uma única operação do shell.
    /// Caminhos inexistentes são ignorados (já não há o que remover).
    /// </summary>
    public static RecycleResult SendToRecycle(IReadOnlyList<string> paths)
    {
        var existing = new List<string>(paths.Count);
        foreach (var path in paths)
        {
            if (Exists(path))
                existing.Add(path);
        }

        if (existing.Count == 0)
            return RecycleResult.Empty;

        return RunOnStaThread(existing);
    }

    /// <summary>Envia um único caminho para a Lixeira.</summary>
    public static RecycleResult SendToRecycle(string path) => SendToRecycle(new[] { path });

    /// <summary>
    /// IFileOperation é um objeto COM de apartamento STA e o Cleaner roda em
    /// Task.Run (MTA), então a operação acontece numa thread STA dedicada.
    /// </summary>
    private static RecycleResult RunOnStaThread(IReadOnlyList<string> paths)
    {
        RecycleResult? result = null;
        Exception? error = null;

        var thread = new Thread(() =>
        {
            try
            {
                result = DeleteOnSta(paths);
            }
            catch (Exception ex)
            {
                error = ex;
            }
        })
        {
            IsBackground = true,
            Name = "RetroCleaner.RecycleBin"
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (result is not null)
            return result;

        // Falha catastrófica (sem COM, por exemplo): nada foi tocado.
        return new RecycleResult(
            paths.ToList(),
            new[] { $"Falha ao iniciar a operação na Lixeira: {error?.Message}" });
    }

    private static RecycleResult DeleteOnSta(IReadOnlyList<string> paths)
    {
        var errors = new List<string>();

        var operation = (IFileOperation)new FileOperation();
        try
        {
            operation.SetOperationFlags(FofAllowUndo | FofNoConfirmation | FofSilent | FofNoErrorUi);

            foreach (var path in paths)
            {
                try
                {
                    var iid = typeof(IShellItem).GUID;
                    Native.SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var item);
                    try
                    {
                        operation.DeleteItem((IShellItem)item, IntPtr.Zero);
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(item);
                    }
                }
                catch (Exception ex)
                {
                    errors.Add($"{path}: {ex.Message}");
                }
            }

            try
            {
                operation.PerformOperations();
                operation.GetAnyOperationsAborted(out bool aborted);
                if (aborted)
                    errors.Add("A operação na Lixeira foi interrompida pelo Windows.");
            }
            catch (Exception ex)
            {
                errors.Add($"Falha ao mover para a Lixeira: {ex.Message}");
            }
        }
        finally
        {
            Marshal.ReleaseComObject(operation);
        }

        // Confere o resultado no disco: o que continua existindo é falha.
        var failed = new List<string>();
        foreach (var path in paths)
        {
            if (Exists(path))
                failed.Add(path);
        }

        return new RecycleResult(failed, errors);
    }

    private static bool Exists(string path) =>
        Directory.Exists(path) || File.Exists(path);

    [ComImport]
    [Guid("3AD05575-8857-4850-9277-11B85BDB8E09")]
    private class FileOperation
    {
    }

    [ComImport]
    [Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOperation
    {
        void Advise(IntPtr pfops, out uint pdwCookie);
        void Unadvise(uint dwCookie);
        void SetOperationFlags(uint dwOperationFlags);
        void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string pszMessage);
        void SetProgressDialog(IntPtr popd);
        void SetProperties(IntPtr pproparray);
        void SetOwnerWindow(IntPtr hwndOwner);
        void ApplyPropertiesToItem(IShellItem psiItem);
        void ApplyPropertiesToItems(IntPtr punkItems);
        void RenameItem(IShellItem psiItem, [MarshalAs(UnmanagedType.LPWStr)] string pszNewName, IntPtr pfopsItem);
        void RenameItems(IntPtr pUnkItems, [MarshalAs(UnmanagedType.LPWStr)] string pszNewName);
        void MoveItem(IShellItem psiItem, IShellItem psiDestinationFolder, [MarshalAs(UnmanagedType.LPWStr)] string? pszNewName, IntPtr pfopsItem);
        void MoveItems(IntPtr punkItems, IShellItem psiDestinationFolder);
        void CopyItem(IShellItem psiItem, IShellItem psiDestinationFolder, [MarshalAs(UnmanagedType.LPWStr)] string? pszNewName, IntPtr pfopsItem);
        void CopyItems(IntPtr punkItems, IShellItem psiDestinationFolder);
        void DeleteItem(IShellItem psiItem, IntPtr pfopsItem);
        void DeleteItems(IntPtr punkItems);
        void NewItem(
            IShellItem psiDestinationFolder,
            uint dwFileAttributes,
            [MarshalAs(UnmanagedType.LPWStr)] string pszName,
            [MarshalAs(UnmanagedType.LPWStr)] string? pszTemplateName,
            IntPtr pfopsItem);
        void PerformOperations();
        void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool pfAnyOperationsAborted);
    }

    [ComImport]
    [Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
        void GetParent(out IShellItem ppsi);
        void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
        void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
        void Compare(IShellItem psi, uint hint, out int piOrder);
    }

    private static class Native
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        internal static extern void SHCreateItemFromParsingName(
            [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
            IntPtr pbc,
            ref Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out object ppv);
    }
}

/// <summary>
/// Resultado de um envio em lote para a Lixeira: quais caminhos continuaram no disco
/// e mensagens de erro do shell.
/// </summary>
public sealed class RecycleResult
{
    internal RecycleResult(IReadOnlyList<string> failedPaths, IReadOnlyList<string> errors)
    {
        FailedPaths = failedPaths;
        Errors = errors;
    }

    internal static RecycleResult Empty { get; } = new(Array.Empty<string>(), Array.Empty<string>());

    /// <summary>Caminhos que não foram movidos e continuam no disco.</summary>
    public IReadOnlyList<string> FailedPaths { get; }

    /// <summary>Mensagens do shell (podem existir mesmo sem falha de caminho).</summary>
    public IReadOnlyList<string> Errors { get; }

    public bool Success => FailedPaths.Count == 0;
}
