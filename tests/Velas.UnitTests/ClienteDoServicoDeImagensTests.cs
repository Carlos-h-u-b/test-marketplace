using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Velas.Application.Imagens;
using Velas.Imagens.Contratos;
using Velas.Infrastructure.Imagens;

namespace Velas.UnitTests;

/// <summary>O cliente da loja assina como o serviço de imagens espera, e nada vaza para fora dele.</summary>
public class ClienteDoServicoDeImagensTests
{
    private static readonly byte[] Segredo = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
    private const string IdValido = "0193c3f0000070008000000000000001";

    [Fact]
    public async Task Envio_e_assinado_com_metodo_caminho_data_e_corpo()
    {
        var servidor = new ServidorFalso(HttpStatusCode.Created,
            $$"""{"id":"{{IdValido}}","largura":10,"altura":10,"bytes":3,"sha256":"x","versoes":["mini","p","m","g"]}""");
        var cliente = Criar(servidor);

        var foto = await cliente.EnviarAsync([1, 2, 3]);

        Assert.Equal(IdValido, foto.Id);
        Assert.Equal("http://imagens:8081/interno/fotos", servidor.Endereco);
        Assert.True(servidor.AssinaturaConfere);
        Assert.DoesNotContain(Convert.ToBase64String(Segredo), servidor.TudoQueChegou, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Exclusao_e_listagem_tambem_sao_assinadas()
    {
        var servidor = new ServidorFalso(HttpStatusCode.OK, """{"fotos":[],"pagina":1,"temMais":false}""");
        var cliente = Criar(servidor);

        await cliente.ListarTodasAsync();
        Assert.True(servidor.AssinaturaConfere);
        Assert.Equal("http://imagens:8081/interno/fotos?pagina=1", servidor.Endereco);

        servidor.Status = HttpStatusCode.NoContent;
        await cliente.ExcluirAsync(IdValido);
        Assert.True(servidor.AssinaturaConfere);
        Assert.Equal($"http://imagens:8081/interno/fotos/{IdValido}", servidor.Endereco);
    }

    [Fact]
    public async Task Id_invalido_nunca_vira_requisicao()
    {
        var servidor = new ServidorFalso(HttpStatusCode.NoContent, "");
        var cliente = Criar(servidor);

        await cliente.ExcluirAsync("../../interno/uso");

        Assert.Null(servidor.Endereco);
        Assert.Throws<ArgumentException>(() => cliente.Url("../x", "g"));
        Assert.Throws<ArgumentException>(() => cliente.Url(IdValido, "original"));
        Assert.Equal($"https://img.minhaloja.com.br/v/{IdValido}/g.webp", cliente.Url(IdValido, "g"));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "{}")]
    [InlineData(HttpStatusCode.InternalServerError, "{}")]
    [InlineData(HttpStatusCode.Created, """{"id":"../../etc/passwd"}""")]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{"erro":"x"}""")]
    public async Task Respostas_ruins_viram_falha_controlada(HttpStatusCode status, string corpo)
    {
        var cliente = Criar(new ServidorFalso(status, corpo));

        await Assert.ThrowsAsync<FalhaNoServicoDeImagensException>(() => cliente.EnviarAsync([1]));
    }

    [Theory]
    [InlineData("http://imagens:8081/caminho", "https://img.x")]
    [InlineData("http://user:senha@imagens:8081", "https://img.x")]
    [InlineData("ftp://imagens", "https://img.x")]
    [InlineData("http://imagens:8081", "javascript:alert(1)")]
    public void Configuracao_invalida_e_recusada(string interno, string publico)
    {
        var opcoes = new OpcoesDoServicoDeImagens { EnderecoInterno = interno, EnderecoPublico = publico, Segredo = Convert.ToBase64String(Segredo) };

        Assert.Throws<InvalidOperationException>(() => opcoes.Validar());
    }

    private static ClienteDoServicoDeImagens Criar(ServidorFalso servidor) =>
        new(new HttpClient(servidor),
            new ConfiguracaoValidada(new Uri("http://imagens:8081"), new Uri("https://img.minhaloja.com.br"), Segredo),
            TimeProvider.System, NullLogger<ClienteDoServicoDeImagens>.Instance);

    private sealed class ServidorFalso(HttpStatusCode status, string resposta) : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = status;
        public string? Endereco { get; private set; }
        public bool AssinaturaConfere { get; private set; }
        public string TudoQueChegou { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Endereco = request.RequestUri!.ToString();
            var corpo = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
            TudoQueChegou = request.Headers + Encoding.UTF8.GetString(corpo);
            AssinaturaConfere = AssinaturaInterna.Conferir([Segredo], request.Method.Method, request.RequestUri.PathAndQuery,
                request.Headers.GetValues(AssinaturaInterna.CabecalhoData).Single(),
                request.Headers.GetValues(AssinaturaInterna.CabecalhoAssinatura).Single(), corpo, DateTimeOffset.UtcNow);
            return new HttpResponseMessage(Status) { Content = new StringContent(resposta, Encoding.UTF8, "application/json") };
        }
    }
}
