using Brisa.Modelos;

namespace Brisa.Modelos;

public sealed record Secao(string Nome, string Glifo, string Caminho);

/// <summary>
/// Constantes e regras de navegação do original: site, aba inicial, hosts que
/// abrem dentro do app e os endereços de cada aba.
/// </summary>
public static class Abas
{
    public const string Site = "https://www.youtube.com";
    public const string CaminhoInscricoes = "/feed/subscriptions";
    public const string CaminhoMusica = "https://music.youtube.com/";

    public static readonly Secao[] Todas =
    {
        new("Inscrições", "\uE714", CaminhoInscricoes),
        new("Assistir mais tarde", "\uE823", "/playlist?list=WL"),
        new("Recomendados", "\uE735", "/"),
        new("Histórico", "\uE81C", "/feed/history"),
        new("Playlists", "\uE8FD", "/feed/playlists"),
        new("Canais", "\uE716", "/feed/channels"),
        new("Música", "\uE8D6", CaminhoMusica),
    };

    public static string Endereco(string caminho) =>
        caminho.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? caminho : Site + caminho;

    public static bool EhMusica(string caminhoOuUrl) =>
        caminhoOuUrl.StartsWith(CaminhoMusica, StringComparison.OrdinalIgnoreCase) ||
        Uri.TryCreate(caminhoOuUrl, UriKind.Absolute, out var u) &&
        string.Equals(u.Host, "music.youtube.com", StringComparison.OrdinalIgnoreCase);

    public static bool HostInterno(string? host)
    {
        if (string.IsNullOrWhiteSpace(host)) return false;
        var h = host.ToLowerInvariant();
        string[] dentro =
        {
            "youtube.com", "google.com", "google.com.br", "gstatic.com", "googleusercontent.com",
            "youtube-nocookie.com", "ytimg.com", "googlevideo.com", "gg.google.com",
        };
        return dentro.Any(d => h == d || h.EndsWith("." + d, StringComparison.Ordinal));
    }

    public static bool EhYoutube(string? urlOuHost)
    {
        if (string.IsNullOrWhiteSpace(urlOuHost)) return false;
        var h = urlOuHost.Trim().ToLowerInvariant();
        if (Uri.TryCreate(h, UriKind.Absolute, out var u) && !string.IsNullOrEmpty(u.Host))
            h = u.Host.ToLowerInvariant();
        return h == "youtube.com" || h.EndsWith(".youtube.com", StringComparison.Ordinal);
    }

    public static List<Secao> Visiveis(Preferencias preferencias) =>
        Todas.Where(s => s.Caminho == CaminhoInscricoes || !preferencias.AbasOcultas.Contains(s.Caminho)).ToList();

    public static string CaminhoDaUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return "";
        return u.AbsolutePath + (string.IsNullOrEmpty(u.Query) ? "" : u.Query);
    }
}
