using System.Buffers;

namespace Velas.Imagens;

/// <summary>Garante uma foto processada por vez.</summary>
internal sealed class FilaDeProcessamento : IDisposable
{
    private readonly SemaphoreSlim _vaga = new(1, 1);

    public void Dispose() => _vaga.Dispose();

    public Task<bool> EntrarAsync(TimeSpan espera, CancellationToken ct) => _vaga.WaitAsync(espera, ct);

    public void Sair() => _vaga.Release();
}

internal static class LeitorDeCorpo
{
    public const string Chave = "velas.corpo";

    /// <summary>Lê o corpo inteiro até <paramref name="maximo"/> bytes; null se passar disso.</summary>
    public static async Task<byte[]?> LerAsync(HttpRequest requisicao, int maximo, CancellationToken ct)
    {
        if (requisicao.ContentLength > maximo)
        {
            return null;
        }

        using var memoria = new MemoryStream();
        var buffer = ArrayPool<byte>.Shared.Rent(81920);
        try
        {
            int lidos;
            while ((lidos = await requisicao.Body.ReadAsync(buffer, ct)) > 0)
            {
                if (memoria.Length + lidos > maximo)
                {
                    return null;
                }
                memoria.Write(buffer, 0, lidos);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
        return memoria.ToArray();
    }
}

internal static class CabecalhosDeSeguranca
{
    public static Task Aplicar(HttpContext contexto, Func<Task> proximo)
    {
        contexto.Response.OnStarting(() =>
        {
            var h = contexto.Response.Headers;
            h.XContentTypeOptions = "nosniff";
            // Mesmo aberta direto numa aba, nada roda: sem scripts, sem estilos, em sandbox.
            h.ContentSecurityPolicy = "default-src 'none'; sandbox";
            h.XFrameOptions = "DENY";
            h["Referrer-Policy"] = "no-referrer";
            if (!h.ContainsKey("Cross-Origin-Resource-Policy"))
            {
                h["Cross-Origin-Resource-Policy"] = "same-origin";
            }
            return Task.CompletedTask;
        });
        return proximo();
    }
}

internal static partial class Registro
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Foto {Id} gravada ({Largura}x{Altura}, {Bytes} bytes).")]
    public static partial void FotoGravada(ILogger logger, string id, int largura, int altura, long bytes);

    [LoggerMessage(Level = LogLevel.Information, Message = "Foto {Id} apagada (existia: {Existia}).")]
    public static partial void FotoApagada(ILogger logger, string id, bool existia);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Assinatura inválida em {Metodo} {Caminho}.")]
    public static partial void AssinaturaInvalida(ILogger logger, string metodo, string caminho);
}

internal static class Comandos
{
    public static async Task<int> RegerarVersoesAsync(Acervo acervo, TextWriter saida)
    {
        var (ok, falhas) = (0, 0);
        foreach (var id in acervo.Ids())
        {
            try
            {
                var original = await acervo.LerOriginalAsync(id, CancellationToken.None);
                await acervo.SubstituirVersoesAsync(id, Processador.Regerar(original), CancellationToken.None);
                ok++;
            }
            catch (Exception e) when (e is IOException or ImagemInvalidaException)
            {
                falhas++;
                await saida.WriteLineAsync($"Falha em {id}: {e.GetType().Name}");
            }
        }
        await saida.WriteLineAsync($"Versões regeradas: {ok}. Falhas: {falhas}.");
        return falhas == 0 ? 0 : 1;
    }
}
