using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Brisa.Modelos;

/// <summary>Uma página por aba, como as WKWebView do original.</summary>
public sealed class Pagina : IDisposable
{
    public string Caminho { get; }
    public WebView2 Vista { get; }
    public CoreWebView2? Nucleo { get; set; }

    public bool Carregando { get; set; }
    public bool Caiu { get; set; }
    /// <summary>O player do YouTube está em modo teatro (a faixa da janela fica preta).</summary>
    public bool Teatro { get; set; }
    public bool JaCarregou { get; set; }
    public DateTimeOffset? UltimaAtualizacao { get; set; }
    public int GeracaoSuspensao { get; set; }
    public string? ScriptYoutubeId { get; set; }
    public string? ScriptMusicaId { get; set; }
    public int TentativasDeFoto { get; set; }

    public Pagina(string caminho, WebView2 vista)
    {
        Caminho = caminho;
        Vista = vista;
    }

    public bool EhMusica => Caminho == Abas.CaminhoMusica;

    public string Url => Nucleo?.Source ?? "";

    public string CaminhoAtual => Abas.CaminhoDaUrl(Url);

    public bool PodeVoltar => Nucleo?.CanGoBack ?? false;

    public bool PodeAvancar => Nucleo?.CanGoForward ?? false;

    public void Dispose()
    {
        try
        {
            Vista.Dispose();
        }
        catch
        {
            // já pode ter sido descartada
        }
    }
}
