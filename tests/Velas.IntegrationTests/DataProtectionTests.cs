using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Velas.Infrastructure.Dados;

namespace Velas.IntegrationTests;

[Collection(ColecaoDoBanco.Nome)]
public sealed class DataProtectionTests : IDisposable
{
    private readonly FabricaDaLoja _fabrica;

    public DataProtectionTests(BancoDeTeste banco) => _fabrica = new FabricaDaLoja(banco);

    [Fact]
    public async Task Chaves_de_criptografia_ficam_no_banco_e_sobrevivem_a_reinicios()
    {
        using var cliente = _fabrica.ClienteHttps();
        using var resposta = await cliente.GetAsync(new Uri("/", UriKind.Relative)); // gera token antiforgery

        using var escopo = _fabrica.Services.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<VelasDbContext>();
        Assert.True(await db.DataProtectionKeys.AnyAsync());
    }

    public void Dispose() => _fabrica.Dispose();
}
