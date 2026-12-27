using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Brisa.Modelos;
using Brisa.Servicos;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Brisa;

/// <summary>
/// Janela principal: barra Fluent nativa + uma WebView2 por aba, como o original
/// tinha uma WKWebView por aba. A lógica do main.swift foi preservada: pré-carregamento,
/// abas ocultas, tema, idioma, modo cinema, tela cheia, zoom, links
/// externos, Shorts, atualização em segundo plano e modo de depuração.
/// </summary>
public partial class MainWindow : Window
{
    private static readonly string Versao = ObterVersaoApp();
    private const int AlturaBarra = 52;
    // faixa livre nas laterais e na base para arrastar as bordas da janela:
    // a página fica recuada e a moldura do WindowsChrome alcança o mouse
    private const int BordaRedimensionar = 6;

    private static string ObterVersaoApp()
    {
        var assembly = typeof(MainWindow).Assembly;
        var info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
            return info.Split('+')[0];
        var v = assembly.GetName().Version;
        return v is null ? "1.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
    }

    private static bool _atalhosDaPaginaAvisados;
    private bool _usarFallbackAtalhosJs;

    private readonly Dictionary<string, Pagina> _paginas = new();
    private readonly Queue<string> _filaPre = new();
    private readonly SemaphoreSlim _travaAbas = new(1, 1);
    private readonly SemaphoreSlim _travaCriacao = new(1, 1);

    private CoreWebView2Environment? _ambiente;
    private Pagina? _atual;
    private string _abaAtual = Abas.CaminhoInscricoes;
    private bool _pronto;
    private bool _claro;
    private bool _cinema;
    private bool _telaCheia;
    private bool _sobreposicaoVisivel = true;
    private bool _fechando;
    private bool _comecouPre;
    private Pagina? _carregandoPre;
    private DispatcherTimer? _relogioPre;
#if DEBUG
    private DispatcherTimer? _relogioDepurar;
    private bool _depurando;
    private string? _pastaDepurar;
#endif
    private string _ultimoAviso = "";
    private string _css = "";
    private string _jsTela = "";
    private string _agente = "";
    private ImageSource? _iconeBrisaOriginal;
    private (WindowState Estado, Rect Area)? _antesTelaCheia;
    private HwndSource? _origemDaJanela;

    public MainWindow()
    {
        InitializeComponent();
        _iconeBrisaOriginal = Icon;
        _claro = Preferencias.Atual.TemaClaro;
        AtualizarIconeAplicativo();

        RolagemAbas.PreviewMouseWheel += RolagemAbas_PreviewMouseWheel;
        SourceInitialized += (_, _) =>
        {
            AplicarTemaNaJanela();
            InstalarGanchoDaJanela();
        };
    }

    // ---------------------------------------------------------------- início

    private async void AoCarregar(object sender, RoutedEventArgs e)
    {
        if (_pronto) return;

        RestaurarJanela();
        AtualizarTextosDaBarra();
        AplicarTemaNaJanela();
        MontarAbas();
        MostrarSobreposicao(Textos.T("Abrindo o Brisa…"), "", erro: false);
        CarregarRecursos();

        if (!await PrepararAmbienteAsync())
        {
            Close();
            return;
        }

        _pronto = true;
        Pagina inicial;
        try
        {
            inicial = await CriarPaginaAsync(Abas.CaminhoInscricoes);
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao criar a primeira página.", ex);
            MostrarSobreposicao(Textos.T("Não foi possível carregar. Verifique sua conexão."), ex.Message, erro: true);
            return;
        }

        _atual = inicial;
        _abaAtual = Abas.CaminhoInscricoes;
        AplicarAparencia(inicial);
        await AtualizarIdiomaDoYouTubeAsync(inicial.Nucleo?.CookieManager);
        MostrarSobreposicao(Textos.T("Carregando o YouTube…"), "youtube.com", erro: false);
        NavegarPagina(inicial);
        MostrarPagina(inicial);
        MarcarSecao();
        AtualizarSetas();

        IniciarVigilanciaDaConta();

        LigarDepuracao();
    }

    private void CarregarRecursos()
    {
        var pasta = Path.Combine(AppContext.BaseDirectory, "Recursos");
        _css = LerArquivo(Path.Combine(pasta, "estilo.css"));
        _jsTela = LerArquivo(Path.Combine(pasta, "tela.js"));
    }

    private static string LerArquivo(string caminho)
    {
        try
        {
            return File.Exists(caminho) ? File.ReadAllText(caminho, Encoding.UTF8) : "";
        }
        catch (Exception ex)
        {
            Registro.Escrever($"Falha ao ler {caminho}.", ex);
            return "";
        }
    }

