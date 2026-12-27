using System.Windows;
using System.Windows.Controls;
using Brisa.Modelos;
using Brisa.Servicos;

namespace Brisa;

public partial class MainWindow
{
    // ---------------------------------------------------------------- menu de ajustes

    private ContextMenu MontarMenuConta()
    {
        var menu = new ContextMenu();
        var ocultas = Preferencias.Atual.AbasOcultas;

        // conta do YouTube
        var tituloConta = ItemMenu(Textos.T("Conta do YouTube"), habilitado: false);
        tituloConta.FontWeight = FontWeights.SemiBold;
        menu.Items.Add(tituloConta);

        if (DeveMostrarEntrarNaConta(_contaLogada, Preferencias.Atual.ContaAtiva))
        {
            menu.Items.Add(ItemMenu(
                Textos.T("Entrar na conta do Google"), "\uE8FA", (_, _) => EntrarNaConta()));
        }
        menu.Items.Add(ItemMenu(
            Textos.T("Trocar de conta"), "\uE716", (_, _) => TrocarDeConta()));
        menu.Items.Add(ItemMenu(
            Textos.T("Notificações"), "\uEA8F", (_, _) => AbrirNotificacoes()));
        menu.Items.Add(ItemMenu(
            Textos.T("Configurações do YouTube"), "\uE713", (_, _) => AbrirConfiguracoesDoYouTube()));
        menu.Items.Add(ItemMenu(
            Textos.T("Sair da conta"), "\uF3B1", (_, _) => { _ = SairDaContaAsync(); }));

        menu.Items.Add(new Separator());

        // ajustes do app
        var tituloAjustes = ItemMenu(Textos.T("Configurações do aplicativo"), habilitado: false);
        tituloAjustes.FontWeight = FontWeights.SemiBold;
        menu.Items.Add(tituloAjustes);

        // abas na barra
        var abas = ItemMenu(Textos.T("Abas na barra"), "\uE8FD");
        foreach (var secao in Abas.Todas)
        {
            var fixa = secao.Caminho == Abas.CaminhoInscricoes;
            var caminho = secao.Caminho;
            var item = ItemMenu(
                Textos.T(secao.Nome),
                secao.Glifo,
                (_, _) => { if (!fixa) AlternarAba(caminho); },
                marcado: fixa || !ocultas.Contains(caminho),
                habilitado: !fixa);
            if (fixa)
                item.ToolTip = Textos.T("Inscrições fica sempre na barra");
            abas.Items.Add(item);
        }
        menu.Items.Add(abas);

        // tema
        var temas = ItemMenu(Textos.T("Tema"), "\uE790");
        temas.Items.Add(ItemMenu(
            Textos.T("Escuro"), null, (_, _) => EscolherTema(false), marcado: !_claro));
        temas.Items.Add(ItemMenu(
            Textos.T("Claro"), null, (_, _) => EscolherTema(true), marcado: _claro));
        menu.Items.Add(temas);

        // idioma
        var idiomas = ItemMenu(Textos.T("Idioma"), "\uE774");
        idiomas.Items.Add(ItemMenu(
            Textos.T("Automático (do Windows)"), null,
            (_, _) => EscolherIdioma("auto"),
            marcado: Preferencias.Atual.Idioma == "auto"));
        idiomas.Items.Add(new Separator());
        idiomas.Items.Add(ItemMenu(
            "Português (Brasil)", null, (_, _) => EscolherIdioma("pt-BR"),
            marcado: Preferencias.Atual.Idioma == "pt-BR"));
        idiomas.Items.Add(ItemMenu(
            "English", null, (_, _) => EscolherIdioma("en"),
            marcado: Preferencias.Atual.Idioma == "en"));
        idiomas.Items.Add(ItemMenu(
            "Español", null, (_, _) => EscolherIdioma("es"),
            marcado: Preferencias.Atual.Idioma == "es"));
        idiomas.Items.Add(ItemMenu(
            "中文（简体）", null, (_, _) => EscolherIdioma("zh-CN"),
            marcado: Preferencias.Atual.Idioma == "zh-CN"));
        menu.Items.Add(idiomas);

        var icone = ItemMenu(Textos.T("Ícone do aplicativo"), "\uE74C");
        icone.Items.Add(ItemMenu(
            Textos.T("Ícone do Brisa"), null, (_, _) => EscolherIconeAplicativo(false),
            marcado: !Preferencias.Atual.IconeYoutube));
        icone.Items.Add(ItemMenu(
            Textos.T("Ícone do YouTube"), null, (_, _) => EscolherIconeAplicativo(true),
            marcado: Preferencias.Atual.IconeYoutube));
        menu.Items.Add(icone);

        // coluna "A seguir" (recomendações ao lado dos comentários)
        menu.Items.Add(ItemMenu(
            Textos.T("Recomendações ao lado dos comentários"), "\uE7C4",
            (_, _) => AlternarRecomendacoes(),
            marcado: AseguirVisivel));

        // tamanho da interface
        var tamanho = ItemMenu(Textos.T("Tamanho da interface"), "\uE8E9");
        var rotulo = ItemMenu(
            Textos.Formatar("Tamanho: {0}%", (int)Math.Round(Preferencias.Atual.Zoom * 100)),
            habilitado: false);
        tamanho.Items.Add(rotulo);
        tamanho.Items.Add(new Separator());
        tamanho.Items.Add(ItemMenu(Textos.T("Aumentar"), null, (_, _) => AumentarZoom()));
        tamanho.Items.Add(ItemMenu(Textos.T("Diminuir"), null, (_, _) => DiminuirZoom()));
        tamanho.Items.Add(ItemMenu(Textos.T("Tamanho normal"), null, (_, _) => ZoomNormal()));
        menu.Items.Add(tamanho);

        // pré-carregar abas
        var pre = ItemMenu(Textos.T("Pré-carregar abas"), "\uE945");
        pre.Items.Add(ItemMenu(
            Textos.T("Desligado (carrega ao clicar)"), null,
            (_, _) => EscolherPreCarregar("desligado"),
            marcado: Preferencias.Atual.PreCarregar == "desligado"));
        pre.Items.Add(ItemMenu(
            TituloPrincipais(), null,
            (_, _) => EscolherPreCarregar("principais"),
            marcado: Preferencias.Atual.PreCarregar == "principais"));
        pre.Items.Add(ItemMenu(
            Textos.T("Todas as abas"), null,
            (_, _) => EscolherPreCarregar("todas"),
            marcado: Preferencias.Atual.PreCarregar == "todas"));
        pre.Items.Add(new Separator());
        pre.Items.Add(ItemMenu(
            Textos.T("Cada aba carregada usa de 400 a 650 MB de memória"),
            habilitado: false));
        menu.Items.Add(pre);

        menu.Items.Add(new Separator());

        menu.Items.Add(ItemMenu(
            Textos.T("Sobre o Brisa"), "\uE946", (_, _) => MostrarSobre()));
        menu.Items.Add(ItemMenu(
            Textos.T("Atalhos de teclado"), "\uE765", (_, _) => MostrarAtalhos()));
        menu.Items.Add(new Separator());
        menu.Items.Add(ItemMenu(
            Textos.T("Sair do Brisa"), "\uE8BB", (_, _) => Close()));

        return menu;
    }

