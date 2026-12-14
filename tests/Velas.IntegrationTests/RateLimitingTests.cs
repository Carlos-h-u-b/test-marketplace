using System.Net;

namespace Velas.IntegrationTests;

[Collection(ColecaoDoBanco.Nome)]
public sealed class RateLimitingTests : IDisposable
{
    private readonly FabricaDaLoja _fabrica;

    public RateLimitingTests(BancoDeTeste banco) =>
        _fabrica = new FabricaDaLoja(banco).ComConfiguracao("Seguranca:LimiteGlobalPorMinuto", "3");

    [Fact]
    public async Task Excesso_de_requisicoes_do_mesmo_cliente_recebe_429()
    {
        using var cliente = _fabrica.ClienteHttps();

        for (var i = 0; i < 3; i++)
        {
            using var ok = await cliente.GetAsync(new Uri("/", UriKind.Relative));
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        using var bloqueada = await cliente.GetAsync(new Uri("/", UriKind.Relative));
        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueada.StatusCode);
    }

    public void Dispose() => _fabrica.Dispose();
}
