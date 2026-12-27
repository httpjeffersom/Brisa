using Xunit;

namespace Brisa.Tests;

public class MemoriaTests
{
    [Theory]
    [InlineData(false, false, false, false, true, true)]
    [InlineData(true, false, false, false, true, false)]   // aba atual
    [InlineData(false, true, false, false, true, false)]   // música tocando em segundo plano
    [InlineData(false, false, true, false, true, false)]   // ainda carregando
    [InlineData(false, false, false, true, true, false)]   // página caiu
    [InlineData(false, false, false, false, false, false)] // nunca carregou
    public void PodeSuspenderAba_RespeitaEstadoDaAba(
        bool ehAtual, bool ehMusica, bool carregando, bool caiu, bool jaCarregou, bool esperado)
    {
        Assert.Equal(
            esperado,
            MainWindow.PodeSuspenderAba(ehAtual, ehMusica, carregando, caiu, jaCarregou));
    }

    [Fact]
    public void PrecisaAtualizarAoVoltar_AtualizaAposDezMinutosNaUrlInicial()
    {
        var agora = DateTimeOffset.UtcNow;
        Assert.True(MainWindow.PrecisaAtualizarAoVoltar(
            ehMusica: false, caiu: false, naUrlInicial: true,
            ultimaAtualizacao: agora.AddMinutes(-10), agora: agora));
    }

    [Fact]
    public void PrecisaAtualizarAoVoltar_NaoAtualizaAntesDeDezMinutosOuForaDaUrlInicialOuMusica()
    {
        var agora = DateTimeOffset.UtcNow;
        Assert.False(MainWindow.PrecisaAtualizarAoVoltar(
            ehMusica: false, caiu: false, naUrlInicial: true,
            ultimaAtualizacao: agora.AddMinutes(-9), agora: agora));
        Assert.False(MainWindow.PrecisaAtualizarAoVoltar(
            ehMusica: false, caiu: false, naUrlInicial: false,
            ultimaAtualizacao: agora.AddMinutes(-30), agora: agora));
        Assert.False(MainWindow.PrecisaAtualizarAoVoltar(
            ehMusica: true, caiu: false, naUrlInicial: true,
            ultimaAtualizacao: agora.AddMinutes(-30), agora: agora));
        Assert.False(MainWindow.PrecisaAtualizarAoVoltar(
            ehMusica: false, caiu: false, naUrlInicial: true,
            ultimaAtualizacao: null, agora: agora));
    }
}