    private static string TituloPrincipais()
    {
        var nomes = Abas.Todas.Take(4).Select(s => Textos.T(s.Nome)).ToList();
        var lista = nomes.Count > 1
            ? string.Join(", ", nomes.Take(nomes.Count - 1)) + " " + Textos.T("e") + " " + nomes[^1]
            : string.Join("", nomes);
        return Textos.T("Principais") + " (" + lista + ")";
    }

    private static MenuItem ItemMenu(
        string texto,
        string? glifo = null,
        RoutedEventHandler? clique = null,
        bool marcado = false,
        bool habilitado = true)
    {
        var item = new MenuItem
        {
            Header = texto,
            IsEnabled = habilitado,
        };

        // itens marcáveis de verdade (tema, idioma, abas, pré-carregar, recomendações)
        // mostram o marcador; os demais não mostram nada.
        if (marcado)
        {
            item.IsCheckable = true;
            item.IsChecked = true;
        }

        if (glifo is not null)
            item.Icon = IconeMenu(glifo);

        if (clique is not null)
            item.Click += clique;

        return item;
    }

    private static TextBlock IconeMenu(string glifo)
    {
        return new TextBlock
        {
            Text = glifo,
            FontFamily = (System.Windows.Media.FontFamily)Application.Current.Resources["FonteIcones"],
            FontSize = 13,
            Width = 16,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.92,
        };
    }

    internal static bool DeveMostrarEntrarNaConta(bool contaLogada, bool contaAtiva) =>
        !contaLogada && !contaAtiva;

    private bool AseguirVisivel =>
        !Preferencias.Atual.SemRecomendacoes && !Preferencias.Atual.SemASeguir;

    private void DefinirRecomendacoes(bool visivel)
    {
        Preferencias.Atual.SemRecomendacoes = !visivel;
        Preferencias.Atual.SemASeguir = !visivel;
        Preferencias.Atual.Salvar();
        AplicarRecomendacoes();
    }

    private void AlternarRecomendacoes() => DefinirRecomendacoes(!AseguirVisivel);

    private void AlternarASeguir() => DefinirRecomendacoes(!AseguirVisivel);

    private void AplicarRecomendacoes()
    {
        _ = ReinstalarScriptsAsync();
        ExecutarEmTodas(
            "window.telaRecomendacoes && window.telaRecomendacoes(" +
            (AseguirVisivel ? "true" : "false") + ")");
    }

    private void EscolherIconeAplicativo(bool youtube)
    {
        Preferencias.Atual.IconeYoutube = youtube;
        Preferencias.Atual.Salvar();
        AtualizarIconeAplicativo();
    }
}
