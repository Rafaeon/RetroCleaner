using System.Security.Cryptography.X509Certificates;

namespace RetroCleaner.Core.Startup.Support;

/// <summary>
/// Lê o signatário Authenticode embutido no arquivo.
/// Vazio quando não há assinatura embutida (catálogo do Windows não conta).
/// </summary>
public static class SignatureReader
{
    public static string GetSigner(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return "";

            // CreateFromSignedFile ainda é a única API que lê o certificado
            // embutido num PE; o substituto sugerido (X509CertificateLoader)
            // só carrega arquivos de certificado, não executáveis assinados.
#pragma warning disable SYSLIB0057
            using var certificate = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
#pragma warning restore SYSLIB0057

            var simpleName = certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: false);

            if (!string.IsNullOrWhiteSpace(simpleName))
                return simpleName.Trim();

            return certificate.Subject?.Trim() ?? "";
        }
        catch
        {
            return "";
        }
    }
}
