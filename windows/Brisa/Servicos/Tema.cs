using System.Windows;
using System.Windows.Media;

namespace Brisa.Servicos;

/// <summary>
/// Paleta Fluent do app. O original usava aparência clara/escura do macOS; aqui as
/// cores são atualizadas nos DynamicResource do WPF, mantendo a mesma lógica de tema.
/// </summary>
public static class Tema
{
    public static bool Escuro { get; private set; } = true;
    public static bool MicaAtivo { get; private set; }
    public static Color CorDeAcento { get; private set; } = Color.FromRgb(0x60, 0xCD, 0xFF);
    public static string AcentoRgb => $"{CorDeAcento.R}, {CorDeAcento.G}, {CorDeAcento.B}";

    public static System.Drawing.Color FundoDaPagina =>
        System.Drawing.Color.FromArgb(255, Fundo.R, Fundo.G, Fundo.B);

    public static Color Fundo { get; private set; } = Color.FromRgb(0x0F, 0x0F, 0x10);

    public static void Aplicar(bool escuro, bool mica)
    {
        Escuro = escuro;
        MicaAtivo = mica;

        var acentoBase = Interop.CorDeAcento();
        CorDeAcento = AjustarAcento(acentoBase, escuro);

        Color fundo, superficie, menu, hover, press, controle, controleHover,
              borda, bordaForte, texto, texto2, texto3, perigo,
              barraTopo, barraBase, fundoBusca, fundoNavegacao, trilhaAbas, abaSelecionada;

        if (escuro)
        {
            fundo = Color.FromRgb(0x0F, 0x0F, 0x10);
            // barra de vidro escura, no espírito da toolbar do macOS
            barraTopo = Color.FromRgb(0x30, 0x30, 0x33);
            barraBase = Color.FromRgb(0x25, 0x25, 0x28);
            fundoBusca = Color.FromArgb(0xE6, 0x1B, 0x1B, 0x1D);
            fundoNavegacao = Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF);
            trilhaAbas = Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF);
            abaSelecionada = Color.FromArgb(0x3A, 0xFF, 0xFF, 0xFF);
            superficie = Color.FromRgb(0x17, 0x17, 0x1A);
            menu = Color.FromArgb(0xF2, 0x1B, 0x1B, 0x1F);
            hover = Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF);
            press = Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF);
            controle = Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF);
            controleHover = Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF);
            borda = Color.FromArgb(0x17, 0xFF, 0xFF, 0xFF);
            bordaForte = Color.FromArgb(0x2B, 0xFF, 0xFF, 0xFF);
            texto = Colors.White;
            texto2 = Color.FromArgb(0xB3, 0xFF, 0xFF, 0xFF);
            texto3 = Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF);
            perigo = Color.FromRgb(0xFF, 0x99, 0xA4);
        }
        else
        {
            fundo = Color.FromRgb(0xF3, 0xF3, 0xF3);
            barraTopo = Color.FromRgb(0xF9, 0xF9, 0xF9);
            barraBase = Color.FromRgb(0xEE, 0xEE, 0xEE);
            fundoBusca = Color.FromArgb(0xFF, 0xFD, 0xFD, 0xFD);
            fundoNavegacao = Color.FromArgb(0xFF, 0xFD, 0xFD, 0xFD);
            trilhaAbas = Color.FromArgb(0xFF, 0xFD, 0xFD, 0xFD);
            abaSelecionada = Color.FromRgb(0xE7, 0xE7, 0xE9);
            superficie = Colors.White;
            menu = Color.FromArgb(0xFC, 0xFF, 0xFF, 0xFF);
            hover = Color.FromArgb(0x0F, 0x00, 0x00, 0x00);
            press = Color.FromArgb(0x1C, 0x00, 0x00, 0x00);
            controle = Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
            controleHover = Color.FromRgb(0xF7, 0xF7, 0xF7);
            borda = Color.FromArgb(0x18, 0x00, 0x00, 0x00);
            bordaForte = Color.FromArgb(0x2A, 0x00, 0x00, 0x00);
            texto = Color.FromRgb(0x1A, 0x1A, 0x1A);
            texto2 = Color.FromRgb(0x5E, 0x5E, 0x5E);
            texto3 = Color.FromRgb(0x8A, 0x8A, 0x8A);
            perigo = Color.FromRgb(0xC4, 0x2B, 0x1C);
        }

        Fundo = fundo;

        // um pouco de transparência quando o Mica está ativo: o papel de parede
        // aparece de leve atrás da barra, como o vidro da toolbar do macOS
        var alfa = mica ? (byte)0xE8 : (byte)0xFF;
        var gradiente = new LinearGradientBrush(
            Color.FromArgb(alfa, barraTopo.R, barraTopo.G, barraTopo.B),
            Color.FromArgb(alfa, barraBase.R, barraBase.G, barraBase.B),
            new Point(0.5, 0), new Point(0.5, 1));
        gradiente.Freeze();

        Definir("FundoJanelaBrush", fundo);
        DefinirPincel("FundoBarraBrush", gradiente);
        Definir("FundoBuscaBrush", fundoBusca);
        Definir("FundoNavegacaoBrush", fundoNavegacao);
        Definir("TrilhaAbasBrush", trilhaAbas);
        Definir("AbaSelecionadaBrush", abaSelecionada);
        Definir("SuperficieBrush", superficie);
        Definir("SuperficieMenuBrush", menu);
        Definir("SuperficieHoverBrush", hover);
        Definir("SuperficiePressBrush", press);
        Definir("ControleBrush", controle);
        Definir("ControleHoverBrush", controleHover);
        Definir("BordaBrush", borda);
        Definir("BordaForteBrush", bordaForte);
        Definir("TextoBrush", texto);
        Definir("TextoSecundarioBrush", texto2);
        Definir("TextoTerciarioBrush", texto3);
        Definir("AcentoBrush", CorDeAcento);
        Definir("AcentoSuaveBrush", ComAlfa(CorDeAcento, escuro ? (byte)0x2E : (byte)0x1C));
        Definir("AcentoHoverBrush", ComAlfa(CorDeAcento, escuro ? (byte)0x40 : (byte)0x2E));
        Definir("PerigoBrush", perigo);
        Definir("TextoSobreAcentoBrush", escuro ? Color.FromRgb(0x08, 0x13, 0x1A) : Colors.White);
    }

    public static Brush Pincel(Color cor)
    {
        var b = new SolidColorBrush(cor);
        b.Freeze();
        return b;
    }

    private static void Definir(string chave, Color cor)
    {
        var app = Application.Current;
        if (app is null) return;
        app.Resources[chave] = Pincel(cor);
    }

    private static void DefinirPincel(string chave, Brush pincel)
    {
        var app = Application.Current;
        if (app is null) return;
        app.Resources[chave] = pincel;
    }

    private static Color ComAlfa(Color cor, byte alfa) => Color.FromArgb(alfa, cor.R, cor.G, cor.B);

    private static Color AjustarAcento(Color cor, bool escuro)
    {
        var luminancia = (0.2126 * cor.R + 0.7152 * cor.G + 0.0722 * cor.B) / 255.0;
        if (escuro)
        {
            if (luminancia < 0.58)
            {
                var fator = Math.Min(0.75, (0.58 - luminancia) / 0.58);
                return Misturar(cor, Colors.White, fator);
            }

            return cor;
        }

        if (luminancia > 0.52)
        {
            var fator = Math.Min(0.7, (luminancia - 0.52) / 0.48);
            return Misturar(cor, Colors.Black, fator);
        }

        return cor;
    }

    private static Color Misturar(Color a, Color b, double fator)
    {
        fator = Math.Clamp(fator, 0, 1);
        return Color.FromRgb(
            (byte)(a.R + (b.R - a.R) * fator),
            (byte)(a.G + (b.G - a.G) * fator),
            (byte)(a.B + (b.B - a.B) * fator));
    }
}
