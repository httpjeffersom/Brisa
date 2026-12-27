using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Brisa.Modelos;
using Brisa.Servicos;
using Microsoft.Web.WebView2.Core;

namespace Brisa;

public partial class MainWindow
{
    // ---------------------------------------------------------------- abas

    private void MontarAbas()
    {
        PainelAbas.Children.Clear();
        var secoes = Abas.Visiveis(Preferencias.Atual);
        foreach (var secao in secoes)
        {
            var botao = new RadioButton
            {
                Style = (Style)FindResource("AbaRadio"),
                Content = Textos.T(secao.Nome),
                ToolTip = Textos.T(secao.Nome),
                Tag = secao.Caminho,
                GroupName = "abas",
                IsChecked = secao.Caminho == _abaAtual,
            };
            botao.Click += (_, _) =>
            {
                if (botao.Tag is string caminho)
                    _ = NavegarAbaAsync(caminho);
            };
            PainelAbas.Children.Add(botao);
        }

        Dispatcher.BeginInvoke(new Action(() =>
        {
            try
            {
                RolagemAbas.ScrollToHorizontalOffset(0);
                AjustarTrilhaDasAbas();
            }
            catch { }
        }), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Mantém a trilha encostada à direita (junto do cinema) quando cabe na
    /// janela e volta a alinhar à esquerda quando as abas passam a rolar.
    /// </summary>
    private void AjustarTrilhaDasAbas()
    {
        if (TrilhaDasAbas is null) return;

        var visivel = RolagemAbas.ViewportWidth > 0
            ? RolagemAbas.ViewportWidth
            : RolagemAbas.ActualWidth;
        if (visivel <= 0) return;

        var alinhamento = TrilhaDasAbas.ActualWidth <= visivel + 1
            ? HorizontalAlignment.Right
            : HorizontalAlignment.Left;

        if (TrilhaDasAbas.HorizontalAlignment != alinhamento)
        {
            TrilhaDasAbas.HorizontalAlignment = alinhamento;
            if (alinhamento == HorizontalAlignment.Right)
                RolagemAbas.ScrollToHorizontalOffset(0);
        }
    }

    private void RolagemAbas_SizeChanged(object sender, SizeChangedEventArgs e) =>
        AjustarTrilhaDasAbas();

    /// <summary>
    /// Mantém o grupo abas + cinema + busca no centro da barra. Em janelas estreitas
    /// as abas e a busca encolhem (as abas passam a rolar) para o grupo continuar
    /// centralizado sem encostar na navegação nem nos botões da janela.
    /// </summary>
    private void AjustarBarra(double largura)
    {
        if (RolagemAbas is null || CaixaBusca is null) return;
        if (largura <= 0) return;

        var centro = Math.Max(420, largura - 460); // 230 px de respiro de cada lado
        var busca = Math.Clamp(centro * 0.36, 200, 320);
        CaixaBusca.Width = busca;
        RolagemAbas.MaxWidth = Math.Max(120, centro - busca - 62);
    }

    private async Task NavegarAbaAsync(string caminho)
    {
        await _travaAbas.WaitAsync();
        try
        {
            if (_fechando || _limpandoDadosUsuario || _saindoDaConta) return;
            if (_cinema) SairCinema();

            if (caminho == _abaAtual && _atual is not null)
            {
                await VoltarAoInicioDaAbaAsync(_atual, caminho);
                return;
            }

            var anterior = _atual;
            if (anterior is not null && !anterior.EhMusica)
                PausarVideos(anterior);

            Pagina pagina;
            if (!_paginas.TryGetValue(caminho, out pagina!))
            {
                pagina = await CriarPaginaAsync(caminho);
                NavegarPagina(pagina);
            }
            else
            {
                ReativarPagina(pagina);
                if (pagina.Caiu)
                {
                    pagina.Caiu = false;
                    NavegarPagina(pagina);
                }
                else if (PrecisaAtualizarAoVoltar(
                             pagina.EhMusica,
                             pagina.Caiu,
                             Abas.CaminhoDaUrl(pagina.Url) == pagina.Caminho,
                             pagina.UltimaAtualizacao,
                             DateTimeOffset.UtcNow))
                {
                    pagina.Carregando = true;
                    pagina.UltimaAtualizacao = DateTimeOffset.UtcNow;
                    try { pagina.Nucleo?.Reload(); } catch { }
                }
            }

            _abaAtual = caminho;
            _atual = pagina;
            AplicarAparencia(pagina);
            MostrarPagina(pagina);
            AplicarTemaNaJanela();
            AtualizarSetas();
            MarcarSecao();
            AvisarColunas(forcar: true, pagina);
            AgendarAtualizacaoFotoConta(pagina);
            try { pagina.Vista.Focus(); } catch { }

            if (anterior is not null && anterior != pagina && !anterior.EhMusica)
                AgendarSuspensao(anterior);
        }
        catch (Exception ex)
        {
            Registro.Escrever($"Falha ao abrir a aba {caminho}.", ex);
            MostrarSobreposicao(
                Textos.T("Não foi possível carregar. Verifique sua conexão."),
                ex.Message,
                erro: true);
        }
        finally
        {
            _travaAbas.Release();
        }
    }

    private async Task VoltarAoInicioDaAbaAsync(Pagina pagina, string caminho)
    {
        var nucleo = pagina.Nucleo;
        if (nucleo is null) return;

        var agora = Abas.CaminhoDaUrl(nucleo.Source);
        var argumento = JsonSerializer.Serialize(caminho);

        if (!Abas.EhYoutube(nucleo.Source))
        {
            nucleo.Navigate(Abas.Endereco(caminho));
            return;
        }

        _ = nucleo.ExecuteScriptAsync($"window.telaNavegar && window.telaNavegar({argumento})");
        if (agora == caminho)
            return;

        // o tela.js pede a troca por dentro do site; se não mudar em 2,5 s, recarrega
        for (var i = 0; i < 26; i++)
        {
            await Task.Delay(100);
            if (_atual != pagina) return;
            if (Abas.CaminhoDaUrl(nucleo.Source) != agora) return;
        }

        if (Abas.CaminhoDaUrl(nucleo.Source) != caminho)
            nucleo.Navigate(Abas.Endereco(caminho));
    }

    private static void PausarVideos(Pagina pagina)
    {
        _ = pagina.Nucleo?.ExecuteScriptAsync(
            "(function(){var p=document.getElementById('movie_player');if(p&&p.pauseVideo)p.pauseVideo();" +
            "document.querySelectorAll('video').forEach(function(x){if(!x.paused)x.pause();});})()");
    }

    private void AtualizarSetas()
    {
        var nucleo = _atual?.Nucleo;
        BotaoVoltar.IsEnabled = nucleo?.CanGoBack ?? false;
        BotaoAvancar.IsEnabled = nucleo?.CanGoForward ?? false;
    }

    private void MarcarSecao()
    {
        foreach (var filho in PainelAbas.Children)
        {
            if (filho is RadioButton botao && botao.Tag is string caminho)
                botao.IsChecked = caminho == _abaAtual;
        }

        var atual = _atual is null ? "" : CaminhoDoNucleo(_atual);
        BotaoCinema.IsEnabled = _atual is not null;
        AtualizarDicaCinema();
        if (_cinema && atual != "/watch")
            SairCinema();
    }

    private void AtualizarDicaCinema()
    {
        var emVideo = _atual is not null && CaminhoDoNucleo(_atual) == "/watch";
        BotaoCinema.ToolTip = emVideo
            ? Textos.T("Modo cinema: só o vídeo na janela (Ctrl+Shift+C)")
            : Textos.T("Preencher a tela (Ctrl+Shift+C)");
    }

    private void Voltar_Click(object sender, RoutedEventArgs e)
    {
        try { _atual?.Nucleo?.GoBack(); } catch { }
    }

    private void Avancar_Click(object sender, RoutedEventArgs e)
    {
        try { _atual?.Nucleo?.GoForward(); } catch { }
    }

    // ---------------------------------------------------------------- pré-carregamento

    private List<string> AbasParaPreCarregar()
    {
        var visiveis = Abas.Visiveis(Preferencias.Atual).Select(s => s.Caminho).ToList();
        switch (Preferencias.Atual.PreCarregar)
        {
            case "todas":
                return visiveis;
            case "desligado":
                return new List<string> { Abas.CaminhoInscricoes };
            default:
                var principais = Abas.Todas.Take(4).Select(s => s.Caminho).ToHashSet();
                return visiveis.Where(principais.Contains).ToList();
        }
    }

    private async Task IniciarPreCarregamentoAsync()
    {
        if (_fechando || _limpandoDadosUsuario || _saindoDaConta) return;
        _filaPre.Clear();
        foreach (var caminho in AbasParaPreCarregar())
            if (!_paginas.ContainsKey(caminho))
                _filaPre.Enqueue(caminho);

        if (_carregandoPre is null)
            await ProximaPreAsync();
    }

    private async Task ProximaPreAsync()
    {
        if (_carregandoPre is not null)
            return;

        while (_filaPre.Count > 0)
        {
            if (_fechando || _limpandoDadosUsuario || _saindoDaConta) return;
            var caminho = _filaPre.Dequeue();
            if (_paginas.ContainsKey(caminho)) continue;

            try
            {
                var pagina = await CriarPaginaAsync(caminho);
                if (_fechando || _limpandoDadosUsuario || _saindoDaConta) return;
                _carregandoPre = pagina;
                NavegarPagina(pagina);
                IniciarRelogioPre(pagina);
            }
            catch (Exception ex)
            {
                Registro.Escrever($"Falha ao pré-carregar {caminho}.", ex);
            }
            return;
        }
    }

    private void IniciarRelogioPre(Pagina pagina)
    {
        PararRelogioPre();
        _relogioPre = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(15),
        };
        _relogioPre.Tick += (_, _) =>
        {
            if (!ReferenceEquals(_carregandoPre, pagina)) return;
            _carregandoPre = null;
            PararRelogioPre();
            _ = ProximaPreAsync();
        };
        _relogioPre.Start();
    }

    private void PararRelogioPre()
    {
        _relogioPre?.Stop();
        _relogioPre = null;
    }

    private static readonly TimeSpan IntervaloAtualizacaoOciosa = TimeSpan.FromMinutes(10);

    internal static bool PodeSuspenderAba(
        bool ehAtual, bool ehMusica, bool carregando, bool caiu, bool jaCarregou) =>
        !ehAtual && !ehMusica && !carregando && !caiu && jaCarregou;

    internal static bool PrecisaAtualizarAoVoltar(
        bool ehMusica, bool caiu, bool naUrlInicial,
        DateTimeOffset? ultimaAtualizacao, DateTimeOffset agora) =>
        !ehMusica && !caiu && naUrlInicial &&
        ultimaAtualizacao is not null &&
        (agora - ultimaAtualizacao.Value) >= IntervaloAtualizacaoOciosa;

    private void ReativarPagina(Pagina pagina)
    {
        pagina.GeracaoSuspensao++;
        var nucleo = pagina.Nucleo;
        if (nucleo is null) return;

        try
        {
            if (nucleo.IsSuspended)
                nucleo.Resume();
            nucleo.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
        }
        catch (Exception ex)
        {
            Registro.Escrever($"Falha ao reativar a aba {pagina.Caminho}.", ex);
        }
    }

    private void AgendarSuspensao(Pagina pagina)
    {
        if (!PodeSuspenderAba(pagina == _atual, pagina.EhMusica, pagina.Carregando, pagina.Caiu, pagina.JaCarregou))
            return;

        var geracao = ++pagina.GeracaoSuspensao;
        _ = SuspenderPaginaDepoisAsync(pagina, geracao);
    }

    private async Task SuspenderPaginaDepoisAsync(Pagina pagina, int geracao)
    {
        await Task.Delay(2000);
        if (_fechando || _limpandoDadosUsuario || _saindoDaConta) return;
        if (pagina.GeracaoSuspensao != geracao) return;
        if (!PodeSuspenderAba(pagina == _atual, pagina.EhMusica, pagina.Carregando, pagina.Caiu, pagina.JaCarregou))
            return;

        var nucleo = pagina.Nucleo;
        if (nucleo is null) return;

        try
        {
            nucleo.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
            await nucleo.TrySuspendAsync();
        }
        catch (Exception ex)
        {
            Registro.Escrever($"Falha ao suspender a aba {pagina.Caminho}.", ex);
        }
    }

    private void EscolherPreCarregar(string modo)
    {
        Preferencias.Atual.PreCarregar = modo;
        Preferencias.Atual.Salvar();

        var manter = AbasParaPreCarregar();
        manter.Add(_abaAtual);
        manter.Add(Abas.CaminhoInscricoes);
        var conjunto = manter.ToHashSet();

        foreach (var (caminho, pagina) in _paginas.ToList())
        {
            if (conjunto.Contains(caminho)) continue;
            _paginas.Remove(caminho);
            if (ReferenceEquals(pagina, _carregandoPre))
            {
                _carregandoPre = null;
                PararRelogioPre();
            }
            try
            {
                AreaPaginas.Children.Remove(pagina.Vista);
                pagina.Dispose();
            }
            catch { }
        }

        if (_comecouPre)
            _ = IniciarPreCarregamentoAsync();
    }

    // ---------------------------------------------------------------- abas ocultas

    private void AlternarAba(string caminho)
    {
        if (caminho == Abas.CaminhoInscricoes) return;

        var ocultas = Preferencias.Atual.AbasOcultas;
        if (ocultas.Contains(caminho))
            ocultas.Remove(caminho);
        else
            ocultas.Add(caminho);
        Preferencias.Atual.Salvar();

        if (ocultas.Contains(_abaAtual))
            _ = NavegarAbaAsync(Abas.CaminhoInscricoes);

        MontarAbas();
        if (_comecouPre)
            _ = IniciarPreCarregamentoAsync();
    }

    // ---------------------------------------------------------------- busca

    private void Buscar()
    {
        var termo = CampoBusca.Text.Trim();
        if (termo.Length == 0) return;

        var codificado = Uri.EscapeDataString(termo);
        var endereco = _atual?.EhMusica == true
            ? Abas.CaminhoMusica + "search?q=" + codificado
            : Abas.Site + "/results?search_query=" + codificado;

        Abrir(endereco);
        _atual?.Vista.Focus();
    }

    private void FocarBusca()
    {
        CaixaBusca.Visibility = Visibility.Visible;
        CampoBusca.Focus();
        CampoBusca.SelectAll();
    }

    private void Abrir(string endereco)
    {
        try { _atual?.Nucleo?.Navigate(endereco); }
        catch (Exception ex) { Registro.Escrever($"Falha ao abrir {Registro.SanitizarUrl(endereco)}.", ex); }
    }

    // ---------------------------------------------------------------- atalhos

    private void AoPressionarTecla(object sender, KeyEventArgs e)
    {
        if (CampoBusca.IsKeyboardFocusWithin && e.Key == Key.Escape)
        {
            CampoBusca.Text = "";
            _atual?.Vista.Focus();
            e.Handled = true;
            return;
        }

        if (TratarAtalho(e.Key, Keyboard.Modifiers))
            e.Handled = true;
    }

    private void AoTeclarNoNucleo(object? sender, CoreWebView2AcceleratorKeyPressedEventArgs e)
    {
        if (e.KeyEventKind is not (CoreWebView2KeyEventKind.KeyDown or CoreWebView2KeyEventKind.SystemKeyDown))
            return;

        var tecla = KeyInterop.KeyFromVirtualKey((int)e.VirtualKey);
        if (TratarAtalho(tecla, Keyboard.Modifiers))
            e.Handled = true;
    }

    private void TratarAtalhoDaPagina(System.Text.Json.JsonElement raiz)
    {
        if (!raiz.TryGetProperty("tecla", out var propTecla)) return;
        var nome = propTecla.GetString() ?? "";
        var ctrl = raiz.TryGetProperty("ctrl", out var c) && c.ValueKind == System.Text.Json.JsonValueKind.True;
        var alt = raiz.TryGetProperty("alt", out var a) && a.ValueKind == System.Text.Json.JsonValueKind.True;
        var shift = raiz.TryGetProperty("shift", out var s) && s.ValueKind == System.Text.Json.JsonValueKind.True;

        var mods = ModifierKeys.None;
        if (ctrl) mods |= ModifierKeys.Control;
        if (alt) mods |= ModifierKeys.Alt;
        if (shift) mods |= ModifierKeys.Shift;

        Key tecla = nome switch
        {
            "1" => Key.D1,
            "2" => Key.D2,
            "3" => Key.D3,
            "4" => Key.D4,
            "5" => Key.D5,
            "6" => Key.D6,
            "7" => Key.D7,
            "0" => Key.D0,
            "f" or "F" => Key.F,
            "l" or "L" => Key.L,
            "r" or "R" => Key.R,
            "c" or "C" => Key.C,
            "m" or "M" => Key.M,
            "q" or "Q" => Key.Q,
            "[" => Key.OemOpenBrackets,
            "]" => Key.OemCloseBrackets,
            "+" or "=" => Key.OemPlus,
            "-" or "_" => Key.OemMinus,
            "ArrowLeft" => Key.Left,
            "ArrowRight" => Key.Right,
            "F5" => Key.F5,
            "F11" => Key.F11,
            "Escape" => Key.Escape,
            _ => Key.None,
        };

        if (tecla != Key.None)
            TratarAtalho(tecla, mods);
    }

    private bool TratarAtalho(Key tecla, ModifierKeys modos)
    {
        var ctrl = modos.HasFlag(ModifierKeys.Control);
        var alt = modos.HasFlag(ModifierKeys.Alt);
        var shift = modos.HasFlag(ModifierKeys.Shift);

        // Ctrl+1 … Ctrl+7 abrem as abas na ordem visível da barra
        if (ctrl && !alt && !shift && tecla >= Key.D1 && tecla <= Key.D7)
        {
            var indice = tecla - Key.D1;
            var visiveis = Abas.Visiveis(Preferencias.Atual);
            if (indice < visiveis.Count)
                _ = NavegarAbaAsync(visiveis[indice].Caminho);
            return true;
        }

        if (ctrl && !alt && (tecla == Key.F || tecla == Key.L))
        {
            FocarBusca();
            return true;
        }

        if ((ctrl && tecla == Key.OemOpenBrackets) || (alt && tecla == Key.Left))
        {
            try { _atual?.Nucleo?.GoBack(); } catch { }
            return true;
        }

        if ((ctrl && tecla == Key.OemCloseBrackets) || (alt && tecla == Key.Right))
        {
            try { _atual?.Nucleo?.GoForward(); } catch { }
            return true;
        }

        if ((ctrl && tecla == Key.R) || tecla == Key.F5)
        {
            try { _atual?.Nucleo?.Reload(); } catch { }
            return true;
        }

        if (ctrl && shift && tecla == Key.C)
        {
            _ = AlternarCinemaAsync();
            return true;
        }

        if (ctrl && !alt && (tecla == Key.OemPlus || tecla == Key.Add))
        {
            AumentarZoom();
            return true;
        }

        if (ctrl && !alt && (tecla == Key.OemMinus || tecla == Key.Subtract))
        {
            DiminuirZoom();
            return true;
        }

        if (ctrl && !alt && tecla == Key.D0)
        {
            ZoomNormal();
            return true;
        }

        if (tecla == Key.F11 || (ctrl && shift && tecla == Key.F))
        {
            AlternarTelaCheia();
            return true;
        }

        if (tecla == Key.Escape)
        {
            if (_cinema)
            {
                SairCinema();
                return true;
            }
            if (_janelaCheia)
            {
                SairJanelaCheia();
                return true;
            }
            if (_telaCheia)
            {
                SairTelaCheia();
                return true;
            }
            return false;
        }

        if (ctrl && tecla == Key.M)
        {
            WindowState = WindowState.Minimized;
            return true;
        }

        if (ctrl && !alt && tecla == Key.Q)
        {
            Close();
            return true;
        }

        return false;
    }

    // ---------------------------------------------------------------- tema

    private void AplicarTemaNaJanela()
    {
        if (!_pronto && !IsLoaded)
        {
            _claro = Preferencias.Atual.TemaClaro;
        }

        var escuroEfetivo = !_claro || (_atual?.EhMusica ?? false);
        var mica = Interop.MicaDisponivel && !_telaCheia;
        var aplicado = false;

        try
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
                aplicado = Interop.AplicarBackdrop(hwnd, escuroEfetivo, mica);
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao aplicar o fundo da janela.", ex);
        }

        Tema.Aplicar(escuroEfetivo, aplicado);

        foreach (var pagina in _paginas.Values)
            AplicarAparencia(pagina);

        AtualizarFundoDasPaginas();
        AtualizarIconeTema();
        AplicarAcentoNaPagina();
    }

