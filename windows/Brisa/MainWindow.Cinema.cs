using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Brisa.Servicos;
using Microsoft.Web.WebView2.Wpf;

namespace Brisa;

public partial class MainWindow
{
    private bool _janelaCheia;
    private bool _cinemaEmJanelaCheia;
    private (WindowState Estado, Rect Area)? _antesJanelaCheia;

    // ---------------------------------------------------------------- modo cinema

    private async Task AlternarCinemaAsync()
    {
        if (_cinema)
        {
            SairCinema();
            return;
        }

        var pagina = _atual;
        if (pagina?.Nucleo is null) return;

        // fora de um vídeo o botão de cinema preenche a tela, mantendo a barra
        if (CaminhoDoNucleo(pagina) != "/watch")
        {
            AlternarJanelaCheia();
            return;
        }

        string resultado;
        try
        {
            resultado = await pagina.Nucleo.ExecuteScriptAsync(
                "window.telaCinema ? window.telaCinema(true) : false");
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao entrar no modo cinema.", ex);
            return;
        }

        if (resultado.Trim() != "true")
            return;

        // trocou de aba enquanto a página respondia: desfaz lá e não esconde a barra
        if (_atual != pagina)
        {
            _ = pagina.Nucleo.ExecuteScriptAsync("window.telaCinema && window.telaCinema(false)");
            return;
        }

        _cinema = true;
        MolduraJanela.CaptionHeight = 0;
        LinhaBarra.Height = new GridLength(0);
        Barra.Visibility = Visibility.Collapsed;
        AlcaCinema.Visibility = Visibility.Collapsed;

        MostrarBotoesCinema(false);
        try { pagina.Vista.Focus(); } catch { }
        AplicarTemaNaJanela();
        AvisarColunas(forcar: true);

        // o botão de cinema preenche a tela inteira, mantendo a faixa de cinema
        if (!_telaCheia)
        {
            _cinemaEmJanelaCheia = true;
            if (!_janelaCheia) EntrarJanelaCheia();
        }
    }

    private void SairCinema()
    {
        if (!_cinema) return;
        _cinema = false;

        // sair do cinema também devolve a janela ao tamanho normal
        if (_cinemaEmJanelaCheia)
        {
            _cinemaEmJanelaCheia = false;
            if (_janelaCheia) SairJanelaCheia();
        }
        if (_telaCheia)
            SairTelaCheia();

        if (!_telaCheia)
        {
            Barra.Visibility = Visibility.Visible;
            AlcaCinema.Visibility = Visibility.Collapsed;
            LinhaBarra.Height = new GridLength(AlturaBarra);
            MolduraJanela.CaptionHeight = AlturaBarra;
        }

        MostrarBotoesCinema(false);
        try { _atual?.Nucleo?.ExecuteScriptAsync("window.telaCinema && window.telaCinema(false)"); } catch { }
        try { _atual?.Vista.Focus(); } catch { }

        AplicarTemaNaJanela();
        AvisarColunas(forcar: true);
    }

    private void MostrarBotoesCinema(bool ver)
    {
        BotoesCinema.IsHitTestVisible = ver;
        var animacao = new DoubleAnimation(ver ? 1 : 0, TimeSpan.FromMilliseconds(140));
        BotoesCinema.BeginAnimation(OpacityProperty, animacao);
    }

    // ---------------------------------------------------------------- tela cheia

    private void AlternarTelaCheia()
    {
        if (_telaCheia)
            SairTelaCheia();
        else
            EntrarTelaCheia();
    }

    private void EntrarTelaCheia()
    {
        if (_telaCheia) return;
        if (_janelaCheia) SairJanelaCheia();

        var estado = WindowState == WindowState.Normal ? WindowState.Normal : WindowState;
        var area = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;
        _antesTelaCheia = (estado, area);

        _telaCheia = true;
        WindowState = WindowState.Normal;
        PosicionarNoMonitor();

        Topmost = true;
        Barra.Visibility = Visibility.Collapsed;
        AlcaCinema.Visibility = Visibility.Collapsed;
        LinhaBarra.Height = new GridLength(0);
        MolduraJanela.CaptionHeight = 0;

        AtualizarBordaDasPaginas();
        AplicarTemaNaJanela();
        AvisarColunas(forcar: true);
        try { _atual?.Vista.Focus(); } catch { }
    }

