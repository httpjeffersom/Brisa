using System.IO;
using System.Text;

namespace Brisa.Servicos;

/// <summary>Registro simples em %LOCALAPPDATA%\Brisa\brisa.log.</summary>
public static class Registro
{
    private static readonly object Trava = new();

    public static string Arquivo => Path.Combine(Modelos.Preferencias.PastaDados, "brisa.log");

    /// <summary>
    /// Remove query string e fragmento antes de gravar um endereço no log local.
    /// </summary>
    internal static string SanitizarUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return "(url inválida)";
        if (uri.Scheme.Equals("mailto", StringComparison.OrdinalIgnoreCase)) return "mailto:(omitido)";
        return uri.GetLeftPart(UriPartial.Path);
    }

    public static void Apagar()
    {
        try
        {
            lock (Trava)
            {
                if (File.Exists(Arquivo))
                    File.Delete(Arquivo);
                var antigo = Arquivo + ".antigo";
                if (File.Exists(antigo))
                    File.Delete(antigo);
            }
        }
        catch
        {
            // apagar o registro nunca deve derrubar o app
        }
    }

    /// <summary>
    /// Versões antigas do port escreviam no registro o endereço da foto da conta.
    /// Como o registro atual nunca grava esses dados, qualquer linha com esse texto
    /// é vestígio legado e o arquivo inteiro é descartado.
    /// </summary>
    public static void LimparVestigiosLegados()
    {
        try
        {
            lock (Trava)
            {
                var contem = false;
                foreach (var caminho in new[] { Arquivo, Arquivo + ".antigo" })
                {
                    if (!File.Exists(caminho)) continue;
                    string texto;
                    try { texto = File.ReadAllText(caminho, Encoding.UTF8); }
                    catch { continue; }
                    if (texto.Contains("Foto da conta", StringComparison.OrdinalIgnoreCase))
                    {
                        contem = true;
                        break;
                    }
                }

                if (!contem) return;
                if (File.Exists(Arquivo)) File.Delete(Arquivo);
                if (File.Exists(Arquivo + ".antigo")) File.Delete(Arquivo + ".antigo");
            }
        }
        catch
        {
            // registro nunca deve derrubar o app
        }
    }

    public static void Escrever(string mensagem, Exception? erro = null)
    {
        try
        {
            lock (Trava)
            {
                Directory.CreateDirectory(Modelos.Preferencias.PastaDados);
                if (File.Exists(Arquivo) && new FileInfo(Arquivo).Length > 1_000_000)
                    File.Copy(Arquivo, Arquivo + ".antigo", overwrite: true);

                var sb = new StringBuilder();
                sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append("  ").AppendLine(mensagem);
                if (erro is not null)
                    sb.AppendLine(erro.ToString());
                File.AppendAllText(Arquivo, sb.ToString(), Encoding.UTF8);
            }
        }
        catch
        {
            // registro nunca deve derrubar o app
        }
    }
}
