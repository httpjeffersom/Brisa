using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using Brisa.Modelos;
using Brisa.Servicos;

namespace Brisa;

/// <summary>
/// Ponto de entrada do Brisa para Windows. Cuida do idioma, do tema inicial, do
/// identificador do app na barra de tarefas e de mostrar um aviso amigável quando
/// algo dá errado (sem fechar a janela de surpresa).
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Interop.DefinirAppUserModelId("Brisa.YouTube");

        try
        {
            Registro.LimparVestigiosLegados();
            Preferencias.RemoverVestigiosLegados();
        }
        catch
        {
            // melhor esforço: nunca impede a abertura
        }

        try
        {
            Textos.Inicializar();
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao iniciar os textos; seguindo em pt-BR.", ex);
            CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("pt-BR");
            CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("pt-BR");
        }

        // cai no tema escolhido (padrão: escuro, como no original)
        try
        {
            Tema.Aplicar(!Preferencias.Atual.TemaClaro, mica: false);
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao preparar o tema inicial.", ex);
        }

        DispatcherUnhandledException += AoDarErro;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Registro.Escrever("Erro não tratado.", args.ExceptionObject as Exception);

        var janela = new MainWindow();
        MainWindow = janela;
        janela.Show();
    }

    private void AoDarErro(object? remetente, DispatcherUnhandledExceptionEventArgs e)
    {
        Registro.Escrever("Erro inesperado na interface.", e.Exception);

        // um erro numa ação isolada (uma página que não carregou, por exemplo) não deve
        // derrubar o app inteiro; só avisa uma vez e segue.
        e.Handled = true;
        try
        {
            MessageBox.Show(
                Textos.T("Ocorreu um erro inesperado no Brisa.") + "\n\n" + e.Exception.Message,
                Textos.T("Erro inesperado"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        catch
        {
            // sem interface para avisar; o registro já guardou o detalhe
        }
    }
}
