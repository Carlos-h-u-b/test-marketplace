namespace Velas.Web.Seguranca;

/// <summary>
/// Adiciona cabeçalhos de segurança a todas as respostas (páginas, arquivos estáticos e erros).
/// </summary>
internal sealed class CabecalhosDeSegurancaMiddleware
{
    private readonly RequestDelegate _proximo;
    private readonly string _csp;

    public CabecalhosDeSegurancaMiddleware(RequestDelegate proximo, IWebHostEnvironment ambiente, IConfiguration configuracao)
    {
        _proximo = proximo;
        string[] destinos = ConfiguracaoDeIdentidade.GoogleConfigurado(configuracao) ? ["https://accounts.google.com"] : [];
        _csp = PoliticaDeConteudo.Montar(ambiente.IsDevelopment(), destinos);
    }

    public Task InvokeAsync(HttpContext contexto)
    {
        contexto.Response.OnStarting(() =>
        {
            var h = contexto.Response.Headers;
            h.ContentSecurityPolicy = _csp;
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
            return Task.CompletedTask;
        });

        return _proximo(contexto);
    }
}
