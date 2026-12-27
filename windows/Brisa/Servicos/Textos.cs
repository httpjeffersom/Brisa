using System.Globalization;
using Brisa.Modelos;

namespace Brisa.Servicos;

public enum IdiomaApp
{
    Pt,
    En,
    Es,
    Zh,
}

/// <summary>
/// Textos da interface. A chave é sempre o texto em pt-BR; as colunas en/es
/// preservam o recurso de idiomas do original. O padrão do port é pt-BR.
/// </summary>
public static class Textos
{
    public static IdiomaApp Atual { get; private set; } = IdiomaApp.Pt;

    public static string Escolha
    {
        get => Preferencias.Atual.Idioma;
        set
        {
            Preferencias.Atual.Idioma = value;
            Preferencias.Atual.Salvar();
            DefinirEscolha(value);
        }
    }

    public static void Inicializar()
    {
        DefinirEscolha(Preferencias.Atual.Idioma);
    }

    public static void DefinirEscolha(string escolha)
    {
        Atual = escolha switch
        {
            "pt-BR" => IdiomaApp.Pt,
            "en" => IdiomaApp.En,
            "es" => IdiomaApp.Es,
            "zh-CN" or "zh" => IdiomaApp.Zh,
            _ => IdiomaDoWindows(),
        };

        var cultura = Atual switch
        {
            IdiomaApp.Pt => new CultureInfo("pt-BR"),
            IdiomaApp.En => new CultureInfo("en-US"),
            IdiomaApp.Es => new CultureInfo("es-ES"),
            _ => new CultureInfo("zh-CN"),
        };
        CultureInfo.DefaultThreadCurrentCulture = cultura;
        CultureInfo.DefaultThreadCurrentUICulture = cultura;
    }

    private static IdiomaApp IdiomaDoWindows()
    {
        var nome = CultureInfo.CurrentUICulture.Name.ToLowerInvariant();
        if (nome.StartsWith("pt", StringComparison.Ordinal)) return IdiomaApp.Pt;
        if (nome.StartsWith("es", StringComparison.Ordinal)) return IdiomaApp.Es;
        if (nome.StartsWith("zh", StringComparison.Ordinal)) return IdiomaApp.Zh;
        return IdiomaApp.En;
    }

    public static string NomeDoIdioma(IdiomaApp idioma) => idioma switch
    {
        IdiomaApp.Pt => "Português (Brasil)",
        IdiomaApp.En => "English",
        IdiomaApp.Es => "Español",
        _ => "中文（简体）",
    };

    /// <summary>Código hl do YouTube; null = automático (sem hl no cookie).</summary>
    public static string? CodigoYouTube()
    {
        switch (Preferencias.Atual.Idioma)
        {
            case "pt-BR": return "pt-BR";
            case "en":
                return CultureInfo.CurrentCulture.Name.EndsWith("-GB", StringComparison.OrdinalIgnoreCase)
                    ? "en-GB" : "en";
            case "es":
                return CultureInfo.CurrentCulture.Name.EndsWith("-ES", StringComparison.OrdinalIgnoreCase)
                    ? "es" : "es-419";
            case "zh-CN" or "zh": return "zh-CN";
            default: return null;
        }
    }

    public static string T(string pt) => Atual switch
    {
        IdiomaApp.Pt => pt,
        IdiomaApp.En => Traducoes.TryGetValue(pt, out var v) ? v.En : pt,
        IdiomaApp.Es => Traducoes.TryGetValue(pt, out var v) ? v.Es : pt,
        _ => TraducoesZh.TryGetValue(pt, out var zh) ? zh : pt,
    };

    public static string Formatar(string pt, params object[] valores)
        => string.Format(CultureInfo.CurrentCulture, T(pt), valores);

