using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.CookiePolicy;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

namespace Velas.Web.Seguranca;

/// <summary>
/// Concentra a configuração de segurança da aplicação. Cada decisão está explicada em
/// docs/seguranca.md; mudanças aqui devem atualizar aquele documento.
/// </summary>
internal static class ConfiguracaoDeSeguranca
{
    public static WebApplicationBuilder AdicionarSeguranca(this WebApplicationBuilder builder)
    {
        var opcoes = builder.Configuration.GetSection(OpcoesDeSeguranca.Secao).Get<OpcoesDeSeguranca>()
            ?? new OpcoesDeSeguranca();
        builder.Services.Configure<OpcoesDeSeguranca>(builder.Configuration.GetSection(OpcoesDeSeguranca.Secao));

        // Kestrel: não anuncia o servidor e limita o tamanho do corpo (uploads terão limite próprio).
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = opcoes.TamanhoMaximoDoCorpoBytes;
        });

        // HTTPS obrigatório. HSTS de 1 ano em produção.
        builder.Services.AddHsts(hsts =>
        {
            hsts.MaxAge = TimeSpan.FromDays(365);
            hsts.IncludeSubDomains = true;
            hsts.Preload = false; // ligar só depois de confirmar o domínio definitivo
        });
        builder.Services.AddHttpsRedirection(https =>
            https.RedirectStatusCode = StatusCodes.Status308PermanentRedirect);

        // Proxy reverso: só confia em X-Forwarded-* vindos de proxies listados explicitamente.
        builder.Services.Configure<ForwardedHeadersOptions>(fwd =>
        {
            fwd.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            fwd.ForwardLimit = 1;
            fwd.KnownProxies.Clear();
            fwd.KnownIPNetworks.Clear();
            foreach (var ip in opcoes.ProxiesConfiaveis)
            {
                fwd.KnownProxies.Add(IPAddress.Parse(ip));
            }
            foreach (var rede in opcoes.RedesDeProxiesConfiaveis)
            {
                fwd.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(rede));
            }
        });

        // Todos os cookies: Secure, HttpOnly e SameSite=Lax no mínimo.
        builder.Services.Configure<CookiePolicyOptions>(cookies =>
        {
            cookies.Secure = CookieSecurePolicy.Always;
            cookies.HttpOnly = HttpOnlyPolicy.Always;
            cookies.MinimumSameSitePolicy = SameSiteMode.Lax;
        });

        // Antiforgery (CSRF): cookie com prefixo __Host- (só HTTPS, só este host, path /).
        builder.Services.AddAntiforgery(af =>
        {
            af.Cookie.Name = "__Host-velas-af";
            af.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            af.Cookie.HttpOnly = true;
            af.Cookie.SameSite = SameSiteMode.Strict;
            af.HeaderName = "X-CSRF-TOKEN";
        });

        // Data Protection (chaves de cookies/tokens) é configurado em ConfiguracaoDoBanco:
        // as chaves ficam no PostgreSQL para sobreviver a reinícios do contêiner.

        // Rate limiting por IP: um limite global e um estrito para rotas sensíveis.
        builder.Services.AddRateLimiter(rl =>
        {
            rl.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            rl.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                RateLimitPartition.GetSlidingWindowLimiter(ChaveDoCliente(ctx), _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = opcoes.LimiteGlobalPorMinuto,
                    Window = TimeSpan.FromMinutes(1),
                    SegmentsPerWindow = 6,
                    QueueLimit = 0,
                }));
            // Conta só envios (POST): abrir a página de login não gasta tentativas.
            rl.AddPolicy(PoliticasDeLimite.Sensivel, ctx => !HttpMethods.IsPost(ctx.Request.Method)
                ? RateLimitPartition.GetNoLimiter("leitura")
                : RateLimitPartition.GetFixedWindowLimiter(ChaveDoCliente(ctx), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = opcoes.LimiteSensivelPorMinuto,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
            rl.OnRejected = (ctx, _) =>
            {
                if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
                {
                    ctx.HttpContext.Response.Headers.RetryAfter =
                        ((int)espera.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                return ValueTask.CompletedTask;
            };
        });

        return builder;
    }

    /// <summary>
    /// Pipeline de segurança. A ordem importa: proxy → erros → HSTS/HTTPS → cabeçalhos →
    /// cookies → roteamento → rate limit → autenticação → autorização.
    /// </summary>
    public static WebApplication UsarSeguranca(this WebApplication app)
    {
        app.UseForwardedHeaders();

        if (!app.Environment.IsDevelopment())
        {
            // Nunca exibe stack trace ao visitante; o detalhe fica só no log do servidor.
            app.UseExceptionHandler("/Error", createScopeForErrors: true);
            app.UseHsts();
        }

        app.UseHttpsRedirection();
        app.UseMiddleware<CabecalhosDeSegurancaMiddleware>();
        app.UseCookiePolicy();
        app.UseRouting();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        return app;
    }

    private static string ChaveDoCliente(HttpContext ctx) =>
        ctx.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";
}
