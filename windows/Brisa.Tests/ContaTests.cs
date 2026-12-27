using Xunit;

namespace Brisa.Tests;

public class ContaTests
{
    [Theory]
    [InlineData("https://www.youtube.com/logout", true)]
    [InlineData("https://accounts.google.com/Logout", true)]
    [InlineData("https://accounts.google.com/signout/options", true)]
    [InlineData("https://www.youtube.com/feed/subscriptions", false)]
    [InlineData("https://accounts.google.com/ServiceLogin", false)]
    [InlineData("https://www.youtube.com/canal/logout-teste", false)]
    [InlineData("https://example.com/logout", false)]
    [InlineData("invalid", false)]
    public void EhEnderecoDeLogout_DetectaUrlsDeSaida(string url, bool esperado)
    {
        Assert.Equal(esperado, MainWindow.EhEnderecoDeLogout(url));
    }

    [Theory]
    [InlineData("youtube.com", true)]
    [InlineData(".youtube.com", true)]
    [InlineData("accounts.google.com", true)]
    [InlineData("google.com.br", true)]
    [InlineData("evilgoogle.com", false)]
    [InlineData("example.com", false)]
    public void DominioDeConta_ValidaDominiosGoogleEYouTube(string dominio, bool esperado)
    {
        Assert.Equal(esperado, MainWindow.DominioDeConta(dominio));
    }

    [Theory]
    [InlineData("https://lh3.googleusercontent.com/a/avatar", true)]
    [InlineData("//lh3.googleusercontent.com/a/avatar", true)]
    [InlineData("https://yt3.ggpht.com/ytc/avatar", true)]
    [InlineData("http://lh3.googleusercontent.com/a/avatar", false)]
    [InlineData("https://example.com/avatar.png", false)]
    [InlineData("https://googleusercontent.com.evil.com/a", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void EhUrlFotoContaValida_AceitaApenasHttpsDoGoogle(string? url, bool esperado)
    {
        var valida = MainWindow.EhUrlFotoContaValida(url, out var uri);
        Assert.Equal(esperado, valida);
        if (esperado)
            Assert.NotNull(uri);
        else
            Assert.Null(uri);
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    public void DeveMostrarEntrarNaConta_SomeQuandoLogado(bool contaLogada, bool contaAtiva, bool esperado)
    {
        Assert.Equal(esperado, MainWindow.DeveMostrarEntrarNaConta(contaLogada, contaAtiva));
    }
}