    public static Dictionary<string, string> TextosDaPagina() => Atual switch
    {
        IdiomaApp.Pt => new()
        {
            ["aSeguir"] = "A seguir",
            ["sair"] = "Sair do modo cinema (Esc)",
            ["voltar"] = "Voltar 10 segundos (←)",
            ["tocar"] = "Reproduzir ou pausar (espaço)",
            ["avancar"] = "Avançar 10 segundos (→)",
        },
        IdiomaApp.En => new()
        {
            ["aSeguir"] = "Up next",
            ["sair"] = "Exit cinema mode (Esc)",
            ["voltar"] = "Back 10 seconds (←)",
            ["tocar"] = "Play or pause (space)",
            ["avancar"] = "Forward 10 seconds (→)",
        },
        IdiomaApp.Es => new()
        {
            ["aSeguir"] = "A continuación",
            ["sair"] = "Salir del modo cine (Esc)",
            ["voltar"] = "Atrás 10 segundos (←)",
            ["tocar"] = "Reproducir o pausar (espacio)",
            ["avancar"] = "Adelante 10 segundos (→)",
        },
        _ => new()
        {
            ["aSeguir"] = "接下来",
            ["sair"] = "退出影院模式 (Esc)",
            ["voltar"] = "后退 10 秒 (←)",
            ["tocar"] = "播放或暂停 (空格)",
            ["avancar"] = "前进 10 秒 (→)",
        },
    };

