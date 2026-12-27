using Brisa.Servicos;
using Xunit;

namespace Brisa.Tests;

public class NavegacaoTests
{
    [Fact]
    public void ResolverEndereco_ShortsValidoViraWatch()
    {
        var acao = MainWindow.ResolverEndereco(
            "https://www.youtube.com/shorts/abcDEF123_-",
            out var externo,
            out var substituir);

        Assert.Equal(MainWindow.AcaoEndereco.Substituir, acao);
        Assert.Null(externo);
        Assert.Equal("https://www.youtube.com/watch?v=abcDEF123_-", substituir);
    }

    [Fact]
    public void ResolverEndereco_ShortsInvalidoVoltaParaInscricoes()
    {
        var acao = MainWindow.ResolverEndereco(
            "https://www.youtube.com/shorts/invalido!@$",
            out _,
            out var substituir);

        Assert.Equal(MainWindow.AcaoEndereco.Substituir, acao);
        Assert.Equal("https://www.youtube.com/feed/subscriptions", substituir);
    }

    [Fact]
    public void ResolverEndereco_RedirectExtraiDestinoExterno()
    {
        var acao = MainWindow.ResolverEndereco(
            "https://www.youtube.com/redirect?q=https%3A%2F%2Fexample.com%2Fpagina",
            out var externo,
            out var substituir);

        Assert.Equal(MainWindow.AcaoEndereco.AbrirExterno, acao);
        Assert.Equal("https://example.com/pagina", externo?.AbsoluteUri);
        Assert.Null(substituir);
    }

    [Fact]
    public void ResolverEndereco_RedirectSemDestinoEhIgnorado()
    {
        var acao = MainWindow.ResolverEndereco(
            "https://www.youtube.com/redirect?event=video_description",
            out var externo,
            out var substituir);

        Assert.Equal(MainWindow.AcaoEndereco.Ignorar, acao);
        Assert.Null(externo);
        Assert.Null(substituir);
    }

    [Fact]
    public void ResolverEndereco_MailtoELinksExternosAbremNoNavegador()
    {
        Assert.Equal(
            MainWindow.AcaoEndereco.AbrirExterno,
            MainWindow.ResolverEndereco("mailto:contato@example.com", out _, out _));

        Assert.Equal(
            MainWindow.AcaoEndereco.AbrirExterno,
            MainWindow.ResolverEndereco("https://example.com/", out _, out _));
    }

    [Theory]
    [InlineData("about:blank")]
    [InlineData("data:text/plain,oi")]
    [InlineData("https://www.youtube.com/feed/subscriptions")]
    public void ResolverEndereco_PermiteEsquemasInternosEYouTube(string url)
    {
        Assert.Equal(
            MainWindow.AcaoEndereco.Permitir,
            MainWindow.ResolverEndereco(url, out _, out _));
    }

    [Theory]
    [InlineData("https://example.com/", true)]
    [InlineData("http://example.com/", true)]
    [InlineData("mailto:teste@example.com", true)]
    [InlineData("file:///C:/Windows/System32/cmd.exe", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("ms-settings:display", false)]
    public void EsquemaPermitido_BloqueiaEsquemasPerigosos(string url, bool esperado)
    {
        Assert.Equal(esperado, NavegadorExterno.EsquemaPermitido(new Uri(url)));
    }
}
