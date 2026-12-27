using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Brisa.Modelos;
using Brisa.Servicos;
using Microsoft.Web.WebView2.Core;

namespace Brisa;

public partial class MainWindow
{
#if DEBUG
    private static readonly UTF8Encoding Utf8SemBom = new(false);
#endif

    /// <summary>
    /// Modo de teste, igual ao original: liga só com BRISA_DEPURAR (ou YT_DEPURAR)
    /// apontando para uma pasta. A cada segundo:
    ///   ir.txt        abre o endereço na aba à vista e é apagado;
    ///   aba.txt       troca de aba e é apagado;
    ///   estado        escreve estado.txt com as páginas abertas e é apagado;
    ///   comando.js    roda na página e grava resultado.txt;
    ///   foto          vira foto.png (captura da página) e é apagado.
    /// </summary>
    private void LigarDepuracao()
    {
#if DEBUG
        _pastaDepurar = PrimeiroNaoVazio(
            Environment.GetEnvironmentVariable("BRISA_DEPURAR"),
            Environment.GetEnvironmentVariable("YT_DEPURAR"));

        if (string.IsNullOrWhiteSpace(_pastaDepurar))
            return;

        try
        {
            Directory.CreateDirectory(_pastaDepurar);
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao preparar a pasta de depuração.", ex);
            _pastaDepurar = null;
            return;
        }

        _relogioDepurar = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _relogioDepurar.Tick += async (_, _) => await RodarDepuracaoAsync();
        _relogioDepurar.Start();
        Registro.Escrever("Modo de depuração ligado em " + _pastaDepurar);
#endif
    }

#if DEBUG
    private static string? PrimeiroNaoVazio(params string?[] valores)
    {
        foreach (var valor in valores)
            if (!string.IsNullOrWhiteSpace(valor))
                return valor;
        return null;
    }