    private static readonly Dictionary<string, (string En, string Es)> Traducoes = new()
    {
        // abas
        ["Inscrições"] = ("Subscriptions", "Suscripciones"),
        ["Assistir mais tarde"] = ("Watch later", "Ver más tarde"),
        ["Recomendados"] = ("Recommended", "Recomendados"),
        ["Histórico"] = ("History", "Historial"),
        ["Playlists"] = ("Playlists", "Listas"),
        ["Canais"] = ("Channels", "Canales"),
        ["Música"] = ("Music", "Música"),
        ["Inscrições fica sempre na barra"] = ("Subscriptions always stays in the bar", "Suscripciones siempre queda en la barra"),

        // barra
        ["Voltar"] = ("Back", "Atrás"),
        ["Avançar"] = ("Forward", "Adelante"),
        ["Buscar no YouTube"] = ("Search YouTube", "Buscar en YouTube"),
        ["Modo cinema"] = ("Cinema mode", "Modo cine"),
        ["Modo cinema: só o vídeo na janela (Ctrl+Shift+C)"] = ("Cinema mode: just the video in the window (Ctrl+Shift+C)", "Modo cine: solo el video en la ventana (Ctrl+Shift+C)"),
        ["Tema"] = ("Theme", "Tema"),
        ["Alternar modo claro e escuro"] = ("Switch between light and dark mode", "Cambiar entre modo claro y oscuro"),
        ["Conta"] = ("Account", "Cuenta"),
        ["Conta do YouTube"] = ("YouTube account", "Cuenta de YouTube"),
        ["Entrar na conta do Google"] = ("Sign in with Google", "Iniciar sesión con Google"),
        ["Trocar de conta"] = ("Switch account", "Cambiar de cuenta"),
        ["Notificações"] = ("Notifications", "Notificaciones"),
        ["Configurações do YouTube"] = ("YouTube settings", "Configuración de YouTube"),
        ["Sair da conta"] = ("Sign out", "Cerrar sesión"),
        ["Saindo da conta…"] = ("Signing out…", "Cerrando sesión…"),
        ["Minimizar"] = ("Minimize", "Minimizar"),
        ["Maximizar"] = ("Maximize", "Maximizar"),
        ["Restaurar"] = ("Restore", "Restaurar"),
        ["Fechar"] = ("Close", "Cerrar"),

        // ajustes
        ["Configurações do aplicativo"] = ("App settings", "Ajustes de la app"),
        ["Abas na barra"] = ("Tabs in the bar", "Pestañas en la barra"),
        ["Escuro"] = ("Dark", "Oscuro"),
        ["Claro"] = ("Light", "Claro"),
        ["Recomendações ao lado dos comentários"] = ("Recommendations next to comments", "Recomendaciones junto a los comentarios"),
        ["A seguir"] = ("Up next", "A continuación"),
        ["Tamanho: {0}%"] = ("Size: {0}%", "Tamaño: {0}%"),
        ["Aumentar"] = ("Zoom in", "Ampliar"),
        ["Diminuir"] = ("Zoom out", "Reducir"),
        ["Tamanho normal"] = ("Actual size", "Tamaño real"),
        ["Tamanho da interface"] = ("Interface size", "Tamaño de la interfaz"),
        ["Desligado (carrega ao clicar)"] = ("Off (loads when clicked)", "Desactivado (carga al hacer clic)"),
        ["Principais"] = ("Main tabs", "Principales"),
        ["Todas as abas"] = ("All tabs", "Todas las pestañas"),
        ["e"] = ("and", "y"),
        ["Cada aba carregada usa de 400 a 650 MB de memória"] = ("Each loaded tab uses about 400 to 650 MB of memory", "Cada pestaña cargada usa unos 400 a 650 MB de memoria"),
        ["Pré-carregar abas"] = ("Preload tabs", "Precargar pestañas"),
        ["Idioma"] = ("Language", "Idioma"),
        ["Automático (do Windows)"] = ("Automatic (Windows language)", "Automático (idioma de Windows)"),
        ["Sobre o Brisa"] = ("About Brisa", "Acerca de Brisa"),
        ["Atalhos de teclado"] = ("Keyboard shortcuts", "Atajos de teclado"),
        ["Sair do Brisa"] = ("Quit Brisa", "Salir de Brisa"),

        // sobre
        ["Um jeito calmo de assistir YouTube no Windows."] = ("A calm way to watch YouTube on Windows.", "Una forma tranquila de ver YouTube en Windows."),
        ["Versão {0} para Windows"] = ("Version {0} for Windows", "Versión {0} para Windows"),
        ["Código aberto, licença MIT."] = ("Open source, MIT license.", "Código abierto, licencia MIT."),
        ["Os dados de navegação ficam somente neste computador. O Brisa não coleta nem envia dados."] = ("Browsing data stays only on this computer. Brisa collects and sends nothing.", "Los datos de navegación quedan solo en este equipo. Brisa no recopila ni envía datos."),
        ["Não é afiliado ao YouTube nem ao Google. YouTube é marca do Google LLC."] = ("Not affiliated with YouTube or Google. YouTube is a trademark of Google LLC.", "No está afiliado a YouTube ni a Google. YouTube es una marca de Google LLC."),

        // atalhos
        ["Abre as abas na ordem da barra"] = ("Opens the tabs in bar order", "Abre las pestañas en el orden de la barra"),
        ["Busca"] = ("Search", "Buscar"),
        ["Volta e avança"] = ("Back and forward", "Atrás y adelante"),
        ["Recarrega a página"] = ("Reloads the page", "Vuelve a cargar la página"),
        ["Só o vídeo na janela"] = ("Just the video in the window", "Solo el video en la ventana"),
        ["Aumenta, diminui e volta o tamanho da interface"] = ("Zoom in, zoom out and reset interface size", "Amplía, reduce y restaura el tamaño de la interfaz"),
        ["Tela cheia"] = ("Full screen", "Pantalla completa"),
        ["Preencher a tela (Ctrl+Shift+C)"] = ("Fill the screen (Ctrl+Shift+C)", "Llenar la pantalla (Ctrl+Shift+C)"),
        ["Sai do modo cinema ou da tela cheia"] = ("Exits cinema mode or full screen", "Sale del modo cine o de pantalla completa"),
        ["No modo cinema: espaço pausa, ← e → pulam 10 segundos e Esc sai."] = ("In cinema mode: space pauses, ← and → skip 10 seconds and Esc exits.", "En modo cine: espacio pausa, ← y → saltan 10 segundos y Esc sale."),
        ["Atalhos"] = ("Shortcuts", "Atajos"),

        // carregamento e erros
        ["Carregando o YouTube…"] = ("Loading YouTube…", "Cargando YouTube…"),
        ["Carregando o YouTube Music…"] = ("Loading YouTube Music…", "Cargando YouTube Music…"),
        ["Carregando o YouTube."] = ("Loading YouTube…", "Cargando YouTube…"),
        ["Carregando o YouTube Music."] = ("Loading YouTube Music…", "Cargando YouTube Music…"),
        ["Abrindo o Brisa…"] = ("Opening Brisa…", "Abriendo Brisa…"),
        ["Não foi possível carregar. Verifique sua conexão."] = ("Could not load. Check your connection.", "No se pudo cargar. Revisa tu conexión."),
        ["Tentar novamente"] = ("Try again", "Intentar de nuevo"),
        ["Não foi possível iniciar o Brisa"] = ("Could not start Brisa", "No se pudo iniciar Brisa"),
        ["O Microsoft Edge WebView2 Runtime é necessário para o Brisa abrir o YouTube."] = ("Microsoft Edge WebView2 Runtime is required for Brisa to open YouTube.", "Microsoft Edge WebView2 Runtime es necesario para que Brisa abra YouTube."),
        ["Instalar o WebView2"] = ("Install WebView2", "Instalar WebView2"),
        ["Erro inesperado"] = ("Unexpected error", "Error inesperado"),
        ["Ocorreu um erro inesperado no Brisa."] = ("An unexpected error occurred in Brisa.", "Se produjo un error inesperado en Brisa."),
        ["Copiar detalhes"] = ("Copy details", "Copiar detalles"),
        ["O aplicativo será encerrado."] = ("The app will close.", "La aplicación se cerrará."),

        // janela
        ["Brisa"] = ("Brisa", "Brisa"),
        ["Página inicial"] = ("Home", "Inicio"),
        ["Ícone do aplicativo"] = ("App icon", "Icono de la aplicación"),
        ["Ícone do Brisa"] = ("Brisa icon", "Icono de Brisa"),
        ["Ícone do YouTube"] = ("YouTube icon", "Icono de YouTube"),
    };