    private async Task<bool> PrepararAmbienteAsync()
    {
        try
        {
            if (File.Exists(MarcadorLimpezaWebView))
            {
                // uma saída de conta anterior gravou o marcador: o perfil é apagado
                // por inteiro antes de o WebView2 abrir. O marcador só fica até a
                // pessoa entrar de novo (ou até o perfil anônimo ser apagado ao fechar).
                Preferencias.Atual.ContaAtiva = false;
                Preferencias.Atual.Salvar();
                if (await ApagarPastaWebViewAsync(20, 100))
                {
                    LimparArquivosLegadosDaConta();
                    Registro.Apagar();
                }
                else
                {
                    // o marcador fica para tentar de novo na próxima abertura
                    Registro.Escrever("Falha ao apagar o perfil WebView2 completo.");
                }
            }

            await CriarAmbienteWebViewAsync();
            return true;
        }
        catch (Exception ex)
        {
            Registro.Escrever("WebView2 indisponível.", ex);
            var resposta = MessageBox.Show(
                Textos.T("O Microsoft Edge WebView2 Runtime é necessário para o Brisa abrir o YouTube.") +
                "\n\n" + Textos.T("Instalar o WebView2") + "?",
                Textos.T("Não foi possível iniciar o Brisa"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (resposta == MessageBoxResult.Yes)
                NavegadorExterno.Abrir("https://go.microsoft.com/fwlink/p/?LinkId=2124703");
            return false;
        }
    }

    /// <summary>Cria o ambiente do WebView2 na pasta do perfil (vazia ou já existente).</summary>
    private async Task CriarAmbienteWebViewAsync()
    {
        Directory.CreateDirectory(Preferencias.PastaWebView);
        var opcoes = new CoreWebView2EnvironmentOptions();
        _ambiente = await CoreWebView2Environment.CreateAsync(null, Preferencias.PastaWebView, opcoes);

        var versao = CoreWebView2Environment.GetAvailableBrowserVersionString();
        var principal = versao.Split('.')[0];
        // Um agente de Chrome comum: o Google recusa login em navegador que ele
        // não reconhece, e o WebView2 manda "Edg/..." por padrão.
        _agente = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 " +
                  "(KHTML, like Gecko) Chrome/" + principal + ".0.0.0 Safari/537.36";
    }

    // ---------------------------------------------------------------- páginas

    private async Task<Pagina> CriarPaginaAsync(string caminho)
    {
        if (_paginas.TryGetValue(caminho, out var existente))
            return existente;

        if (_ambiente is null)
            throw new InvalidOperationException("O WebView2 ainda não está pronto.");

        await _travaCriacao.WaitAsync();
        try
        {
            if (_limpandoDadosUsuario && !_recriandoPaginas)
                throw new InvalidOperationException("O perfil da conta está sendo limpo.");

            if (_paginas.TryGetValue(caminho, out existente))
                return existente;

            var vista = new WebView2
            {
                Visibility = Visibility.Collapsed,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                // sem isso o WebView2 cobre a borda da janela e engole o arrasto de redimensionar
                Margin = MargemDaBorda(),
            };
            var pagina = new Pagina(caminho, vista);
            _paginas[caminho] = pagina;
            AreaPaginas.Children.Add(vista);

            try
            {
                await vista.EnsureCoreWebView2Async(_ambiente);
            }
            catch
            {
                _paginas.Remove(caminho);
                AreaPaginas.Children.Remove(vista);
                vista.Dispose();
                throw;
            }

            pagina.Nucleo = vista.CoreWebView2;
            ConfigurarNucleo(pagina);
            await ReinstalarScriptsAsync(pagina);
            AplicarZoom(pagina);
            AplicarAparencia(pagina);
            return pagina;
        }
        finally
        {
            _travaCriacao.Release();
        }
    }

    private void ConfigurarNucleo(Pagina pagina)
    {
        var nucleo = pagina.Nucleo;
        if (nucleo is null) return;

        try
        {
            var cfg = nucleo.Settings;
            // os atalhos do app chegam pelo AcceleratorKeyPressed, não pelo Edge
            cfg.AreBrowserAcceleratorKeysEnabled = false;
            cfg.AreDevToolsEnabled = true;
            cfg.AreDefaultContextMenusEnabled = true;
            cfg.AreDefaultScriptDialogsEnabled = true;
            cfg.IsStatusBarEnabled = false;
            cfg.IsZoomControlEnabled = false;
            cfg.IsBuiltInErrorPageEnabled = true;
            cfg.IsSwipeNavigationEnabled = true;
            cfg.IsPasswordAutosaveEnabled = false;
            cfg.IsGeneralAutofillEnabled = false;
            if (!string.IsNullOrWhiteSpace(_agente))
                cfg.UserAgent = _agente;
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao ajustar o WebView2.", ex);
        }

        nucleo.NavigationStarting += (_, args) => AoIniciarNavegacao(pagina, args);
        nucleo.NavigationCompleted += (_, args) => AoCompletarNavegacao(pagina, args);
        nucleo.SourceChanged += (_, _) => AoMudarEndereco(pagina);
        nucleo.HistoryChanged += (_, _) => { if (pagina == _atual) AtualizarSetas(); };
        nucleo.NewWindowRequested += (_, args) => AoPedirJanelaNova(pagina, args);
        nucleo.WebMessageReceived += (_, args) => AoReceberMensagem(pagina, args);
        nucleo.ProcessFailed += (_, args) => AoFalharProcesso(pagina, args);
        nucleo.ContainsFullScreenElementChanged += (_, _) => AoTelaCheiaDoPlayer(pagina);
        nucleo.DocumentTitleChanged += (_, _) => { };

        try
        {
            var controlador = ObterControlador(pagina.Vista);
            if (controlador is not null)
            {
                controlador.AcceleratorKeyPressed += AoTeclarNoNucleo;
                if (!_atalhosDaPaginaAvisados)
                {
                    _atalhosDaPaginaAvisados = true;
                    Registro.Escrever("Atalhos de teclado da página ligados.");
                }
            }
            else
            {
                _usarFallbackAtalhosJs = true;
                if (!_atalhosDaPaginaAvisados)
                {
                    _atalhosDaPaginaAvisados = true;
                    Registro.Escrever("Controlador do WebView2 não exposto: usando fallback de atalhos via JavaScript.");
                }
            }
        }
        catch (Exception ex)
        {
            _usarFallbackAtalhosJs = true;
            Registro.Escrever("Falha ao ligar os atalhos de teclado; usando fallback via JavaScript.", ex);
        }
    }

    /// <summary>
    /// O controle WPF do WebView2 não expõe o CoreWebView2Controller como API pública,
    /// mas é ele quem entrega os atalhos antes do Chromium. Se o membro interno mudar
    /// em uma versão futura do pacote, o fallback via JavaScript no tela.js assume.
    /// </summary>
    private static CoreWebView2Controller? ObterControlador(WebView2 vista)
    {
        try
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
            var tipo = typeof(WebView2);

            object? baseWebView =
                tipo.GetField("m_webview2Base", flags)?.GetValue(vista) ??
                tipo.GetProperty("webview2Base", flags)?.GetValue(vista) ??
                tipo.GetProperty("Microsoft.Web.WebView2.Wpf.IWebView2Private.webview2Base", flags)?.GetValue(vista);

            if (baseWebView is not null)
            {
                var prop = baseWebView.GetType().GetProperty("CoreWebView2Controller", flags);
                if (prop?.GetValue(baseWebView) is CoreWebView2Controller ctrl)
                    return ctrl;

                foreach (var p in baseWebView.GetType().GetProperties(flags))
                {
                    if (typeof(CoreWebView2Controller).IsAssignableFrom(p.PropertyType) &&
                        p.GetIndexParameters().Length == 0 &&
                        p.GetValue(baseWebView) is CoreWebView2Controller encontrado)
                        return encontrado;
                }
            }
        }
        catch
        {
            // o fallback via JavaScript assume os atalhos
        }

        return null;
    }

    private async Task ReinstalarScriptsAsync(Pagina pagina)
    {
        var nucleo = pagina.Nucleo;
        if (nucleo is null) return;

        try
        {
            if (!string.IsNullOrEmpty(pagina.ScriptYoutubeId))
                nucleo.RemoveScriptToExecuteOnDocumentCreated(pagina.ScriptYoutubeId);
            if (!string.IsNullOrEmpty(pagina.ScriptMusicaId))
                nucleo.RemoveScriptToExecuteOnDocumentCreated(pagina.ScriptMusicaId);
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao remover os scripts antigos.", ex);
        }

        try
        {
            pagina.ScriptYoutubeId = await nucleo.AddScriptToExecuteOnDocumentCreatedAsync(MontarScriptYouTube());
            pagina.ScriptMusicaId = await nucleo.AddScriptToExecuteOnDocumentCreatedAsync(MontarScriptMusica());
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao instalar os scripts da página.", ex);
        }
    }

    private async Task ReinstalarScriptsAsync()
    {
        foreach (var pagina in _paginas.Values.ToList())
            await ReinstalarScriptsAsync(pagina);
    }

    private string MontarScriptYouTube()
    {
        var textos = JsonSerializer.Serialize(Textos.TextosDaPagina());
        var css = JsonSerializer.Serialize(_css);
        var acento = JsonSerializer.Serialize(Tema.AcentoRgb);
        var claro = _claro ? "true" : "false";
        var semRec = Preferencias.Atual.SemRecomendacoes || Preferencias.Atual.SemASeguir
            ? "true" : "false";
        var atalhosJs = _usarFallbackAtalhosJs ? "true" : "false";

        return "(function(){\n" +
               "try {\n" +
               "  if (!/(^|\\.)youtube\\.com$/.test(location.hostname) || location.hostname === 'music.youtube.com') return;\n" +
               "  const TELA_CLARO = " + claro + ";\n" +
               "  const TELA_SEM_REC = " + semRec + ";\n" +
               "  const TELA_ATALHOS_JS = " + atalhosJs + ";\n" +
               "  const TELA_TEXTOS = " + textos + ";\n" +
               "  const TELA_ACENTO = " + acento + ";\n" +
               "  const TELA_CSS = " + css + ";\n" +
               _jsTela + "\n" +
               "} catch (e) { try { window.__erroTela = String((e && e.stack) || e); } catch (x) {} }\n" +
               "})();";
    }

    private static string MontarScriptMusica()
    {
        // No YouTube Music o estilo do Brisa não entra (quebraria a página): só some
        // a barra de rolagem, como no resto do app. A rolagem continua pelo mouse.
        return @"
(function(){
  if (location.hostname !== 'music.youtube.com') return;
  const s = document.createElement('style');
  s.textContent = 'html, body, * { scrollbar-width: none !important; } ::-webkit-scrollbar { display: none !important; width: 0 !important; height: 0 !important; }';
  (document.head || document.documentElement).appendChild(s);
})();";
    }

    private void NavegarPagina(Pagina pagina)
    {
        if (pagina.Nucleo is null) return;
        pagina.Carregando = true;
        pagina.Caiu = false;
        pagina.Nucleo.Navigate(Abas.Endereco(pagina.Caminho));
    }

    private void AplicarZoom(Pagina pagina)
    {
        try
        {
            pagina.Vista.ZoomFactor = Preferencias.Atual.Zoom;
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao aplicar o zoom.", ex);
        }
    }

    private void AplicarAparencia(Pagina pagina)
    {
        if (pagina.Nucleo is null) return;
        var escuro = pagina.EhMusica || !_claro;
        try
        {
            pagina.Nucleo.Profile.PreferredColorScheme =
                escuro ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light;
        }
        catch
        {
            // a versão do runtime pode não ter a propriedade; o CSS cobre o resto
        }

        try
        {
            pagina.Vista.DefaultBackgroundColor = pagina.EhMusica
                ? System.Drawing.Color.Black
                : Tema.FundoDaPagina;
        }
        catch
        {
            // melhor esforço
        }
    }

    // ---------------------------------------------------------------- navegação

    private void AoIniciarNavegacao(Pagina pagina, CoreWebView2NavigationStartingEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.Uri)) return;

