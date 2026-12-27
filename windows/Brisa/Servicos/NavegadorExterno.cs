using System.Diagnostics;

namespace Brisa.Servicos;

public static class NavegadorExterno
{
    /// <summary>
    /// Só abre endereços da web ou e-mail no navegador padrão. É a mesma proteção
    /// do original (PR #1): links com file://, javascript: ou esquemas de app são
    /// ignorados para não abrir programas ou arquivos sem permissão.
    /// </summary>
    internal static bool EsquemaPermitido(Uri? uri)
    {
        if (uri is null) return false;
        var esquema = uri.Scheme.ToLowerInvariant();
        return esquema is "http" or "https" or "mailto";
    }

    public static bool Abrir(Uri? uri)
    {
        if (!EsquemaPermitido(uri)) return false;

        try
        {
            Process.Start(new ProcessStartInfo(uri!.AbsoluteUri) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            Registro.Escrever($"Falha ao abrir link externo: {Registro.SanitizarUrl(uri!.AbsoluteUri)}", ex);
            return false;
        }
    }

    public static bool Abrir(string endereco) => Abrir(Uri.TryCreate(endereco, UriKind.Absolute, out var u) ? u : null);
}
