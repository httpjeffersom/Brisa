using Brisa.Modelos;
using Xunit;

namespace Brisa.Tests;

public class AbasTests
{
    [Theory]
    [InlineData("youtube.com", true)]
    [InlineData("www.youtube.com", true)]
    [InlineData("music.youtube.com", true)]
    [InlineData("accounts.google.com", true)]
    [InlineData("google.com.br", true)]
    [InlineData("lh3.googleusercontent.com", true)]
    [InlineData("i.ytimg.com", true)]
    [InlineData("youtube.com.evil.com", false)]
    [InlineData("notyoutube.com", false)]
    [InlineData("example.com", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void HostInterno_ValidaHostsCorretamente(string? host, bool esperado)
    {
        Assert.Equal(esperado, Abas.HostInterno(host));
    }

    [Theory]
    [InlineData("youtube.com", true)]
    [InlineData("www.youtube.com", true)]
    [InlineData("music.youtube.com", true)]
    [InlineData("https://www.youtube.com/feed/subscriptions", true)]
    [InlineData("https://accounts.google.com/ServiceLogin", false)]
    [InlineData("https://youtube.com.evil.com/", false)]
    [InlineData("", false)]
    public void EhYoutube_ValidaUrlsEHosts(string urlOuHost, bool esperado)
    {
        Assert.Equal(esperado, Abas.EhYoutube(urlOuHost));
    }

    [Fact]
    public void Visiveis_SempreMantemInscricoesERespeitaOcultas()
    {
        var prefs = new Preferencias
        {
            AbasOcultas = new List<string>
            {
                Abas.CaminhoInscricoes,
                "/",
                "/feed/playlists",
                Abas.CaminhoMusica,
            },
        };

        var visiveis = Abas.Visiveis(prefs).Select(s => s.Caminho).ToList();

        Assert.Equal(
            new[] { "/feed/subscriptions", "/playlist?list=WL", "/feed/history", "/feed/channels" },
            visiveis);
    }

    [Theory]
    [InlineData("https://www.youtube.com/feed/subscriptions", "/feed/subscriptions")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "/watch?v=dQw4w9WgXcQ")]
    [InlineData("invalid", "")]
    [InlineData(null, "")]
    public void CaminhoDaUrl_ExtraiCaminhoEQuery(string? url, string esperado)
    {
        Assert.Equal(esperado, Abas.CaminhoDaUrl(url));
    }
}
