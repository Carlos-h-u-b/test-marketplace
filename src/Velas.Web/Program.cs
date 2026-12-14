using Velas.Web.Components;
using Velas.Web.Seguranca;

var builder = WebApplication.CreateBuilder(args);

builder.AdicionarSeguranca();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(circuito =>
        // Detalhes de exceções só vão para o navegador em desenvolvimento.
        circuito.DetailedErrors = builder.Environment.IsDevelopment());

builder.Services.AddHealthChecks();

var app = builder.Build();

app.UsarSeguranca();

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();
app.MapHealthChecks("/health").DisableRateLimiting();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

await app.RunAsync();

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
