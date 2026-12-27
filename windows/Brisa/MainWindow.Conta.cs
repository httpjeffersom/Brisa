using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Brisa.Modelos;
using Brisa.Servicos;
using Microsoft.Web.WebView2.Core;

namespace Brisa;

/// <summary>
/// Conta do YouTube: menu de entrar/trocar/notificações/configurações/sair, foto do
/// perfil (só em memória) e limpeza completa ao sair — cookies, cache, armazenamento,
/// foto, registro, preferências antigas e a pasta inteira do WebView2, que é apagada
/// e recriada vazia antes de o app continuar aberto.
/// </summary>
public partial class MainWindow
{
    // cookies que só existem com uma conta Google/YouTube conectada (os anônimos,
    // como PREF, VISITOR_INFO1_LIVE, NID e CONSENT, ficam de fora)
    private static readonly HashSet<string> CookiesDeConta = new(StringComparer.Ordinal)
    {
        "SID", "HSID", "SSID", "APISID", "SAPISID", "SIDCC", "LSID", "OSID",
        "__Secure-1PSID", "__Secure-3PSID",
        "__Secure-1PAPISID", "__Secure-3PAPISID",
        "__Secure-1PSIDCC", "__Secure-3PSIDCC",
        "__Secure-1PSIDTS", "__Secure-3PSIDTS",
        "__Host-1PLSID", "__Host-3PLSID", "__Host-GAPS",
        "LOGIN_INFO", "ACCOUNT_CHOOSER", "SMSV",
    };

    private static readonly string[] EnderecosDeCookies =
    {
        "https://www.youtube.com", "https://music.youtube.com",
        "https://accounts.google.com", "https://www.google.com",
        "https://www.google.com.br",
    };

    private const string ScriptEstadoDaConta =
        "(function(){" +
        "try{if(window.ytcfg&&typeof window.ytcfg.get==='function'){" +
        "var li=window.ytcfg.get('LOGGED_IN');" +
        "if(li===true)return 'in';if(li===false)return 'out';}}catch(e){}" +
        "try{var a=document.querySelector('#avatar-btn img,ytd-topbar-menu-button-renderer #avatar-btn img,ytmusic-nav-bar #avatar-btn img,ytmusic-nav-bar .avatar img');" +
        "if(a&&(a.src||a.getAttribute('src')))return 'in';" +
        "var l=document.querySelector('ytd-masthead a[href*=\"ServiceLogin\"],ytd-masthead a[href*=\"/signin\"],#buttons a[href*=\"ServiceLogin\"],ytmusic-nav-bar a[href*=\"ServiceLogin\"],ytmusic-nav-bar a[href*=\"/signin\"]');" +
        "if(l)return 'out';}catch(e){}return '';})()";

    private const string ScriptFotoConta =
        "(function(){try{" +
        "var r=document.querySelector('ytd-topbar-menu-button-renderer');" +
        "var t=r&&r.data&&r.data.avatar&&r.data.avatar.thumbnails;" +
        "if(t&&t.length)return t[t.length-1].url;" +
        "var i=document.querySelector('#avatar-btn img,ytmusic-nav-bar #avatar-btn img,ytmusic-nav-bar .avatar img');" +
        "if(i&&i.src)return i.src;" +
        "var l=document.querySelector('ytd-masthead a[href*=\"ServiceLogin\"],ytd-masthead a[href*=\"/signin\"],#buttons a[href*=\"ServiceLogin\"],ytmusic-nav-bar a[href*=\"ServiceLogin\"],ytmusic-nav-bar a[href*=\"/signin\"]');" +
        "if(l)return 'SAIU';}catch(e){}return '';})()";

