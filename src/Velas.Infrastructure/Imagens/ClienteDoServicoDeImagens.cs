using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Velas.Application.Imagens;
using Velas.Imagens.Contratos;

namespace Velas.Infrastructure.Imagens;

/// <summary>Fala com a API interna do Velas.Imagens, assinando cada requisição (HMAC).</summary>
internal sealed partial class ClienteDoServicoDeImagens : IArmazenamentoDeImagens
{
    private readonly HttpClient _http;
    private readonly byte[] _segredo;
    private readonly string _publico;
    private readonly TimeProvider _relogio;
    private readonly ILogger<ClienteDoServicoDeImagens> _log;

    public ClienteDoServicoDeImagens(HttpClient http, ConfiguracaoValidada configuracao, TimeProvider relogio, ILogger<ClienteDoServicoDeImagens> log)
    {
        _http = http;
        _http.BaseAddress = configuracao.Interno;
        _segredo = configuracao.Segredo;
        _publico = configuracao.Publico.ToString().TrimEnd('/');
        _relogio = relogio;
        _log = log;
    }

    public bool Configurado => true;

    public string? Origem => new Uri(_publico).GetLeftPart(UriPartial.Authority);

    public async Task<FotoArmazenada> EnviarAsync(byte[] arquivo, CancellationToken ct = default)
    {
        using var resposta = await EnviarAssinadoAsync(HttpMethod.Post, "/interno/fotos", arquivo, ct);
        if (resposta.StatusCode == HttpStatusCode.UnprocessableEntity)
        {
            throw new FalhaNoServicoDeImagensException("O serviço de imagens recusou o arquivo: não é uma foto válida.");
        }
        Garantir(resposta, "envio");

        var foto = await resposta.Content.ReadFromJsonAsync<FotoArmazenada>(ct);
        return foto is not null && Versoes.IdValido(foto.Id)
            ? foto
            : throw new FalhaNoServicoDeImagensException();
    }

    public async Task ExcluirAsync(string id, CancellationToken ct = default)
    {
        if (!Versoes.IdValido(id))
        {
            return;
        }
        using var resposta = await EnviarAssinadoAsync(HttpMethod.Delete, $"/interno/fotos/{id}", [], ct);
        Garantir(resposta, "exclusão");
    }

    public async Task<IReadOnlyList<FotoListada>> ListarTodasAsync(CancellationToken ct = default)
    {
        var todas = new List<FotoListada>();
        for (var pagina = 1; pagina <= 500; pagina++)
        {
            using var resposta = await EnviarAssinadoAsync(HttpMethod.Get, $"/interno/fotos?pagina={pagina.ToString(CultureInfo.InvariantCulture)}", [], ct);
            Garantir(resposta, "listagem");
            var dados = await resposta.Content.ReadFromJsonAsync<PaginaDeFotos>(ct) ?? throw new FalhaNoServicoDeImagensException();
            todas.AddRange(dados.Fotos.Where(f => Versoes.IdValido(f.Id)));
            if (!dados.TemMais)
            {
                break;
            }
        }
        return todas;
    }

    public async Task<UsoDoDisco> UsoAsync(CancellationToken ct = default)
    {
        using var resposta = await EnviarAssinadoAsync(HttpMethod.Get, "/interno/uso", [], ct);
        Garantir(resposta, "uso");
        return await resposta.Content.ReadFromJsonAsync<UsoDoDisco>(ct) ?? throw new FalhaNoServicoDeImagensException();
    }

    public string Url(string id, string versao) =>
        Versoes.IdValido(id) && Versoes.Publicas.Contains(versao)
            ? $"{_publico}/v/{id}/{versao}.webp"
            : throw new ArgumentException("Foto ou versão inválida.");

    private async Task<HttpResponseMessage> EnviarAssinadoAsync(HttpMethod metodo, string caminho, byte[] corpo, CancellationToken ct)
    {
        var data = _relogio.GetUtcNow().ToUnixTimeSeconds();
        using var requisicao = new HttpRequestMessage(metodo, caminho);
        if (metodo == HttpMethod.Post)
        {
            requisicao.Content = new ByteArrayContent(corpo);
            requisicao.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        }
        requisicao.Headers.Add(AssinaturaInterna.CabecalhoData, data.ToString(CultureInfo.InvariantCulture));
        requisicao.Headers.Add(AssinaturaInterna.CabecalhoAssinatura, AssinaturaInterna.Calcular(_segredo, metodo.Method, caminho, data, corpo));

        try
        {
            return await _http.SendAsync(requisicao, ct);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            LogFora(_log, metodo.Method, e.GetType().Name);
            throw new FalhaNoServicoDeImagensException();
        }
    }

    private void Garantir(HttpResponseMessage resposta, string operacao)
    {
        if (!resposta.IsSuccessStatusCode)
        {
            LogRecusa(_log, operacao, (int)resposta.StatusCode);
            throw new FalhaNoServicoDeImagensException();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Serviço de imagens respondeu {Status} na operação {Operacao}.")]
    private static partial void LogRecusa(ILogger logger, string operacao, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Serviço de imagens fora do alcance ({Metodo}): {Erro}.")]
    private static partial void LogFora(ILogger logger, string metodo, string erro);
}

internal sealed record ConfiguracaoValidada(Uri Interno, Uri Publico, byte[] Segredo);

/// <summary>Envio de fotos desligado: o serviço de imagens não foi configurado.</summary>
internal sealed class ImagensNaoConfiguradas : IArmazenamentoDeImagens
{
    public bool Configurado => false;
    public string? Origem => null;

    public Task<FotoArmazenada> EnviarAsync(byte[] arquivo, CancellationToken ct = default) =>
        throw new FalhaNoServicoDeImagensException("O envio de fotos ainda não foi configurado.");

    public Task ExcluirAsync(string id, CancellationToken ct = default) => Task.CompletedTask;

    public Task<IReadOnlyList<FotoListada>> ListarTodasAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<FotoListada>>([]);

    public Task<UsoDoDisco> UsoAsync(CancellationToken ct = default) =>
        throw new FalhaNoServicoDeImagensException("O envio de fotos ainda não foi configurado.");

    public string Url(string id, string versao) => "";
}