    private async Task RodarDepuracaoAsync()
    {
        if (_depurando || _fechando || _pastaDepurar is null) return;
        _depurando = true;

        try
        {
            var pasta = _pastaDepurar;

            var arquivoIr = Path.Combine(pasta, "ir.txt");
            if (File.Exists(arquivoIr))
            {
                var endereco = (await File.ReadAllTextAsync(arquivoIr, Encoding.UTF8)).Trim();
                TryDelete(arquivoIr);
                if (endereco.Length > 0) Abrir(endereco);
            }

            var arquivoAba = Path.Combine(pasta, "aba.txt");
            if (File.Exists(arquivoAba))
            {
                var caminho = (await File.ReadAllTextAsync(arquivoAba, Encoding.UTF8)).Trim();
                TryDelete(arquivoAba);
                if (caminho.Length > 0) _ = NavegarAbaAsync(caminho);
            }

            var arquivoTema = Path.Combine(pasta, "tema.txt");
            if (File.Exists(arquivoTema))
            {
                var tema = (await File.ReadAllTextAsync(arquivoTema, Encoding.UTF8)).Trim().ToLowerInvariant();
                TryDelete(arquivoTema);
                if (tema is "claro" or "light") EscolherTema(true);
                else if (tema is "escuro" or "dark") EscolherTema(false);
            }

            var arquivoRecomendacoes = Path.Combine(pasta, "recomendacoes.txt");
            if (File.Exists(arquivoRecomendacoes))
            {
                var acao = (await File.ReadAllTextAsync(arquivoRecomendacoes, Encoding.UTF8)).Trim().ToLowerInvariant();
                TryDelete(arquivoRecomendacoes);
                if (acao is "ligar" or "mostrar" or "on") DefinirRecomendacoes(true);
                else if (acao is "desligar" or "esconder" or "off") DefinirRecomendacoes(false);
                else AlternarRecomendacoes();
            }

            var arquivoASeguir = Path.Combine(pasta, "aseguir.txt");
            if (File.Exists(arquivoASeguir))
            {
                var acao = (await File.ReadAllTextAsync(arquivoASeguir, Encoding.UTF8)).Trim().ToLowerInvariant();
                TryDelete(arquivoASeguir);
                if (acao is "ligar" or "mostrar" or "on") DefinirRecomendacoes(true);
                else if (acao is "desligar" or "esconder" or "off") DefinirRecomendacoes(false);
                else AlternarASeguir();
            }

            var arquivoCinema = Path.Combine(pasta, "cinema.txt");
            if (File.Exists(arquivoCinema))
            {
                var acao = (await File.ReadAllTextAsync(arquivoCinema, Encoding.UTF8)).Trim().ToLowerInvariant();
                TryDelete(arquivoCinema);
                if (acao.Contains("sair")) SairCinema();
                else if (_cinema) SairCinema();
                else _ = AlternarCinemaAsync();
            }

            var arquivoCheio = Path.Combine(pasta, "tela-cheia.txt");
            if (File.Exists(arquivoCheio))
            {
                var acao = (await File.ReadAllTextAsync(arquivoCheio, Encoding.UTF8)).Trim().ToLowerInvariant();
                TryDelete(arquivoCheio);
                if (acao.Contains("sair")) SairTelaCheia();
                else if (_telaCheia) SairTelaCheia();
                else EntrarTelaCheia();
            }

            var arquivoZoom = Path.Combine(pasta, "zoom.txt");
            if (File.Exists(arquivoZoom))
            {
                var valor = (await File.ReadAllTextAsync(arquivoZoom, Encoding.UTF8)).Trim();
                TryDelete(arquivoZoom);
                if (valor == "+") AumentarZoom();
                else if (valor == "-") DiminuirZoom();
                else if (valor == "0") ZoomNormal();
                else if (double.TryParse(valor, System.Globalization.NumberStyles.Float,
                             System.Globalization.CultureInfo.InvariantCulture, out var nivel))
                    MudarZoom(nivel);
            }

            var arquivoPre = Path.Combine(pasta, "pre.txt");
            if (File.Exists(arquivoPre))
            {
                var modo = (await File.ReadAllTextAsync(arquivoPre, Encoding.UTF8)).Trim().ToLowerInvariant();
                TryDelete(arquivoPre);
                if (modo is "desligado" or "principais" or "todas") EscolherPreCarregar(modo);
            }

            var arquivoIdioma = Path.Combine(pasta, "idioma.txt");
            if (File.Exists(arquivoIdioma))
            {
                var idioma = (await File.ReadAllTextAsync(arquivoIdioma, Encoding.UTF8)).Trim();
                TryDelete(arquivoIdioma);
                if (idioma.Length > 0) EscolherIdioma(idioma);
            }

            var arquivoIcone = Path.Combine(pasta, "icone.txt");
            if (File.Exists(arquivoIcone))
            {
                var icone = (await File.ReadAllTextAsync(arquivoIcone, Encoding.UTF8)).Trim().ToLowerInvariant();
                TryDelete(arquivoIcone);
                if (icone is "youtube" or "yt") EscolherIconeAplicativo(true);
                else if (icone is "brisa" or "padrao") EscolherIconeAplicativo(false);
            }

            var arquivoOcultar = Path.Combine(pasta, "ocultar.txt");
            if (File.Exists(arquivoOcultar))
            {
                var caminho = (await File.ReadAllTextAsync(arquivoOcultar, Encoding.UTF8)).Trim();
                TryDelete(arquivoOcultar);
                if (caminho.Length > 0) AlternarAba(caminho);
            }

            var pedidoMenu = Path.Combine(pasta, "menu");
            if (File.Exists(pedidoMenu))
            {
                TryDelete(pedidoMenu);
                Conta_Click(BotaoConta, new RoutedEventArgs());
            }

            var pedidoConta = Path.Combine(pasta, "verificar-conta");
            if (File.Exists(pedidoConta))
            {
                TryDelete(pedidoConta);
                if (_atual is not null) _ = VerificarSessaoAsync(_atual);
            }

            var pedidoMenuItens = Path.Combine(pasta, "menu-itens");
            if (File.Exists(pedidoMenuItens))
            {
                TryDelete(pedidoMenuItens);
                var linhas = new List<string>();
                foreach (var item in MontarMenuConta().Items)
                {
                    if (item is Separator)
                    {
                        linhas.Add("---");
                        continue;
                    }
                    if (item is not MenuItem mi) continue;
                    var texto = "  " + mi.Header;
                    if (!mi.IsEnabled) texto = "[título] " + mi.Header;
                    else if (mi.IsCheckable) texto += mi.IsChecked == true ? " [x]" : " [ ]";
                    linhas.Add(texto);
                }
                await File.WriteAllTextAsync(
                    Path.Combine(pasta, "menu-itens.txt"),
                    string.Join("\n", linhas) + "\n", Utf8SemBom);
            }

            var pedidoContaAcao = Path.Combine(pasta, "conta-acao.txt");
            if (File.Exists(pedidoContaAcao))
            {
                var acao = (await File.ReadAllTextAsync(pedidoContaAcao, Encoding.UTF8)).Trim().ToLowerInvariant();
                TryDelete(pedidoContaAcao);
                switch (acao)
                {
                    case "entrar": EntrarNaConta(); break;
                    case "trocar": TrocarDeConta(); break;
                    case "notificacoes": AbrirNotificacoes(); break;
                    case "configuracoes": AbrirConfiguracoesDoYouTube(); break;
                }
            }

            var pedidoSairConta = Path.Combine(pasta, "sair-conta");
            if (File.Exists(pedidoSairConta))
            {
                TryDelete(pedidoSairConta);
                _ = SairDaContaAsync();
            }

            var pedidoEstado = Path.Combine(pasta, "estado");
            if (File.Exists(pedidoEstado))
            {
                TryDelete(pedidoEstado);
                await File.WriteAllTextAsync(
                    Path.Combine(pasta, "estado.txt"), MontarEstado(), Utf8SemBom);
            }

            var comando = Path.Combine(pasta, "comando.js");
            if (File.Exists(comando) && _atual?.Nucleo is not null)
            {
                var js = await File.ReadAllTextAsync(comando, Encoding.UTF8);
                TryDelete(comando);
                string resultado;
                try
                {
                    resultado = await _atual.Nucleo.ExecuteScriptAsync(js);
                }
                catch (Exception ex)
                {
                    resultado = "ERRO: " + ex.Message;
                }
                await File.WriteAllTextAsync(
                    Path.Combine(pasta, "resultado.txt"), resultado, Utf8SemBom);
            }

            var pedidoFoto = Path.Combine(pasta, "foto");
            if (File.Exists(pedidoFoto) && _atual?.Nucleo is not null)
            {
                TryDelete(pedidoFoto);
                try
                {
                    await using var destino = File.Create(Path.Combine(pasta, "foto.png"));
                    await _atual.Nucleo.CapturePreviewAsync(
                        CoreWebView2CapturePreviewImageFormat.Png, destino);
                }
                catch (Exception ex)
                {
                    Registro.Escrever("Falha ao capturar a foto de depuração.", ex);
                }
            }
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha no ciclo de depuração.", ex);
        }
        finally
        {
            _depurando = false;
        }
    }