    // A foto é baixada só para a memória do app: nada de foto/URL em preferências,
    // arquivo temporário, cookies ou redirecionamentos para fora dos hosts validados.
    private static readonly HttpClient HttpFoto = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
    })
    {
        Timeout = TimeSpan.FromSeconds(15),
    };

    private bool _limpandoDadosUsuario;
    private bool _verificandoSessao;
    private bool _limpezaAgendada;
    private bool _saidaPendente;
    private bool _saindoDaConta;
    private bool _recriandoPaginas;
    private bool _contaLogada;
    private int _geracaoConta;
    private string _fotoContaUrl = "";
    private DispatcherTimer? _relogioSessao;

    /// <summary>
    /// Marcador de que houve uma saída de conta e o perfil WebView2 precisa ser
    /// apagado. Ele só some quando a pessoa entra de novo (daí o perfil novo é
    /// preservado) ou quando o perfil anônimo é apagado ao fechar o app.
    /// </summary>
    private static string MarcadorLimpezaWebView =>
        Path.Combine(Preferencias.PastaDados, "limpar-webview.txt");

    // ---------------------------------------------------------------- sessão

    private void IniciarVigilanciaDaConta()
    {
        _relogioSessao = new DispatcherTimer { Interval = TimeSpan.FromSeconds(45) };
        _relogioSessao.Tick += (_, _) => _ = VerificarSessaoPeriodicaAsync();
        _relogioSessao.Start();
    }

    private void PararVigilanciaDaConta()
    {
        _relogioSessao?.Stop();
        _relogioSessao = null;
    }

    private async Task VerificarSessaoPeriodicaAsync()
    {
        if (_fechando || _limpandoDadosUsuario || _verificandoSessao || _limpezaAgendada || _saindoDaConta)
            return;

        var pagina = _atual is not null && !_atual.Carregando && !_atual.Caiu &&
                     _atual.Nucleo?.IsSuspended != true &&
                     PaginaDoYouTube(_atual)
            ? _atual
            : _paginas.Values.FirstOrDefault(p =>
                !p.Carregando && !p.Caiu && p.Nucleo?.IsSuspended != true && PaginaDoYouTube(p));
        if (pagina?.Nucleo is null) return;

        await VerificarSessaoAsync(pagina);
    }

    private async Task VerificarSessaoAsync(Pagina pagina)
    {
        if (_fechando || _limpandoDadosUsuario || _verificandoSessao || _limpezaAgendada || _saindoDaConta)
            return;
        if (pagina.Nucleo is null || !PaginaDoYouTube(pagina)) return;
        if (pagina.Carregando || pagina.Caiu) return;

        _verificandoSessao = true;
        try
        {
            string? estado = null;
            for (var tentativa = 0; tentativa < 2; tentativa++)
            {
                if (_fechando || _limpandoDadosUsuario || pagina.Nucleo is null) return;
                try
                {
                    var resposta = await pagina.Nucleo.ExecuteScriptAsync(ScriptEstadoDaConta);
                    estado = JsonSerializer.Deserialize<string?>(resposta);
                }
                catch
                {
                    estado = null;
                }

                if (estado is "in" or "out") break;
                if (tentativa == 0)
                {
                    // o ytcfg pode demorar um instante depois do carregamento
                    await Task.Delay(1200);
                    if (_fechando || _limpandoDadosUsuario || pagina.Carregando ||
                        pagina.Caiu || !PaginaDoYouTube(pagina))
                        return;
                }
            }

            if (estado == "in")
            {
                await MarcarContaAtivaAsync();
                AgendarAtualizacaoFotoConta(pagina);
                return;
            }

            if (estado != "out") return;
            if (_fechando || _limpandoDadosUsuario || _limpezaAgendada || _saindoDaConta) return;
            if (ExistePaginaDeLoginGoogle()) return;
            if (File.Exists(MarcadorLimpezaWebView)) return;

            var temVestigios = Preferencias.Atual.ContaAtiva ||
                               await HaCookiesDeContaAsync(pagina);
            if (!temVestigios)
            {
                _contaLogada = false;
                LimparFotoConta();
                return;
            }
            if (_fechando || _limpandoDadosUsuario || _limpezaAgendada || _saindoDaConta) return;
            if (File.Exists(MarcadorLimpezaWebView)) return;

            await LimparDadosDaContaAsync(pagina);
        }
        finally
        {
            _verificandoSessao = false;
        }
    }

    private Task MarcarContaAtivaAsync()
    {
        _contaLogada = true;
        var mudou = false;
        if (!Preferencias.Atual.ContaAtiva)
        {
            Preferencias.Atual.ContaAtiva = true;
            Preferencias.Atual.Salvar();
            mudou = true;
        }

        // se a pessoa entrou de novo depois de uma limpeza, o perfil novo não
        // pode ser apagado na próxima abertura
        if (File.Exists(MarcadorLimpezaWebView))
        {
            TryDelete(MarcadorLimpezaWebView);
            mudou = true;
        }

        if (mudou) Registro.Escrever("Conta ativa detectada.");
        return Task.CompletedTask;
    }

    private static bool PaginaDoYouTube(Pagina pagina)
    {
        if (!Uri.TryCreate(pagina.Url, UriKind.Absolute, out var uri)) return false;
        return Abas.EhYoutube(uri.Host);
    }

    private bool ExistePaginaDeLoginGoogle()
    {
        foreach (var pagina in _paginas.Values)
        {
            if (!Uri.TryCreate(pagina.Url, UriKind.Absolute, out var uri)) continue;
            var host = uri.Host.ToLowerInvariant();
            var caminho = uri.AbsolutePath.ToLowerInvariant();

            if (host.StartsWith("accounts.google.", StringComparison.Ordinal))
            {
                if (!caminho.Contains("logout") && !caminho.Contains("signout"))
                    return true;
                continue;
            }

            if (DominioDeConta(host) &&
                (caminho.Contains("servicelogin") || caminho.Contains("signin") ||
                 caminho.Contains("/oauth") || caminho.Contains("accountchooser")))
                return true;
        }

        return false;
    }

    internal static bool DominioDeConta(string dominio)
    {
        var d = dominio.TrimStart('.').ToLowerInvariant();
        if (d == "youtube.com" || d.EndsWith(".youtube.com", StringComparison.Ordinal))
            return true;
        if (d.StartsWith("google.", StringComparison.Ordinal)) return true;
        if (d.Contains(".google.", StringComparison.Ordinal)) return true;
        return d == "google.com" || d.EndsWith(".google.com", StringComparison.Ordinal);
    }

    private async Task<bool> HaCookiesDeContaAsync(Pagina pagina)
    {
        var nucleo = pagina.Nucleo;
        if (nucleo is null) return false;

        try
        {
            var json = await nucleo.CallDevToolsProtocolMethodAsync("Network.getAllCookies", "{}");
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("cookies", out var cookies) &&
                cookies.ValueKind == JsonValueKind.Array)
            {
                foreach (var cookie in cookies.EnumerateArray())
                {
                    var nome = cookie.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                    if (!CookiesDeConta.Contains(nome)) continue;
                    var dominio = cookie.TryGetProperty("domain", out var d) ? d.GetString() ?? "" : "";
                    if (DominioDeConta(dominio)) return true;
                }
            }
            return false;
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao consultar os cookies da conta; usando o gerenciador do WebView2.", ex);
        }

        try
        {
            var gerenciador = nucleo.CookieManager;
            foreach (var endereco in EnderecosDeCookies)
            {
                var lista = await gerenciador.GetCookiesAsync(endereco);
                if (lista.Any(c => CookiesDeConta.Contains(c.Name))) return true;
            }
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao consultar os cookies da conta.", ex);
        }

        return false;
    }

    internal static bool EhEnderecoDeLogout(string endereco)
    {
        if (!Uri.TryCreate(endereco, UriKind.Absolute, out var uri)) return false;
        if (!DominioDeConta(uri.Host)) return false;
        var caminho = uri.AbsolutePath.TrimEnd('/').ToLowerInvariant();
        return caminho is "/logout" or "/signout" ||
               caminho.StartsWith("/logout/", StringComparison.Ordinal) ||
               caminho.StartsWith("/signout/", StringComparison.Ordinal);
    }

    internal static bool EhUrlFotoContaValida(string? url, out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(url)) return false;
        var normalizada = url.StartsWith("//", StringComparison.Ordinal) ? "https:" + url : url;
        if (!Uri.TryCreate(normalizada, UriKind.Absolute, out var candidato)) return false;
        if (candidato.Scheme != Uri.UriSchemeHttps) return false;

        var host = candidato.Host.ToLowerInvariant();
        string[] permitidos = { "googleusercontent.com", "ggpht.com", "gstatic.com", "google.com" };
        if (!permitidos.Any(d => host == d || host.EndsWith("." + d, StringComparison.Ordinal)))
            return false;

        uri = candidato;
        return true;
    }

    /// <summary>Dá um instante para a navegação de saída começar e limpa em seguida.</summary>
    private async void AgendarLimpezaDeConta()
    {
        if (_fechando || _limpandoDadosUsuario || _limpezaAgendada || _saindoDaConta) return;
        _limpezaAgendada = true;
        _saidaPendente = true;
        try
        {
            await Task.Delay(900);
            if (_fechando || _limpandoDadosUsuario) return;
            await LimparDadosDaContaAsync(_atual);
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao concluir a limpeza agendada da conta.", ex);
        }
        finally
        {
            _limpezaAgendada = false;
            _saidaPendente = false;
        }
    }

    /// <summary>
    /// Se a janela for fechada no meio de uma saída de conta, grava o marcador na
    /// hora: assim o perfil (que ainda podia ter a sessão) some ao fechar mesmo que
    /// a limpeza em andamento não chegue até o fim.
    /// </summary>
    private void MarcarLimpezaParaOFechamento()
    {
        if (!(_saindoDaConta || _limpandoDadosUsuario || _saidaPendente || _limpezaAgendada))
            return;

        try
        {
            Preferencias.Atual.ContaAtiva = false;
            Preferencias.Atual.Salvar();
            Directory.CreateDirectory(Preferencias.PastaDados);
            File.WriteAllText(MarcadorLimpezaWebView, "1");
        }
        catch
        {
            // melhor esforço: TentarApagarPerfilPendente e a próxima abertura tentam de novo
        }
    }

    // ---------------------------------------------------------------- menu da conta

    private void EntrarNaConta()
    {
        var continuar = Uri.EscapeDataString(
            Abas.Site + "/signin?action_handle_signin=true&next=%2Ffeed%2Fsubscriptions");
        Abrir("https://accounts.google.com/ServiceLogin?service=youtube&continue=" + continuar);
    }

    private void TrocarDeConta() => Abrir(Abas.Site + "/channel_switcher");

    private void AbrirConfiguracoesDoYouTube() => Abrir(Abas.Site + "/account");

    private async void AbrirNotificacoes()
    {
        var pagina = _atual;
        if (pagina?.Nucleo is null || _limpandoDadosUsuario || _saindoDaConta) return;

        try
        {
            if (!PaginaDoYouTube(pagina))
            {
                Abrir(Abas.Site + "/");
                await Task.Delay(3000);
                if (_fechando || _limpandoDadosUsuario || _saindoDaConta ||
                    !ReferenceEquals(_atual, pagina) || pagina.Nucleo is null ||
                    !PaginaDoYouTube(pagina))
                    return;
            }

            await pagina.Nucleo.ExecuteScriptAsync(
                "document.querySelector('ytd-notification-topbar-button-renderer button, #notification-button button')?.click()");
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao abrir as notificações.", ex);
        }
    }

    /// <summary>
    /// Saída manual pedida pelo menu: primeiro conclui o logout no YouTube/Google
    /// e só então apaga o perfil inteiro do WebView2 e recria as páginas vazias.
    /// </summary>
    private async Task SairDaContaAsync()
    {
        if (_fechando || _limpandoDadosUsuario || _saindoDaConta) return;
        _saindoDaConta = true;
        try
        {
            // a foto some da barra na hora, sem esperar a limpeza terminar
            _geracaoConta++;
            _contaLogada = false;
            LimparFotoConta();

            MostrarSobreposicao(Textos.T("Saindo da conta…"), Abas.Site, erro: false);
            var pagina = PaginaParaSairDaConta();
            if (pagina?.Nucleo is not null)
                await NavegarParaLogoutAsync(pagina);
            await LimparDadosDaContaAsync(pagina);
        }
        finally
        {
            _saindoDaConta = false;
        }
    }

    private Pagina? PaginaParaSairDaConta()
    {
        if (_atual is not null && PaginaDoYouTube(_atual) && _atual.Nucleo is not null)
            return _atual;
        return _paginas.Values.FirstOrDefault(p => PaginaDoYouTube(p) && p.Nucleo is not null);
    }

    private static async Task NavegarParaLogoutAsync(Pagina pagina)
    {
        var nucleo = pagina.Nucleo;
        if (nucleo is null) return;

        var concluida = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void AoConcluir(object? remetente, CoreWebView2NavigationCompletedEventArgs e) =>
            concluida.TrySetResult(true);

        nucleo.NavigationCompleted += AoConcluir;
        try
        {
            pagina.Carregando = true;
            try
            {
                nucleo.Navigate(Abas.Site + "/logout");
            }
            catch (Exception ex)
            {
                Registro.Escrever("Falha ao abrir a saída da conta.", ex);
            }

            // espera o Google concluir a saída (ou desiste em 6 s e limpa localmente)
            if (await Task.WhenAny(concluida.Task, Task.Delay(6000)) == concluida.Task)
                await Task.Delay(500);
        }
        finally
        {
            try { nucleo.NavigationCompleted -= AoConcluir; } catch { }
        }
    }

    // ---------------------------------------------------------------- foto do perfil

    /// <summary>
    /// A foto vem da própria página e fica só na memória: não é gravada em
    /// preferências, disco nem cache do app. Ao sair da conta ela é descartada.
    /// </summary>
    private void AgendarAtualizacaoFotoConta(Pagina pagina)
    {
        if (_fechando || _limpandoDadosUsuario || _saindoDaConta) return;
        if (!PaginaDoYouTube(pagina)) return;
        _ = AtualizarFotoContaAsync(pagina, _geracaoConta);
    }

    private bool ContaMudou(int geracao) =>
        geracao != _geracaoConta || _fechando || _limpandoDadosUsuario || _saindoDaConta;

    private async Task AtualizarFotoContaAsync(Pagina pagina, int geracao)
    {
        for (var tentativa = 0; tentativa < 2; tentativa++)
        {
            await Task.Delay(tentativa == 0 ? 1500 : 4000);
            if (ContaMudou(geracao)) return;

            var nucleo = pagina.Nucleo;
            if (nucleo is null || !PaginaDoYouTube(pagina)) return;

            string? url;
            try
            {
                var resposta = await nucleo.ExecuteScriptAsync(ScriptFotoConta);
                url = JsonSerializer.Deserialize<string?>(resposta);
            }
            catch
            {
                return;
            }

            if (ContaMudou(geracao)) return;

            if (url == "SAIU")
            {
                _contaLogada = false;
                LimparFotoConta();
                return;
            }
            if (string.IsNullOrWhiteSpace(url)) continue;

            if (!EhUrlFotoContaValida(url, out var uri) || uri is null) continue;
            var urlNormalizada = uri.AbsoluteUri;
            if (urlNormalizada == _fotoContaUrl) return;

            try
            {
                using var pedido = new HttpRequestMessage(HttpMethod.Get, uri);
                pedido.Headers.Accept.ParseAdd("image/jpeg");
                pedido.Headers.Accept.ParseAdd("image/png");
                pedido.Headers.Accept.ParseAdd("image/*;q=0.8");
                using var resposta = await HttpFoto.SendAsync(pedido);
                if (!resposta.IsSuccessStatusCode) continue;
                var bytes = await resposta.Content.ReadAsByteArrayAsync();
                if (bytes.Length == 0 || bytes.Length > 4_000_000) continue;
                if (ContaMudou(geracao)) return;

                var imagem = DecodificarImagem(bytes);
                if (imagem is null) continue;
                if (ContaMudou(geracao)) return;

                // ter uma foto na página também confirma que a conta está ativa
                await MarcarContaAtivaAsync();
                if (ContaMudou(geracao)) return;

                _fotoContaUrl = urlNormalizada;
                AplicarFotoConta(imagem);
                return;
            }
            catch
            {
                // rede/oscilação: a segunda tentativa (ou a próxima página) tenta de novo
            }
        }
    }

    private static ImageSource? DecodificarImagem(byte[] bytes)
    {
        try
        {
            using var fluxo = new MemoryStream(bytes);
            var imagem = new BitmapImage();
            imagem.BeginInit();
            imagem.CacheOption = BitmapCacheOption.OnLoad;
            imagem.StreamSource = fluxo;
            imagem.EndInit();
            imagem.Freeze();
            return imagem;
        }
        catch
        {
            // formato que o WPF não decodifica (por exemplo, WebP): tenta de novo depois
            return null;
        }
    }

    private void LimparFotoConta()
    {
        _fotoContaUrl = "";
        AplicarFotoConta(null);
    }

    private void AplicarFotoConta(ImageSource? fonte)
    {
        if (FotoConta is null || IconeConta is null) return;
        if (fonte is null)
        {
            FotoConta.Fill = null;
            FotoConta.Visibility = Visibility.Collapsed;
            IconeConta.Visibility = Visibility.Visible;
            return;
        }

        var pincel = new ImageBrush(fonte) { Stretch = Stretch.UniformToFill };
        pincel.Freeze();
        FotoConta.Fill = pincel;
        FotoConta.Visibility = Visibility.Visible;
        IconeConta.Visibility = Visibility.Collapsed;
    }

    // ---------------------------------------------------------------- limpeza completa

    private async Task LimparDadosDaContaAsync(Pagina? pagina)
    {
        if (_limpandoDadosUsuario) return;
        _limpandoDadosUsuario = true;
        _geracaoConta++;
        _contaLogada = false;
        LimparFotoConta();

        try
        {
            // interrompe o pré-carregamento e qualquer criação de página nova
            _filaPre.Clear();
            _carregandoPre = null;
            PararRelogioPre();

            Preferencias.Atual.ContaAtiva = false;
            Preferencias.Atual.Salvar();

            var marcador = MarcadorLimpezaWebView;
            try
            {
                Directory.CreateDirectory(Preferencias.PastaDados);
                await File.WriteAllTextAsync(marcador, "1");
            }
            catch (Exception ex)
            {
                Registro.Escrever("Falha ao marcar a limpeza do perfil WebView2.", ex);
            }

            // o registro antigo pode guardar endereços/dados da conta: some já
            Registro.Apagar();

            // primeiro pede ao próprio WebView2 que apague cookies, cache, histórico,
            // armazenamento, dados de sites e tudo o mais que existir no perfil
            await LimparDadosDoNucleoAsync(pagina);

            // backups antigos também não podem guardar foto nem URL da conta
            LimparArquivosLegadosDaConta();

            // descarta todas as páginas para liberar a pasta do WebView2
            await _travaAbas.WaitAsync();
            try
            {
                await _travaCriacao.WaitAsync();
                try
                {
                    foreach (var p in _paginas.Values.ToList())
                    {
                        try { AreaPaginas.Children.Remove(p.Vista); } catch { }
                        try { p.Nucleo = null; } catch { }
                        try { p.Dispose(); } catch { }
                    }
                    _paginas.Clear();
                    _atual = null;
                    _ambiente = null;
                    _carregandoPre = null;
                    PararRelogioPre();
                }
                finally
                {
                    _travaCriacao.Release();
                }
            }
            finally
            {
                _travaAbas.Release();
            }

            // solta a referência à página que pediu a limpeza antes de forçar o GC
            pagina = null;

            // força a liberação dos objetos COM antes de apagar a pasta
            for (var i = 0; i < 3; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                await Task.Delay(50);
            }

            // apaga a pasta inteira do WebView2: cache em disco, cookies, IndexedDB,
            // Service Workers, GPU cache, histórico — tudo o que o perfil continha
            var apagou = await ApagarPastaWebViewAsync(80, 125);
            if (!apagou)
            {
                // o marcador fica: a pasta será apagada ao fechar o app ou na próxima abertura
                Registro.Escrever(
                    "Não foi possível apagar o perfil WebView2 agora; ele será apagado ao fechar o Brisa.");
            }

            // a busca é só da interface, mas também não precisa guardar o que foi digitado
            try { CampoBusca.Text = ""; } catch { }

            if (_fechando) return;

            // recria o ambiente já vazio, sem nenhum cookie ou cache da conta anterior
            await CriarAmbienteWebViewAsync();

            _abaAtual = Abas.CaminhoInscricoes;
            _comecouPre = false;
            _recriandoPaginas = true;
            Pagina inicial;
            try
            {
                inicial = await CriarPaginaAsync(Abas.CaminhoInscricoes);
            }
            finally
            {
                _recriandoPaginas = false;
            }

            if (_fechando)
            {
                try { AreaPaginas.Children.Remove(inicial.Vista); } catch { }
                try { inicial.Nucleo = null; inicial.Dispose(); } catch { }
                _paginas.Clear();
                _atual = null;
                _ambiente = null;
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
            AvisarColunas(forcar: true, inicial);

            // o marcador continua até a pessoa entrar de novo: se ela fechar o app
            // sem entrar, o perfil anônimo recriado também é apagado
            Registro.Apagar();
            Registro.Escrever("Dados locais da conta removidos deste computador.");
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao limpar os dados da conta.", ex);
            if (!_fechando)
            {
                MostrarSobreposicao(
                    Textos.T("Não foi possível carregar. Verifique sua conexão."),
                    ex.Message,
                    erro: true);
            }
        }
        finally
        {
            _limpandoDadosUsuario = false;
        }
    }

    private async Task LimparDadosDoNucleoAsync(Pagina? pagina)
    {
        var nucleo = pagina?.Nucleo ?? _atual?.Nucleo ??
                     _paginas.Values.Select(p => p.Nucleo).FirstOrDefault(n => n is not null);
        if (nucleo is null) return;

        try
        {
            var tudo = CoreWebView2BrowsingDataKinds.AllProfile;
            foreach (var tipo in Enum.GetValues<CoreWebView2BrowsingDataKinds>())
                tudo |= tipo;
            await nucleo.Profile.ClearBrowsingDataAsync(tudo);
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao limpar os dados de navegação.", ex);
        }

        try { await nucleo.Profile.ClearBrowsingDataAsync(); } catch { }
        try { nucleo.CookieManager.DeleteAllCookies(); } catch { }
    }

    private static void LimparArquivosLegadosDaConta()
    {
        // backups antigos também não podem guardar foto nem URL da conta
        foreach (var sobra in new[]
                 {
                     Preferencias.Arquivo + ".invalido",
                     Preferencias.Arquivo + ".tmp",
                     Registro.Arquivo + ".antigo",
                 })
        {
            TryDelete(sobra);
        }
    }

    private static async Task<bool> ApagarPastaWebViewAsync(int tentativas, int esperaMs)
    {
        var pasta = Preferencias.PastaWebView;
        for (var i = 0; i < tentativas; i++)
        {
            try
            {
                if (Directory.Exists(pasta))
                    Directory.Delete(pasta, recursive: true);
                return true;
            }
            catch
            {
                // arquivos ainda presos pelo processo do WebView2: tenta de novo
            }

            if (i is 2 or 8 or 20)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            await Task.Delay(esperaMs);
        }

        return !Directory.Exists(pasta);
    }

    /// <summary>
    /// Quando o app fecha depois de uma saída de conta, apaga a pasta do WebView2
    /// na hora (inclusive o perfil anônimo recriado). Se algum processo ainda segurar
    /// arquivos, o marcador continua e a pasta some na próxima abertura.
    /// </summary>
    private void TentarApagarPerfilPendente()
    {
        if (!File.Exists(MarcadorLimpezaWebView)) return;

        // Tenta por ~0,5 s ao fechar para não travar a saída; se algum arquivo
        // continuar preso pelo WebView2, o marcador garante a limpeza na próxima abertura.
        for (var tentativa = 0; tentativa < 10; tentativa++)
        {
            try
            {
                if (Directory.Exists(Preferencias.PastaWebView))
                    Directory.Delete(Preferencias.PastaWebView, recursive: true);
                TryDelete(MarcadorLimpezaWebView);
                LimparArquivosLegadosDaConta();
                // sem conta desde a saída: o registro também não precisa ficar
                Registro.Apagar();
                return;
            }
            catch
            {
                if (tentativa == 2)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                }
                Thread.Sleep(50);
            }
        }
    }
}
