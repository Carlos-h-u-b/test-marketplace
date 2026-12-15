using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Velas.Imagens;
using Velas.Imagens.Contratos;

var builder = WebApplication.CreateBuilder(args);
var opcoes = builder.Configuration.GetSection("Imagens").Get<OpcoesDoServico>() ?? new OpcoesDoServico();
if (string.IsNullOrWhiteSpace(opcoes.Pasta))
{
    throw new InvalidOperationException("Configure Imagens:Pasta (pasta do volume persistente).");
}
var segredos = opcoes.Segredos(); // falha na inicialização se o segredo estiver ausente ou fraco

builder.WebHost.ConfigureKestrel(k =>
{
    k.AddServerHeader = false;
    k.Limits.MaxRequestBodySize = ValidadorDeImagem.TamanhoMaximoBytes + 64 * 1024;
    k.Limits.MaxRequestHeadersTotalSize = 16 * 1024;
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(sp => new Acervo(opcoes.Pasta, sp.GetRequiredService<TimeProvider>()));
builder.Services.AddSingleton<IVerificadorDeRede>(new VerificadorPorPorta(opcoes.PortaInterna));
builder.Services.AddSingleton<FilaDeProcessamento>();
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
    foreach (var rede in opcoes.ProxiesConfiaveis)
    {
        o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(rede));
    }
});
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "?", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 600,
            Window = TimeSpan.FromMinutes(1),
        }));
});

var app = builder.Build();

// "dotnet Velas.Imagens.dll regerar-versoes": refaz as versões públicas a partir dos originais.
if (args.Contains("regerar-versoes", StringComparer.Ordinal))
{
    Environment.ExitCode = await Comandos.RegerarVersoesAsync(app.Services.GetRequiredService<Acervo>(), Console.Out);
    return;
}

app.UseForwardedHeaders();
app.Use(CabecalhosDeSeguranca.Aplicar);
app.UseRateLimiter();

app.MapGet("/saude", (Acervo acervo) => acervo.Gravavel() ? Results.Ok("ok") : Results.StatusCode(503))
    .DisableRateLimiting();

// ---------- Entrega pública ----------
app.MapGet("/v/{id}/{arquivo}", (string id, string arquivo, Acervo acervo, HttpContext ctx, IVerificadorDeRede rede) =>
{
    var versao = arquivo.EndsWith(".webp", StringComparison.Ordinal) ? arquivo[..^5] : null;
    if (versao is null || acervo.Versao(id, versao) is not { } caminho)
    {
        return Results.NotFound();
    }

    ctx.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
    // A loja (outra origem) precisa poder exibir a imagem.
    ctx.Response.Headers["Cross-Origin-Resource-Policy"] = "cross-origin";
    return Results.File(caminho, "image/webp",
        entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue($"\"{id}-{versao}\""),
        enableRangeProcessing: false);
});

// ---------- API interna (só pela porta interna e com assinatura) ----------
var interno = app.MapGroup("/interno")
    .DisableRateLimiting()
    .AddEndpointFilter(async (contexto, proximo) =>
    {
        var http = contexto.HttpContext;
        if (!http.RequestServices.GetRequiredService<IVerificadorDeRede>().Interna(http))
        {
            return Results.NotFound(); // pela porta pública a API interna nem "existe"
        }

        var corpo = await LeitorDeCorpo.LerAsync(http.Request, ValidadorDeImagem.TamanhoMaximoBytes, http.RequestAborted);
        if (corpo is null)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var relogio = http.RequestServices.GetRequiredService<TimeProvider>();
        var valida = AssinaturaInterna.Conferir(segredos, http.Request.Method, http.Request.Path + http.Request.QueryString,
            http.Request.Headers[AssinaturaInterna.CabecalhoData], http.Request.Headers[AssinaturaInterna.CabecalhoAssinatura],
            corpo, relogio.GetUtcNow());
        if (!valida)
        {
            Registro.AssinaturaInvalida(http.RequestServices.GetRequiredService<ILogger<Program>>(), http.Request.Method, http.Request.Path);
            return Results.Unauthorized();
        }

        http.Items[LeitorDeCorpo.Chave] = corpo;
        return await proximo(contexto);
    });

interno.MapPost("/fotos", async (HttpContext http, Acervo acervo, FilaDeProcessamento fila, ILogger<Program> log) =>
{
    var corpo = (byte[])http.Items[LeitorDeCorpo.Chave]!;
    var (validada, erro) = ValidadorDeImagem.Validar(corpo);
    if (validada is null)
    {
        return Results.UnprocessableEntity(new { erro });
    }

    // Uma foto por vez: limita memória e CPU (imagens grandes ocupam centenas de MB enquanto processam).
    if (!await fila.EntrarAsync(TimeSpan.FromSeconds(30), http.RequestAborted))
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }

    try
    {
        // Processa o arquivo como chegou (a orientação da câmera ainda está nele); a regravação descarta o resto.
        var processada = Processador.Processar(corpo);
        var gravada = await acervo.GravarAsync(processada, http.RequestAborted);
        Registro.FotoGravada(log, gravada.Id, gravada.Largura, gravada.Altura, gravada.Bytes);
        return Results.Created($"/v/{gravada.Id}/{Versoes.Grande}.webp", gravada);
    }
    catch (ImagemInvalidaException)
    {
        return Results.UnprocessableEntity(new { erro = "O arquivo está corrompido ou não é uma imagem válida." });
    }
    finally
    {
        fila.Sair();
    }
});

interno.MapDelete("/fotos/{id}", (string id, Acervo acervo, ILogger<Program> log) =>
{
    if (!Versoes.IdValido(id))
    {
        return Results.NotFound();
    }
    var existia = acervo.Apagar(id);
    Registro.FotoApagada(log, id, existia);
    return Results.NoContent();
});

interno.MapGet("/fotos", (int? pagina, Acervo acervo) => Results.Ok(acervo.Listar(pagina ?? 1)));
interno.MapGet("/uso", (Acervo acervo) => Results.Ok(acervo.Uso()));

app.MapFallback(() => Results.NotFound());

app.Run();

public partial class Program;
