using System.Net;

namespace Velas.IntegrationTests;

public class TransporteEHostTests : IClassFixture<FabricaDaLoja>
{
    private readonly FabricaDaLoja _fabrica;

    public TransporteEHostTests(FabricaDaLoja fabrica) => _fabrica = fabrica;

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

    [Fact]
    public async Task Health_check_responde_sem_detalhes()
    {
        using var cliente = _fabrica.ClienteHttps();

        using var resposta = await cliente.GetAsync(new Uri("/health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Healthy", await resposta.Content.ReadAsStringAsync());
    }
}