    private static readonly Dictionary<string, string> TraducoesZh = new()
    {
        ["Inscrições"] = "订阅",
        ["Assistir mais tarde"] = "稍后观看",
        ["Recomendados"] = "推荐",
        ["Histórico"] = "历史记录",
        ["Playlists"] = "播放列表",
        ["Canais"] = "频道",
        ["Música"] = "音乐",
        ["Inscrições fica sempre na barra"] = "订阅始终显示在栏中",
        ["Voltar"] = "后退",
        ["Avançar"] = "前进",
        ["Buscar no YouTube"] = "搜索 YouTube",
        ["Modo cinema"] = "影院模式",
        ["Modo cinema: só o vídeo na janela (Ctrl+Shift+C)"] = "影院模式：窗口中仅显示视频 (Ctrl+Shift+C)",
        ["Tema"] = "主题",
        ["Alternar modo claro e escuro"] = "切换浅色和深色模式",
        ["Conta"] = "账户",
        ["Conta do YouTube"] = "YouTube 账户",
        ["Entrar na conta do Google"] = "使用 Google 账号登录",
        ["Trocar de conta"] = "切换账号",
        ["Notificações"] = "通知",
        ["Configurações do YouTube"] = "YouTube 设置",
        ["Sair da conta"] = "退出账号",
        ["Saindo da conta…"] = "正在退出账号…",
        ["Minimizar"] = "最小化",
        ["Maximizar"] = "最大化",
        ["Restaurar"] = "还原",
        ["Fechar"] = "关闭",
        ["Configurações do aplicativo"] = "应用设置",
        ["Abas na barra"] = "栏中的标签页",
        ["Escuro"] = "深色",
        ["Claro"] = "浅色",
        ["Recomendações ao lado dos comentários"] = "在评论旁显示推荐内容",
        ["A seguir"] = "接下来",
        ["Tamanho: {0}%"] = "缩放：{0}%",
        ["Aumentar"] = "放大",
        ["Diminuir"] = "缩小",
        ["Tamanho normal"] = "恢复默认大小",
        ["Tamanho da interface"] = "界面大小",
        ["Desligado (carrega ao clicar)"] = "关闭（点击时加载）",
        ["Principais"] = "主要标签页",
        ["Todas as abas"] = "所有标签页",
        ["e"] = "和",
        ["Cada aba carregada usa de 400 a 650 MB de memória"] = "每个已加载的标签页约占用 400 至 650 MB 内存",
        ["Pré-carregar abas"] = "预加载标签页",
        ["Idioma"] = "语言",
        ["Automático (do Windows)"] = "自动（Windows 语言）",
        ["Sobre o Brisa"] = "关于 Brisa",
        ["Atalhos de teclado"] = "键盘快捷键",
        ["Sair do Brisa"] = "退出 Brisa",
        ["Um jeito calmo de assistir YouTube no Windows."] = "在 Windows 上轻松观看 YouTube。",
        ["Versão {0} para Windows"] = "Windows 版本 {0}",
        ["Código aberto, licença MIT."] = "开源软件，MIT 许可证。",
        ["Os dados de navegação ficam somente neste computador. O Brisa não coleta nem envia dados."] = "浏览数据仅保存在此电脑上。Brisa 不会收集或发送数据。",
        ["Não é afiliado ao YouTube nem ao Google. YouTube é marca do Google LLC."] = "与 YouTube 或 Google 无关联。YouTube 是 Google LLC 的商标。",
        ["Abre as abas na ordem da barra"] = "按栏中的顺序打开标签页",
        ["Busca"] = "搜索",
        ["Volta e avança"] = "后退和前进",
        ["Recarrega a página"] = "重新加载页面",
        ["Só o vídeo na janela"] = "窗口中仅显示视频",
        ["Aumenta, diminui e volta o tamanho da interface"] = "放大、缩小或恢复界面大小",
        ["Tela cheia"] = "全屏",
        ["Preencher a tela (Ctrl+Shift+C)"] = "铺满屏幕 (Ctrl+Shift+C)",
        ["Sai do modo cinema ou da tela cheia"] = "退出影院模式或全屏",
        ["No modo cinema: espaço pausa, ← e → pulam 10 segundos e Esc sai."] = "影院模式下：空格键暂停，← 和 → 快进或后退 10 秒，Esc 退出。",
        ["Atalhos"] = "快捷键",
        ["Carregando o YouTube…"] = "正在加载 YouTube…",
        ["Carregando o YouTube Music…"] = "正在加载 YouTube Music…",
        ["Carregando o YouTube."] = "正在加载 YouTube…",
        ["Carregando o YouTube Music."] = "正在加载 YouTube Music…",
        ["Abrindo o Brisa…"] = "正在打开 Brisa…",
        ["Não foi possível carregar. Verifique sua conexão."] = "无法加载。请检查网络连接。",
        ["Tentar novamente"] = "重试",
        ["Não foi possível iniciar o Brisa"] = "无法启动 Brisa",
        ["O Microsoft Edge WebView2 Runtime é necessário para o Brisa abrir o YouTube."] = "Brisa 需要 Microsoft Edge WebView2 Runtime 才能打开 YouTube。",
        ["Instalar o WebView2"] = "安装 WebView2",
        ["Erro inesperado"] = "意外错误",
        ["Ocorreu um erro inesperado no Brisa."] = "Brisa 发生意外错误。",
        ["Copiar detalhes"] = "复制详细信息",
        ["O aplicativo será encerrado."] = "应用即将关闭。",
        ["Brisa"] = "Brisa",
        ["Página inicial"] = "主页",
        ["Ícone do aplicativo"] = "应用图标",
        ["Ícone do Brisa"] = "Brisa 图标",
        ["Ícone do YouTube"] = "YouTube 图标",
    };
}
