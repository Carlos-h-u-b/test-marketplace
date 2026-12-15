using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Velas.Application.Imagens;
using Velas.Infrastructure.Imagens;

namespace Velas.UnitTests;

public class ArmazenamentoCloudinaryTests
{
    private const string Segredo = "segredo-de-teste";

    private static readonly OpcoesDoCloudinary Opcoes = new()
    {
        CloudName = "minha-loja",
        ApiKey = "123456789012345",
        ApiSecret = Segredo,
    };

    private static readonly ImagemValidada Imagem = new([1, 2, 3], FormatoDeImagem.Png, 300, 300);

    [Fact]
    public async Task Upload_e_assinado_e_o_segredo_nunca_e_enviado()
    {
        var servidor = new ServidorFalso("""{"secure_url":"https://res.cloudinary.com/minha-loja/image/upload/v1/velas/abc.png","public_id":"velas/abc"}""");
        var armazenamento = Criar(servidor);

        var resultado = await armazenamento.EnviarAsync(Imagem, Guid.Parse("0193c3f0-0000-7000-8000-000000000001"));

        Assert.Equal("velas/abc", resultado.IdExterno);
        Assert.Equal("https://api.cloudinary.com/v1_1/minha-loja/image/upload", servidor.Endereco);
        Assert.DoesNotContain(Segredo, servidor.Corpo, StringComparison.Ordinal);

        var campos = servidor.Campos;
        Assert.Equal("123456789012345", campos["api_key"]);
        Assert.Equal("jpg,png,webp", campos["allowed_formats"]);
        var assinado = string.Join('&', campos
            .Where(c => c.Key is not ("api_key" or "signature" or "file"))
            .OrderBy(c => c.Key, StringComparer.Ordinal)
            .Select(c => $"{c.Key}={c.Value}")) + Segredo;
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(assinado))), campos["signature"]);
    }

    [Theory]
    [InlineData("""{"secure_url":"https://evil.example/x.png","public_id":"velas/abc"}""")]
    [InlineData("""{"secure_url":"http://res.cloudinary.com/minha-loja/image/upload/x.png","public_id":"velas/abc"}""")]
    [InlineData("""{"secure_url":"https://res.cloudinary.com/outra-conta/image/upload/x.png","public_id":"velas/abc"}""")]
    [InlineData("""{"public_id":"velas/abc"}""")]
    public async Task Recusa_resposta_com_url_fora_da_conta(string resposta)
    {
        var armazenamento = Criar(new ServidorFalso(resposta));

        await Assert.ThrowsAsync<FalhaNoArmazenamentoException>(() => armazenamento.EnviarAsync(Imagem, Guid.NewGuid()));
    }

    [Fact]
    public async Task Erro_do_cloudinary_vira_falha_generica()
    {
        var armazenamento = Criar(new ServidorFalso("""{"error":{"message":"Invalid Signature"}}""", HttpStatusCode.Unauthorized));

        await Assert.ThrowsAsync<FalhaNoArmazenamentoException>(() => armazenamento.EnviarAsync(Imagem, Guid.NewGuid()));
    }

    [Theory]
    [InlineData("minha-loja.evil.com/x", "123456789012345")]
    [InlineData("MinhaLoja", "123456789012345")]
    [InlineData("minha-loja", "abc")]
    public void Configuracao_que_poderia_desviar_o_envio_e_recusada(string cloudName, string apiKey)
    {
        var opcoes = new OpcoesDoCloudinary { CloudName = cloudName, ApiKey = apiKey, ApiSecret = "x" };

        Assert.Throws<InvalidOperationException>(opcoes.Validar);
    }

    private static ArmazenamentoCloudinary Criar(ServidorFalso servidor) =>
        new(new HttpClient(servidor), Options.Create(Opcoes), TimeProvider.System, NullLogger<ArmazenamentoCloudinary>.Instance);

    private sealed class ServidorFalso(string resposta, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public string? Endereco { get; private set; }
        public string Corpo { get; private set; } = "";
        public Dictionary<string, string> Campos { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Endereco = request.RequestUri!.ToString();
            Corpo = await request.Content!.ReadAsStringAsync(cancellationToken);
            if (request.Content is MultipartFormDataContent partes)
            {
                foreach (var parte in partes)
                {
                    var nome = parte.Headers.ContentDisposition!.Name!.Trim('"');
                    Campos[nome] = nome == "file" ? "(arquivo)" : await parte.ReadAsStringAsync(cancellationToken);
                }
            }
            return new HttpResponseMessage(status) { Content = new StringContent(resposta, Encoding.UTF8, "application/json") };
        }
    }
}