    private string MontarEstado()
    {
        var texto = new StringBuilder();
        texto.AppendLine(
            $"abaAtual={_abaAtual} frente={_atual?.Caminho ?? "?"} " +
            $"modo={Preferencias.Atual.PreCarregar} fila={string.Join(",", _filaPre)} " +
            $"claro={_claro} temaWpf={(Tema.Escuro ? "escuro" : "claro")} " +
            $"cinema={_cinema} telaCheia={_telaCheia} zoom={Preferencias.Atual.Zoom} " +
            $"iconeYoutube={Preferencias.Atual.IconeYoutube} idioma={Preferencias.Atual.Idioma} " +
            $"semRecomendacoes={Preferencias.Atual.SemRecomendacoes} semASeguir={Preferencias.Atual.SemASeguir} " +
            $"contaAtiva={Preferencias.Atual.ContaAtiva} contaLogada={_contaLogada} " +
            $"fotoConta={(_fotoContaUrl.Length > 0 ? "sim" : "nao")} " +
            $"limpezaPendente={File.Exists(MarcadorLimpezaWebView)} " +
            $"teatro={_atual?.Teatro == true} janelaCheia={_janelaCheia}");

        foreach (var (caminho, pagina) in _paginas.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var tema = pagina.EhMusica || !_claro ? "escuro" : "claro";
            var suspensa = false;
            try { suspensa = pagina.Nucleo?.IsSuspended == true; } catch { }
            texto.AppendLine(
                $"{caminho} | carregando={pagina.Carregando} | suspensa={suspensa} | url={pagina.Url} | " +
                $"vista={pagina == _atual} | tema={tema}");
        }

        return texto.ToString();
    }
#endif

    private static void TryDelete(string caminho)
    {
        try { File.Delete(caminho); } catch { }
    }
}
