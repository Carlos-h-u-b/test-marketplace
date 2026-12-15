using Velas.Infrastructure.Imagens;

namespace Velas.Web.Seguranca;

/// <summary>
/// Adiciona cabeçalhos de segurança a todas as respostas (páginas, arquivos estáticos e erros).
/// </summary>
internal sealed class CabecalhosDeSegurancaMiddleware
{
    private readonly RequestDelegate _proximo;
    private readonly string _csp;
    private readonly string _cspDoPainel;

    public CabecalhosDeSegurancaMiddleware(RequestDelegate proximo, IWebHostEnvironment ambiente, IConfiguration configuracao)
    {
        _proximo = proximo;
        string[] destinos = ConfiguracaoDeIdentidade.GoogleConfigurado(configuracao) ? ["https://accounts.google.com"] : [];
        // Fotos vêm do serviço de imagens próprio (outra origem): liberado só em img-src.
        string[] imagens = configuracao.GetSection("Imagens").Get<OpcoesDoServicoDeImagens>()?.OrigemPublica() is { } origem
            ? [origem]
            : [];
        _csp = PoliticaDeConteudo.Montar(ambiente.IsDevelopment(), destinos, origensDeImagem: imagens);
        _cspDoPainel = PoliticaDeConteudo.Montar(ambiente.IsDevelopment(), destinos, estilosInline: true, origensDeImagem: imagens);
    }

    public Task InvokeAsync(HttpContext contexto)
    {
        contexto.Response.OnStarting(() =>
        {
            var h = contexto.Response.Headers;
            h.ContentSecurityPolicy = Painel(contexto.Request.Path) ? _cspDoPainel : _csp;
            // Impede que o navegador "adivinhe" o tipo do conteúdo (MIME sniffing).
            h.XContentTypeOptions = "nosniff";
            // Redundante com frame-ancestors, mas cobre navegadores antigos (clickjacking).
            h.XFrameOptions = "DENY";
            // Não vaza caminho/parâmetros da URL para outros sites.
            h["Referrer-Policy"] = "strict-origin-when-cross-origin";
            // Desliga APIs do navegador que a loja não usa.
            h["Permissions-Policy"] =
                "accelerometer=(), camera=(), geolocation=(), gyroscope=(), magnetometer=(), " +
                "microphone=(), payment=(), usb=(), interest-cohort=()";
            // Isola a janela da loja de janelas abertas por outros sites (Spectre, tabnabbing).
            h["Cross-Origin-Opener-Policy"] = "same-origin";
            h["Cross-Origin-Resource-Policy"] = "same-origin";
            // Desativa o filtro XSS legado, que pode ser explorado; a proteção real é a CSP.
            h.XXSSProtection = "0";
            if (AreaPrivada(contexto.Request.Path))
            {
                // Painel e telas de conta: nada fica em cache (navegador, proxy ou CDN) nem é indexado.
                h.CacheControl = "no-store";
                h.Pragma = "no-cache";
                h["X-Robots-Tag"] = "noindex, nofollow";
            }
            return Task.CompletedTask;
        });

        return _proximo(contexto);
    }

    internal static bool Painel(PathString caminho) =>
        caminho.StartsWithSegments("/admin", StringComparison.OrdinalIgnoreCase);

    internal static bool AreaPrivada(PathString caminho) =>
        caminho.StartsWithSegments("/admin", StringComparison.OrdinalIgnoreCase) ||
        caminho.StartsWithSegments("/Account", StringComparison.OrdinalIgnoreCase);
}