    private void AtualizarIconeTema()
    {
        // lua no tema claro (clique vai para o escuro), sol no tema escuro
        var claro = _claro;
        DesenhoLua.Visibility = claro ? Visibility.Visible : Visibility.Collapsed;
        IconeTema.Visibility = claro ? Visibility.Collapsed : Visibility.Visible;
    }

    private void AplicarAcentoNaPagina()
    {
        var rgb = Tema.AcentoRgb;
        var js = "(function(){var s=document.getElementById('tela-acento');" +
                 "if(!s){s=document.createElement('style');s.id='tela-acento';" +
                 "(document.head||document.documentElement).appendChild(s);}" +
                 "s.textContent=':root{--tela-acento-rgb:" + rgb + " !important;--tela-acento:rgb(" + rgb + ") !important}';})()";
        ExecutarEmTodas(js);
    }

    private void Tema_Click(object sender, RoutedEventArgs e) => AlternarTema();

    private void AlternarTema()
    {
        Preferencias.Atual.TemaClaro = !_claro;
        _claro = Preferencias.Atual.TemaClaro;
        Preferencias.Atual.Salvar();

        _ = ReinstalarScriptsAsync();
        ExecutarEmTodas("window.telaTema && window.telaTema(" + (_claro ? "true" : "false") + ")");
        AplicarTemaNaJanela();
    }

