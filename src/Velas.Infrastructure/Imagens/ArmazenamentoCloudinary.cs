using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Velas.Application.Imagens;

namespace Velas.Infrastructure.Imagens;

/// <summary>
/// Envio assinado pelo servidor para a API de upload do Cloudinary, sem SDK (menos dependências).
/// O segredo só é usado para calcular a assinatura (SHA-256) e nunca sai do servidor nem vai para logs.
/// </summary>
internal sealed partial class ArmazenamentoCloudinary : IArmazenamentoDeImagens
{
    private readonly HttpClient _http;
    private readonly OpcoesDoCloudinary _opcoes;
    private readonly TimeProvider _relogio;
    private readonly ILogger<ArmazenamentoCloudinary> _log;

    public ArmazenamentoCloudinary(HttpClient http, IOptions<OpcoesDoCloudinary> opcoes, TimeProvider relogio, ILogger<ArmazenamentoCloudinary> log)
    {
        _opcoes = opcoes.Value;
        _opcoes.Validar();
        _http = http;
        _relogio = relogio;
        _log = log;
    }

    public bool Configurado => true;

    public string? Origem => "https://res.cloudinary.com";

    public async Task<ImagemArmazenada> EnviarAsync(ImagemValidada imagem, Guid id, CancellationToken ct = default)
    {
        var parametros = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["allowed_formats"] = "jpg,png,webp",
            ["folder"] = _opcoes.Pasta,
            ["overwrite"] = "false",
            ["public_id"] = id.ToString("N"),
            // Transformação na entrada: limita o tamanho e regrava a imagem no Cloudinary (que também descarta metadados).
            ["transformation"] = "c_limit,w_2400,h_2400",
        };

        using var corpo = new MultipartFormDataContent();
        foreach (var (nome, valor) in Assinar(parametros))
        {
            corpo.Add(new StringContent(valor), nome);
        }
        var arquivo = new ByteArrayContent(imagem.Conteudo);
        arquivo.Headers.ContentType = new MediaTypeHeaderValue(imagem.TipoMime);
        corpo.Add(arquivo, "file", $"{id:N}.{imagem.Extensao}");

        using var resposta = await _http.PostAsync(Endereco("upload"), corpo, ct);
        if (!resposta.IsSuccessStatusCode)
        {
            LogFalha(_log, "upload", (int)resposta.StatusCode);
            throw new FalhaNoArmazenamentoException();
        }

        var dados = await resposta.Content.ReadFromJsonAsync<RespostaDeUpload>(ct);
        var prefixo = $"https://res.cloudinary.com/{_opcoes.CloudName}/image/upload/";
        if (dados?.SecureUrl is not { } url || dados.PublicId is not { } publicId ||
            !url.StartsWith(prefixo, StringComparison.Ordinal) || !Uri.TryCreate(url, UriKind.Absolute, out _))
        {
            LogFalha(_log, "upload (resposta inesperada)", (int)resposta.StatusCode);
            throw new FalhaNoArmazenamentoException();
        }

        return new ImagemArmazenada(url, publicId);
    }

    public async Task ExcluirAsync(string idExterno, CancellationToken ct = default)
    {
        var parametros = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["invalidate"] = "true",
            ["public_id"] = idExterno,
        };

        using var corpo = new FormUrlEncodedContent(Assinar(parametros));
        using var resposta = await _http.PostAsync(Endereco("destroy"), corpo, ct);
        if (!resposta.IsSuccessStatusCode)
        {
            LogFalha(_log, "destroy", (int)resposta.StatusCode);
            throw new FalhaNoArmazenamentoException();
        }
    }

    private Uri Endereco(string acao) => new($"https://api.cloudinary.com/v1_1/{_opcoes.CloudName}/image/{acao}");

    /// <summary>Assinatura do Cloudinary: parâmetros em ordem alfabética "a=1&amp;b=2" + segredo, SHA-256 em hexadecimal.</summary>
    private List<KeyValuePair<string, string>> Assinar(SortedDictionary<string, string> parametros)
    {
        parametros["timestamp"] = _relogio.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var texto = string.Join('&', parametros.Select(p => $"{p.Key}={p.Value}")) + _opcoes.ApiSecret;
        var assinatura = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));

        var campos = parametros.ToList();
        campos.Add(new("api_key", _opcoes.ApiKey!));
        campos.Add(new("signature", assinatura));
        return campos;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cloudinary recusou a operação {Operacao} (HTTP {Status}).")]
    private static partial void LogFalha(ILogger logger, string operacao, int status);

    private sealed record RespostaDeUpload(
        [property: JsonPropertyName("secure_url")] string? SecureUrl,
        [property: JsonPropertyName("public_id")] string? PublicId);
}

/// <summary>Imagens desligadas: as credenciais do Cloudinary não foram configuradas.</summary>
internal sealed class ArmazenamentoNaoConfigurado : IArmazenamentoDeImagens
{
    public bool Configurado => false;
    public string? Origem => null;

    public Task<ImagemArmazenada> EnviarAsync(ImagemValidada imagem, Guid id, CancellationToken ct = default) =>
        throw new FalhaNoArmazenamentoException();

    public Task ExcluirAsync(string idExterno, CancellationToken ct = default) => Task.CompletedTask;
}

public sealed class FalhaNoArmazenamentoException : Exception
{
    public FalhaNoArmazenamentoException() : base("Não foi possível falar com o serviço de imagens.") { }
}
