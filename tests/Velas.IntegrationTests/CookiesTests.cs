namespace Velas.IntegrationTests;

[Collection(ColecaoDoBanco.Nome)]
public sealed class CookiesTests : IDisposable
{
    private readonly HttpClient _cliente;

    private readonly FabricaDaLoja _fabricaPropria;

    public CookiesTests(BancoDeTeste banco)
    {
        _fabricaPropria = new FabricaDaLoja(banco);
        _cliente = _fabricaPropria.ClienteHttps();
    }

    public void Dispose() => _fabricaPropria.Dispose();

    [Fact]
    public async Task Cookie_antiforgery_e_host_only_seguro_httponly_e_samesite_strict()
    {
        using var resposta = await _cliente.GetAsync(new Uri("/", UriKind.Relative));

        Assert.True(resposta.Headers.TryGetValues("Set-Cookie", out var cookies));
        var antiforgery = Assert.Single(cookies, c => c.StartsWith("__Host-velas-af=", StringComparison.Ordinal));
        var atributos = antiforgery.ToLowerInvariant();
        Assert.Contains("; secure", atributos, StringComparison.Ordinal);
        Assert.Contains("; httponly", atributos, StringComparison.Ordinal);
        Assert.Contains("; samesite=strict", atributos, StringComparison.Ordinal);
        Assert.Contains("; path=/", atributos, StringComparison.Ordinal);
        Assert.DoesNotContain("domain=", atributos, StringComparison.Ordinal);
    }
}