    private void EscolherTema(bool claro)
    {
        if (claro == _claro) return;
        AlternarTema();
    }

    // ---------------------------------------------------------------- zoom

    private void AumentarZoom() => MudarZoom(Preferencias.Atual.Zoom + 0.1);

    private void DiminuirZoom() => MudarZoom(Preferencias.Atual.Zoom - 0.1);

    private void ZoomNormal() => MudarZoom(1);

    private void MudarZoom(double valor)
    {
        var novo = Math.Round(Math.Clamp(valor, 0.5, 2.0) * 10) / 10;
        Preferencias.Atual.Zoom = novo;
        Preferencias.Atual.Salvar();

        foreach (var pagina in _paginas.Values)
            if (pagina.Nucleo is not null)
                try { pagina.Vista.ZoomFactor = novo; } catch { }

        AvisarColunas(forcar: true);
    }

    // ---------------------------------------------------------------- idioma

    private async Task DefinirIdiomaAsync(string escolha)
    {
        if (Preferencias.Atual.Idioma == escolha) return;

        Preferencias.Atual.Idioma = escolha;
        Preferencias.Atual.Salvar();
        Textos.DefinirEscolha(escolha);

        _ = ReinstalarScriptsAsync();
        var textos = JsonSerializer.Serialize(Textos.TextosDaPagina());
        ExecutarEmTodas($"window.telaIdioma && window.telaIdioma({textos})");

        MontarAbas();
        AtualizarTextosDaBarra();

        if (_sobreposicaoVisivel)
        {
            MostrarSobreposicao(
                Textos.T(_atual?.EhMusica == true ? "Carregando o YouTube Music…" : "Carregando o YouTube…"),
                DetalheCarregando.Text,
                erro: BotaoTentar.Visibility == Visibility.Visible);
        }

        await AtualizarIdiomaDoYouTubeAsync(_atual?.Nucleo?.CookieManager);

        // a aba Música só recarrega se estiver à vista, pra não cortar a música tocando
        foreach (var (caminho, pagina) in _paginas.ToList())
        {
            if (caminho == Abas.CaminhoMusica && pagina != _atual) continue;
            try { pagina.Nucleo?.Reload(); } catch { }
        }
    }

