namespace Velas.Web.Seguranca;

/// <summary>
/// Monta o cabeçalho Content-Security-Policy (CSP).
/// </summary>
/// <remarks>
/// A política é restritiva por padrão: só recursos servidos pela própria loja, nenhum script
/// inline, nenhum <c>eval</c>, nenhuma incorporação da loja em iframes de terceiros.
/// Quando entrarem Mercado Pago, Cloudinary ou login com Google, cada origem nova deve ser
/// adicionada aqui de forma explícita e justificada em docs/seguranca.md.
/// </remarks>
internal static class PoliticaDeConteudo
{
    public static string Montar(bool desenvolvimento)
    {
        var diretivas = new List<string>
        {
            "default-src 'self'",
            "script-src 'self'",
            "style-src 'self'",
            "img-src 'self' data:",
            "font-src 'self'",
            // Blazor Server usa WebSocket na mesma origem; 'self' cobre wss:// do próprio host.
            desenvolvimento
                ? "connect-src 'self' ws://localhost:* wss://localhost:*"
                : "connect-src 'self'",
            "object-src 'none'",
            "base-uri 'self'",
            "form-action 'self'",
            "frame-ancestors 'none'",
            "frame-src 'none'",
            "manifest-src 'self'",
            "worker-src 'self'",
        };

        if (!desenvolvimento)
        {
            diretivas.Add("upgrade-insecure-requests");
        }

        return string.Join("; ", diretivas);
    }
}
