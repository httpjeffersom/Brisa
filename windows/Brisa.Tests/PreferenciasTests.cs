using Brisa.Modelos;
using Xunit;

namespace Brisa.Tests;

public class PreferenciasTests
{
    [Fact]
    public void Normalizar_AjustaValoresInvalidosELimites()
    {
        var prefs = new Preferencias
        {
            Idioma = "pt",
            PreCarregar = "invalido",
            Zoom = 5.0,
            AbasOcultas = new List<string> { "/", "/", "/feed/playlists" },
            JanelaLargura = 100,
            JanelaAltura = 100,
        };

        prefs.Normalizar();

        Assert.Equal("pt-BR", prefs.Idioma);
        Assert.Equal("desligado", prefs.PreCarregar);
        Assert.Equal(2.0, prefs.Zoom);
        Assert.Equal(new[] { "/", "/feed/playlists" }, prefs.AbasOcultas);
        Assert.Equal(1440, prefs.JanelaLargura);
        Assert.Equal(900, prefs.JanelaAltura);
    }

    [Fact]
    public void Normalizar_IdiomaDesconhecidoViraAutoEZoomNaNViraUm()
    {
        var prefs = new Preferencias
        {
            Idioma = "fr-FR",
            Zoom = double.NaN,
        };

        prefs.Normalizar();

        Assert.Equal("auto", prefs.Idioma);
        Assert.Equal(1.0, prefs.Zoom);
    }
}
