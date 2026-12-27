using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using Brisa.Servicos;

namespace Brisa.Modelos;

/// <summary>
/// Preferências do app, equivalentes ao UserDefaults do original.
/// Ficam em %LOCALAPPDATA%\Brisa\preferencias.json e nunca saem do computador.
/// </summary>
public sealed class Preferencias
{
    public int Versao { get; set; } = 2;
    public bool TemaClaro { get; set; }
    public string Idioma { get; set; } = "pt-BR";
    public bool IconeYoutube { get; set; }
    public List<string> AbasOcultas { get; set; } = new()
    {
        // barra com as quatro abas do visual original; as demais ficam em Ajustes
        "/",
        "/feed/playlists",
        Abas.CaminhoMusica,
    };
    public string PreCarregar { get; set; } = "desligado";
    public bool SemRecomendacoes { get; set; }
    public bool SemASeguir { get; set; }
    public double Zoom { get; set; } = 1.0;
    /// <summary>Houve sessão iniciada desde a última saída da conta.</summary>
    public bool ContaAtiva { get; set; }

    public bool JanelaDefinida { get; set; }
    public double JanelaEsquerda { get; set; }
    public double JanelaTopo { get; set; }
    public double JanelaLargura { get; set; } = 1440;
    public double JanelaAltura { get; set; } = 900;
    public bool JanelaMaximizada { get; set; }

    private static readonly object Trava = new();
    private static Preferencias? _atual;

    public static string PastaDados =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Brisa");

    public static string PastaWebView => Path.Combine(PastaDados, "WebView2");

    public static string Arquivo => Path.Combine(PastaDados, "preferencias.json");

    public static Preferencias Atual
    {
        get
        {
            lock (Trava)
            {
                _atual ??= Carregar();
                return _atual;
            }
        }
    }

    public static Preferencias Carregar()
    {
        try
        {
            Directory.CreateDirectory(PastaDados);
            if (!File.Exists(Arquivo))
                return new Preferencias();

            var texto = File.ReadAllText(Arquivo);
            var tinhaFoto = texto.Contains("\"FotoContaBase64\"", StringComparison.Ordinal) ||
                            texto.Contains("\"FotoContaUrl\"", StringComparison.Ordinal);
            var p = JsonSerializer.Deserialize<Preferencias>(texto) ?? new Preferencias();
            p.Normalizar();

            // tira do arquivo qualquer vestígio da foto da conta de versões antigas;
            // se havia uma conta guardada, a próxima verificação confirma se ela ainda está ativa
            if (tinhaFoto)
                p.ContaAtiva = true;

            // quem já usava a barra com todas as abas passa a ver as quatro do
            // visual original; as abas continuam disponíveis nos Ajustes.
            if (p.Versao < 2)
            {
                if (p.AbasOcultas.Count == 0)
                {
                    p.AbasOcultas = new List<string>
                    {
                        "/", "/feed/playlists", Abas.CaminhoMusica,
                    };
                }
                p.Versao = 2;
                p.Salvar();
            }
            else if (tinhaFoto)
            {
                p.Salvar();
            }

            return p;
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao ler preferências; usando os padrões.", ex);
            try
            {
                if (File.Exists(Arquivo))
                    File.Copy(Arquivo, Arquivo + ".invalido", overwrite: true);
            }
            catch
            {
                // melhor abrir com os padrões do que travar
            }

            return new Preferencias();
        }
    }

    public void Salvar()
    {
        lock (Trava)
        {
            try
            {
                Directory.CreateDirectory(PastaDados);
                Normalizar();
                var opcoes = new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                };
                var json = JsonSerializer.Serialize(this, opcoes);
                var temporario = Arquivo + ".tmp";
                File.WriteAllText(temporario, json);
                File.Move(temporario, Arquivo, overwrite: true);
            }
            catch (Exception ex)
            {
                Registro.Escrever("Falha ao salvar preferências.", ex);
            }
        }
    }

    /// <summary>
    /// Apaga backups antigos de preferências que ainda guardavam a foto da conta.
    /// </summary>
    public static void RemoverVestigiosLegados()
    {
        try
        {
            var invalido = Arquivo + ".invalido";
            if (File.Exists(invalido))
            {
                var texto = File.ReadAllText(invalido);
                if (texto.Contains("\"FotoContaBase64\"", StringComparison.Ordinal) ||
                    texto.Contains("\"FotoContaUrl\"", StringComparison.Ordinal))
                    File.Delete(invalido);
            }
        }
        catch
        {
            // melhor esforço
        }
    }

    internal void Normalizar()
    {
        Idioma = Idioma switch
        {
            "pt-BR" or "pt" => "pt-BR",
            "en" => "en",
            "es" => "es",
            "zh-CN" or "zh" => "zh-CN",
            _ => "auto",
        };

        if (PreCarregar is not ("desligado" or "principais" or "todas"))
            PreCarregar = "desligado";

        Zoom = Math.Clamp(Math.Round(Zoom * 10) / 10, 0.5, 2.0);
        if (Zoom <= 0 || double.IsNaN(Zoom) || double.IsInfinity(Zoom))
            Zoom = 1.0;

        AbasOcultas ??= new List<string>();
        AbasOcultas = AbasOcultas.Distinct().ToList();

        if (JanelaLargura < 600 || double.IsNaN(JanelaLargura))
            JanelaLargura = 1440;
        if (JanelaAltura < 400 || double.IsNaN(JanelaAltura))
            JanelaAltura = 900;
    }
}