    private void SairTelaCheia()
    {
        if (!_telaCheia) return;
        _telaCheia = false;
        Topmost = false;

        try
        {
            _atual?.Nucleo?.ExecuteScriptAsync(
                "document.exitFullscreen && document.exitFullscreen();" +
                "document.webkitExitFullscreen && document.webkitExitFullscreen();");
        }
        catch { }

        if (_antesTelaCheia is { } antes)
        {
            WindowState = WindowState.Normal;
            Left = antes.Area.Left;
            Top = antes.Area.Top;
            Width = Math.Max(MinWidth, antes.Area.Width);
            Height = Math.Max(MinHeight, antes.Area.Height);
            if (antes.Estado == WindowState.Maximized)
                WindowState = WindowState.Maximized;
        }
        _antesTelaCheia = null;

        if (_cinema)
        {
            Barra.Visibility = Visibility.Collapsed;
            AlcaCinema.Visibility = Visibility.Collapsed;
            LinhaBarra.Height = new GridLength(0);
            MolduraJanela.CaptionHeight = 0;
        }
        else
        {
            Barra.Visibility = Visibility.Visible;
            AlcaCinema.Visibility = Visibility.Collapsed;
            LinhaBarra.Height = new GridLength(AlturaBarra);
            MolduraJanela.CaptionHeight = AlturaBarra;
        }

        AplicarTemaNaJanela();
        AtualizarBordaDasPaginas();
        AvisarColunas(forcar: true);
        try { _atual?.Vista.Focus(); } catch { }
    }

    // ---------------------------------------------------------------- janela cheia

    // Preenche o monitor inteiro, inclusive a área da barra de tarefas, mas mantém a
    // barra do Brisa e a página como estão. É o que o antigo maximizar fazia; fica no
    // botão de cinema (TV), que assim funciona em todas as abas.

    private void AlternarJanelaCheia()
    {
        if (_telaCheia)
        {
            SairTelaCheia();
            return;
        }

        if (_janelaCheia) SairJanelaCheia();
        else EntrarJanelaCheia();
    }

    private void EntrarJanelaCheia()
    {
        if (_janelaCheia || _telaCheia) return;

        var estado = WindowState;
        var area = estado == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;
        _antesJanelaCheia = (estado, area);

        _janelaCheia = true;
        WindowState = WindowState.Normal;
        PosicionarNoMonitor();
        Topmost = true;

        AtualizarBordaDasPaginas();
        AplicarTemaNaJanela();
        AvisarColunas(forcar: true);
        try { _atual?.Vista.Focus(); } catch { }
    }

    private void SairJanelaCheia()
    {
        if (!_janelaCheia) return;
        _janelaCheia = false;
        Topmost = false;

        if (_antesJanelaCheia is { } antes)
        {
            WindowState = WindowState.Normal;
            Left = antes.Area.Left;
            Top = antes.Area.Top;
            Width = Math.Max(MinWidth, antes.Area.Width);
            Height = Math.Max(MinHeight, antes.Area.Height);
            if (antes.Estado == WindowState.Maximized)
                WindowState = WindowState.Maximized;
        }
        _antesJanelaCheia = null;

        AtualizarBordaDasPaginas();
        AplicarTemaNaJanela();
        AvisarColunas(forcar: true);
        try { _atual?.Vista.Focus(); } catch { }
    }

