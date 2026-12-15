using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using MudBlazor.Services;
using Velas.Infrastructure.Dados;
using Velas.Infrastructure.Imagens;
using Velas.Web.Components;
using Velas.Web.Seguranca;

var builder = WebApplication.CreateBuilder(args);

// TLS com o banco é obrigatório fora do ambiente de desenvolvimento.
var exigirTlsNoBanco = !builder.Environment.IsDevelopment();

// "dotnet Velas.Web.dll migrar": aplica as migrações com o usuário migrador e encerra.
if (args.Contains("migrar", StringComparer.Ordinal))
{
    await Migrador.ExecutarAsync(builder.Configuration, exigirTlsNoBanco);
    return;
}

builder.AdicionarSeguranca();
builder.Services.AdicionarBanco(builder.Configuration, exigirTlsNoBanco);
builder.Services.AdicionarImagens(builder.Configuration);
builder.AdicionarIdentidade();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(circuito =>
        // Detalhes de exceções só vão para o navegador em desenvolvimento.
        circuito.DetailedErrors = builder.Environment.IsDevelopment());

// Componentes visuais do painel administrativo (só as páginas /admin carregam o MudBlazor).
builder.Services.AddMudServices();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<VelasDbContext>("banco", tags: ["pronto"]);

var app = builder.Build();

// "dotnet Velas.Web.dll promover-admin email@exemplo.com": dá o papel ADMIN a uma conta já confirmada.
// Com "--confirmar-email", confirma o e-mail da conta antes (primeiro admin, sem envio de e-mail ainda).
if (args is ["promover-admin", var emailDoAdmin, .. var opcoes])
{
    Environment.ExitCode = await AdministradorInicial.PromoverAsync(app.Services, emailDoAdmin, Console.Out,
        confirmarEmail: opcoes.Contains("--confirmar-email", StringComparer.Ordinal));
    return;
}

app.UsarSeguranca();

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();
// Qualquer POST com token antiforgery inválido para aqui com 400, antes de chegar a um endpoint.
app.Use(async (contexto, proximo) =>
{
    if (contexto.Features.Get<Microsoft.AspNetCore.Antiforgery.IAntiforgeryValidationFeature>() is { IsValid: false })
    {
        // Sem reexecutar a página de erro: ela voltaria a ler o formulário com o token inválido.
        if (contexto.Features.Get<Microsoft.AspNetCore.Diagnostics.IStatusCodePagesFeature>() is { } paginasDeStatus)
        {
            paginasDeStatus.Enabled = false;
        }
        contexto.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }
    await proximo(contexto);
});

app.MapStaticAssets();
// /health: o processo está vivo (não toca no banco). /health/pronto: consegue falar com o banco.
// As respostas trazem só "Healthy"/"Unhealthy", sem detalhes internos.
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false }).DisableRateLimiting();
app.MapHealthChecks("/health/pronto", new HealthCheckOptions { Predicate = c => c.Tags.Contains("pronto") }).DisableRateLimiting();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Endpoints extras das telas de conta (logout, login externo, passkeys, download de dados pessoais).
app.MapAdditionalIdentityEndpoints();

await app.RunAsync();

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
