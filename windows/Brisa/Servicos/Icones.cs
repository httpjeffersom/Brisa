using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Brisa.Servicos;

public static class Icones
{
    public static ImageSource CriarYoutube()
    {
        var desenho = new DrawingVisual();
        using (var contexto = desenho.RenderOpen())
        {
            contexto.DrawRoundedRectangle(
                new SolidColorBrush(Color.FromRgb(255, 0, 0)),
                null,
                new Rect(3, 12, 58, 40),
                12,
                12);
            // triângulo centralizado no retângulo vermelho (centro em 32,32)
            contexto.DrawGeometry(
                Brushes.White,
                null,
                Geometry.Parse("M 23.5,20 L 40.5,32 L 23.5,44 Z"));
        }

        var imagem = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
        imagem.Render(desenho);
        imagem.Freeze();
        return imagem;
    }
}