    private void PosicionarNoMonitor()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (Interop.ObterAreaDoMonitor(hwnd, out var r, out var escala) && escala > 0)
            {
                Left = r.Left / escala;
                Top = r.Top / escala;
                Width = Math.Max(320, (r.Right - r.Left) / escala);
                Height = Math.Max(240, (r.Bottom - r.Top) / escala);
            }
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao calcular a janela cheia.", ex);
        }
    }

    // ---------------------------------------------------------------- diálogos

    private void MostrarSobre()
    {
        var corpo = new StackPanel();

        var topo = new StackPanel { Orientation = Orientation.Horizontal };
        var molduraIcone = new Border
        {
            Width = 64,
            Height = 64,
            CornerRadius = new CornerRadius(16),
            Child = new Image
            {
                Source = new BitmapImage(new Uri("pack://application:,,,/Recursos/brisa.png", UriKind.Absolute)),
                Width = 52,
                Height = 52,
                Stretch = Stretch.Uniform,
            },
        };
        molduraIcone.SetResourceReference(Border.BackgroundProperty, "AcentoSuaveBrush");
        topo.Children.Add(molduraIcone);

        var titulos = new StackPanel { Margin = new Thickness(16, 4, 0, 0) };
        titulos.Children.Add(Texto("Brisa", 24, TextoBrush, FontWeights.SemiBold));
        titulos.Children.Add(Texto(Textos.T("Um jeito calmo de assistir YouTube no Windows."), 13, TextoSecundarioBrush));
        titulos.Children.Add(Texto(Textos.Formatar("Versão {0} para Windows", Versao), 12, TextoTerciarioBrush));
        topo.Children.Add(titulos);
        corpo.Children.Add(topo);

        corpo.Children.Add(new Border
        {
            Height = 1,
            Margin = new Thickness(0, 20, 0, 18),
            Background = (Brush)Application.Current.Resources["BordaBrush"],
        });

        corpo.Children.Add(Texto(Textos.T("Código aberto, licença MIT."), 13, TextoBrush));
        corpo.Children.Add(Texto(
            Textos.T("Os dados de navegação ficam somente neste computador. O Brisa não coleta nem envia dados."),
            12, TextoSecundarioBrush, margem: new Thickness(0, 10, 0, 0)));
        corpo.Children.Add(Texto(
            Textos.T("Não é afiliado ao YouTube nem ao Google. YouTube é marca do Google LLC."),
            12, TextoTerciarioBrush, margem: new Thickness(0, 10, 0, 0)));

        MostrarDialogo(Textos.T("Sobre o Brisa"), corpo, 560);
    }

    private void MostrarAtalhos()
    {
        var corpo = new StackPanel();

        var linhas = new (string Teclas, string Descricao)[]
        {
            ("Ctrl + 1 … Ctrl + 7", Textos.T("Abre as abas na ordem da barra")),
            ("Ctrl + F   /   Ctrl + L", Textos.T("Busca")),
            ("Alt + ←   /   Alt + →", Textos.T("Volta e avança")),
            ("Ctrl + R   /   F5", Textos.T("Recarrega a página")),
            ("Ctrl + Shift + C", Textos.T("Só o vídeo na janela")),
            ("Ctrl + +   /   Ctrl + −   /   Ctrl + 0", Textos.T("Aumenta, diminui e volta o tamanho da interface")),
            ("F11   /   Ctrl + Shift + F", Textos.T("Tela cheia")),
            ("Esc", Textos.T("Sai do modo cinema ou da tela cheia")),
            ("Ctrl + M", Textos.T("Minimizar")),
            ("Ctrl + Q", Textos.T("Sair do Brisa")),
        };

        foreach (var (teclas, descricao) in linhas)
        {
            var linha = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            linha.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
            linha.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var moldura = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(9, 4, 9, 4),
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = Texto(teclas, 12, TextoBrush),
            };
            moldura.SetResourceReference(Border.BackgroundProperty, "ControleBrush");
            moldura.SetResourceReference(Border.BorderBrushProperty, "BordaBrush");
            moldura.BorderThickness = new Thickness(1);
            Grid.SetColumn(moldura, 0);
            linha.Children.Add(moldura);

            var texto = Texto(descricao, 12, TextoSecundarioBrush);
            texto.VerticalAlignment = VerticalAlignment.Center;
            texto.Margin = new Thickness(10, 0, 0, 0);
            Grid.SetColumn(texto, 1);
            linha.Children.Add(texto);

            corpo.Children.Add(linha);
        }

        corpo.Children.Add(new Border
        {
            Height = 1,
            Margin = new Thickness(0, 16, 0, 12),
            Background = (Brush)Application.Current.Resources["BordaBrush"],
        });
        corpo.Children.Add(Texto(
            Textos.T("No modo cinema: espaço pausa, ← e → pulam 10 segundos e Esc sai."),
            12, TextoTerciarioBrush));

        var rolagem = new ScrollViewer
        {
            Content = corpo,
            MaxHeight = 460,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };

        MostrarDialogo(Textos.T("Atalhos de teclado"), rolagem, 640);
    }

    private static TextBlock Texto(
        string texto,
        double tamanho,
        string chaveCor,
        FontWeight? peso = null,
        Thickness? margem = null)
    {
        var bloco = new TextBlock
        {
            Text = texto,
            FontSize = tamanho,
            TextWrapping = TextWrapping.Wrap,
            FontWeight = peso ?? FontWeights.Normal,
            Margin = margem ?? new Thickness(0, 2, 0, 2),
        };
        bloco.SetResourceReference(TextBlock.ForegroundProperty, chaveCor);
        bloco.SetResourceReference(TextBlock.FontFamilyProperty, "FontePadrao");
        return bloco;
    }

    private const string TextoBrush = "TextoBrush";
    private const string TextoSecundarioBrush = "TextoSecundarioBrush";
    private const string TextoTerciarioBrush = "TextoTerciarioBrush";

    private void MostrarDialogo(string titulo, UIElement corpo, double largura)
    {
        var janela = new Window
        {
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ShowInTaskbar = false,
            SizeToContent = SizeToContent.Height,
            Width = largura,
            MaxHeight = Math.Max(360, SystemParameters.WorkArea.Height - 80),
        };
        janela.SetResourceReference(FontFamilyProperty, "FontePadrao");
        janela.SetResourceReference(ForegroundProperty, "TextoBrush");

        var borda = new Border
        {
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(26, 22, 26, 24),
            Margin = new Thickness(12),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 32,
                ShadowDepth = 6,
                Opacity = 0.45,
                Color = Colors.Black,
            },
        };
        borda.SetResourceReference(Border.BackgroundProperty, "SuperficieBrush");
        borda.SetResourceReference(Border.BorderBrushProperty, "BordaForteBrush");

        var pilha = new StackPanel();

        var cabecalho = new Grid { Margin = new Thickness(0, 0, 0, 16) };
        cabecalho.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cabecalho.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var rotulo = Texto(titulo, 19, TextoBrush, FontWeights.SemiBold, new Thickness(0));
        rotulo.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(rotulo, 0);
        cabecalho.Children.Add(rotulo);

        var fechar = new Button
        {
            Style = (Style)FindResource("BotaoLegenda"),
            Width = 34,
            Height = 30,
            Content = new TextBlock
            {
                Text = "\uE8BB",
                FontFamily = (FontFamily)Application.Current.Resources["FonteIcones"],
                FontSize = 10,
            },
            ToolTip = Textos.T("Fechar"),
        };
        fechar.Click += (_, _) => janela.Close();
        Grid.SetColumn(fechar, 1);
        cabecalho.Children.Add(fechar);

        cabecalho.MouseLeftButtonDown += (_, args) =>
        {
            if (args.ChangedButton == MouseButton.Left)
            {
                try { janela.DragMove(); } catch { }
            }
        };

        pilha.Children.Add(cabecalho);
        pilha.Children.Add(corpo);
        borda.Child = pilha;
        janela.Content = borda;

        janela.PreviewKeyDown += (_, args) =>
        {
            if (args.Key == Key.Escape)
            {
                janela.Close();
                args.Handled = true;
            }
        };

        janela.ShowDialog();
    }
}