    private void AtualizarTextosDaBarra()
    {
        Title = Textos.T("Brisa");
        DicaBusca.Text = Textos.T("Buscar no YouTube");
        BotaoVoltar.ToolTip = Textos.T("Voltar");
        BotaoAvancar.ToolTip = Textos.T("Avançar");
        AtualizarDicaCinema();
        BotaoTema.ToolTip = Textos.T("Alternar modo claro e escuro");
        BotaoConta.ToolTip = Textos.T("Conta");
        BotaoMinimizar.ToolTip = Textos.T("Minimizar");
        BotaoMaximizar.ToolTip = Textos.T("Maximizar");
        BotaoFechar.ToolTip = Textos.T("Fechar");
        AtualizarIconeMaximizar();
    }

    private async Task AtualizarIdiomaDoYouTubeAsync(CoreWebView2CookieManager? gerenciador)
    {
        if (gerenciador is null)
            gerenciador = _atual?.Nucleo?.CookieManager;
        if (gerenciador is null) return;

        try
        {
            var cookies = await gerenciador.GetCookiesAsync(Abas.Site);
            var atual = cookies.FirstOrDefault(c =>
                c.Name == "PREF" &&
                c.Domain.TrimStart('.').EndsWith("youtube.com", StringComparison.OrdinalIgnoreCase));

            var partes = (atual?.Value ?? "")
                .Split('&', StringSplitOptions.RemoveEmptyEntries)
                .Where(parte => !parte.StartsWith("hl=", StringComparison.Ordinal))
                .ToList();

            var codigo = Textos.CodigoYouTube();
            if (!string.IsNullOrEmpty(codigo))
                partes.Add("hl=" + codigo);

            var valor = string.Join("&", partes);
            if ((atual?.Value ?? "") == valor)
                return;
            if (atual is null && valor.Length == 0)
                return;

            var cookie = gerenciador.CreateCookie("PREF", valor, ".youtube.com", "/");
            cookie.IsSecure = true;
            cookie.Expires = DateTime.Now.AddYears(2);
            gerenciador.AddOrUpdateCookie(cookie);
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao ajustar o idioma do YouTube.", ex);
        }
    }

    private void EscolherIdioma(string escolha)
    {
        _ = DefinirIdiomaAsync(escolha);
    }

    // ---------------------------------------------------------------- ações

    private void Conta_Click(object sender, RoutedEventArgs e)
    {
        var menu = MontarMenuConta();
        menu.PlacementTarget = BotaoConta;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.HorizontalOffset = 4;
        menu.VerticalOffset = 2;
        menu.IsOpen = true;
    }

    private void Cinema_Click(object sender, RoutedEventArgs e) => _ = AlternarCinemaAsync();

    private void ExecutarEmTodas(string js)
    {
        foreach (var pagina in _paginas.Values)
            if (pagina.Nucleo is not null)
                _ = pagina.Nucleo.ExecuteScriptAsync(js);
    }
}
