using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Velas.Infrastructure.Dados;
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

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(circuito =>
        // Detalhes de exceções só vão para o navegador em desenvolvimento.
        circuito.DetailedErrors = builder.Environment.IsDevelopment());

builder.Services.AddHealthChecks()
    .AddDbContextCheck<VelasDbContext>("banco", tags: ["pronto"]);

var app = builder.Build();

app.UsarSeguranca();

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();
// /health: o processo está vivo (não toca no banco). /health/pronto: consegue falar com o banco.
// As respostas trazem só "Healthy"/"Unhealthy", sem detalhes internos.
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false }).DisableRateLimiting();
app.MapHealthChecks("/health/pronto", new HealthCheckOptions { Predicate = c => c.Tags.Contains("pronto") }).DisableRateLimiting();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

await app.RunAsync();

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
