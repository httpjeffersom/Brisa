using Brisa.Servicos;
using Xunit;

namespace Brisa.Tests;

public class SegurancaTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=abc", "teatro", false, true)]
    [InlineData("https://www.youtube.com/watch?v=abc", "sairCinema", false, true)]
    [InlineData("https://www.youtube.com/watch?v=abc", "telaCheia", false, true)]
    [InlineData("https://www.youtube.com/watch?v=abc", "controles", false, true)]
    [InlineData("https://www.youtube.com/watch?v=abc", "atalho", false, false)]
    [InlineData("https://www.youtube.com/watch?v=abc", "atalho", true, true)]
    [InlineData("https://music.youtube.com/", "telaCheia", true, false)]
    [InlineData("https://accounts.google.com/", "telaCheia", true, false)]
    [InlineData("https://lh3.googleusercontent.com/a/avatar", "atalho", true, false)]
    [InlineData("https://youtube.com.evil.com/", "sairCinema", true, false)]
    [InlineData(null, "sairCinema", true, false)]
    [InlineData("https://www.youtube.com/", "desconhecida", true, false)]
    public void MensagemPermitida_ValidaOrigemEAcao(
        string? origem, string? acao, bool fallbackAtalhosJs, bool esperado)
    {
        Assert.Equal(esperado, MainWindow.MensagemPermitida(origem, acao, fallbackAtalhosJs));
    }

    [Theory]
    [InlineData("https://example.com/pagina?token=segredo#topo", "https://example.com/pagina")]
    [InlineData("https://www.youtube.com/redirect?q=https%3A%2F%2Fevil.com", "https://www.youtube.com/redirect")]
    [InlineData("mailto:usuario@example.com?subject=oi", "mailto:(omitido)")]
    [InlineData("invalido", "(url inválida)")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void SanitizarUrl_RemoveQueryFragmentoEEmail(string? url, string esperado)
    {
        Assert.Equal(esperado, Registro.SanitizarUrl(url));
    }
}
