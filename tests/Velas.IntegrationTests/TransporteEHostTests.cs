using System.Net;

namespace Velas.IntegrationTests;

[Collection(ColecaoDoBanco.Nome)]
public sealed class TransporteEHostTests : IDisposable
{
    private readonly FabricaDaLoja _fabrica;

    public TransporteEHostTests(BancoDeTeste banco) => _fabrica = new FabricaDaLoja(banco);

    public void Dispose() => _fabrica.Dispose();

    [Fact]
    public async Task Http_e_redirecionado_permanentemente_para_https()
    {
        using var cliente = _fabrica.CreateClient(new() { BaseAddress = new Uri($"http://{FabricaDaLoja.Host}"), AllowAutoRedirect = false });

        using var resposta = await cliente.GetAsync(new Uri("/", UriKind.Relative));

        Assert.Equal(HttpStatusCode.PermanentRedirect, resposta.StatusCode);
        Assert.Equal("https", resposta.Headers.Location?.Scheme);
    }

    [Fact]
    public async Task Host_desconhecido_e_rejeitado()
    {
        using var cliente = _fabrica.ClienteHttps();
        using var requisicao = new HttpRequestMessage(HttpMethod.Get, "/");
        requisicao.Headers.Host = "site-falso.example";

        using var resposta = await cliente.SendAsync(requisicao);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/health/pronto")] // consulta o banco com o usuário da aplicação
    public async Task Health_check_responde_sem_detalhes(string caminho)
    {
        using var cliente = _fabrica.ClienteHttps();

        using var resposta = await cliente.GetAsync(new Uri(caminho, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Healthy", await resposta.Content.ReadAsStringAsync());
    }
}