        if (EhEnderecoDeLogout(e.Uri))
            AgendarLimpezaDeConta();

        var antes = pagina.Nucleo?.Source ?? "";
        if (!TratarEndereco(e.Uri, out var substituir))
            return;

        e.Cancel = true;
        if (substituir is null) return;

        // o Shorts vira vídeo normal, como no original
        var nucleo = pagina.Nucleo;
        if (nucleo is null) return;
        try
        {
            nucleo.Navigate(substituir);
        }
        catch (Exception ex)
        {
            Registro.Escrever($"Falha ao abrir {Registro.SanitizarUrl(substituir)}.", ex);
            if (!string.IsNullOrEmpty(antes)) nucleo.Navigate(antes);
        }
    }

    internal enum AcaoEndereco
    {
        Permitir,
        Substituir,
        AbrirExterno,
        Ignorar,
    }

    internal static AcaoEndereco ResolverEndereco(string endereco, out Uri? externo, out string? substituir)
    {
        externo = null;
        substituir = null;
        if (!Uri.TryCreate(endereco, UriKind.Absolute, out var u)) return AcaoEndereco.Permitir;

        var esquema = u.Scheme.ToLowerInvariant();
        if (esquema is "about" or "blob" or "data") return AcaoEndereco.Permitir;

        if (esquema == "mailto")
        {
            externo = u;
            return AcaoEndereco.AbrirExterno;
        }

        if (Abas.HostInterno(u.Host) && u.AbsolutePath == "/redirect")
        {
            var alvo = Consulta(u, "q");
            if (alvo is not null && Uri.TryCreate(alvo, UriKind.Absolute, out var fora))
            {
                externo = fora;
                return AcaoEndereco.AbrirExterno;
            }
            return AcaoEndereco.Ignorar;
        }

        if (Abas.HostInterno(u.Host) && u.AbsolutePath.StartsWith("/shorts/", StringComparison.Ordinal))
        {
            var id = u.AbsolutePath.Substring("/shorts/".Length).Split('/')[0];
            var valido = id.Length > 0 && id.All(c => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-' or '_');
            substituir = Abas.Site + (valido ? "/watch?v=" + id : Abas.CaminhoInscricoes);
            return AcaoEndereco.Substituir;
        }

        if (!Abas.HostInterno(u.Host) && (esquema == "http" || esquema == "https"))
        {
            externo = u;
            return AcaoEndereco.AbrirExterno;
        }

        return AcaoEndereco.Permitir;
    }

    private static bool TratarEndereco(string endereco, out string? substituir)
    {
        var acao = ResolverEndereco(endereco, out var externo, out substituir);
        switch (acao)
        {
            case AcaoEndereco.AbrirExterno:
                NavegadorExterno.Abrir(externo);
                return true;
            case AcaoEndereco.Ignorar:
            case AcaoEndereco.Substituir:
                return true;
            default:
                return false;
        }
    }

    private static string? Consulta(Uri uri, string nome)
    {
        try
        {
            var partes = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
            foreach (var parte in partes)
            {
                var i = parte.IndexOf('=');
                var chave = i >= 0 ? parte[..i] : parte;
                if (!string.Equals(Uri.UnescapeDataString(chave), nome, StringComparison.OrdinalIgnoreCase))
                    continue;
                return i >= 0 ? Uri.UnescapeDataString(parte[(i + 1)..]) : "";
            }
        }
        catch
        {
            // endereço malformado: deixa o WebView2 decidir
        }

        return null;
    }

    private void AoPedirJanelaNova(Pagina pagina, CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        if (string.IsNullOrWhiteSpace(e.Uri)) return;

        if (TratarEndereco(e.Uri, out var substituir))
        {
            if (substituir is not null)
            {
                try { pagina.Nucleo?.Navigate(substituir); }
                catch (Exception ex) { Registro.Escrever("Falha ao abrir janela interna.", ex); }
            }
            return;
        }

        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var u)) return;
        if (Abas.HostInterno(u.Host))
        {
            try { pagina.Nucleo?.Navigate(u.AbsoluteUri); }
            catch (Exception ex) { Registro.Escrever("Falha ao abrir janela interna.", ex); }
        }
        else
        {
            NavegadorExterno.Abrir(u);
        }
    }

    private void AoCompletarNavegacao(Pagina pagina, CoreWebView2NavigationCompletedEventArgs e)
    {
        pagina.Carregando = false;
        if (e.IsSuccess)
        {
            pagina.JaCarregou = true;
            pagina.Caiu = false;
            pagina.UltimaAtualizacao = DateTimeOffset.UtcNow;
            if (EhEnderecoDeLogout(pagina.Nucleo?.Source ?? pagina.Url))
                AgendarLimpezaDeConta();
            else
            {
                _ = VerificarSessaoAsync(pagina);
                // a foto do canto vem da página do YouTube que está à vista (ou da
                // primeira que terminar de carregar, quando ainda não há foto)
                if (PaginaDoYouTube(pagina) &&
                    (pagina == _atual || string.IsNullOrEmpty(_fotoContaUrl)))
                    AgendarAtualizacaoFotoConta(pagina);
            }

            if (pagina != _atual && !pagina.EhMusica)
                AgendarSuspensao(pagina);
        }

        if (pagina == _atual)
        {
            AvisarTeatroDaPagina(pagina);
            if (e.IsSuccess || pagina.JaCarregou)
                EsconderSobreposicao();
            else
                MostrarSobreposicao(
                    Textos.T("Não foi possível carregar. Verifique sua conexão."),
                    pagina.Url,
                    erro: true);

            AtualizarSetas();
            MarcarSecao();
            AvisarColunas(forcar: true, pagina);
        }

        if (ReferenceEquals(pagina, _carregandoPre))
        {
            _carregandoPre = null;
            PararRelogioPre();
            _ = ProximaPreAsync();
        }

        if (!_comecouPre && pagina == _paginas.GetValueOrDefault(Abas.CaminhoInscricoes))
        {
            _comecouPre = true;
            _ = IniciarPreCarregamentoAsync();
        }
    }

    private void AoMudarEndereco(Pagina pagina)
    {
        if (CaminhoDoNucleo(pagina) != "/watch")
        {
            pagina.Teatro = false;
            if (pagina == _atual) AtualizarFundoDasPaginas();
        }

        if (pagina != _atual) return;
        AtualizarSetas();
        MarcarSecao();

        if (_cinema && CaminhoDoNucleo(pagina) != "/watch")
            SairCinema();
    }

    internal static bool MensagemPermitida(string? origem, string? acao, bool fallbackAtalhosJs)
    {
        if (string.IsNullOrWhiteSpace(acao)) return false;
        if (!Abas.EhYoutube(origem) || Abas.EhMusica(origem ?? "")) return false;
        if (acao == "atalho") return fallbackAtalhosJs;
        return acao is "teatro" or "sairCinema" or "telaCheia" or "controles";
    }

    private void AoReceberMensagem(Pagina pagina, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return;
            if (!doc.RootElement.TryGetProperty("acao", out var acaoProp)) return;

            var acao = acaoProp.GetString();
            if (!MensagemPermitida(e.Source, acao, _usarFallbackAtalhosJs)) return;

            // o estado do teatro vale para a aba mesmo em segundo plano
            if (acao == "teatro")
            {
                pagina.Teatro = doc.RootElement.TryGetProperty("ver", out var teatro) &&
                                teatro.ValueKind == JsonValueKind.True;
                if (pagina == _atual) AtualizarFundoDasPaginas();
                return;
            }

            if (pagina != _atual) return;

            switch (acao)
            {
                case "sairCinema":
                    if (_cinema) SairCinema();
                    break;
                case "telaCheia":
                    AlternarTelaCheia();
                    break;
                case "controles":
                    if (_cinema)
                    {
                        var ver = !doc.RootElement.TryGetProperty("ver", out var v) ||
                                  v.ValueKind != JsonValueKind.False;
                        MostrarBotoesCinema(ver);
                    }
                    break;
                case "atalho":
                    TratarAtalhoDaPagina(doc.RootElement);
                    break;
            }
        }
        catch (Exception ex)
        {
            Registro.Escrever("Mensagem da página inválida.", ex);
        }
    }

    private void AoFalharProcesso(Pagina pagina, CoreWebView2ProcessFailedEventArgs e)
    {
        Registro.Escrever($"Processo da página falhou: {e.ProcessFailedKind} ({pagina.Caminho}).");
        if (pagina == _atual)
        {
            try
            {
                pagina.Nucleo?.Reload();
                MostrarSobreposicao(Textos.T("Carregando o YouTube…"), pagina.Url, erro: false);
            }
            catch
            {
                // se nem o reload funcionar, o usuário recarrega no botão
            }
        }
        else
        {
            pagina.Caiu = true;
        }
    }

    private void AoTelaCheiaDoPlayer(Pagina pagina)
    {
        if (pagina != _atual) return;
        if (pagina.Nucleo?.ContainsFullScreenElement == true)
            EntrarTelaCheia();
        else if (_telaCheia)
            SairTelaCheia();
    }

    private static string CaminhoDoNucleo(Pagina pagina)
    {
        try
        {
            var fonte = pagina.Nucleo?.Source;
            if (string.IsNullOrWhiteSpace(fonte)) return "";
            return Abas.CaminhoDaUrl(fonte).Split('?')[0];
        }
        catch
        {
            return "";
        }
    }

    // ---------------------------------------------------------------- sobreposição

    private void MostrarSobreposicao(string titulo, string detalhe, bool erro)
    {
        _sobreposicaoVisivel = true;
        Sobreposicao.Visibility = Visibility.Visible;
        TextoCarregando.Text = titulo;
        DetalheCarregando.Text = detalhe;
        Progresso.Visibility = erro ? Visibility.Collapsed : Visibility.Visible;
        BotaoTentar.Visibility = erro ? Visibility.Visible : Visibility.Collapsed;
        AtualizarVisibilidadeDasPaginas();
    }

    private void EsconderSobreposicao()
    {
        _sobreposicaoVisivel = false;
        Sobreposicao.Visibility = Visibility.Collapsed;
        AtualizarVisibilidadeDasPaginas();
    }

    private void AtualizarVisibilidadeDasPaginas()
    {
        foreach (var pagina in _paginas.Values)
        {
            var mostrar = pagina == _atual && !_sobreposicaoVisivel;
            pagina.Vista.Visibility = mostrar ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void MostrarPagina(Pagina pagina)
    {
        _atual = pagina;
        EsconderSobreposicao();

        AtualizarVisibilidadeDasPaginas();
        AtualizarFundoDasPaginas();
        AvisarTeatroDaPagina(pagina);
        try { pagina.Vista.Focus(); } catch { }
    }

    /// <summary>
    /// A página fica recuada 6 px das laterais e da base para o arrasto de redimensionar
    /// chegar ao WindowChrome. Essa faixa usa a cor do fundo da página (branco, quase preto
    /// ou preto no teatro), então some ao lado do conteúdo. Maximizada ou em tela cheia não
    /// há borda para arrastar, então a página ocupa tudo.
    /// </summary>
    private Thickness MargemDaBorda() =>
        _telaCheia || _janelaCheia || WindowState == WindowState.Maximized
            ? new Thickness(0)
            : new Thickness(BordaRedimensionar, 0, BordaRedimensionar, BordaRedimensionar);

    private void AtualizarBordaDasPaginas()
    {
        var margem = MargemDaBorda();
        foreach (var pagina in _paginas.Values)
            pagina.Vista.Margin = margem;
    }

    private void AtualizarFundoDasPaginas()
    {
        var escuro = _atual?.EhMusica == true || Tema.Escuro;
        var cor = _telaCheia || _cinema || _atual?.Teatro == true
            ? Colors.Black
            : escuro
                ? Color.FromRgb(0x0F, 0x0F, 0x0F)
                : Colors.White;

        var pincel = new SolidColorBrush(cor);
        pincel.Freeze();
        AreaPaginas.Background = pincel;
    }

    private void AvisarTeatroDaPagina(Pagina pagina)
    {
        // o tela.js responde com o estado atual e só avisa o app quando ele muda
        _ = pagina.Nucleo?.ExecuteScriptAsync(
            "window.telaAvisarTeatro && window.telaAvisarTeatro()");
    }

    private void AtualizarIconeAplicativo()
    {
        Icon = Preferencias.Atual.IconeYoutube
            ? Icones.CriarYoutube()
            : _iconeBrisaOriginal;
    }

    // ---------------------------------------------------------------- colunas

    private void AvisarColunas(bool forcar = false, Pagina? so = null)
    {
        if (!_pronto) return;

        var largura = (so ?? _atual)?.Vista.ActualWidth ?? AreaPaginas.ActualWidth;
        if (largura <= 0) largura = ActualWidth;
        var zoom = Math.Max(0.3, Preferencias.Atual.Zoom);
        var larguraDaPagina = largura / zoom;
        // cartão de pelo menos 300 px, 28 px de vão e 40 px de margem de cada lado
        // (os mesmos números do estilo.css): numa janela de 1440 px cabem 4 colunas
        // e 3 linhas à vista, como no original do macOS em tela grande.
        var colunas = Math.Min(6, Math.Max(1, (int)((larguraDaPagina - 80 + 28) / (300 + 28))));
        var aviso = "0/" + colunas;
        if (!forcar && aviso == _ultimoAviso) return;
        if (so is null) _ultimoAviso = aviso;

        var js = "(function(){var s=document.getElementById('tela-topo');" +
                 "if(!s){s=document.createElement('style');s.id='tela-topo';" +
                 "(document.head||document.documentElement).appendChild(s);}" +
                 "s.textContent=':root{--tela-topo:0px !important;--tela-colunas:" + colunas + " !important}';})()";

        if (so is not null)
        {
            _ = so.Nucleo?.ExecuteScriptAsync(js);
            return;
        }

        foreach (var pagina in _paginas.Values)
            if (pagina.Nucleo is not null)
                _ = pagina.Nucleo.ExecuteScriptAsync(js);
    }

    private void AreaPaginas_SizeChanged(object sender, SizeChangedEventArgs e) => AvisarColunas();

    private void AoTamanhoMudar(object sender, SizeChangedEventArgs e)
    {
        AjustarBarra(e.NewSize.Width);
        AvisarColunas();
    }

    // ---------------------------------------------------------------- janela

    private void InstalarGanchoDaJanela()
    {
        if (_origemDaJanela is not null) return;
        _origemDaJanela = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        _origemDaJanela?.AddHook(GanchoDaJanela);
    }

    private IntPtr GanchoDaJanela(IntPtr hwnd, int mensagem, IntPtr wParam, IntPtr lParam, ref bool tratado)
    {
        if (mensagem == Interop.WM_GETMINMAXINFO)
            Interop.AjustarMaximizado(hwnd, lParam);
        return IntPtr.Zero;
    }

    private void RestaurarJanela()
    {
        var p = Preferencias.Atual;
        MinWidth = 880;
        MinHeight = 560;

        if (p.JanelaDefinida &&
            p.JanelaLargura >= MinWidth && p.JanelaAltura >= MinHeight &&
            VisivelNaTela(p.JanelaEsquerda, p.JanelaTopo, p.JanelaLargura, p.JanelaAltura))
        {
            Left = p.JanelaEsquerda;
            Top = p.JanelaTopo;
            Width = p.JanelaLargura;
            Height = p.JanelaAltura;
        }
        else
        {
            Width = 1440;
            Height = 900;
            Left = SystemParameters.PrimaryScreenWidth / 2 - Width / 2;
            Top = SystemParameters.PrimaryScreenHeight / 2 - Height / 2;
        }

        if (p.JanelaMaximizada)
            WindowState = WindowState.Maximized;

        AtualizarIconeMaximizar();
    }

    private static bool VisivelNaTela(double esquerda, double topo, double largura, double altura)
    {
        if (double.IsNaN(esquerda) || double.IsNaN(topo) || double.IsNaN(largura) || double.IsNaN(altura))
            return false;

        var janela = new Rect(esquerda, topo, largura, altura);
        var tela = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);

        var intersecao = Rect.Intersect(janela, tela);
        return !intersecao.IsEmpty && intersecao.Width > 120 && intersecao.Height > 80;
    }

    private void SalvarJanela()
    {
        var p = Preferencias.Atual;
        var area = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;

        if (!double.IsNaN(area.Width) && area.Width >= 200 && area.Height >= 200)
        {
            p.JanelaDefinida = true;
            p.JanelaEsquerda = area.Left;
            p.JanelaTopo = area.Top;
            p.JanelaLargura = area.Width;
            p.JanelaAltura = area.Height;
            p.JanelaMaximizada = WindowState == WindowState.Maximized ||
                                 (_telaCheia && _antesTelaCheia?.Estado == WindowState.Maximized);
        }

        p.Salvar();
    }

    private void AoFechar(object sender, CancelEventArgs e)
    {
        if (_fechando) return;

        if (_telaCheia)
            SairTelaCheia();
        if (_janelaCheia)
            SairJanelaCheia();

        // se uma saída de conta está em andamento, garante que o perfil seja
        // apagado mesmo que a janela feche antes de a limpeza terminar
        MarcarLimpezaParaOFechamento();

        SalvarJanela();
        PararRelogioPre();
        PararVigilanciaDaConta();
#if DEBUG
        _relogioDepurar?.Stop();
#endif
        _fechando = true;

        foreach (var pagina in _paginas.Values.ToList())
        {
            try { AreaPaginas.Children.Remove(pagina.Vista); } catch { }
            try { pagina.Nucleo = null; pagina.Dispose(); } catch { }
        }
        _paginas.Clear();
        _ambiente = null;
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        TentarApagarPerfilPendente();
    }

    private void AoMudarEstado(object sender, EventArgs e)
    {
        AtualizarIconeMaximizar();
        AtualizarBordaDasPaginas();
        Dispatcher.BeginInvoke(new Action(() =>
        {
            AplicarTemaNaJanela();
            AvisarColunas(forcar: true);
        }), DispatcherPriority.Background);
    }

    private void AtualizarIconeMaximizar()
    {
        var cheio = WindowState == WindowState.Maximized;
        var glifo = cheio ? "\uE923" : "\uE922";
        if (IconeMaximizar is not null) IconeMaximizar.Text = glifo;
        if (IconeMaximizarCinema is not null) IconeMaximizarCinema.Text = glifo;
    }

    private void Minimizar_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximizar_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void Fechar_Click(object sender, RoutedEventArgs e) => Close();

    private void TentarNovamente_Click(object sender, RoutedEventArgs e)
    {
        if (_atual?.Nucleo is null) return;
        MostrarSobreposicao(
            Textos.T(_atual.EhMusica ? "Carregando o YouTube Music…" : "Carregando o YouTube…"),
            _atual.Url,
            erro: false);
        _atual.Caiu = false;
        try { _atual.Nucleo.Reload(); }
        catch (Exception ex) { Registro.Escrever("Falha ao tentar de novo.", ex); }
    }

    private void RolagemAbas_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        RolagemAbas.ScrollToHorizontalOffset(RolagemAbas.HorizontalOffset - e.Delta);
        e.Handled = true;
    }

    private void AbasFundo_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (DentroDeControle(e.OriginalSource as DependencyObject)) return;

        if (e.ClickCount == 2)
        {
            Maximizar_Click(sender, e);
            return;
        }

        try { DragMove(); } catch { }
    }

    private static bool DentroDeControle(DependencyObject? origem)
    {
        while (origem is not null)
        {
            if (origem is ButtonBase or TextBoxBase or ScrollBar) return true;
            origem = origem is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(origem)
                : LogicalTreeHelper.GetParent(origem);
        }
        return false;
    }

    private void CaixaBusca_MouseDown(object sender, MouseButtonEventArgs e)
    {
        CampoBusca.Focus();
        CampoBusca.SelectAll();
        e.Handled = true;
    }

    private void CampoBusca_TextChanged(object sender, TextChangedEventArgs e)
    {
        DicaBusca.Visibility = string.IsNullOrEmpty(CampoBusca.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void CampoBusca_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Buscar();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CampoBusca.Text = "";
            _atual?.Vista.Focus();
            e.Handled = true;
        }
    }
}
