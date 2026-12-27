using System.Runtime.InteropServices;
using System.Windows.Media;

namespace Brisa.Servicos;

/// <summary>Chamadas nativas do Windows usadas pelo chrome Fluent e pela tela cheia.</summary>
public static class Interop
{
    // ---------- DWM ----------
    public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    public const int DWMWA_USE_IMMERSIVE_DARK_MODE_ANTIGO = 19;
    public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    public const int DWMWA_BORDER_COLOR = 34;
    public const int DWMWA_SYSTEMBACKDROP_TYPE = 38;

    public const int DWMWCP_DEFAULT = 0;
    public const int DWMWCP_DONOTROUND = 1;
    public const int DWMWCP_ROUND = 2;

    public const int DWMSBT_AUTO = 0;
    public const int DWMSBT_NONE = 1;
    public const int DWMSBT_MAINWINDOW = 2; // Mica
    public const int DWMSBT_TRANSIENTWINDOW = 3; // Acrylic
    public const int DWMSBT_TABBEDWINDOW = 4;

    [StructLayout(LayoutKind.Sequential)]
    public struct MARGINS
    {
        public int cxLeftWidth;
        public int cxRightWidth;
        public int cyTopHeight;
        public int cyBottomHeight;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamanho);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS margens);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetColorizationColor(out uint cor, out bool opaco);

    [DllImport("dwmapi.dll")]
    private static extern int DwmIsCompositionEnabled(out bool habilitado);

    public static bool MicaDisponivel =>
        Environment.OSVersion.Platform == PlatformID.Win32NT &&
        Environment.OSVersion.Version.Build >= 22621;

    public static bool ComposicaoAtiva()
    {
        try
        {
            return DwmIsCompositionEnabled(out var ativa) == 0 && ativa;
        }
        catch
        {
            return false;
        }
    }

    public static bool AplicarBackdrop(IntPtr hwnd, bool escuro, bool mica)
    {
        if (hwnd == IntPtr.Zero) return false;

        try
        {
            var valorEscuro = escuro ? 1 : 0;
            if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref valorEscuro, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_ANTIGO, ref valorEscuro, sizeof(int));

            var canto = DWMWCP_ROUND;
            DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref canto, sizeof(int));

            if (!mica || !MicaDisponivel)
            {
                var semBackdrop = DWMSBT_NONE;
                DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref semBackdrop, sizeof(int));
                var zero = new MARGINS();
                DwmExtendFrameIntoClientArea(hwnd, ref zero);
                return false;
            }

            var tipo = DWMSBT_MAINWINDOW;
            var resultado = DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref tipo, sizeof(int));
            var margens = new MARGINS { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
            var extensao = DwmExtendFrameIntoClientArea(hwnd, ref margens);
            return resultado == 0 && extensao == 0;
        }
        catch (Exception ex)
        {
            Registro.Escrever("Falha ao aplicar o Mica; usando fundo sólido.", ex);
            return false;
        }
    }

    public static Color CorDeAcento()
    {
        try
        {
            if (DwmGetColorizationColor(out var valor, out _) == 0)
            {
                var cor = Color.FromRgb((byte)((valor >> 16) & 0xFF), (byte)((valor >> 8) & 0xFF), (byte)(valor & 0xFF));
                if (cor.R + cor.G + cor.B > 30)
                    return cor;
            }
        }
        catch
        {
            // usa o azul do Windows abaixo
        }

        return Color.FromRgb(0x00, 0x67, 0xC0);
    }

    // ---------- janela / monitor ----------
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    public const uint MONITOR_DEFAULTTONEAREST = 2;

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    // ---------- maximizar respeitando a barra de tarefas ----------

    public const int WM_GETMINMAXINFO = 0x0024;

    [StructLayout(LayoutKind.Sequential)]
    public struct PONTO
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MINMAXINFO
    {
        public PONTO ptReservado;
        public PONTO ptTamanhoMaximo;
        public PONTO ptPosicaoMaxima;
        public PONTO ptTamanhoMinimo;
        public PONTO ptTamanhoMaximoRastreio;
    }

    /// <summary>
    /// Sem estilo de janela o Windows maximiza sobre a barra de tarefas e sobra alguns
    /// pixels da moldura de redimensionar. Aqui o tamanho máximo passa a ser a área de
    /// trabalho do monitor (descontando a barra de tarefas e as barras do sistema).
    /// </summary>
    public static void AjustarMaximizado(IntPtr hwnd, IntPtr lParam)
    {
        if (hwnd == IntPtr.Zero || lParam == IntPtr.Zero) return;

        var monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        if (monitor == IntPtr.Zero) return;

        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(monitor, ref info)) return;

        var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
        mmi.ptPosicaoMaxima.X = info.rcWork.Left - info.rcMonitor.Left;
        mmi.ptPosicaoMaxima.Y = info.rcWork.Top - info.rcMonitor.Top;
        mmi.ptTamanhoMaximo.X = info.rcWork.Right - info.rcWork.Left;
        mmi.ptTamanhoMaximo.Y = info.rcWork.Bottom - info.rcWork.Top;
        Marshal.StructureToPtr(mmi, lParam, true);
    }

    public static bool ObterAreaDoMonitor(IntPtr hwnd, out RECT area, out double escala)
    {
        area = default;
        escala = 1.0;
        if (hwnd == IntPtr.Zero) return false;

        var monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        if (monitor == IntPtr.Zero) return false;

        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(monitor, ref info)) return false;

        area = info.rcMonitor;
        try
        {
            var dpi = GetDpiForWindow(hwnd);
            if (dpi > 0) escala = dpi / 96.0;
        }
        catch
        {
            escala = 1.0;
        }

        return true;
    }

    public static void TrazerParaFrente(IntPtr hwnd)
    {
        try
        {
            if (hwnd != IntPtr.Zero) SetForegroundWindow(hwnd);
        }
        catch
        {
            // sem problema
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

    public static void DefinirAppUserModelId(string id)
    {
        try
        {
            SetCurrentProcessExplicitAppUserModelID(id);
        }
        catch
        {
            // melhor esforço
        }
    }
}
